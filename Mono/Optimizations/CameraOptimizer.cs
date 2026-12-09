using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    internal sealed class CameraOptimizer
    {
        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;
        private readonly Dictionary<Camera, CameraState> states = new Dictionary<Camera, CameraState>();
        private readonly ReflectedStateStore reflected = new ReflectedStateStore();
        private bool liveHookEnabled;

        public CameraOptimizer(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
            this.logger = logger;
        }

        public string Status
        {
            get
            {
                int count = 0;
                float minFar = float.MaxValue;
                float maxFar = 0f;

                foreach (KeyValuePair<Camera, CameraState> pair in states)
                {
                    Camera camera = pair.Key;
                    CameraState state = pair.Value;
                    if (camera == null || !state.Gameplay)
                        continue;

                    count++;
                    float baseline = state.DistanceOverrideActive ? state.FarClipBaseline : camera.farClipPlane;
                    minFar = Mathf.Min(minFar, baseline);
                    maxFar = Mathf.Max(maxFar, baseline);
                }

                if (count == 0)
                    return "No gameplay camera captured yet";

                if (Mathf.Abs(maxFar - minFar) < 0.5f)
                    return count + " game camera(s), baseline far clip " + Mathf.RoundToInt(maxFar) + "m";

                return count + " game camera(s), baseline far clip " +
                       Mathf.RoundToInt(minFar) + "-" + Mathf.RoundToInt(maxFar) + "m";
            }
        }

        public void EnableLiveHook()
        {
            if (liveHookEnabled)
                return;

            Camera.onPreCull += OnCameraPreCull;
            liveHookEnabled = true;
        }

        public void DisableLiveHook()
        {
            if (!liveHookEnabled)
                return;

            Camera.onPreCull -= OnCameraPreCull;
            liveHookEnabled = false;
        }

        public void ApplyScene()
        {
            bool active = HasAnyCameraOverride();
            if (!active)
            {
                if (states.Count > 0)
                    Restore();
                return;
            }

            Camera[] cameras;
            try { cameras = UnityEngine.Object.FindObjectsOfType<Camera>(); }
            catch { return; }

            for (int i = 0; i < cameras.Length; i++)
                ApplyCamera(cameras[i]);

            RemoveDestroyedEntries();
        }

        public void Restore()
        {
            foreach (KeyValuePair<Camera, CameraState> pair in states)
            {
                if (pair.Key != null)
                    RestoreCamera(pair.Key, pair.Value);
            }
            states.Clear();
            reflected.RestoreAll();
        }

        private void OnCameraPreCull(Camera camera)
        {
            if (!HasAnyCameraOverride())
                return;

            try
            {
                ApplyCamera(camera);
            }
            catch (Exception ex)
            {
                logger.LogDebug("Camera pre-cull override failed: " + ex.Message);
            }
        }

        private bool HasAnyCameraOverride()
        {
            return settings.Enabled.Value &&
                   (settings.NoAntiAliasing.Value ||
                    settings.DisableHDR.Value ||
                    settings.CameraFarClip.Value > 1f ||
                    settings.NoSky.Value ||
                    settings.RenderScale.Value < 0.999f);
        }

        private void ApplyCamera(Camera camera)
        {
            if (camera == null)
                return;

            CameraState state;
            if (!states.TryGetValue(camera, out state))
            {
                state = new CameraState(IsGameplayCamera(camera));
                states.Add(camera, state);
            }

            ApplyMsaa(camera, state);
            ApplyHdr(camera, state);
            ApplyDistance(camera, state);
            ApplySky(camera, state);

        }

        private void ApplyMsaa(Camera camera, CameraState state)
        {
            bool active = settings.Enabled.Value && settings.NoAntiAliasing.Value;
            if (active)
            {
                if (!state.MsaaOverrideActive)
                {
                    state.AllowMsaaBaseline = camera.allowMSAA;
                    state.MsaaOverrideActive = true;
                }
                else if (camera.allowMSAA)
                {
                    // The game changed this while our override was active; keep the latest
                    // game value as the restore baseline, then enforce the requested override.
                    state.AllowMsaaBaseline = true;
                }
                camera.allowMSAA = false;
            }
            else if (state.MsaaOverrideActive)
            {
                camera.allowMSAA = state.AllowMsaaBaseline;
                state.MsaaOverrideActive = false;
            }
        }

        private void ApplyHdr(Camera camera, CameraState state)
        {
            bool active = settings.Enabled.Value && settings.DisableHDR.Value;
            if (active)
            {
                if (!state.HdrOverrideActive)
                {
                    state.AllowHdrBaseline = camera.allowHDR;
                    state.HdrOverrideActive = true;
                }
                else if (camera.allowHDR)
                {
                    state.AllowHdrBaseline = true;
                }
                camera.allowHDR = false;
            }
            else if (state.HdrOverrideActive)
            {
                camera.allowHDR = state.AllowHdrBaseline;
                state.HdrOverrideActive = false;
            }
        }

        private void ApplyDistance(Camera camera, CameraState state)
        {
            bool active = settings.Enabled.Value && state.Gameplay && settings.CameraFarClip.Value > 1f;
            if (active)
            {
                if (!state.DistanceOverrideActive)
                {
                    state.FarClipBaseline = camera.farClipPlane;
                    state.LayerCullDistancesBaseline = CloneLayerCullDistances(camera);
                    state.LayerCullSphericalBaseline = ReadLayerCullSpherical(camera);
                    state.DistanceOverrideActive = true;
                    state.HasAppliedFarClip = false;
                    state.LastAppliedFarClip = 0f;
                }
                ApplyFarClip(camera, state);
            }
            else if (state.DistanceOverrideActive)
            {
                RestoreDistance(camera, state);
                state.DistanceOverrideActive = false;
                state.HasAppliedFarClip = false;
            }
        }

        private void ApplySky(Camera camera, CameraState state)
        {
            bool active = settings.Enabled.Value && settings.NoSky.Value && state.Gameplay;
            if (active)
            {
                if (!state.SkyOverrideActive)
                {
                    state.ClearFlagsBaseline = camera.clearFlags;
                    state.BackgroundColorBaseline = camera.backgroundColor;
                    state.SkyOverrideActive = true;
                }
                else if (camera.clearFlags != CameraClearFlags.SolidColor || camera.backgroundColor != Color.black)
                {
                    state.ClearFlagsBaseline = camera.clearFlags;
                    state.BackgroundColorBaseline = camera.backgroundColor;
                }
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
            }
            else if (state.SkyOverrideActive)
            {
                camera.clearFlags = state.ClearFlagsBaseline;
                camera.backgroundColor = state.BackgroundColorBaseline;
                state.SkyOverrideActive = false;
            }
        }

        private void ApplyFarClip(Camera camera, CameraState state)
        {
            float requested = Mathf.Max(camera.nearClipPlane + 1f, settings.CameraFarClip.Value);

            // If the game changed the camera since our last write, treat that as the new
            // game baseline. The OptiBep slider remains a cap and can still move both down
            // and back up without restoring a stale value from an older camera state.
            float current = camera.farClipPlane;
            bool currentIsOurLastValue =
                state.HasAppliedFarClip && Mathf.Abs(current - state.LastAppliedFarClip) <= 0.25f;

            if (!currentIsOurLastValue && current > camera.nearClipPlane + 0.01f)
                state.FarClipBaseline = current;

            float target = Mathf.Min(state.FarClipBaseline, requested);

            camera.farClipPlane = target;
            state.LastAppliedFarClip = target;
            state.HasAppliedFarClip = true;

            float[] layerDistances = BuildLimitedLayerCullDistances(state.LayerCullDistancesBaseline, target);
            if (layerDistances != null)
            {
                try { camera.layerCullDistances = layerDistances; }
                catch { }
            }
        }

        private static void RestoreDistance(Camera camera, CameraState state)
        {
            camera.farClipPlane = state.FarClipBaseline;
            if (state.LayerCullDistancesBaseline != null)
            {
                try { camera.layerCullDistances = CloneArray(state.LayerCullDistancesBaseline); }
                catch { }
            }

            try { camera.layerCullSpherical = state.LayerCullSphericalBaseline; }
            catch { }
        }

        private void RemoveDestroyedEntries()
        {
            List<Camera> dead = null;
            foreach (KeyValuePair<Camera, CameraState> pair in states)
            {
                if (pair.Key != null)
                    continue;
                if (dead == null)
                    dead = new List<Camera>();
                dead.Add(pair.Key);
            }

            if (dead == null)
                return;

            for (int i = 0; i < dead.Count; i++)
                states.Remove(dead[i]);
        }

        private static bool IsGameplayCamera(Camera camera)
        {
            if (camera == null)
                return false;

            // OptiBep's legacy internal-resolution backend intentionally redirects
            // gameplay cameras to its own RT. Do not misclassify those as auxiliary cameras.
            if (camera.targetTexture != null && !LegacyRenderTextureBackend.IsOptiBepTarget(camera.targetTexture))
                return false;

            try
            {
                if (camera.cameraType != CameraType.Game)
                    return false;
            }
            catch
            {
            }

            string name = camera.name;
            if (string.IsNullOrEmpty(name))
                return true;

            string lower = name.ToLowerInvariant();
            return lower.IndexOf("ui") < 0 &&
                   lower.IndexOf("overlay") < 0 &&
                   lower.IndexOf("minimap") < 0 &&
                   lower.IndexOf("mirror") < 0 &&
                   lower.IndexOf("reflection") < 0 &&
                   lower.IndexOf("preview") < 0;
        }

        private static void RestoreCamera(Camera camera, CameraState state)
        {
            if (state.MsaaOverrideActive)
            {
                camera.allowMSAA = state.AllowMsaaBaseline;
                state.MsaaOverrideActive = false;
            }

            if (state.HdrOverrideActive)
            {
                camera.allowHDR = state.AllowHdrBaseline;
                state.HdrOverrideActive = false;
            }

            if (state.DistanceOverrideActive)
            {
                RestoreDistance(camera, state);
                state.DistanceOverrideActive = false;
                state.HasAppliedFarClip = false;
            }

            if (state.SkyOverrideActive)
            {
                camera.clearFlags = state.ClearFlagsBaseline;
                camera.backgroundColor = state.BackgroundColorBaseline;
                state.SkyOverrideActive = false;
            }
        }

        private static float[] CloneLayerCullDistances(Camera camera)
        {
            try
            {
                float[] source = camera.layerCullDistances;
                if (source == null || source.Length == 0)
                    return null;
                return CloneArray(source);
            }
            catch
            {
                return null;
            }
        }

        private static float[] CloneArray(float[] source)
        {
            if (source == null)
                return null;

            float[] copy = new float[source.Length];
            Array.Copy(source, copy, source.Length);
            return copy;
        }

        private static float[] BuildLimitedLayerCullDistances(float[] original, float target)
        {
            int length = 32;
            float[] result = new float[length];

            for (int i = 0; i < length; i++)
            {
                float existing = 0f;
                if (original != null && i < original.Length)
                    existing = original[i];

                result[i] = existing > 0f ? Mathf.Min(existing, target) : target;
            }

            return result;
        }

        private static bool ReadLayerCullSpherical(Camera camera)
        {
            try { return camera.layerCullSpherical; }
            catch { return false; }
        }

        private sealed class CameraState
        {
            public readonly bool Gameplay;

            public bool MsaaOverrideActive;
            public bool AllowMsaaBaseline;

            public bool HdrOverrideActive;
            public bool AllowHdrBaseline;

            public bool DistanceOverrideActive;
            public float FarClipBaseline;
            public float[] LayerCullDistancesBaseline;
            public bool LayerCullSphericalBaseline;
            public bool HasAppliedFarClip;
            public float LastAppliedFarClip;

            public bool SkyOverrideActive;
            public CameraClearFlags ClearFlagsBaseline;
            public Color BackgroundColorBaseline;

            public CameraState(bool gameplay)
            {
                Gameplay = gameplay;
            }
        }
    }
}
