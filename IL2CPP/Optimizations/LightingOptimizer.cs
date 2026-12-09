using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    internal sealed class LightingOptimizer
    {
        private readonly OptiSettings settings;
        private readonly Dictionary<Light, LightState> states = new Dictionary<Light, LightState>();

        public LightingOptimizer(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
        }

        public void ApplyScene()
        {
            bool active = settings.Enabled.Value &&
                          (settings.NoShadows.Value || settings.DynamicLights.Value != DynamicLightMode.Normal);
            if (!active)
            {
                Restore();
                return;
            }

            UnityEngine.Object[] objects = ReflectionUtil.FindObjects(typeof(Light));
            Light main = FindMainDirectional(objects);

            for (int i = 0; i < objects.Length; i++)
            {
                Light light = objects[i] as Light;
                if (light == null)
                    continue;

                LightState state;
                if (!states.TryGetValue(light, out state))
                {
                    state = new LightState();
                    states.Add(light, state);
                }

                ApplyEnabledOverride(light, state, main);
                ApplyShadowOverride(light, state);
            }

            RemoveDestroyedEntries();
        }

        public void Restore()
        {
            foreach (KeyValuePair<Light, LightState> pair in states)
            {
                if (pair.Key == null)
                    continue;
                RestoreLight(pair.Key, pair.Value);
            }
            states.Clear();
        }

        private void ApplyEnabledOverride(Light light, LightState state, Light main)
        {
            DynamicLightMode mode = settings.DynamicLights.Value;
            bool shouldForceOff = mode == DynamicLightMode.Off ||
                                  (mode == DynamicLightMode.MainOnly && light != main);

            if (shouldForceOff)
            {
                if (!state.EnabledOverrideActive)
                {
                    state.EnabledBaseline = light.enabled;
                    state.EnabledOverrideActive = true;
                }
                else if (light.enabled)
                {
                    state.EnabledBaseline = true;
                }
                light.enabled = false;
            }
            else if (state.EnabledOverrideActive)
            {
                light.enabled = state.EnabledBaseline;
                state.EnabledOverrideActive = false;
            }
        }

        private void ApplyShadowOverride(Light light, LightState state)
        {
            bool shouldDisable = settings.NoShadows.Value;
            if (shouldDisable)
            {
                if (!state.ShadowOverrideActive)
                {
                    state.ShadowsBaseline = light.shadows;
                    state.ShadowOverrideActive = true;
                }
                else if (light.shadows != LightShadows.None)
                {
                    state.ShadowsBaseline = light.shadows;
                }
                light.shadows = LightShadows.None;
            }
            else if (state.ShadowOverrideActive)
            {
                light.shadows = state.ShadowsBaseline;
                state.ShadowOverrideActive = false;
            }
        }

        private static Light FindMainDirectional(UnityEngine.Object[] objects)
        {
            try
            {
                if (RenderSettings.sun != null)
                    return RenderSettings.sun;
            }
            catch { }

            Light best = null;
            float bestScore = -1f;
            for (int i = 0; i < objects.Length; i++)
            {
                Light light = objects[i] as Light;
                if (light == null || light.type != LightType.Directional)
                    continue;
                float score = light.intensity;
                if (score > bestScore)
                {
                    best = light;
                    bestScore = score;
                }
            }
            return best;
        }

        private void RemoveDestroyedEntries()
        {
            List<Light> dead = null;
            foreach (KeyValuePair<Light, LightState> pair in states)
            {
                if (pair.Key != null)
                    continue;
                if (dead == null)
                    dead = new List<Light>();
                dead.Add(pair.Key);
            }
            if (dead == null)
                return;
            for (int i = 0; i < dead.Count; i++)
                states.Remove(dead[i]);
        }

        private static void RestoreLight(Light light, LightState state)
        {
            if (state.EnabledOverrideActive)
                light.enabled = state.EnabledBaseline;
            if (state.ShadowOverrideActive)
                light.shadows = state.ShadowsBaseline;
        }

        private sealed class LightState
        {
            public bool EnabledOverrideActive;
            public bool EnabledBaseline;
            public bool ShadowOverrideActive;
            public LightShadows ShadowsBaseline;
        }
    }
}
