using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// Shared spatial manager for renderer distance culling and animation distance optimization.
    /// Uses Unity CullingGroup distance bands so most distance checks happen inside Unity instead of C#.
    /// </summary>
    public sealed class SpatialOptimizationManager
    {
        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;

        private readonly List<RendererEntry> rendererEntries = new List<RendererEntry>();
        private readonly List<AnimatorEntry> animatorEntries = new List<AnimatorEntry>();

        private CullingGroup rendererGroup;
        private CullingGroup animatorGroup;
        private BoundingSphere[] rendererSpheres = new BoundingSphere[0];
        private BoundingSphere[] animatorSpheres = new BoundingSphere[0];

        private Camera camera;
        private readonly PropertyInfo forceRenderingOffProperty;
        private readonly PropertyInfo animatorHasRootMotionProperty;
        private readonly PropertyInfo animatorKeepStateProperty;

        private bool sceneScanningEnabled;
        private float nextRescan;
        private float nextCameraCheck;
        private int rendererUpdateIndex;
        private int animatorUpdateIndex;

        private int rendererCulledCount;
        private int animatorFarCount;
        private int animatorFrozenCount;
        private int animatorProtectedCount;

        private readonly string rendererBackend;

        public string RendererStatus
        {
            get
            {
                string cameraName = camera != null ? camera.name : "none";
                return rendererEntries.Count + " tracked / " + rendererCulledCount + " culled | camera " + cameraName + " | " + rendererBackend;
            }
        }

        public string AnimationStatus
        {
            get
            {
                return animatorEntries.Count + " tracked / " + animatorFarCount + " far / " + animatorFrozenCount +
                       " frozen / " + animatorProtectedCount + " protected";
            }
        }

        public SpatialOptimizationManager(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
            this.logger = logger;

            forceRenderingOffProperty = typeof(Renderer).GetProperty(
                "forceRenderingOff",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            animatorHasRootMotionProperty = typeof(Animator).GetProperty(
                "hasRootMotion",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            animatorKeepStateProperty = typeof(Animator).GetProperty(
                "keepAnimatorControllerStateOnDisable",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (animatorKeepStateProperty == null)
            {
                animatorKeepStateProperty = typeof(Animator).GetProperty(
                    "keepAnimatorStateOnDisable",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            }

            rendererBackend = forceRenderingOffProperty != null
                ? "forceRenderingOff"
                : "Renderer.enabled fallback";
        }

        public void EnableSceneScanning()
        {
            sceneScanningEnabled = true;
            nextRescan = 0f;
            ApplyScene();
        }

        public void NotifySceneChanged()
        {
            if (!sceneScanningEnabled)
                return;

            // Give the new scene a moment to finish spawning, then rescan instead of
            // waiting for the periodic rescan interval.
            nextCameraCheck = 0f;
            nextRescan = Mathf.Min(nextRescan, Time.unscaledTime + 1f);
        }

        public void Update()
        {
            if (!sceneScanningEnabled)
                return;

            if (!settings.Enabled.Value || !AnySpatialFeatureEnabled())
            {
                if (rendererGroup != null || animatorGroup != null || rendererEntries.Count > 0 || animatorEntries.Count > 0)
                    Restore();
                return;
            }

            CleanupDisabledFeatureGroups();

            float now = Time.unscaledTime;

            if (now >= nextCameraCheck)
            {
                nextCameraCheck = now + 1f;
                Camera active = FindGameplayCamera();
                if (active != camera)
                {
                    camera = active;
                    nextRescan = 0f;
                }
            }

            if (camera == null)
                return;

            if (now >= nextRescan)
                ApplyScene();

            UpdateMovingRendererSpheres();
            UpdateMovingAnimatorSpheres();
        }

        public void ApplyScene()
        {
            if (!sceneScanningEnabled)
                return;

            if (!settings.Enabled.Value || !AnySpatialFeatureEnabled())
            {
                Restore();
                return;
            }

            CleanupDisabledFeatureGroups();

            if (camera == null)
                camera = FindGameplayCamera();
            if (camera == null)
                return;

            bool missingRendererGroup = RendererFeatureEnabled() && rendererGroup == null;
            bool missingAnimatorGroup = AnimationFeatureEnabled() && animatorGroup == null;

            float now = Time.unscaledTime;
            if (!missingRendererGroup && !missingAnimatorGroup &&
                (rendererGroup != null || animatorGroup != null) && now < nextRescan)
            {
                ApplyDistances();
                ApplyAllAnimatorBands();
                return;
            }

            nextRescan = now + Mathf.Clamp(settings.DistanceCullingRescanSeconds.Value, 5f, 120f);
            Rebuild();
        }

        public void ApplySettingsNow()
        {
            if (!sceneScanningEnabled)
                return;

            if (!settings.Enabled.Value || !AnySpatialFeatureEnabled())
            {
                Restore();
                return;
            }

            CleanupDisabledFeatureGroups();

            if (camera == null)
                camera = FindGameplayCamera();

            if ((rendererGroup == null && RendererFeatureEnabled()) ||
                (animatorGroup == null && AnimationFeatureEnabled()))
            {
                nextRescan = 0f;
                ApplyScene();
                return;
            }

            ApplyDistances();
            ApplyInitialRendererState();
            ApplyAllAnimatorBands();
        }

        public void Restore()
        {
            RestoreRenderers();
            RestoreAnimators();

            DisposeGroup(ref rendererGroup);
            DisposeGroup(ref animatorGroup);

            rendererEntries.Clear();
            animatorEntries.Clear();
            rendererSpheres = new BoundingSphere[0];
            animatorSpheres = new BoundingSphere[0];

            rendererUpdateIndex = 0;
            animatorUpdateIndex = 0;
            rendererCulledCount = 0;
            animatorFarCount = 0;
            animatorFrozenCount = 0;
            animatorProtectedCount = 0;
        }

        private void CleanupDisabledFeatureGroups()
        {
            if (!RendererFeatureEnabled() && (rendererGroup != null || rendererEntries.Count > 0))
            {
                RestoreRenderers();
                DisposeGroup(ref rendererGroup);
                rendererEntries.Clear();
                rendererSpheres = new BoundingSphere[0];
                rendererUpdateIndex = 0;
                rendererCulledCount = 0;
            }

            if (!AnimationFeatureEnabled() && (animatorGroup != null || animatorEntries.Count > 0))
            {
                RestoreAnimators();
                DisposeGroup(ref animatorGroup);
                animatorEntries.Clear();
                animatorSpheres = new BoundingSphere[0];
                animatorUpdateIndex = 0;
                animatorFarCount = 0;
                animatorFrozenCount = 0;
                animatorProtectedCount = 0;
            }
        }

        private void Rebuild()
        {
            Restore();

            if (RendererFeatureEnabled())
                RebuildRendererGroup();

            if (AnimationFeatureEnabled())
                RebuildAnimatorGroup();
        }

        private bool AnySpatialFeatureEnabled()
        {
            return RendererFeatureEnabled() || AnimationFeatureEnabled();
        }

        private bool RendererFeatureEnabled()
        {
            return settings.DistanceCullingDistance.Value >= 1f;
        }

        private bool AnimationFeatureEnabled()
        {
            return settings.CullOffscreenAnimations.Value || settings.AnimationDistanceOptimization.Value;
        }

        private void RebuildRendererGroup()
        {
            Renderer[] renderers;
            try
            {
                renderers = UnityEngine.Object.FindObjectsOfType<Renderer>();
            }
            catch (Exception ex)
            {
                logger.LogDebug("Spatial renderer scan failed: " + ex.Message);
                return;
            }

            int maxTracked = Mathf.Clamp(settings.DistanceCullingMaxRenderers.Value, 128, 20000);
            bool includeSkinned = settings.DistanceCullSkinnedMeshes.Value;

            for (int i = 0; i < renderers.Length && rendererEntries.Count < maxTracked; i++)
            {
                Renderer renderer = renderers[i];
                if (!ShouldTrackRenderer(renderer, includeSkinned))
                    continue;

                RendererEntry entry = CreateRendererEntry(renderer);
                if (entry != null)
                    rendererEntries.Add(entry);
            }

            if (rendererEntries.Count == 0)
                return;

            rendererSpheres = new BoundingSphere[rendererEntries.Count];
            for (int i = 0; i < rendererEntries.Count; i++)
                rendererSpheres[i] = MakeRendererSphere(rendererEntries[i].Renderer);

            try
            {
                rendererGroup = new CullingGroup();
                rendererGroup.targetCamera = camera;
                rendererGroup.SetDistanceReferencePoint(camera.transform);
                rendererGroup.SetBoundingSpheres(rendererSpheres);
                rendererGroup.SetBoundingSphereCount(rendererSpheres.Length);
                rendererGroup.onStateChanged = OnRendererStateChanged;
                ApplyRendererDistances();
                ApplyInitialRendererState();
                logger.LogDebug("Spatial manager tracking " + rendererEntries.Count + " renderers.");
            }
            catch (Exception ex)
            {
                logger.LogWarning("Spatial renderer culling setup failed: " + ex.Message);
                RestoreRenderers();
                DisposeGroup(ref rendererGroup);
                rendererEntries.Clear();
                rendererSpheres = new BoundingSphere[0];
            }
        }

        private void RebuildAnimatorGroup()
        {
            Animator[] animators;
            try
            {
                animators = UnityEngine.Object.FindObjectsOfType<Animator>();
            }
            catch (Exception ex)
            {
                logger.LogDebug("Spatial animator scan failed: " + ex.Message);
                return;
            }

            int maxTracked = Mathf.Clamp(settings.AnimationMaxAnimators.Value, 32, 4096);

            for (int i = 0; i < animators.Length && animatorEntries.Count < maxTracked; i++)
            {
                Animator animator = animators[i];
                AnimatorEntry entry = CreateAnimatorEntry(animator);
                if (entry != null)
                    animatorEntries.Add(entry);
            }

            if (animatorEntries.Count == 0)
                return;

            animatorSpheres = new BoundingSphere[animatorEntries.Count];
            for (int i = 0; i < animatorEntries.Count; i++)
                animatorSpheres[i] = MakeAnimatorSphere(animatorEntries[i]);

            try
            {
                animatorGroup = new CullingGroup();
                animatorGroup.targetCamera = camera;
                animatorGroup.SetDistanceReferencePoint(camera.transform);
                animatorGroup.SetBoundingSpheres(animatorSpheres);
                animatorGroup.SetBoundingSphereCount(animatorSpheres.Length);
                animatorGroup.onStateChanged = OnAnimatorStateChanged;
                ApplyAnimatorDistances();
                ApplyInitialAnimatorState();
                logger.LogDebug("Spatial manager tracking " + animatorEntries.Count + " animators.");
            }
            catch (Exception ex)
            {
                logger.LogWarning("Spatial animator culling setup failed: " + ex.Message);
                RestoreAnimators();
                DisposeGroup(ref animatorGroup);
                animatorEntries.Clear();
                animatorSpheres = new BoundingSphere[0];
            }
        }

        private void ApplyDistances()
        {
            ApplyRendererDistances();
            ApplyAnimatorDistances();

            if (camera != null)
            {
                try
                {
                    if (rendererGroup != null)
                    {
                        rendererGroup.targetCamera = camera;
                        rendererGroup.SetDistanceReferencePoint(camera.transform);
                    }
                    if (animatorGroup != null)
                    {
                        animatorGroup.targetCamera = camera;
                        animatorGroup.SetDistanceReferencePoint(camera.transform);
                    }
                }
                catch
                {
                }
            }
        }

        private void ApplyRendererDistances()
        {
            if (rendererGroup == null)
                return;

            float distance = Mathf.Clamp(settings.DistanceCullingDistance.Value, 10f, 5000f);
            float hysteresis = Mathf.Clamp(settings.DistanceCullingHysteresis.Value, 1f, 500f);

            try
            {
                rendererGroup.SetBoundingDistances(new float[] { distance, distance + hysteresis });
            }
            catch
            {
            }
        }

        private void ApplyAnimatorDistances()
        {
            if (animatorGroup == null)
                return;

            float fullDistance = Mathf.Clamp(settings.AnimationFullRateDistance.Value, 5f, 3000f);
            float freezeDistance = Mathf.Clamp(settings.AnimationFreezeDistance.Value, 10f, 5000f);
            if (freezeDistance <= fullDistance)
                freezeDistance = fullDistance + Mathf.Max(10f, settings.DistanceCullingHysteresis.Value);

            try
            {
                animatorGroup.SetBoundingDistances(new float[] { fullDistance, freezeDistance });
            }
            catch
            {
            }
        }

        private void ApplyInitialRendererState()
        {
            if (camera == null)
                return;

            float outer = Mathf.Clamp(settings.DistanceCullingDistance.Value, 10f, 5000f) +
                          Mathf.Clamp(settings.DistanceCullingHysteresis.Value, 1f, 500f);
            float outerSqr = outer * outer;
            Vector3 cameraPosition = camera.transform.position;

            for (int i = 0; i < rendererEntries.Count; i++)
            {
                RendererEntry entry = rendererEntries[i];
                if (entry.Renderer == null)
                    continue;

                Bounds bounds = entry.Renderer.bounds;
                Vector3 closest = bounds.ClosestPoint(cameraPosition);
                bool shouldCull = (closest - cameraPosition).sqrMagnitude > outerSqr;
                SetRendererCulled(entry, shouldCull, false);
            }
        }

        private void ApplyInitialAnimatorState()
        {
            if (camera == null)
                return;

            Vector3 cameraPosition = camera.transform.position;
            float full = Mathf.Clamp(settings.AnimationFullRateDistance.Value, 5f, 3000f);
            float freeze = Mathf.Clamp(settings.AnimationFreezeDistance.Value, 10f, 5000f);
            if (freeze <= full)
                freeze = full + Mathf.Max(10f, settings.DistanceCullingHysteresis.Value);

            float fullSqr = full * full;
            float freezeSqr = freeze * freeze;

            for (int i = 0; i < animatorEntries.Count; i++)
            {
                AnimatorEntry entry = animatorEntries[i];
                if (entry.Animator == null)
                    continue;

                Vector3 point = animatorSpheres[i].position;
                float distanceSqr = (point - cameraPosition).sqrMagnitude;
                int band = distanceSqr > freezeSqr ? 2 : (distanceSqr > fullSqr ? 1 : 0);
                ApplyAnimatorBand(entry, band, true);
            }

            RecountAnimationStats();
        }

        private void ApplyAllAnimatorBands()
        {
            if (animatorEntries.Count == 0 || camera == null)
                return;

            Vector3 cameraPosition = camera.transform.position;
            float full = Mathf.Clamp(settings.AnimationFullRateDistance.Value, 5f, 3000f);
            float freeze = Mathf.Clamp(settings.AnimationFreezeDistance.Value, 10f, 5000f);
            if (freeze <= full)
                freeze = full + Mathf.Max(10f, settings.DistanceCullingHysteresis.Value);

            float fullSqr = full * full;
            float freezeSqr = freeze * freeze;

            for (int i = 0; i < animatorEntries.Count; i++)
            {
                AnimatorEntry entry = animatorEntries[i];
                if (entry.Animator == null)
                    continue;

                Vector3 point = i < animatorSpheres.Length ? animatorSpheres[i].position : entry.Animator.transform.position;
                float distanceSqr = (point - cameraPosition).sqrMagnitude;
                int band = distanceSqr > freezeSqr ? 2 : (distanceSqr > fullSqr ? 1 : 0);
                ApplyAnimatorBand(entry, band, false);
            }

            RecountAnimationStats();
        }

        private void UpdateMovingRendererSpheres()
        {
            if (rendererGroup == null || rendererEntries.Count == 0 || rendererSpheres.Length != rendererEntries.Count)
                return;

            int batch = Mathf.Clamp(settings.DistanceCullingBatchSize.Value, 8, 512);
            for (int n = 0; n < batch; n++)
            {
                if (rendererUpdateIndex >= rendererEntries.Count)
                    rendererUpdateIndex = 0;

                int index = rendererUpdateIndex++;
                RendererEntry entry = rendererEntries[index];
                Renderer renderer = entry.Renderer;
                if (renderer == null)
                    continue;

                rendererSpheres[index] = MakeRendererSphere(renderer);

                if (entry.Culled)
                    SetRendererCulled(entry, true, false);
            }
        }

        private void UpdateMovingAnimatorSpheres()
        {
            if (animatorGroup == null || animatorEntries.Count == 0 || animatorSpheres.Length != animatorEntries.Count)
                return;

            int batch = Mathf.Clamp(settings.AnimationUpdateBatchSize.Value, 4, 256);
            for (int n = 0; n < batch; n++)
            {
                if (animatorUpdateIndex >= animatorEntries.Count)
                    animatorUpdateIndex = 0;

                int index = animatorUpdateIndex++;
                AnimatorEntry entry = animatorEntries[index];
                if (entry.Animator == null)
                    continue;

                animatorSpheres[index] = MakeAnimatorSphere(entry);

                // Re-enforce the frozen state in small batches because games can toggle Animator.enabled.
                if (entry.Frozen)
                    ApplyAnimatorBand(entry, 2, false);
            }
        }

        private void OnRendererStateChanged(CullingGroupEvent evt)
        {
            if (evt.index < 0 || evt.index >= rendererEntries.Count)
                return;

            if (evt.currentDistance >= 2)
                SetRendererCulled(rendererEntries[evt.index], true, false);
            else if (evt.currentDistance == 0)
                SetRendererCulled(rendererEntries[evt.index], false, false);
        }

        private void OnAnimatorStateChanged(CullingGroupEvent evt)
        {
            if (evt.index < 0 || evt.index >= animatorEntries.Count)
                return;

            ApplyAnimatorBand(animatorEntries[evt.index], evt.currentDistance, false);
            RecountAnimationStats();
        }

        private RendererEntry CreateRendererEntry(Renderer renderer)
        {
            if (renderer == null || !renderer.enabled)
                return null;

            RendererEntry entry = new RendererEntry();
            entry.Renderer = renderer;

            if (forceRenderingOffProperty != null)
            {
                try
                {
                    object value = forceRenderingOffProperty.GetValue(renderer, null);
                    if (value is bool)
                    {
                        entry.UsesForceRenderingOff = true;
                        // A renderer already forced off by the game is not ours to manage.
                        if ((bool)value)
                            return null;
                    }
                }
                catch
                {
                    entry.UsesForceRenderingOff = false;
                }
            }

            return entry;
        }

        private AnimatorEntry CreateAnimatorEntry(Animator animator)
        {
            if (animator == null || !animator.enabled || !animator.gameObject.activeInHierarchy)
                return null;

            if (IsLikelyCriticalAnimator(animator))
                return null;

            SkinnedMeshRenderer[] skinned;
            try
            {
                skinned = animator.GetComponentsInChildren<SkinnedMeshRenderer>();
            }
            catch
            {
                return null;
            }

            if (skinned == null || skinned.Length == 0)
                return null;

            List<SkinnedState> skins = new List<SkinnedState>();
            for (int i = 0; i < skinned.Length; i++)
            {
                SkinnedMeshRenderer renderer = skinned[i];
                if (renderer == null)
                    continue;

                SkinnedState state = new SkinnedState();
                state.Renderer = renderer;
                state.OriginalUpdateWhenOffscreen = renderer.updateWhenOffscreen;
                skins.Add(state);
            }

            if (skins.Count == 0)
                return null;

            AnimatorEntry entry = new AnimatorEntry();
            entry.Animator = animator;
            entry.OriginalEnabled = animator.enabled;
            entry.OriginalCullingMode = animator.cullingMode;
            entry.SkinnedRenderers = skins.ToArray();
            entry.ProtectedFromFreeze = IsProtectedFromHardFreeze(animator);

            if (animatorKeepStateProperty != null)
            {
                try
                {
                    object keepState = animatorKeepStateProperty.GetValue(animator, null);
                    if (keepState is bool)
                    {
                        entry.HasKeepStateProperty = true;
                        entry.OriginalKeepStateOnDisable = (bool)keepState;
                    }
                }
                catch
                {
                }
            }

            return entry;
        }

        private bool IsProtectedFromHardFreeze(Animator animator)
        {
            if (animator == null)
                return true;

            if (settings.ProtectRootMotionAnimations.Value)
            {
                try
                {
                    if (animator.applyRootMotion)
                        return true;
                }
                catch
                {
                }

                if (animatorHasRootMotionProperty != null)
                {
                    try
                    {
                        object value = animatorHasRootMotionProperty.GetValue(animator, null);
                        if (value is bool && (bool)value)
                            return true;
                    }
                    catch
                    {
                    }
                }
            }

            return false;
        }

        private bool IsLikelyCriticalAnimator(Animator animator)
        {
            if (animator == null)
                return true;

            try
            {
                if (animator.GetComponentInParent<Canvas>() != null)
                    return true;
                if (animator.GetComponentInParent<Camera>() != null)
                    return true;
                if (animator.GetComponentInChildren<Camera>() != null)
                    return true;
            }
            catch
            {
            }

            try
            {
                if (animator.gameObject.CompareTag("Player"))
                    return true;
                Transform taggedRoot = animator.transform != null ? animator.transform.root : null;
                if (taggedRoot != null && taggedRoot.gameObject.CompareTag("Player"))
                    return true;
            }
            catch
            {
            }

            string layerName = LayerMask.LayerToName(animator.gameObject.layer);
            if (!string.IsNullOrEmpty(layerName) && layerName.IndexOf("UI", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            Transform root = animator.transform != null ? animator.transform.root : null;
            string combined = (animator.name ?? string.Empty) + " " + (root != null ? root.name : string.Empty);

            string[] blocked = new string[]
            {
                "Player", "FirstPerson", "ViewModel", "Weapon", "Hands", "Arms",
                "HUD", "UI", "Camera", "Cursor"
            };

            for (int i = 0; i < blocked.Length; i++)
            {
                if (combined.IndexOf(blocked[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        private bool ShouldTrackRenderer(Renderer renderer, bool includeSkinned)
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                return false;

            if (renderer is MeshRenderer)
            {
            }
            else if (renderer is SkinnedMeshRenderer)
            {
                if (!includeSkinned)
                    return false;
            }
            else
            {
                return false;
            }

            string layerName = LayerMask.LayerToName(renderer.gameObject.layer);
            if (!string.IsNullOrEmpty(layerName) && layerName.IndexOf("UI", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            string name = renderer.name;
            if (!string.IsNullOrEmpty(name))
            {
                if (name.IndexOf("HUD", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("UI", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Cursor", StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;
            }

            return true;
        }

        private BoundingSphere MakeRendererSphere(Renderer renderer)
        {
            if (renderer == null)
                return new BoundingSphere(Vector3.zero, 0.1f);

            Bounds bounds = renderer.bounds;
            float radius = Mathf.Max(0.1f, bounds.extents.magnitude);
            return new BoundingSphere(bounds.center, radius);
        }

        private BoundingSphere MakeAnimatorSphere(AnimatorEntry entry)
        {
            if (entry == null || entry.Animator == null)
                return new BoundingSphere(Vector3.zero, 0.5f);

            bool hasBounds = false;
            Bounds combined = new Bounds(entry.Animator.transform.position, Vector3.one);

            if (entry.SkinnedRenderers != null)
            {
                for (int i = 0; i < entry.SkinnedRenderers.Length; i++)
                {
                    SkinnedState state = entry.SkinnedRenderers[i];
                    if (state == null || state.Renderer == null)
                        continue;

                    Bounds bounds = state.Renderer.bounds;
                    if (!hasBounds)
                    {
                        combined = bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        combined.Encapsulate(bounds);
                    }
                }
            }

            if (!hasBounds)
                combined = new Bounds(entry.Animator.transform.position, Vector3.one * 2f);

            return new BoundingSphere(combined.center, Mathf.Max(0.5f, combined.extents.magnitude));
        }

        private void SetRendererCulled(RendererEntry entry, bool culled, bool restoring)
        {
            if (entry == null || entry.Renderer == null)
                return;

            bool targetCulled = !restoring && culled;
            if (entry.Culled == targetCulled)
            {
                if (targetCulled)
                    EnforceRendererCulled(entry);
                return;
            }

            bool wasCulled = entry.Culled;

            if (targetCulled)
            {
                BeginRendererOverride(entry);
                EnforceRendererCulled(entry);
                entry.Culled = true;
            }
            else
            {
                RestoreRendererOverride(entry);
                entry.Culled = false;
            }

            if (!wasCulled && entry.Culled)
                rendererCulledCount++;
            else if (wasCulled && !entry.Culled)
                rendererCulledCount = Mathf.Max(0, rendererCulledCount - 1);
        }

        private void BeginRendererOverride(RendererEntry entry)
        {
            if (entry.OverrideActive || entry.Renderer == null)
                return;

            if (entry.UsesForceRenderingOff && forceRenderingOffProperty != null)
            {
                try
                {
                    object value = forceRenderingOffProperty.GetValue(entry.Renderer, null);
                    if (value is bool)
                    {
                        entry.ForceRenderingOffBeforeCull = (bool)value;
                        entry.OverrideActive = true;
                        return;
                    }
                }
                catch
                {
                    entry.UsesForceRenderingOff = false;
                }
            }

            entry.EnabledBeforeCull = entry.Renderer.enabled;
            entry.OverrideActive = true;
        }

        private void RestoreRendererOverride(RendererEntry entry)
        {
            if (!entry.OverrideActive || entry.Renderer == null)
                return;

            if (entry.UsesForceRenderingOff && forceRenderingOffProperty != null)
            {
                try
                {
                    forceRenderingOffProperty.SetValue(entry.Renderer, entry.ForceRenderingOffBeforeCull, null);
                    entry.OverrideActive = false;
                    return;
                }
                catch
                {
                    entry.UsesForceRenderingOff = false;
                }
            }

            try { entry.Renderer.enabled = entry.EnabledBeforeCull; }
            catch { }
            entry.OverrideActive = false;
        }

        private void EnforceRendererCulled(RendererEntry entry)
        {
            if (entry.Renderer == null)
                return;

            if (entry.UsesForceRenderingOff && forceRenderingOffProperty != null)
            {
                try
                {
                    forceRenderingOffProperty.SetValue(entry.Renderer, true, null);
                    return;
                }
                catch
                {
                    // If the reflected property stops being usable, switch to enabled without
                    // reusing a stale discovery-time value from the game.
                    entry.UsesForceRenderingOff = false;
                    entry.EnabledBeforeCull = entry.Renderer.enabled;
                    entry.OverrideActive = true;
                }
            }

            if (entry.Renderer.enabled)
                entry.Renderer.enabled = false;
        }

        private void ApplyAnimatorBand(AnimatorEntry entry, int band, bool initial)
        {
            if (entry == null || entry.Animator == null)
                return;

            int normalizedBand = band < 0 ? 0 : (band > 2 ? 2 : band);
            entry.Band = normalizedBand;
            entry.ProtectedFromFreeze = IsProtectedFromHardFreeze(entry.Animator);

            bool offscreenCulling = settings.CullOffscreenAnimations.Value;
            bool distanceOptimization = settings.AnimationDistanceOptimization.Value;
            bool hardFreeze = distanceOptimization && settings.HardFreezeFarAnimations.Value && normalizedBand >= 2;

            if (normalizedBand == 0 || !distanceOptimization)
            {
                RestoreAnimatorEnabled(entry);
                SetAnimatorCullingMode(entry, offscreenCulling ? AnimatorCullingMode.CullCompletely : entry.OriginalCullingMode);
                SetSkinnedOffscreenState(entry, offscreenCulling ? false : (bool?)null);
                entry.Frozen = false;
                return;
            }

            // Mid/far animators are allowed to stop updating transforms when Unity already regards them as culled.
            RestoreAnimatorEnabled(entry);
            SetAnimatorCullingMode(entry, normalizedBand >= 2 ? AnimatorCullingMode.CullCompletely : AnimatorCullingMode.CullUpdateTransforms);
            SetSkinnedOffscreenState(entry, false);
            entry.Frozen = false;

            if (hardFreeze && !entry.ProtectedFromFreeze)
            {
                try
                {
                    SetAnimatorKeepState(entry, true);
                    entry.Animator.enabled = false;
                    entry.Frozen = true;
                }
                catch
                {
                }
            }
        }

        private void RestoreAnimatorEnabled(AnimatorEntry entry)
        {
            if (entry == null || entry.Animator == null)
                return;

            if (entry.Animator.enabled != entry.OriginalEnabled)
            {
                try { entry.Animator.enabled = entry.OriginalEnabled; }
                catch { }
            }

            if (entry.HasKeepStateProperty)
                SetAnimatorKeepState(entry, entry.OriginalKeepStateOnDisable);
        }

        private void SetAnimatorKeepState(AnimatorEntry entry, bool value)
        {
            if (entry == null || entry.Animator == null || !entry.HasKeepStateProperty || animatorKeepStateProperty == null)
                return;

            try
            {
                animatorKeepStateProperty.SetValue(entry.Animator, value, null);
            }
            catch
            {
            }
        }

        private void SetAnimatorCullingMode(AnimatorEntry entry, AnimatorCullingMode mode)
        {
            if (entry == null || entry.Animator == null)
                return;

            try
            {
                entry.Animator.cullingMode = mode;
            }
            catch
            {
            }
        }

        private void SetSkinnedOffscreenState(AnimatorEntry entry, bool? value)
        {
            if (entry == null || entry.SkinnedRenderers == null)
                return;

            for (int i = 0; i < entry.SkinnedRenderers.Length; i++)
            {
                SkinnedState state = entry.SkinnedRenderers[i];
                if (state == null || state.Renderer == null)
                    continue;

                try
                {
                    state.Renderer.updateWhenOffscreen = value.HasValue ? value.Value : state.OriginalUpdateWhenOffscreen;
                }
                catch
                {
                }
            }
        }

        private void RestoreRenderers()
        {
            for (int i = 0; i < rendererEntries.Count; i++)
                SetRendererCulled(rendererEntries[i], false, true);
        }

        private void RestoreAnimators()
        {
            for (int i = 0; i < animatorEntries.Count; i++)
            {
                AnimatorEntry entry = animatorEntries[i];
                if (entry == null || entry.Animator == null)
                    continue;

                try { entry.Animator.enabled = entry.OriginalEnabled; }
                catch { }
                try { entry.Animator.cullingMode = entry.OriginalCullingMode; }
                catch { }
                if (entry.HasKeepStateProperty)
                    SetAnimatorKeepState(entry, entry.OriginalKeepStateOnDisable);
                SetSkinnedOffscreenState(entry, null);
                entry.Frozen = false;
                entry.Band = 0;
            }
        }

        private void RecountAnimationStats()
        {
            int far = 0;
            int frozen = 0;
            int protectedCount = 0;

            for (int i = 0; i < animatorEntries.Count; i++)
            {
                AnimatorEntry entry = animatorEntries[i];
                if (entry == null)
                    continue;

                if (entry.Band > 0)
                    far++;
                if (entry.Frozen)
                    frozen++;
                if (entry.ProtectedFromFreeze)
                    protectedCount++;
            }

            animatorFarCount = far;
            animatorFrozenCount = frozen;
            animatorProtectedCount = protectedCount;
        }

        private Camera FindGameplayCamera()
        {
            try
            {
                Camera main = Camera.main;
                if (IsUsableCamera(main))
                    return main;
            }
            catch
            {
            }

            try
            {
                Camera[] cameras = UnityEngine.Object.FindObjectsOfType<Camera>();
                Camera best = null;
                float bestDepth = float.MinValue;

                for (int i = 0; i < cameras.Length; i++)
                {
                    Camera candidate = cameras[i];
                    if (!IsUsableCamera(candidate))
                        continue;

                    if (best == null || candidate.depth > bestDepth)
                    {
                        best = candidate;
                        bestDepth = candidate.depth;
                    }
                }

                return best;
            }
            catch
            {
                return null;
            }
        }

        private static bool IsUsableCamera(Camera candidate)
        {
            if (candidate == null || !candidate.enabled || !candidate.gameObject.activeInHierarchy)
                return false;

            string name = candidate.name;
            if (!string.IsNullOrEmpty(name))
            {
                if (name.IndexOf("UI", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("HUD", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Overlay", StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;
            }

            return true;
        }

        private static void DisposeGroup(ref CullingGroup group)
        {
            if (group == null)
                return;

            try { group.Dispose(); }
            catch { }
            group = null;
        }

        private sealed class RendererEntry
        {
            public Renderer Renderer;
            public bool UsesForceRenderingOff;
            public bool OverrideActive;
            public bool EnabledBeforeCull;
            public bool ForceRenderingOffBeforeCull;
            public bool Culled;
        }

        private sealed class AnimatorEntry
        {
            public Animator Animator;
            public bool OriginalEnabled;
            public AnimatorCullingMode OriginalCullingMode;
            public SkinnedState[] SkinnedRenderers;
            public bool ProtectedFromFreeze;
            public bool HasKeepStateProperty;
            public bool OriginalKeepStateOnDisable;
            public bool Frozen;
            public int Band;
        }

        private sealed class SkinnedState
        {
            public SkinnedMeshRenderer Renderer;
            public bool OriginalUpdateWhenOffscreen;
        }
    }
}
