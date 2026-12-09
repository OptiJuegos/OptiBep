using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// Conservative IL2CPP spatial backend. Unlike the Mono backend it does not use CullingGroup
    /// callbacks yet; it amortizes distance checks in configurable batches. This avoids delegate/
    /// array marshalling differences across Il2CppInterop generations while retaining most of the
    /// CPU/GPU benefit of distance-based renderer and Animator culling.
    /// </summary>
    internal sealed class SpatialOptimizationManager
    {
        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;
        private readonly List<RendererEntry> rendererEntries = new List<RendererEntry>();
        private readonly List<AnimatorEntry> animatorEntries = new List<AnimatorEntry>();
        private readonly Dictionary<Renderer, RendererEntry> rendererMap = new Dictionary<Renderer, RendererEntry>();
        private readonly Dictionary<Animator, AnimatorEntry> animatorMap = new Dictionary<Animator, AnimatorEntry>();

        private Camera gameplayCamera;
        private bool sceneScanningEnabled;
        private float nextCameraSearch;
        private float nextRescan;
        private float nextStatsRefresh;
        private int rendererCursor;
        private int animatorCursor;
        private int culledRenderers;
        private int farAnimators;
        private int frozenAnimators;
        private int protectedAnimators;

        public SpatialOptimizationManager(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
            this.logger = logger;
        }

        public string RendererStatus
        {
            get
            {
                if (!sceneScanningEnabled)
                    return "IL2CPP spatial scanner waiting for runtime init";
                if (!RendererCullingActive())
                    return rendererEntries.Count + " tracked / distance culling off";
                return rendererEntries.Count + " tracked / " + culledRenderers + " culled";
            }
        }

        public string AnimationStatus
        {
            get
            {
                if (!sceneScanningEnabled)
                    return "IL2CPP animation scanner waiting for runtime init";
                if (!AnimationActive())
                    return animatorEntries.Count + " tracked / animation distance off";
                return animatorEntries.Count + " tracked / " + farAnimators + " far / " +
                       frozenAnimators + " frozen / " + protectedAnimators + " protected";
            }
        }

        public void EnableSceneScanning()
        {
            if (sceneScanningEnabled)
                return;
            sceneScanningEnabled = true;
            nextCameraSearch = 0f;
            nextRescan = 0f;
            nextStatsRefresh = 0f;

            if (AnySpatialFeatureEnabled())
            {
                FindGameplayCamera(true);
                Rescan();
            }
        }

        public void NotifySceneChanged()
        {
            if (!sceneScanningEnabled)
                return;

            // Give the new scene a moment to finish spawning, then rescan instead of
            // waiting for the periodic rescan interval.
            nextCameraSearch = 0f;
            nextRescan = Mathf.Min(nextRescan, Time.unscaledTime + 1f);
        }

        public void Update()
        {
            if (!sceneScanningEnabled)
                return;

            if (!AnySpatialFeatureEnabled())
            {
                ClearRendererTracking(true);
                ClearAnimatorTracking(true);
                gameplayCamera = null;
                return;
            }

            float now = Time.unscaledTime;
            if (gameplayCamera == null || now >= nextCameraSearch)
            {
                FindGameplayCamera(false);
                nextCameraSearch = now + 1f;
            }

            if (now >= nextRescan)
                Rescan();

            if (gameplayCamera == null)
                return;

            ProcessRendererBatch(Mathf.Clamp(settings.DistanceCullingBatchSize.Value, 8, 256));
            ProcessAnimatorBatch(Mathf.Clamp(settings.AnimationUpdateBatchSize.Value, 4, 128));

            // Status counters are diagnostic only. Recounting every tracked object after each
            // small batch defeats the purpose of amortizing spatial work across frames.
            if (now >= nextStatsRefresh)
            {
                Recount();
                nextStatsRefresh = now + 0.5f;
            }
        }

        public void ApplyScene()
        {
            if (!sceneScanningEnabled)
                return;

            if (!AnySpatialFeatureEnabled())
            {
                ClearRendererTracking(true);
                ClearAnimatorTracking(true);
                gameplayCamera = null;
                return;
            }

            FindGameplayCamera(false);
            float now = Time.unscaledTime;
            bool needsRendererScan = RendererCullingActive() && rendererEntries.Count == 0;
            bool needsAnimatorScan = AnimationActive() && animatorEntries.Count == 0;
            if (now >= nextRescan || needsRendererScan || needsAnimatorScan)
                Rescan();

            ApplySettingsNow();
        }

        public void ApplySettingsNow()
        {
            if (!sceneScanningEnabled)
                return;

            if (!AnySpatialFeatureEnabled())
            {
                ClearRendererTracking(true);
                ClearAnimatorTracking(true);
                return;
            }

            if (gameplayCamera == null)
                FindGameplayCamera(true);

            bool missingRendererScan = RendererCullingActive() && rendererEntries.Count == 0;
            bool missingAnimatorScan = AnimationActive() && animatorEntries.Count == 0;
            if (missingRendererScan || missingAnimatorScan)
                Rescan();

            if (!RendererCullingActive())
                ClearRendererTracking(true);
            else if (gameplayCamera != null)
                ProcessAllRenderers();

            if (!AnimationActive())
                ClearAnimatorTracking(true);
            else if (gameplayCamera != null)
                ProcessAllAnimators();

            Recount();
            nextStatsRefresh = Time.unscaledTime + 0.5f;
        }

        public void Restore()
        {
            sceneScanningEnabled = false;
            RestoreRendererOverrides();
            RestoreAnimatorOverrides();
            rendererEntries.Clear();
            animatorEntries.Clear();
            rendererMap.Clear();
            animatorMap.Clear();
            gameplayCamera = null;
            rendererCursor = 0;
            animatorCursor = 0;
            culledRenderers = farAnimators = frozenAnimators = protectedAnimators = 0;
        }

        private bool RendererCullingActive()
        {
            return settings.Enabled.Value && settings.DistanceCullingDistance.Value > 1f;
        }

        private bool AnimationActive()
        {
            return settings.Enabled.Value && (settings.CullOffscreenAnimations.Value || settings.AnimationDistanceOptimization.Value);
        }

        private bool AnySpatialFeatureEnabled()
        {
            return RendererCullingActive() || AnimationActive();
        }

        private void FindGameplayCamera(bool force)
        {
            try
            {
                Camera main = Camera.main;
                if (IsGameplayCamera(main))
                {
                    gameplayCamera = main;
                    return;
                }
            }
            catch { }

            UnityEngine.Object[] cameras = ReflectionUtil.FindObjects(typeof(Camera));
            Camera fallback = null;
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera camera = cameras[i] as Camera;
                if (!IsGameplayCamera(camera))
                    continue;
                if (fallback == null)
                    fallback = camera;
                try
                {
                    if (camera.enabled && camera.gameObject != null && camera.gameObject.activeInHierarchy)
                    {
                        gameplayCamera = camera;
                        return;
                    }
                }
                catch { }
            }
            if (force || gameplayCamera == null)
                gameplayCamera = fallback;
        }

        private void Rescan()
        {
            // Schedule the next attempt before scanning. If a game's generated IL2CPP
            // wrappers throw while enumerating renderers/animators, an expired timer
            // must not turn the failure into a rescan attempt every frame.
            float interval = Mathf.Clamp(settings.DistanceCullingRescanSeconds.Value, 5f, 120f);
            nextRescan = Time.unscaledTime + interval;

            try
            {
                if (RendererCullingActive())
                    RescanRenderers();
                else
                    ClearRendererTracking(true);

                if (AnimationActive())
                    RescanAnimators();
                else
                    ClearAnimatorTracking(true);

                Recount();
            }
            catch (Exception ex)
            {
                logger.LogDebug("IL2CPP spatial rescan failed: " + ex.Message);
            }
        }

        private void RescanRenderers()
        {
            int max = Mathf.Clamp(settings.DistanceCullingMaxRenderers.Value, 256, 8192);
            UnityEngine.Object[] objects = ReflectionUtil.FindObjects(typeof(Renderer));
            HashSet<Renderer> seen = new HashSet<Renderer>();
            List<RendererEntry> next = new List<RendererEntry>(Mathf.Min(max, objects.Length));

            for (int i = 0; i < objects.Length && next.Count < max; i++)
            {
                Renderer renderer = objects[i] as Renderer;
                if (!ShouldTrackRenderer(renderer))
                    continue;

                RendererEntry entry;
                if (!rendererMap.TryGetValue(renderer, out entry))
                    entry = new RendererEntry(renderer);
                seen.Add(renderer);
                next.Add(entry);
            }

            List<Renderer> oldKeys = new List<Renderer>(rendererMap.Keys);
            for (int i = 0; i < oldKeys.Count; i++)
            {
                Renderer old = oldKeys[i];
                if (old != null && !seen.Contains(old))
                    rendererMap[old].Restore();
            }

            rendererMap.Clear();
            rendererEntries.Clear();
            for (int i = 0; i < next.Count; i++)
            {
                RendererEntry entry = next[i];
                if (entry.Renderer == null) continue;
                rendererEntries.Add(entry);
                rendererMap[entry.Renderer] = entry;
            }
            if (rendererCursor >= rendererEntries.Count) rendererCursor = 0;
        }

        private void RescanAnimators()
        {
            int max = Mathf.Clamp(settings.AnimationMaxAnimators.Value, 64, 2048);
            UnityEngine.Object[] objects = ReflectionUtil.FindObjects(typeof(Animator));
            HashSet<Animator> seen = new HashSet<Animator>();
            List<AnimatorEntry> next = new List<AnimatorEntry>(Mathf.Min(max, objects.Length));

            for (int i = 0; i < objects.Length && next.Count < max; i++)
            {
                Animator animator = objects[i] as Animator;
                if (animator == null || animator.gameObject == null || !animator.enabled || !animator.gameObject.activeInHierarchy)
                    continue;

                AnimatorEntry entry;
                if (!animatorMap.TryGetValue(animator, out entry))
                    entry = new AnimatorEntry(animator, IsProtectedAnimator(animator));
                else
                    entry.Protected = IsProtectedAnimator(animator);

                seen.Add(animator);
                next.Add(entry);
            }

            List<Animator> oldKeys = new List<Animator>(animatorMap.Keys);
            for (int i = 0; i < oldKeys.Count; i++)
            {
                Animator old = oldKeys[i];
                if (old != null && !seen.Contains(old))
                    animatorMap[old].RestoreRuntimeOverride();
            }

            animatorMap.Clear();
            animatorEntries.Clear();
            for (int i = 0; i < next.Count; i++)
            {
                AnimatorEntry entry = next[i];
                if (entry.Animator == null) continue;
                animatorEntries.Add(entry);
                animatorMap[entry.Animator] = entry;
            }
            if (animatorCursor >= animatorEntries.Count) animatorCursor = 0;
        }

        private bool ShouldTrackRenderer(Renderer renderer)
        {
            if (renderer == null || renderer.gameObject == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                return false;

            string typeName = renderer.GetType().Name;
            if (typeName.IndexOf("ParticleSystemRenderer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                typeName.IndexOf("TrailRenderer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                typeName.IndexOf("LineRenderer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                typeName.IndexOf("SpriteRenderer", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            if (!settings.DistanceCullSkinnedMeshes.Value && renderer is SkinnedMeshRenderer)
                return false;

            return !LooksProtected(renderer.gameObject, true);
        }

        private bool IsProtectedAnimator(Animator animator)
        {
            if (animator == null || animator.gameObject == null)
                return true;

            if (LooksProtected(animator.gameObject, false))
                return true;

            if (settings.ProtectRootMotionAnimations.Value)
            {
                try { if (animator.applyRootMotion) return true; }
                catch { }
                object hasRootMotion = ReflectionUtil.GetMember(animator, "hasRootMotion");
                if (hasRootMotion is bool && (bool)hasRootMotion)
                    return true;
            }
            return false;
        }

        private bool LooksProtected(GameObject go, bool rendererMode)
        {
            Transform t = go == null ? null : go.transform;
            int depth = 0;
            while (t != null && depth++ < 8)
            {
                string n = string.Empty;
                try { n = t.gameObject != null ? t.gameObject.name : t.name; }
                catch { }
                if (NameLooksProtected(n, rendererMode))
                    return true;
                try { t = t.parent; }
                catch { break; }
            }

            if (gameplayCamera != null)
            {
                try
                {
                    Transform c = gameplayCamera.transform;
                    Transform current = go.transform;
                    int d = 0;
                    while (current != null && d++ < 10)
                    {
                        if (current == c)
                            return true;
                        current = current.parent;
                    }
                }
                catch { }
            }
            return false;
        }

        private static bool NameLooksProtected(string name, bool rendererMode)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            if (n.Contains("player") || n.Contains("viewmodel") || n.Contains("firstperson") ||
                n.Contains("first person") || n.Contains("weapon") || n.Contains("hand") ||
                n.Contains("cursor") || n.Contains("hud") || n.Contains("canvas") ||
                n.Contains("ui_") || n.StartsWith("ui") || n.Contains("camera"))
                return true;
            if (rendererMode && (n.Contains("minimap") || n.Contains("overlay") || n.Contains("reflection")))
                return true;
            return false;
        }

        private static bool IsGameplayCamera(Camera camera)
        {
            if (camera == null)
                return false;
            if (camera.targetTexture != null && !LegacyRenderTextureBackend.IsOptiBepTarget(camera.targetTexture))
                return false;
            string name = camera.name;
            if (!string.IsNullOrEmpty(name))
            {
                string n = name.ToLowerInvariant();
                if (n.Contains("ui") || n.Contains("overlay") || n.Contains("minimap") ||
                    n.Contains("mirror") || n.Contains("reflection") || n.Contains("preview"))
                    return false;
            }
            return true;
        }

        private void ProcessRendererBatch(int budget)
        {
            if (!RendererCullingActive())
            {
                ClearRendererTracking(true);
                return;
            }
            if (rendererEntries.Count == 0) return;

            Vector3 cameraPosition = gameplayCamera.transform.position;
            int count = Mathf.Min(budget, rendererEntries.Count);
            for (int i = 0; i < count; i++)
            {
                if (rendererCursor >= rendererEntries.Count) rendererCursor = 0;
                RendererEntry entry = rendererEntries[rendererCursor++];
                UpdateRendererEntry(entry, cameraPosition);
            }
        }

        private void ProcessAllRenderers()
        {
            Vector3 cameraPosition = gameplayCamera.transform.position;
            for (int i = 0; i < rendererEntries.Count; i++)
                UpdateRendererEntry(rendererEntries[i], cameraPosition);
            RecountRenderers();
        }

        private void UpdateRendererEntry(RendererEntry entry, Vector3 cameraPosition)
        {
            Renderer renderer = entry.Renderer;
            if (renderer == null) return;

            try
            {
                float distance = settings.DistanceCullingDistance.Value;
                float hysteresis = Mathf.Max(0f, settings.DistanceCullingHysteresis.Value);
                float threshold = entry.Culled ? distance : distance + hysteresis;
                Vector3 delta = renderer.bounds.center - cameraPosition;
                bool shouldCull = delta.sqrMagnitude > threshold * threshold;
                entry.SetCulled(shouldCull);
            }
            catch { }
        }

        private void ProcessAnimatorBatch(int budget)
        {
            if (!AnimationActive())
            {
                ClearAnimatorTracking(true);
                return;
            }
            if (animatorEntries.Count == 0) return;

            Vector3 cameraPosition = gameplayCamera.transform.position;
            int count = Mathf.Min(budget, animatorEntries.Count);
            for (int i = 0; i < count; i++)
            {
                if (animatorCursor >= animatorEntries.Count) animatorCursor = 0;
                AnimatorEntry entry = animatorEntries[animatorCursor++];
                UpdateAnimatorEntry(entry, cameraPosition);
            }
        }

        private void ProcessAllAnimators()
        {
            Vector3 cameraPosition = gameplayCamera.transform.position;
            for (int i = 0; i < animatorEntries.Count; i++)
                UpdateAnimatorEntry(animatorEntries[i], cameraPosition);
            RecountAnimators();
        }

        private void UpdateAnimatorEntry(AnimatorEntry entry, Vector3 cameraPosition)
        {
            Animator animator = entry.Animator;
            if (animator == null) return;

            try
            {
                entry.Protected = IsProtectedAnimator(animator);
                if (entry.Protected)
                {
                    entry.RestoreRuntimeOverride();
                    return;
                }

                Vector3 delta = animator.transform.position - cameraPosition;
                float sq = delta.sqrMagnitude;
                float full = Mathf.Max(1f, settings.AnimationFullRateDistance.Value);
                float freeze = Mathf.Max(full, settings.AnimationFreezeDistance.Value);
                bool distanceMode = settings.AnimationDistanceOptimization.Value;
                bool far = distanceMode && sq > full * full;
                bool hard = distanceMode && settings.HardFreezeFarAnimations.Value && sq > freeze * freeze;

                entry.SetFrozen(hard);
                if (hard)
                {
                    entry.Far = true;
                    return;
                }

                entry.Far = far;
                AnimatorCullingMode desired = entry.OriginalCulling;
                if (far)
                    desired = AnimatorCullingMode.CullCompletely;
                else if (settings.CullOffscreenAnimations.Value && desired == AnimatorCullingMode.AlwaysAnimate)
                    desired = AnimatorCullingMode.CullUpdateTransforms;

                if (entry.OriginalEnabled)
                    animator.enabled = true;
                animator.cullingMode = desired;
            }
            catch { }
        }

        private void ClearRendererTracking(bool restore)
        {
            if (rendererEntries.Count == 0 && rendererMap.Count == 0)
                return;

            if (restore)
                RestoreRendererOverrides();
            rendererEntries.Clear();
            rendererMap.Clear();
            rendererCursor = 0;
            culledRenderers = 0;
        }

        private void ClearAnimatorTracking(bool restore)
        {
            if (animatorEntries.Count == 0 && animatorMap.Count == 0)
                return;

            if (restore)
                RestoreAnimatorOverrides();
            animatorEntries.Clear();
            animatorMap.Clear();
            animatorCursor = 0;
            farAnimators = 0;
            frozenAnimators = 0;
            protectedAnimators = 0;
        }

        private void RestoreRendererOverrides()
        {
            for (int i = 0; i < rendererEntries.Count; i++)
                rendererEntries[i].Restore();
            culledRenderers = 0;
        }

        private void RestoreAnimatorOverrides()
        {
            for (int i = 0; i < animatorEntries.Count; i++)
                animatorEntries[i].RestoreRuntimeOverride();
            farAnimators = frozenAnimators = 0;
            RecountAnimators();
        }

        private void Recount()
        {
            RecountRenderers();
            RecountAnimators();
        }

        private void RecountRenderers()
        {
            int count = 0;
            for (int i = 0; i < rendererEntries.Count; i++)
                if (rendererEntries[i].Culled) count++;
            culledRenderers = count;
        }

        private void RecountAnimators()
        {
            int far = 0, frozen = 0, protectedCount = 0;
            for (int i = 0; i < animatorEntries.Count; i++)
            {
                AnimatorEntry entry = animatorEntries[i];
                if (entry.Protected) protectedCount++;
                if (entry.Far) far++;
                if (entry.Frozen) frozen++;
            }
            farAnimators = far;
            frozenAnimators = frozen;
            protectedAnimators = protectedCount;
        }

        private sealed class RendererEntry
        {
            public readonly Renderer Renderer;
            private bool hasForceRenderingOff;
            private bool overrideActive;
            private bool enabledBeforeCull;
            private bool forceRenderingOffBeforeCull;
            public bool Culled { get; private set; }

            public RendererEntry(Renderer renderer)
            {
                Renderer = renderer;
                object force = ReflectionUtil.GetMember(renderer, "forceRenderingOff");
                hasForceRenderingOff = force is bool;
            }

            public void SetCulled(bool culled)
            {
                if (Renderer == null) return;

                if (culled)
                {
                    if (!overrideActive)
                        BeginOverride();
                    EnforceCulled();
                    Culled = true;
                    return;
                }

                if (overrideActive)
                    RestoreOverride();
                Culled = false;
            }

            public void Restore()
            {
                if (Renderer == null) return;
                if (overrideActive)
                    RestoreOverride();
                Culled = false;
            }

            private void BeginOverride()
            {
                if (Renderer == null || overrideActive)
                    return;

                if (hasForceRenderingOff)
                {
                    object force = ReflectionUtil.GetMember(Renderer, "forceRenderingOff");
                    if (force is bool)
                    {
                        forceRenderingOffBeforeCull = (bool)force;
                        overrideActive = true;
                        return;
                    }
                    hasForceRenderingOff = false;
                }

                enabledBeforeCull = Renderer.enabled;
                overrideActive = true;
            }

            private void EnforceCulled()
            {
                if (Renderer == null) return;

                if (hasForceRenderingOff)
                {
                    if (ReflectionUtil.SetMember(Renderer, "forceRenderingOff", true))
                        return;

                    hasForceRenderingOff = false;
                    enabledBeforeCull = Renderer.enabled;
                    overrideActive = true;
                }

                Renderer.enabled = false;
            }

            private void RestoreOverride()
            {
                if (Renderer == null || !overrideActive)
                    return;

                if (hasForceRenderingOff)
                {
                    if (ReflectionUtil.SetMember(Renderer, "forceRenderingOff", forceRenderingOffBeforeCull))
                    {
                        overrideActive = false;
                        return;
                    }
                    hasForceRenderingOff = false;
                }

                Renderer.enabled = enabledBeforeCull;
                overrideActive = false;
            }
        }

        private sealed class AnimatorEntry
        {
            public readonly Animator Animator;
            public readonly bool OriginalEnabled;
            public readonly AnimatorCullingMode OriginalCulling;
            public bool Protected;
            public bool Far;
            public bool Frozen;

            public AnimatorEntry(Animator animator, bool protectedAnimator)
            {
                Animator = animator;
                OriginalEnabled = animator != null && animator.enabled;
                OriginalCulling = animator == null ? AnimatorCullingMode.AlwaysAnimate : animator.cullingMode;
                Protected = protectedAnimator;
            }

            public void SetFrozen(bool frozen)
            {
                if (Animator == null) return;
                Frozen = frozen;
                if (frozen)
                    Animator.enabled = false;
                else if (OriginalEnabled)
                    Animator.enabled = true;
            }

            public void RestoreRuntimeOverride()
            {
                if (Animator == null) return;
                Animator.enabled = OriginalEnabled;
                Animator.cullingMode = OriginalCulling;
                Frozen = false;
                Far = false;
            }
        }
    }
}
