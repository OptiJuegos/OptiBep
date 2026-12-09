using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    // Universal Built-in renderer costs common in 2D games: OnRenderImage effects on
    // cameras, and auxiliary cameras that draw into game RenderTextures before the
    // main camera (blurred backgrounds, minimaps). Every write captures the game
    // value first and is restored when its option is turned off.
    internal sealed class Render2DOptimizer
    {
        private const float ScanInterval = 1.5f;
        private const float IdentityInterval = 0.25f;

        private static readonly Func<object, string, object> ReadMember = ReflectionUtil.GetMember;
        private static readonly string[] DownsampleMember = { "downsample" };

        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;
        private readonly Dictionary<Type, EffectType> effectTypes = new Dictionary<Type, EffectType>();
        private readonly Dictionary<Behaviour, EffectState> effects = new Dictionary<Behaviour, EffectState>();
        private readonly Dictionary<RenderTexture, TextureState> textures = new Dictionary<RenderTexture, TextureState>();
        private readonly Dictionary<Camera, CameraState> throttled = new Dictionary<Camera, CameraState>();
        private readonly List<Camera> offscreen = new List<Camera>();
        private readonly HashSet<Behaviour> seenEffects = new HashSet<Behaviour>();
        private readonly HashSet<RenderTexture> seenTextures = new HashSet<RenderTexture>();
        private readonly List<object> stale = new List<object>();
        private readonly int[] kindCounts = new int[Render2DPolicy.KindCount];
        private bool sceneEnabled;
        private float nextScan;
        private float nextIdentityCheck;
        private bool warningLogged;
        private int foundEffects;
        private int identityEffects;
        private int passEffects;
        private int qualityEffects;
        private int offscreenFound;
        private int detectedCameras;
        private float nextDetect;
        private string lastReport;
        private float nextReportTime;

        internal Render2DOptimizer(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
            this.logger = logger;
        }

        internal string Status
        {
            get
            {
                if (!sceneEnabled || !IsActive())
                    return "Off (game values unchanged)";
                int disabled = 0, identity = 0, tuned = 0;
                foreach (KeyValuePair<Behaviour, EffectState> pair in effects)
                {
                    if (pair.Value.DisableActive)
                    {
                        if (pair.Value.IdentityNow && !pair.Value.Disable) identity++;
                        else disabled++;
                    }
                    if (pair.Value.Overrides.Count > 0) tuned++;
                }
                return "Image effects " + foundEffects +
                    " (bloom " + kindCounts[(int)ImageEffectKind.Bloom] +
                    ", grain " + kindCounts[(int)ImageEffectKind.Grain] +
                    ", lens " + kindCounts[(int)ImageEffectKind.Lens] +
                    ", blur " + kindCounts[(int)ImageEffectKind.Blur] +
                    ", grading " + kindCounts[(int)ImageEffectKind.Grading] +
                    ", adjust " + kindCounts[(int)ImageEffectKind.Adjustment] +
                    ", other " + kindCounts[(int)ImageEffectKind.Other] +
                    "); disabled " + disabled + ", no-op skipped " + identity + ", cheaper " + tuned +
                    ". Offscreen cameras " + offscreen.Count + ", textures scaled " + textures.Count +
                    ", throttled " + throttled.Count + ".";
            }
        }

        internal void EnableSceneScanning() { sceneEnabled = true; }

        internal int DetectedEffects(ImageEffectKind kind) { return kindCounts[(int)kind]; }
        internal int DetectedIdentityEffects { get { return identityEffects; } }
        internal int DetectedPassEffects { get { return passEffects; } }
        internal int DetectedQualityEffects { get { return qualityEffects; } }
        internal int DetectedOffscreenCameras { get { return offscreenFound; } }
        internal int DetectedCameras { get { return detectedCameras; } }
        internal int DetectedImageEffects { get { return foundEffects; } }

        // Read-only count for the menu while the optimizer is off; Scan keeps it current otherwise.
        internal void Detect() { Detect(false); }

        // Explicit scene probe: never enters Scan(), which may apply render overrides.
        internal void ScanNow() { Detect(true); }

        private void Detect(bool force)
        {
            if (!force && (!sceneEnabled || IsActive() || Time.unscaledTime < nextDetect)) return;
            nextDetect = Time.unscaledTime + 2f;
            Camera[] cameras;
            try { cameras = UnityEngine.Object.FindObjectsOfType<Camera>(); }
            catch (Exception ex) { WarnOnce(ex); return; }
            Camera main = null;
            try { main = Camera.main; }
            catch { }
            float mainDepth = main != null ? main.depth : 0f;

            ResetCounts();
            detectedCameras = cameras.Length;
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera camera = cameras[i];
                if (camera == null) continue;
                try
                {
                    List<MonoBehaviour> behaviours = Render2DInterop.GetBehaviours(camera);
                    for (int j = 0; j < behaviours.Count; j++)
                    {
                        if (behaviours[j] == null) continue;
                        Type runtimeType;
                        Render2DInterop.ResolveTarget(behaviours[j], out runtimeType);
                        EffectType type = GetEffectType(runtimeType);
                        if (type.RendersImage) CountEffect(type);
                    }
                    if (IsOffscreenCamera(camera, main, mainDepth)) offscreenFound++;
                }
                catch (Exception ex) { WarnOnce(ex); }
            }
        }

        internal void Update()
        {
            if (!sceneEnabled) return;
            if (!IsActive())
            {
                if (effects.Count != 0 || textures.Count != 0 || throttled.Count != 0) RestoreAll();
                return;
            }
            float now = Time.unscaledTime;
            if (now >= nextScan) Scan();
            if (now >= nextIdentityCheck)
            {
                nextIdentityCheck = now + IdentityInterval;
                RefreshIdentity();
            }
            // Games re-enable their effects on scene loads, so hold the override every frame.
            EnforceEffects();
            ThrottleCameras();
        }

        internal void ApplyScene()
        {
            if (!sceneEnabled) return;
            if (!IsActive())
            {
                RestoreAll();
                return;
            }
            Scan();
            RefreshIdentity();
            EnforceEffects();
        }

        internal void RestoreAll()
        {
            foreach (KeyValuePair<Behaviour, EffectState> pair in effects)
            {
                if (pair.Key == null) continue;
                try { RestoreEffect(pair.Key, pair.Value); }
                catch (Exception ex) { WarnOnce(ex); }
            }
            foreach (KeyValuePair<RenderTexture, TextureState> pair in textures)
            {
                if (pair.Key == null) continue;
                try { Resize(pair.Key, pair.Value.BaseWidth, pair.Value.BaseHeight); }
                catch (Exception ex) { WarnOnce(ex); }
            }
            foreach (KeyValuePair<Camera, CameraState> pair in throttled)
            {
                if (pair.Key == null) continue;
                try { pair.Key.enabled = pair.Value.Baseline; }
                catch (Exception ex) { WarnOnce(ex); }
            }
            effects.Clear();
            textures.Clear();
            throttled.Clear();
            offscreen.Clear();
            ResetCounts();
            detectedCameras = 0;
            nextScan = 0f;
            nextDetect = 0f;
            lastReport = null;
        }

        private void ResetCounts()
        {
            Array.Clear(kindCounts, 0, kindCounts.Length);
            foundEffects = identityEffects = passEffects = qualityEffects = offscreenFound = 0;
        }

        private void CountEffect(EffectType type)
        {
            foundEffects++;
            kindCounts[(int)type.Kind]++;
            if (type.HasIdentityRule) identityEffects++;
            if (type.HasPassMember) passEffects++;
            if (type.HasQualityMember) qualityEffects++;
        }

        private static bool IsOffscreenCamera(Camera camera, Camera main, float mainDepth)
        {
            RenderTexture target = camera.targetTexture;
            if (target == null || LegacyRenderTextureBackend.IsOptiBepTarget(target)) return false;
            bool isMain = camera == main || IsMainTagged(camera);
            return Render2DPolicy.IsOffscreenCandidate(camera.name, isMain, main != null, camera.depth, mainDepth);
        }

        private bool IsActive()
        {
            return settings.Enabled.Value && (settings.NoBloom.Value || settings.Render2DEnabled.Value);
        }

        private bool RenderActive()
        {
            return settings.Enabled.Value && settings.Render2DEnabled.Value;
        }

        private void Scan()
        {
            nextScan = Time.unscaledTime + ScanInterval;
            Camera[] cameras;
            try { cameras = UnityEngine.Object.FindObjectsOfType<Camera>(); }
            catch (Exception ex) { WarnOnce(ex); return; }

            Camera main = null;
            try { main = Camera.main; }
            catch { }
            float mainDepth = main != null ? main.depth : 0f;
            bool render = RenderActive();
            float scale = render ? Mathf.Clamp(settings.Render2DOffscreenCameraScale.Value, 0.25f, 1f) : 1f;

            seenEffects.Clear();
            seenTextures.Clear();
            offscreen.Clear();
            ResetCounts();
            detectedCameras = cameras.Length;

            for (int i = 0; i < cameras.Length; i++)
            {
                Camera camera = cameras[i];
                if (camera == null) continue;
                try
                {
                    ScanEffects(camera);
                    if (!IsOffscreenCamera(camera, main, mainDepth)) continue;
                    offscreen.Add(camera);
                    if (seenTextures.Add(camera.targetTexture)) ApplyTexture(camera.targetTexture, scale);
                }
                catch (Exception ex) { WarnOnce(ex); }
            }

            KeepThrottledCameras();
            offscreenFound = offscreen.Count;
            ReleaseStale();
            ReportStatus();
        }

        private void ScanEffects(Camera camera)
        {
            List<MonoBehaviour> behaviours = Render2DInterop.GetBehaviours(camera);
            bool render = RenderActive();
            for (int i = 0; i < behaviours.Count; i++)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (behaviour == null) continue;
                Type runtimeType;
                object target = Render2DInterop.ResolveTarget(behaviour, out runtimeType);
                EffectType type = GetEffectType(runtimeType);
                if (!type.RendersImage) continue;
                CountEffect(type);

                EffectState state;
                if (!effects.TryGetValue(behaviour, out state))
                    state = new EffectState(type);
                state.Target = target;
                state.Disable = WantsDisable(type);
                state.Identity = render && settings.Render2DSkipIdentityEffects.Value && type.HasIdentityRule;
                // A disabled effect costs nothing; keep its members at game values.
                ApplyTuning(target, state, render && !state.Disable);

                if (state.Disable || state.Identity || state.DisableActive || state.Overrides.Count > 0)
                {
                    effects[behaviour] = state;
                    seenEffects.Add(behaviour);
                }
            }
        }

        private bool WantsDisable(EffectType type)
        {
            bool render = RenderActive();
            switch (type.Kind)
            {
                // Exact Bloom types stay owned by EffectsOptimizer under the same NoBloom switch.
                case ImageEffectKind.Bloom:
                    return settings.Enabled.Value && settings.NoBloom.Value && !EffectsOptimizer.IsBloomType(type.FullName);
                case ImageEffectKind.Grain: return render && settings.Render2DDisableFilmGrain.Value;
                case ImageEffectKind.Lens: return render && settings.Render2DDisableLensEffects.Value;
                case ImageEffectKind.Blur: return render && settings.Render2DDisableBlurEffects.Value;
                case ImageEffectKind.Grading: return render && settings.Render2DDisableColorGrading.Value;
                default: return false;
            }
        }

        private void ApplyTuning(object effect, EffectState state, bool render)
        {
            int maxIterations = render ? settings.Render2DMaxEffectIterations.Value : 0;
            bool cheap = render && settings.Render2DCheapEffectQuality.Value;
            for (int i = 0; i < Render2DPolicy.IterationMembers.Length; i++)
                TuneInt(effect, state, Render2DPolicy.IterationMembers[i], maxIterations, false);
            TuneInt(effect, state, DownsampleMember[0], cheap ? 1 : 0, true);
            for (int i = 0; i < Render2DPolicy.QualityEnumMembers.Length; i++)
                TuneEnum(effect, state, Render2DPolicy.QualityEnumMembers[i], cheap);
        }

        private static void TuneInt(object effect, EffectState state, string member, int parameter, bool downsample)
        {
            FieldOverride existing = state.Find(member);
            if (parameter <= 0 && existing == null) return;
            object current = ReflectionUtil.GetMember(effect, member);
            if (!(current is int)) return;
            int value = (int)current;
            // The game wrote a new value since our last write: treat it as the new baseline.
            if (existing != null && !current.Equals(existing.Written)) existing.Baseline = value;
            int baseline = existing != null ? (int)existing.Baseline : value;
            int target = parameter <= 0 ? baseline :
                downsample ? Render2DPolicy.CheapDownsample(baseline) : Render2DPolicy.ClampIterations(baseline, parameter);
            ApplyOverride(effect, state, existing, member, current, baseline, target);
        }

        private static void TuneEnum(object effect, EffectState state, string member, bool cheap)
        {
            FieldOverride existing = state.Find(member);
            if (!cheap && existing == null) return;
            object current = ReflectionUtil.GetMember(effect, member);
            if (current == null || !current.GetType().IsEnum) return;
            if (existing != null && !current.Equals(existing.Written)) existing.Baseline = current;
            object baseline = existing != null ? existing.Baseline : current;
            object target = baseline;
            if (cheap)
            {
                string name = Render2DPolicy.CheapEnumName(Enum.GetNames(current.GetType()));
                if (name != null) target = Enum.Parse(current.GetType(), name);
            }
            ApplyOverride(effect, state, existing, member, current, baseline, target);
        }

        private static void ApplyOverride(object effect, EffectState state, FieldOverride existing,
            string member, object current, object baseline, object target)
        {
            if (!target.Equals(baseline))
            {
                if (!target.Equals(current) && !ReflectionUtil.SetMember(effect, member, target)) return;
                if (existing == null)
                {
                    existing = new FieldOverride(member, baseline);
                    state.Overrides.Add(existing);
                }
                existing.Written = target;
            }
            else if (existing != null)
            {
                if (!baseline.Equals(current)) ReflectionUtil.SetMember(effect, member, baseline);
                state.Overrides.Remove(existing);
            }
        }

        private void RefreshIdentity()
        {
            foreach (KeyValuePair<Behaviour, EffectState> pair in effects)
            {
                EffectState state = pair.Value;
                state.IdentityNow = state.Identity && pair.Key != null &&
                    Render2DPolicy.IsIdentity(state.Type.ShortName, state.Target, ReadMember);
            }
        }

        private void EnforceEffects()
        {
            foreach (KeyValuePair<Behaviour, EffectState> pair in effects)
            {
                Behaviour behaviour = pair.Key;
                if (behaviour == null) continue;
                EffectState state = pair.Value;
                bool off = state.Disable || (state.Identity && state.IdentityNow);
                if (off)
                {
                    if (!state.DisableActive)
                    {
                        state.EnabledBaseline = behaviour.enabled;
                        state.DisableActive = true;
                    }
                    else if (behaviour.enabled)
                    {
                        // The game re-enabled it while our override is held; that is the new baseline.
                        state.EnabledBaseline = true;
                    }
                    if (behaviour.enabled) behaviour.enabled = false;
                }
                else if (state.DisableActive)
                {
                    behaviour.enabled = state.EnabledBaseline;
                    state.DisableActive = false;
                }
            }
        }

        private void ApplyTexture(RenderTexture texture, float scale)
        {
            TextureState state;
            textures.TryGetValue(texture, out state);
            int width = texture.width;
            int height = texture.height;
            // The game resized the texture itself (aspect change): adopt it as the new baseline.
            if (state != null && (width != state.AppliedWidth || height != state.AppliedHeight))
            {
                state.BaseWidth = width;
                state.BaseHeight = height;
            }
            int baseWidth = state != null ? state.BaseWidth : width;
            int baseHeight = state != null ? state.BaseHeight : height;

            int targetWidth, targetHeight;
            if (!IsPlain2D(texture) ||
                !Render2DPolicy.TryScaledSize(baseWidth, baseHeight, scale, out targetWidth, out targetHeight))
            {
                if (state != null)
                {
                    Resize(texture, state.BaseWidth, state.BaseHeight);
                    textures.Remove(texture);
                }
                return;
            }
            if (targetWidth == width && targetHeight == height) return;
            if (!Resize(texture, targetWidth, targetHeight)) return;
            if (state == null)
            {
                state = new TextureState(baseWidth, baseHeight);
                textures.Add(texture, state);
            }
            state.AppliedWidth = targetWidth;
            state.AppliedHeight = targetHeight;
        }

        private void ThrottleCameras()
        {
            int interval = RenderActive() ? Mathf.Clamp(settings.Render2DOffscreenCameraInterval.Value, 1, 4) : 1;
            if (interval <= 1)
            {
                if (throttled.Count != 0) RestoreCameras();
                return;
            }
            int frame = Time.frameCount;
            for (int i = 0; i < offscreen.Count; i++)
            {
                Camera camera = offscreen[i];
                if (camera == null) continue;
                CameraState state;
                if (!throttled.TryGetValue(camera, out state))
                {
                    state = new CameraState(camera.enabled, throttled.Count);
                    throttled.Add(camera, state);
                }
                else if (camera.enabled != state.LastWrite)
                {
                    // Only visible when the game's write differs from ours; a disable made on a
                    // skipped frame looks like our own write and is overwritten on the next drawn frame.
                    state.Baseline = camera.enabled;
                }
                if (!state.Baseline)
                {
                    state.LastWrite = camera.enabled;
                    continue; // The game turned this camera off; leave it alone.
                }
                // Skipped frames keep the previous image in the target texture.
                bool draw = Render2DPolicy.ShouldRender(frame, interval, state.Phase);
                if (camera.enabled != draw) camera.enabled = draw;
                state.LastWrite = draw;
            }
        }

        // A throttled camera may be disabled during the scan; keep managing it while it still renders to a texture.
        private void KeepThrottledCameras()
        {
            foreach (KeyValuePair<Camera, CameraState> pair in throttled)
            {
                Camera camera = pair.Key;
                if (camera == null || offscreen.Contains(camera)) continue;
                if (!pair.Value.LastWrite && camera.targetTexture != null && camera.gameObject.activeInHierarchy)
                    offscreen.Add(camera);
            }
        }

        private void ReleaseStale()
        {
            stale.Clear();
            foreach (KeyValuePair<Behaviour, EffectState> pair in effects)
            {
                if (seenEffects.Contains(pair.Key)) continue;
                stale.Add(pair.Key);
                if (pair.Key != null) RestoreEffect(pair.Key, pair.Value);
            }
            for (int i = 0; i < stale.Count; i++) effects.Remove((Behaviour)stale[i]);

            stale.Clear();
            foreach (KeyValuePair<RenderTexture, TextureState> pair in textures)
            {
                if (seenTextures.Contains(pair.Key)) continue;
                stale.Add(pair.Key);
                if (pair.Key != null) Resize(pair.Key, pair.Value.BaseWidth, pair.Value.BaseHeight);
            }
            for (int i = 0; i < stale.Count; i++) textures.Remove((RenderTexture)stale[i]);

            stale.Clear();
            foreach (KeyValuePair<Camera, CameraState> pair in throttled)
            {
                if (pair.Key != null && offscreen.Contains(pair.Key)) continue;
                stale.Add(pair.Key);
                if (pair.Key != null) pair.Key.enabled = pair.Value.Baseline;
            }
            for (int i = 0; i < stale.Count; i++) throttled.Remove((Camera)stale[i]);
        }

        private void RestoreCameras()
        {
            foreach (KeyValuePair<Camera, CameraState> pair in throttled)
                if (pair.Key != null) pair.Key.enabled = pair.Value.Baseline;
            throttled.Clear();
        }

        private static void RestoreEffect(Behaviour behaviour, EffectState state)
        {
            if (state.DisableActive)
            {
                behaviour.enabled = state.EnabledBaseline;
                state.DisableActive = false;
            }
            for (int i = 0; i < state.Overrides.Count; i++)
                ReflectionUtil.SetMember(state.Target, state.Overrides[i].Member, state.Overrides[i].Baseline);
            state.Overrides.Clear();
        }

        private EffectType GetEffectType(Type type)
        {
            EffectType info;
            if (effectTypes.TryGetValue(type, out info)) return info;
            bool own = type.Namespace != null && type.Namespace.StartsWith("OptiBep", StringComparison.Ordinal);
            info = new EffectType(type, !own && HasOnRenderImage(type));
            effectTypes.Add(type, info);
            return info;
        }

        private static bool HasMember(Type type, string[] names, bool wantEnum)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            for (int i = 0; i < names.Length; i++)
            {
                Type memberType = null;
                try
                {
                    FieldInfo field = type.GetField(names[i], flags);
                    if (field != null) memberType = field.FieldType;
                    else
                    {
                        PropertyInfo property = type.GetProperty(names[i], flags);
                        if (property != null && property.CanWrite) memberType = property.PropertyType;
                    }
                }
                catch (AmbiguousMatchException) { }
                if (memberType != null && (wantEnum ? memberType.IsEnum : memberType == typeof(int))) return true;
            }
            return false;
        }

        private static bool HasOnRenderImage(Type type)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (Type t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
            {
                try
                {
                    MethodInfo method = t.GetMethod("OnRenderImage", flags);
                    if (method != null && method.GetParameters().Length == 2) return true;
                }
                catch (AmbiguousMatchException) { return true; }
            }
            return false;
        }

        private static bool IsMainTagged(Camera camera)
        {
            try { return camera.CompareTag("MainCamera"); }
            catch { return false; }
        }

        private static bool IsPlain2D(RenderTexture texture)
        {
            try { return texture.dimension == UnityEngine.Rendering.TextureDimension.Tex2D; }
            catch { return false; }
        }

        // Resizing in place keeps every material and script reference to this texture valid.
        private static bool Resize(RenderTexture texture, int width, int height)
        {
            if (texture.width == width && texture.height == height) return true;
            try
            {
                texture.Release();
                texture.width = width;
                texture.height = height;
                texture.Create();
                return true;
            }
            catch { return false; }
        }

        private void ReportStatus()
        {
            if (Time.unscaledTime < nextReportTime) return;
            string now = Status;
            if (now == lastReport) return;
            lastReport = now;
            nextReportTime = Time.unscaledTime + 12f;
            logger.LogInfo("OptiBep 2D render: " + now);
        }

        private void WarnOnce(Exception ex)
        {
            if (warningLogged) return;
            warningLogged = true;
            logger.LogWarning("OptiBep 2D render: skipped an unsupported camera or effect: " + ex.Message);
        }

        private sealed class EffectType
        {
            internal readonly string FullName;
            internal readonly string ShortName;
            internal readonly bool RendersImage;
            internal readonly ImageEffectKind Kind;
            internal readonly bool HasIdentityRule;
            internal readonly bool HasPassMember;
            internal readonly bool HasQualityMember;

            internal EffectType(Type type, bool rendersImage)
            {
                FullName = type.FullName ?? type.Name;
                ShortName = type.Name;
                RendersImage = rendersImage;
                Kind = Render2DPolicy.Classify(ShortName);
                HasIdentityRule = Render2DPolicy.HasIdentityRule(ShortName);
                if (!rendersImage) return;
                HasPassMember = HasMember(type, Render2DPolicy.IterationMembers, false);
                HasQualityMember = HasMember(type, DownsampleMember, false) ||
                    HasMember(type, Render2DPolicy.QualityEnumMembers, true);
            }
        }

        private sealed class EffectState
        {
            internal readonly EffectType Type;
            internal readonly List<FieldOverride> Overrides = new List<FieldOverride>();
            // Object whose members are read and written; on IL2CPP it may be a derived proxy of the behaviour.
            internal object Target;
            internal bool Disable, Identity, IdentityNow;
            internal bool DisableActive, EnabledBaseline;

            internal EffectState(EffectType type) { Type = type; }

            internal FieldOverride Find(string member)
            {
                for (int i = 0; i < Overrides.Count; i++)
                    if (Overrides[i].Member == member) return Overrides[i];
                return null;
            }
        }

        private sealed class FieldOverride
        {
            internal readonly string Member;
            internal object Baseline;
            internal object Written;

            internal FieldOverride(string member, object baseline)
            {
                Member = member;
                Baseline = baseline;
            }
        }

        private sealed class TextureState
        {
            internal int BaseWidth, BaseHeight, AppliedWidth, AppliedHeight;

            internal TextureState(int baseWidth, int baseHeight)
            {
                BaseWidth = baseWidth;
                BaseHeight = baseHeight;
            }
        }

        private sealed class CameraState
        {
            internal bool Baseline, LastWrite;
            internal readonly int Phase;

            internal CameraState(bool enabled, int phase)
            {
                Baseline = enabled;
                LastWrite = enabled;
                Phase = phase;
            }
        }
    }
}
