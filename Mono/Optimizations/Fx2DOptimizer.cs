using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    // Opt-in visual effects only. Never disables ParticleSystem behaviours or
    // changes physics, collision events, sub-emitters, global 2D lights or cameras.
    internal sealed class Fx2DOptimizer
    {
        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;
        private readonly Dictionary<UnityEngine.Object, ParticleState> particles =
            new Dictionary<UnityEngine.Object, ParticleState>();
        private readonly Dictionary<UnityEngine.Object, LightState> lights =
            new Dictionary<UnityEngine.Object, LightState>();
        private bool sceneEnabled;
        private float avgDelta;
        private float assessmentSeconds;
        private float sinceAdjustment;
        private int adaptiveLevel;
        private int modifiedParticles;
        private int modifiedLights;
        private bool warningLogged;
        private float nextShortScan;
        private int scannedParticles;
        private int eligibleLoops;
        private int eligibleBursts;
        private int skippedProtected;
        private int skippedUnmatched;
        private int confirmedParticleWrites;
        private int unsupportedWrites;
        private string lastReport;
        private float nextReportTime;
        private float nextSpriteProbe;
        private int tk2dSprites;
        private bool tk2dDetected;
        private float nextDetect;
        private int detectedParticles;
        private int detectedLights;
        private bool light2DTypePresent;
        private int detectedSpriteRenderers;
        private int detectedCanvases;
        private int detectedTk2dSprites;
        private bool futileTypePresent;
        private bool tk2dTypePresent;
        private readonly FutileSceneScanner futileScanner = new FutileSceneScanner();
        private FutileSceneScanner.Result futileScene = new FutileSceneScanner.Result();
        private float nextFutileScan;
        private readonly Framework2DScanner frameworkScanner = new Framework2DScanner();
        private Framework2DScanner.Snapshot frameworkScene =
            new Framework2DScanner.Snapshot(new Framework2DScanner.Entry[0]);
        private float nextFrameworkScan;

        internal Fx2DOptimizer(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
            this.logger = logger;
        }

        internal string Status
        {
            get
            {
                if (!sceneEnabled || !settings.Enabled.Value || !settings.Fx2DEnabled.Value)
                    return "Off (game values unchanged)";
                return "Found " + scannedParticles + " ParticleSystems; loops " + eligibleLoops +
                    ", short FX " + eligibleBursts + ", protected " + skippedProtected +
                    ", other bursts " + skippedUnmatched + ". Modified " +
                    modifiedParticles + " particles, " + modifiedLights + " URP lights" +
                    "; confirmed writes " + confirmedParticleWrites +
                    ", unavailable API " + unsupportedWrites +
                    "; adaptive " + adaptiveLevel +
                    (tk2dDetected ? "; tk2d sprites " + tk2dSprites + " (not modified)." : ".");
            }
        }

        internal void EnableSceneScanning() { sceneEnabled = true; }

        internal int DetectedParticles { get { return detectedParticles; } }
        internal int DetectedLights { get { return detectedLights; } }
        internal int DetectedSpriteRenderers { get { return detectedSpriteRenderers; } }
        internal int DetectedCanvases { get { return detectedCanvases; } }
        internal int DetectedTk2dSprites { get { return detectedTk2dSprites; } }
        // Futile's FSprite/FStage objects are managed draw nodes, not UnityEngine.Object
        // components. A loaded runtime type is evidence of the backend, NOT a sprite count.
        internal bool FutileTypePresent { get { return futileTypePresent; } }
        internal FutileSceneScanner.Result FutileScene { get { return futileScene; } }
        internal Framework2DScanner.Snapshot FrameworkScene { get { return frameworkScene; } }
        internal bool Tk2dTypePresent { get { return tk2dTypePresent; } }
        // False when the game ships without URP 2D: light options can never act.
        internal bool Light2DTypePresent { get { return light2DTypePresent; } }
        internal int AdaptiveLevel { get { return adaptiveLevel; } }
        internal float AverageFps { get { return avgDelta > 0f ? 1f / avgDelta : 0f; } }

        // Read-only count for the menu, independent of whether the optimizer is enabled.
        internal void Detect() { Detect(false); }

        // Manual discovery bypasses the menu throttle, even with all optimization flags off.
        // Never calls ApplyScene or modifies an effect or a camera.
        internal void ScanNow()
        {
            Detect(true);
            StringBuilder report = new StringBuilder("OptiBep 2D framework scan: recognized groups " +
                frameworkScene.LoadedFrameworks + ", renderer components " +
                frameworkScene.SceneRendererComponents + ", third-party components " +
                frameworkScene.ThirdPartyComponents + ".");
            foreach (Framework2DScanner.Entry entry in frameworkScene.Entries)
            {
                if (entry.LoadedTypes == 0) continue;
                report.Append(" ").Append(entry.Name).Append("=")
                    .Append(entry.SceneComponents).Append(" [types ")
                    .Append(entry.LoadedTypes).Append("];");
            }
            logger.LogInfo(report.ToString());
            if (!futileScene.BackendLoaded) return;
            logger.LogInfo("OptiBep Futile scan: stages " + futileScene.Stages +
                ", nodes " + futileScene.Nodes + ", sprites " + futileScene.Sprites +
                ", Futile particles " + futileScene.ParticleSystems +
                ", Rain World cameras " + futileScene.Cameras +
                ", room drawables " + futileScene.RoomDrawables +
                ", cosmetic sprites " + futileScene.CosmeticSprites +
                (futileScene.CosmeticTypeSummary.Length != 0
                    ? ", cosmetic types [" + futileScene.CosmeticTypeSummary + "]" : "") +
                ", room FX " + futileScene.RoomEffects +
                ", lights " + futileScene.Lights +
                ", cosmetic lights " + futileScene.CosmeticLights +
                (futileScene.LayerDataAccessible
                    ? ", render layers " + futileScene.LiveRenderLayers + " live/" +
                        futileScene.TotalRenderLayers + " total, " +
                        futileScene.UniqueLayerMaterials + " materials, " +
                        futileScene.UniqueLayerShaders + " shaders" : ", render layers unavailable") +
                (futileScene.LayerError == null ? "" : " (layers " + futileScene.LayerError + ")") +
                (futileScene.LayerTruncated ? " (layers capped)" : "") +
                (futileScene.AtlasDataAccessible
                    ? ", atlases " + futileScene.AtlasCount +
                        ", textures " + futileScene.UniqueAtlasTextures +
                        ", elements " + futileScene.AtlasElements +
                        ", RGBA32 equivalent MiB " +
                        (futileScene.AtlasRgba32EquivalentBytes / 1048576.0).ToString("0.0")
                    : ", atlases unavailable") +
                (futileScene.AtlasError == null ? "" : " (atlases " + futileScene.AtlasError + ")") +
                (futileScene.AtlasTruncated ? " (atlases capped)" : "") +
                (futileScene.TreeError != null ? ", tree error " + futileScene.TreeError : "") +
                (futileScene.Truncated ? " (capped)" : "") + ".");
            if (futileScene.LayerDataAccessible && futileScene.TopLayerShaders.Length > 0)
                logger.LogInfo("OptiBep Futile layer shaders: " + futileScene.TopLayerShaders);
            if (futileScene.AtlasDataAccessible && futileScene.TopAtlasTextures.Length > 0)
                logger.LogInfo("OptiBep Futile largest atlas textures: " + futileScene.TopAtlasTextures);
        }

        private void Detect(bool force)
        {
            if (!force && (!sceneEnabled || Time.unscaledTime < nextDetect)) return;
            nextDetect = Time.unscaledTime + 3f;
            Type particle = ReflectionUtil.FindType("UnityEngine.ParticleSystem");
            detectedParticles = particle == null ? 0 : ReflectionUtil.FindObjects(particle).Length;
            Type light = ReflectionUtil.FindType("UnityEngine.Rendering.Universal.Light2D");
            light2DTypePresent = light != null;
            detectedLights = light == null ? 0 : ReflectionUtil.FindObjects(light).Length;
            Type sprite = ReflectionUtil.FindType("UnityEngine.SpriteRenderer");
            detectedSpriteRenderers = sprite == null ? 0 : ReflectionUtil.FindObjects(sprite).Length;
            Type canvas = ReflectionUtil.FindType("UnityEngine.Canvas");
            detectedCanvases = canvas == null ? 0 : ReflectionUtil.FindObjects(canvas).Length;
            Type tk2d = ReflectionUtil.FindType("tk2dSprite");
            tk2dTypePresent = tk2d != null;
            detectedTk2dSprites = tk2d == null ? 0 : ReflectionUtil.FindObjects(tk2d).Length;
            futileTypePresent = HasRuntimeType("Futile") || HasRuntimeType("FSprite") ||
                HasRuntimeType("FStage");
            if (force || Time.unscaledTime >= nextFutileScan)
            {
                nextFutileScan = Time.unscaledTime + 12f;
                futileScene = futileTypePresent
                    ? futileScanner.Scan() : new FutileSceneScanner.Result();
            }
            if (force || Time.unscaledTime >= nextFrameworkScan)
            {
                nextFrameworkScan = Time.unscaledTime + 20f;
                frameworkScene = frameworkScanner.Scan();
            }
        }

        private static bool HasRuntimeType(string name)
        {
            // BepInEx IL2CPP proxy generation can prefix classes with Il2Cpp.
            return ReflectionUtil.FindType(name) != null ||
                ReflectionUtil.FindType("Il2Cpp" + name) != null ||
                ReflectionUtil.FindType("Il2Cpp." + name) != null;
        }

        internal void Update()
        {
            if (!sceneEnabled) return;
            if (!settings.Enabled.Value || !settings.Fx2DEnabled.Value)
            {
                if (particles.Count != 0 || lights.Count != 0) RestoreAll();
                return;
            }
            // The central scheduler scans this module once every ~8 seconds.
            // Short-lived pooled VFX need a separately bounded opt-in scan.
            if (settings.Fx2DShortBursts.Value &&
                (settings.Fx2DEmissionPercent.Value < 99.9f || adaptiveLevel > 0) &&
                Time.unscaledTime >= nextShortScan)
            {
                nextShortScan = Time.unscaledTime + 1.5f;
                ApplyParticles();
                ReportStatus();
            }
            if (!settings.Fx2DAdaptive.Value)
            {
                if (adaptiveLevel != 0)
                {
                    adaptiveLevel = 0;
                    ApplyScene();
                }
                return;
            }

            // Smooth out individual spikes and adjust at most once per ~3 seconds.
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || dt > 0.25f) return;
            avgDelta = avgDelta <= 0f ? dt : avgDelta * 0.96f + dt * 0.04f;
            assessmentSeconds += dt;
            sinceAdjustment += dt;
            if (assessmentSeconds < 3f || sinceAdjustment < 3f) return;
            int next = Fx2DPolicy.NextLevel(adaptiveLevel, 1f / avgDelta,
                Mathf.Clamp(settings.Fx2DTargetFPS.Value, 30, 120), assessmentSeconds);
            assessmentSeconds = 0f;
            if (next == adaptiveLevel) return;
            adaptiveLevel = next;
            sinceAdjustment = 0f;
            ApplyScene();
        }

        internal void ApplyScene()
        {
            if (!sceneEnabled) return;
            if (!settings.Enabled.Value || !settings.Fx2DEnabled.Value)
            {
                RestoreAll();
                return;
            }
            ApplyParticles();
            ApplyLights();
            PruneDestroyed();
            ProbeSpriteBackend();
            ReportStatus();
        }

        internal void RestoreAll()
        {
            foreach (KeyValuePair<UnityEngine.Object, ParticleState> p in particles)
            {
                if (p.Key == null) continue;
                try { RestoreParticle(p.Key, p.Value); }
                catch (Exception ex) { WarnOnce(ex); }
            }
            foreach (KeyValuePair<UnityEngine.Object, LightState> p in lights)
            {
                if (p.Key == null) continue;
                try { RestoreLight(p.Key, p.Value); }
                catch (Exception ex) { WarnOnce(ex); }
            }
            particles.Clear();
            lights.Clear();
            modifiedParticles = modifiedLights = adaptiveLevel = 0;
            scannedParticles = eligibleLoops = eligibleBursts = 0;
            skippedProtected = skippedUnmatched = confirmedParticleWrites = unsupportedWrites = 0;
            avgDelta = assessmentSeconds = sinceAdjustment = 0f;
            nextShortScan = 0f;
            nextSpriteProbe = 0f;
            tk2dDetected = false;
            tk2dSprites = 0;
            lastReport = null;
        }

        private void ProbeSpriteBackend()
        {
            if (Time.unscaledTime < nextSpriteProbe) return;
            nextSpriteProbe = Time.unscaledTime + 20f;
            Type type = ReflectionUtil.FindType("tk2dSprite");
            tk2dDetected = type != null;
            if (!tk2dDetected) { tk2dSprites = 0; return; }
            try { tk2dSprites = ReflectionUtil.FindObjects(type).Length; }
            catch (Exception ex) { WarnOnce(ex); }
        }

        private void ReportStatus()
        {
            if (Time.unscaledTime < nextReportTime) return;
            string now = Status;
            if (now == lastReport) return;
            lastReport = now;
            nextReportTime = Time.unscaledTime + 12f;
            logger.LogInfo("OptiBep 2D FX: " + now);
        }

        private void ApplyParticles()
        {
            float emission = Mathf.Clamp(settings.Fx2DEmissionPercent.Value, 0f, 100f) *
                Fx2DPolicy.AdaptiveFactor(adaptiveLevel) / 100f;
            bool trailsOff = settings.Fx2DDisableTrails.Value;
            bool cull = settings.Fx2DOffscreenCulling.Value;
            bool shortBursts = settings.Fx2DShortBursts.Value &&
                settings.ParticlePercent.Value >= 99.9f;
            Type type = ReflectionUtil.FindType("UnityEngine.ParticleSystem");
            if (type == null) return;
            UnityEngine.Object[] found = ReflectionUtil.FindObjects(type);
            HashSet<UnityEngine.Object> eligible = new HashSet<UnityEngine.Object>();
            int applied = 0;
            scannedParticles = found.Length;
            eligibleLoops = eligibleBursts = skippedProtected = skippedUnmatched = 0;
            confirmedParticleWrites = unsupportedWrites = 0;
            for (int i = 0; i < found.Length; i++)
            {
                UnityEngine.Object p = found[i];
                if (p == null) continue;
                try
                {
                    object main = ReflectionUtil.GetMember(p, "main");
                    if (main == null)
                    {
                        unsupportedWrites++;
                        continue;
                    }
                    object loopValue = ReflectionUtil.GetMember(main, "loop");
                    bool collisions, triggers, subemitters;
                    if (loopValue == null || !TryModuleEnabled(p, "collision", out collisions) ||
                        !TryModuleEnabled(p, "trigger", out triggers) ||
                        !TryModuleEnabled(p, "subEmitters", out subemitters))
                    {
                        unsupportedWrites++;
                        continue; // Unknown gameplay interactions: never assume safe.
                    }
                    bool loop = IsTrue(loopValue);
                    if (collisions || triggers || subemitters)
                    {
                        skippedProtected++;
                        continue;
                    }
                    bool regular = Fx2DPolicy.IsDecorativeLoop(loop, collisions, triggers, subemitters);
                    bool burst = shortBursts && Fx2DPolicy.IsDecorativeBurst(
                        p.name, loop, collisions, triggers, subemitters);
                    if (!regular && !burst)
                    {
                        if (!loop) skippedUnmatched++;
                        continue;
                    }
                    if (burst) eligibleBursts++;
                    else eligibleLoops++;
                    eligible.Add(p);
                    ParticleState state;
                    if (!particles.TryGetValue(p, out state))
                    {
                        state = new ParticleState();
                        particles.Add(p, state);
                    }
                    if (burst && emission < 0.999f)
                    {
                        object max = ReflectionUtil.GetMember(main, "maxParticles");
                        if (max == null) unsupportedWrites++;
                        else if (!state.MaxCaptured)
                        {
                            int original = Convert.ToInt32(max);
                            int target = Mathf.Max(1, Mathf.RoundToInt(original * emission));
                            if (ReflectionUtil.SetMember(main, "maxParticles", target))
                            {
                                state.MaxParticles = original;
                                state.MaxCaptured = true;
                                CountWrite(main, "maxParticles", target);
                            }
                            else unsupportedWrites++;
                        }
                        else if (ReflectionUtil.SetMember(main, "maxParticles",
                            Mathf.Max(1, Mathf.RoundToInt(state.MaxParticles * emission))))
                            CountWrite(main, "maxParticles",
                                Mathf.Max(1, Mathf.RoundToInt(state.MaxParticles * emission)));
                        else unsupportedWrites++;
                        RestoreEmission(p, state);
                    }
                    else if (emission < 0.999f)
                    {
                        RestoreMax(p, state);
                        object module = ReflectionUtil.GetMember(p, "emission");
                        object original = module == null ? null : ReflectionUtil.GetMember(module, "rateOverTimeMultiplier");
                        if (original != null)
                        {
                            if (!state.EmissionCaptured)
                            {
                                float baseline = Convert.ToSingle(original);
                                if (ReflectionUtil.SetMember(module, "rateOverTimeMultiplier", baseline * emission))
                                {
                                    state.Emission = baseline;
                                    state.EmissionCaptured = true;
                                    CountWrite(module, "rateOverTimeMultiplier", baseline * emission);
                                }
                                else unsupportedWrites++;
                            }
                            else if (ReflectionUtil.SetMember(module, "rateOverTimeMultiplier", state.Emission * emission))
                                CountWrite(module, "rateOverTimeMultiplier", state.Emission * emission);
                            else unsupportedWrites++;
                        }
                        else unsupportedWrites++;
                    }
                    else
                    {
                        RestoreEmission(p, state);
                        RestoreMax(p, state);
                    }

                    object trails = ReflectionUtil.GetMember(p, "trails");
                    object trailEnabled = trails == null ? null : ReflectionUtil.GetMember(trails, "enabled");
                    if (trailsOff && trailEnabled != null)
                    {
                        if (!state.TrailsCaptured)
                        {
                            bool baseline = Convert.ToBoolean(trailEnabled);
                            if (ReflectionUtil.SetMember(trails, "enabled", false))
                            {
                                state.Trails = baseline;
                                state.TrailsCaptured = true;
                                CountWrite(trails, "enabled", false);
                            }
                            else unsupportedWrites++;
                        }
                        else if (ReflectionUtil.SetMember(trails, "enabled", false))
                            CountWrite(trails, "enabled", false);
                        else unsupportedWrites++;
                    }
                    else RestoreTrails(p, state);

                    object originalCull = ReflectionUtil.GetMember(main, "cullingMode");
                    if (regular && cull && originalCull != null && originalCull.GetType().IsEnum)
                    {
                        if (!state.CullingCaptured)
                        {
                            if (ReflectionUtil.SetMember(main, "cullingMode",
                                Enum.ToObject(originalCull.GetType(), 1)))
                            {
                                state.Culling = originalCull;
                                state.CullingCaptured = true;
                                CountWrite(main, "cullingMode", Enum.ToObject(originalCull.GetType(), 1));
                            }
                            else unsupportedWrites++;
                        }
                        else if (ReflectionUtil.SetMember(main, "cullingMode",
                            Enum.ToObject(originalCull.GetType(), 1)))
                            CountWrite(main, "cullingMode", Enum.ToObject(originalCull.GetType(), 1));
                        else unsupportedWrites++;
                    }
                    else RestoreCulling(p, state);
                    if (state.EmissionCaptured || state.TrailsCaptured || state.CullingCaptured || state.MaxCaptured)
                        applied++;
                    else particles.Remove(p);
                }
                catch (Exception ex) { WarnOnce(ex); }
            }
            RestoreMissingParticles(eligible);
            modifiedParticles = applied;
        }

        private void ApplyLights()
        {
            Light2DQuality mode = settings.Fx2DLightQuality.Value;
            if (mode == Light2DQuality.Original)
            {
                RestoreLights();
                return;
            }
            Type type = ReflectionUtil.FindType("UnityEngine.Rendering.Universal.Light2D");
            if (type == null) return; // Built-in games such as MiSide have no URP Light2D.
            UnityEngine.Object[] found = ReflectionUtil.FindObjects(type);
            HashSet<UnityEngine.Object> eligible = new HashSet<UnityEngine.Object>();
            int applied = 0;
            for (int i = 0; i < found.Length; i++)
            {
                UnityEngine.Object light = found[i];
                if (light == null) continue;
                try
                {
                    object typeValue = ReflectionUtil.GetMember(light, "lightType");
                    string typeName = typeValue == null ? string.Empty : typeValue.ToString();
                    if (typeName.IndexOf("Global", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    eligible.Add(light);
                    LightState state;
                    if (!lights.TryGetValue(light, out state))
                    {
                        state = new LightState();
                        lights.Add(light, state);
                    }
                    bool decorative = Fx2DPolicy.IsDecorativeLight(light.name, typeName);
                    if (mode == Light2DQuality.DisableDecorative && decorative)
                    {
                        Behaviour behaviour = light as Behaviour;
                        if (behaviour != null)
                        {
                            if (!state.EnabledCaptured)
                            {
                                state.Enabled = behaviour.enabled;
                                state.EnabledCaptured = true;
                            }
                            behaviour.enabled = false;
                        }
                    }
                    else RestoreEnabled(light, state);
                    // Low quality preserves lighting intensity; only expensive
                    // volumetric/shadow contributions are reduced.
                    if (mode == Light2DQuality.Low)
                    {
                        ApplyLightScalar(light, "volumeIntensity", ref state.Volume, ref state.VolumeCaptured, 0f);
                        ApplyLightScalar(light, "shadowIntensity", ref state.Shadow, ref state.ShadowCaptured, 0f);
                    }
                    else
                    {
                        RestoreLightScalar(light, "volumeIntensity", ref state.Volume, ref state.VolumeCaptured);
                        RestoreLightScalar(light, "shadowIntensity", ref state.Shadow, ref state.ShadowCaptured);
                    }
                    if (state.EnabledCaptured || state.VolumeCaptured || state.ShadowCaptured)
                        applied++;
                    else lights.Remove(light);
                }
                catch (Exception ex) { WarnOnce(ex); }
            }
            RestoreMissingLights(eligible);
            modifiedLights = applied;
        }

        private void RestoreMissingParticles(HashSet<UnityEngine.Object> eligible)
        {
            List<UnityEngine.Object> stale = null;
            foreach (KeyValuePair<UnityEngine.Object, ParticleState> entry in particles)
            {
                if (eligible.Contains(entry.Key)) continue;
                if (stale == null) stale = new List<UnityEngine.Object>();
                stale.Add(entry.Key);
                if (entry.Key == null) continue;
                try { RestoreParticle(entry.Key, entry.Value); }
                catch (Exception ex) { WarnOnce(ex); }
            }
            if (stale != null) for (int i = 0; i < stale.Count; i++) particles.Remove(stale[i]);
        }
        private void RestoreMissingLights(HashSet<UnityEngine.Object> eligible)
        {
            List<UnityEngine.Object> stale = null;
            foreach (KeyValuePair<UnityEngine.Object, LightState> entry in lights)
            {
                if (eligible.Contains(entry.Key)) continue;
                if (stale == null) stale = new List<UnityEngine.Object>();
                stale.Add(entry.Key);
                if (entry.Key == null) continue;
                try { RestoreLight(entry.Key, entry.Value); }
                catch (Exception ex) { WarnOnce(ex); }
            }
            if (stale != null) for (int i = 0; i < stale.Count; i++) lights.Remove(stale[i]);
        }

        private static void ApplyLightScalar(UnityEngine.Object light, string member,
            ref float baseline, ref bool captured, float target)
        {
            object value = ReflectionUtil.GetMember(light, member);
            if (value == null) return;
            if (!captured)
            {
                float original = Convert.ToSingle(value);
                if (!ReflectionUtil.SetMember(light, member, target)) return;
                baseline = original;
                captured = true;
            }
            else ReflectionUtil.SetMember(light, member, target);
        }

        private static bool ModuleEnabled(UnityEngine.Object particle, string moduleName)
        {
            object module = ReflectionUtil.GetMember(particle, moduleName);
            return IsTrue(module == null ? null : ReflectionUtil.GetMember(module, "enabled"));
        }
        private static bool TryModuleEnabled(UnityEngine.Object particle, string moduleName, out bool enabled)
        {
            enabled = false;
            object module = ReflectionUtil.GetMember(particle, moduleName);
            if (module == null) return false;
            object value = ReflectionUtil.GetMember(module, "enabled");
            if (value == null) return false;
            try { enabled = Convert.ToBoolean(value); return true; }
            catch { return false; }
        }
        private void CountWrite(object module, string property, object expected)
        {
            object observed = ReflectionUtil.GetMember(module, property);
            if (observed != null && observed.Equals(expected))
                confirmedParticleWrites++;
            else if (observed != null && expected is float &&
                Math.Abs(Convert.ToSingle(observed) - Convert.ToSingle(expected)) <= 0.001f)
                confirmedParticleWrites++;
            else unsupportedWrites++;
        }
        private static bool IsTrue(object value)
        {
            try { return value != null && Convert.ToBoolean(value); }
            catch { return false; }
        }

        private void RestoreParticles()
        {
            foreach (KeyValuePair<UnityEngine.Object, ParticleState> p in particles)
            {
                if (p.Key == null) continue;
                try { RestoreParticle(p.Key, p.Value); }
                catch (Exception ex) { WarnOnce(ex); }
            }
            particles.Clear();
            modifiedParticles = 0;
        }
        private void RestoreLights()
        {
            foreach (KeyValuePair<UnityEngine.Object, LightState> p in lights)
            {
                if (p.Key == null) continue;
                try { RestoreLight(p.Key, p.Value); }
                catch (Exception ex) { WarnOnce(ex); }
            }
            lights.Clear();
            modifiedLights = 0;
        }
        private static void RestoreParticle(UnityEngine.Object p, ParticleState state)
        {
            RestoreEmission(p, state);
            RestoreTrails(p, state);
            RestoreCulling(p, state);
            RestoreMax(p, state);
        }
        private static void RestoreMax(UnityEngine.Object p, ParticleState state)
        {
            if (!state.MaxCaptured) return;
            object main = ReflectionUtil.GetMember(p, "main");
            if (main != null && ReflectionUtil.SetMember(main, "maxParticles", state.MaxParticles))
                state.MaxCaptured = false;
        }
        private static void RestoreEmission(UnityEngine.Object p, ParticleState state)
        {
            if (!state.EmissionCaptured) return;
            object module = ReflectionUtil.GetMember(p, "emission");
            if (module != null && ReflectionUtil.SetMember(module, "rateOverTimeMultiplier", state.Emission))
                state.EmissionCaptured = false;
        }
        private static void RestoreTrails(UnityEngine.Object p, ParticleState state)
        {
            if (!state.TrailsCaptured) return;
            object module = ReflectionUtil.GetMember(p, "trails");
            if (module != null && ReflectionUtil.SetMember(module, "enabled", state.Trails))
                state.TrailsCaptured = false;
        }
        private static void RestoreCulling(UnityEngine.Object p, ParticleState state)
        {
            if (!state.CullingCaptured) return;
            object module = ReflectionUtil.GetMember(p, "main");
            if (module != null && ReflectionUtil.SetMember(module, "cullingMode", state.Culling))
                state.CullingCaptured = false;
        }
        private static void RestoreLight(UnityEngine.Object light, LightState state)
        {
            RestoreEnabled(light, state);
            RestoreLightScalar(light, "volumeIntensity", ref state.Volume, ref state.VolumeCaptured);
            RestoreLightScalar(light, "shadowIntensity", ref state.Shadow, ref state.ShadowCaptured);
        }
        private static void RestoreEnabled(UnityEngine.Object light, LightState state)
        {
            if (!state.EnabledCaptured) return;
            Behaviour behaviour = light as Behaviour;
            if (behaviour != null)
            {
                behaviour.enabled = state.Enabled;
                state.EnabledCaptured = false;
            }
        }
        private static void RestoreLightScalar(UnityEngine.Object light, string member,
            ref float value, ref bool captured)
        {
            if (captured && ReflectionUtil.SetMember(light, member, value)) captured = false;
        }
        private void PruneDestroyed()
        {
            List<UnityEngine.Object> dead = null;
            foreach (UnityEngine.Object p in particles.Keys)
            {
                if (p != null) continue;
                if (dead == null) dead = new List<UnityEngine.Object>();
                dead.Add(p);
            }
            if (dead != null) for (int i = 0; i < dead.Count; i++) particles.Remove(dead[i]);
            dead = null;
            foreach (UnityEngine.Object p in lights.Keys)
            {
                if (p != null) continue;
                if (dead == null) dead = new List<UnityEngine.Object>();
                dead.Add(p);
            }
            if (dead != null) for (int i = 0; i < dead.Count; i++) lights.Remove(dead[i]);
        }
        private void WarnOnce(Exception ex)
        {
            if (warningLogged) return;
            warningLogged = true;
            logger.LogWarning("OptiBep 2D FX: some IL2CPP proxy members are unavailable; skipped: " + ex.Message);
        }

        private sealed class ParticleState
        {
            internal bool EmissionCaptured, TrailsCaptured, CullingCaptured, MaxCaptured;
            internal float Emission;
            internal bool Trails;
            internal object Culling;
            internal int MaxParticles;
        }
        private sealed class LightState
        {
            internal bool EnabledCaptured, VolumeCaptured, ShadowCaptured;
            internal bool Enabled;
            internal float Volume, Shadow;
        }
    }
}
