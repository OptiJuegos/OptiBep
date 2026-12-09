using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// IL2CPP camera backend. It avoids Camera.onPreCull and reapplies only active camera
    /// overrides from UpdateLive. Baselines are captured per feature when that override starts,
    /// so unrelated runtime changes made by the game are not continually overwritten.
    /// </summary>
    internal sealed class CameraOptimizer
    {
        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;
        private readonly Dictionary<Camera, CameraState> states = new Dictionary<Camera, CameraState>();
        private readonly ReflectedStateStore reflected = new ReflectedStateStore();
        private bool liveEnabled;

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
                return count + " game camera(s), baseline far clip " + Mathf.RoundToInt(minFar) + "-" + Mathf.RoundToInt(maxFar) + "m";
            }
        }

        public void EnableLiveHook() { liveEnabled = true; }
        public void DisableLiveHook() { liveEnabled = false; }

        public void UpdateLive()
        {
            if (!liveEnabled || !HasAnyCameraOverride())
                return;

            // Do not allocate a List<Camera> every frame. ApplyCamera only changes values in the
            // existing CameraState and does not mutate the dictionary itself.
            foreach (KeyValuePair<Camera, CameraState> pair in states)
            {
                Camera camera = pair.Key;
                if (camera == null)
                    continue;
                try { ApplyCamera(camera); }
                catch (Exception ex) { logger.LogDebug("IL2CPP live camera override failed: " + ex.Message); }
            }
        }

        public void ApplyScene()
        {
            if (!HasAnyCameraOverride())
            {
                Restore();
                return;
            }

            UnityEngine.Object[] objects = ReflectionUtil.FindObjects(typeof(Camera));
            for (int i = 0; i < objects.Length; i++)
            {
                Camera camera = objects[i] as Camera;
                if (camera != null)
                    ApplyCamera(camera);
            }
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

        private bool HasAnyCameraOverride()
        {
            return settings.Enabled.Value &&
                   (settings.NoAntiAliasing.Value || settings.DisableHDR.Value ||
                    settings.CameraFarClip.Value > 1f || settings.NoSky.Value ||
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
            float current = camera.farClipPlane;
            bool currentIsOurLastValue = state.HasAppliedFarClip && Mathf.Abs(current - state.LastAppliedFarClip) <= 0.25f;

            if (!currentIsOurLastValue && current > camera.nearClipPlane + 0.01f)
                state.FarClipBaseline = current;

            float target = Mathf.Min(state.FarClipBaseline, requested);

            camera.farClipPlane = target;
            state.LastAppliedFarClip = target;
            state.HasAppliedFarClip = true;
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
            catch { }

            string name = camera.name;
            if (string.IsNullOrEmpty(name))
                return true;
            string lower = name.ToLowerInvariant();
            return lower.IndexOf("ui") < 0 && lower.IndexOf("overlay") < 0 &&
                   lower.IndexOf("minimap") < 0 && lower.IndexOf("mirror") < 0 &&
                   lower.IndexOf("reflection") < 0 && lower.IndexOf("preview") < 0;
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

        private static void RestoreDistance(Camera camera, CameraState state)
        {
            camera.farClipPlane = state.FarClipBaseline;
        }

        private void RemoveDestroyedEntries()
        {
            List<Camera> dead = null;
            foreach (KeyValuePair<Camera, CameraState> pair in states)
            {
                if (pair.Key != null) continue;
                if (dead == null) dead = new List<Camera>();
                dead.Add(pair.Key);
            }
            if (dead == null) return;
            for (int i = 0; i < dead.Count; i++) states.Remove(dead[i]);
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
