using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    internal sealed class EffectsOptimizer
    {
        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;
        private readonly Dictionary<object, RenderSettingsSceneState> renderSettingsStates =
            new Dictionary<object, RenderSettingsSceneState>();

        private readonly Dictionary<Skybox, bool> skyboxStates = new Dictionary<Skybox, bool>();
        private readonly Dictionary<Behaviour, bool> bloomBehaviourStates = new Dictionary<Behaviour, bool>();
        private readonly Dictionary<Behaviour, bool> cloudBehaviourStates = new Dictionary<Behaviour, bool>();
        private readonly Dictionary<Renderer, bool> cloudRendererStates = new Dictionary<Renderer, bool>();
        private readonly Dictionary<Behaviour, bool> postProcessStates = new Dictionary<Behaviour, bool>();
        private readonly ReflectedStateStore bloomStates = new ReflectedStateStore();
        private readonly ReflectedStateStore cloudStates = new ReflectedStateStore();

        public EffectsOptimizer(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
            this.logger = logger;
        }

        public void ApplyGlobal()
        {
            SceneSnapshot scene;
            if (!SceneAccess.TryGetActive(out scene)) return;

            object handle = scene.Identity;
            string sceneName = scene.Name;
            RenderSettingsSceneState state;
            if (!renderSettingsStates.TryGetValue(handle, out state) || state.SceneName != sceneName)
            {
                state = new RenderSettingsSceneState(sceneName);
                renderSettingsStates[handle] = state;
            }

            ApplyFogGlobal(state);
            ApplySkyGlobal(state);

            if (!state.FogCaptured && !state.SkyCaptured)
                renderSettingsStates.Remove(handle);
        }

        private void ApplyFogGlobal(RenderSettingsSceneState state)
        {
            bool active = settings.Enabled.Value && settings.NoFog.Value;
            if (!active)
            {
                if (state.FogCaptured)
                {
                    RenderSettings.fog = state.OriginalFog;
                    state.FogCaptured = false;
                }
                return;
            }

            if (!state.FogCaptured)
            {
                state.OriginalFog = RenderSettings.fog;
                state.FogCaptured = true;
            }

            RenderSettings.fog = false;
        }

        private void ApplySkyGlobal(RenderSettingsSceneState state)
        {
            bool active = settings.Enabled.Value && settings.NoSky.Value;
            if (!active)
            {
                if (state.SkyCaptured)
                {
                    RenderSettings.skybox = state.OriginalSkybox;
                    state.SkyCaptured = false;
                }
                return;
            }

            if (!state.SkyCaptured)
            {
                state.OriginalSkybox = RenderSettings.skybox;
                state.SkyCaptured = true;
            }

            RenderSettings.skybox = null;
        }

        public void ApplyScene()
        {
            ApplySkyboxes();

            bool bloom = settings.Enabled.Value && settings.NoBloom.Value;
            bool clouds = settings.Enabled.Value && settings.NoClouds.Value;
            bool postProcessing = settings.Enabled.Value && settings.NoPostProcessing.Value;

            if (!bloom)
            {
                bloomStates.RestoreAll();
                RestoreBehaviours(bloomBehaviourStates);
            }

            if (!clouds)
            {
                cloudStates.RestoreAll();
                RestoreBehaviours(cloudBehaviourStates);
                RestoreRenderers(cloudRendererStates);
            }

            if (!postProcessing)
                RestoreBehaviours(postProcessStates);

            // Each scene-wide Find* call is expensive on large scenes, so every effect
            // shares one scan per object kind instead of rescanning per feature.
            if (bloom || clouds)
                ApplyVolumeComponents(bloom, clouds);
            if (bloom || clouds || postProcessing)
                ApplyEffectBehaviours(bloom, clouds, postProcessing);
            if (clouds)
                ApplyCloudRenderers();

            RemoveDestroyedEntries();
        }

        public void Restore()
        {
            RestoreCurrentRenderSettings();

            RestoreBehaviours(bloomBehaviourStates);
            RestoreBehaviours(cloudBehaviourStates);
            RestoreRenderers(cloudRendererStates);
            RestoreBehaviours(postProcessStates);
            RestoreSkyboxes();
            bloomStates.RestoreAll();
            cloudStates.RestoreAll();
        }

        private void RestoreCurrentRenderSettings()
        {
            SceneSnapshot scene;
            if (!SceneAccess.TryGetActive(out scene))
            {
                renderSettingsStates.Clear();
                return;
            }

            RenderSettingsSceneState state;
            if (renderSettingsStates.TryGetValue(scene.Identity, out state) &&
                state.SceneName == scene.Name)
            {
                if (state.FogCaptured)
                    RenderSettings.fog = state.OriginalFog;
                if (state.SkyCaptured)
                    RenderSettings.skybox = state.OriginalSkybox;
            }

            // We can only address RenderSettings for the active scene through the public static
            // API. Other scene entries are discarded during full plugin restore; normal runtime
            // toggles restore each scene when it next becomes active.
            renderSettingsStates.Clear();
        }

        private void ApplySkyboxes()
        {
            if (!settings.Enabled.Value || !settings.NoSky.Value)
            {
                if (skyboxStates.Count > 0)
                    RestoreSkyboxes();
                return;
            }

            Skybox[] skyboxes;
            try { skyboxes = UnityEngine.Object.FindObjectsOfType<Skybox>(); }
            catch { return; }

            for (int i = 0; i < skyboxes.Length; i++)
            {
                Skybox skybox = skyboxes[i];
                if (skybox == null)
                    continue;

                if (!skyboxStates.ContainsKey(skybox))
                    skyboxStates.Add(skybox, skybox.enabled);

                skybox.enabled = false;
            }
        }

        private void ApplyVolumeComponents(bool bloom, bool clouds)
        {
            UnityEngine.Object[] objects;
            try { objects = Resources.FindObjectsOfTypeAll(typeof(ScriptableObject)); }
            catch { return; }

            for (int i = 0; i < objects.Length; i++)
            {
                UnityEngine.Object obj = objects[i];
                if (obj == null)
                    continue;

                string typeName = obj.GetType().FullName;
                if (bloom && IsBloomType(typeName))
                {
                    bloomStates.Override(obj, "active", false);
                    bloomStates.Override(obj, "enabled", false);
                }
                else if (clouds && IsCloudVolumeType(typeName))
                {
                    cloudStates.Override(obj, "active", false);
                    cloudStates.Override(obj, "enabled", false);
                }
            }
        }

        private void ApplyEffectBehaviours(bool bloom, bool clouds, bool postProcessing)
        {
            Behaviour[] behaviours;
            try { behaviours = UnityEngine.Object.FindObjectsOfType<Behaviour>(); }
            catch { return; }

            for (int i = 0; i < behaviours.Length; i++)
            {
                Behaviour behaviour = behaviours[i];
                if (behaviour == null)
                    continue;

                string typeName = behaviour.GetType().FullName;
                Dictionary<Behaviour, bool> states;
                if (bloom && IsBloomType(typeName))
                    states = bloomBehaviourStates;
                else if (clouds && IsCloudBehaviour(typeName))
                    states = cloudBehaviourStates;
                else if (postProcessing && IsPostProcessBehaviour(typeName))
                    states = postProcessStates;
                else
                    continue;

                RememberBehaviour(behaviour, states);
                behaviour.enabled = false;
            }
        }

        private void ApplyCloudRenderers()
        {
            Renderer[] renderers;
            try { renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(); }
            catch { return; }

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled)
                    continue;

                // Component.name is the GameObject name, so one read covers both.
                if (!LooksLikeCloud(renderer.name))
                    continue;

                if (!cloudRendererStates.ContainsKey(renderer))
                    cloudRendererStates.Add(renderer, renderer.enabled);
                renderer.enabled = false;
            }
        }

        private void RemoveDestroyedEntries()
        {
            RemoveDeadKeys(skyboxStates);
            RemoveDeadKeys(bloomBehaviourStates);
            RemoveDeadKeys(cloudBehaviourStates);
            RemoveDeadKeys(cloudRendererStates);
            RemoveDeadKeys(postProcessStates);
        }

        private static void RemoveDeadKeys<T>(Dictionary<T, bool> states) where T : UnityEngine.Object
        {
            List<T> dead = null;
            foreach (KeyValuePair<T, bool> pair in states)
            {
                if (pair.Key != null)
                    continue;
                if (dead == null)
                    dead = new List<T>();
                dead.Add(pair.Key);
            }

            if (dead == null)
                return;

            for (int i = 0; i < dead.Count; i++)
                states.Remove(dead[i]);
        }

        internal static bool IsBloomType(string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return false;
            return fullName == "UnityEngine.Rendering.Universal.Bloom" ||
                   fullName == "UnityEngine.Rendering.HighDefinition.Bloom" ||
                   fullName == "UnityEngine.Rendering.PostProcessing.Bloom" ||
                   fullName.EndsWith(".Bloom", StringComparison.Ordinal);
        }

        private static bool IsCloudVolumeType(string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return false;
            return fullName == "UnityEngine.Rendering.HighDefinition.VolumetricClouds" ||
                   fullName == "UnityEngine.Rendering.HighDefinition.CloudLayer" ||
                   fullName.EndsWith(".VolumetricClouds", StringComparison.Ordinal) ||
                   fullName.EndsWith(".CloudLayer", StringComparison.Ordinal);
        }

        private static bool IsCloudBehaviour(string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return false;
            return fullName.EndsWith(".CloudRenderer", StringComparison.Ordinal) ||
                   fullName.EndsWith(".CloudsRenderer", StringComparison.Ordinal) ||
                   fullName.EndsWith(".VolumetricCloudRenderer", StringComparison.Ordinal);
        }

        private static bool IsPostProcessBehaviour(string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return false;
            return fullName == "UnityEngine.Rendering.PostProcessing.PostProcessLayer" ||
                   fullName == "UnityEngine.Rendering.PostProcessing.PostProcessVolume";
        }

        private static bool LooksLikeCloud(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            return string.Equals(value, "cloud", StringComparison.OrdinalIgnoreCase) ||
                   value.StartsWith("cloud_", StringComparison.OrdinalIgnoreCase) ||
                   value.StartsWith("cloud ", StringComparison.OrdinalIgnoreCase) ||
                   value.IndexOf("clouds", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   value.IndexOf("volumetriccloud", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void RememberBehaviour(Behaviour behaviour, Dictionary<Behaviour, bool> states)
        {
            if (!states.ContainsKey(behaviour))
                states.Add(behaviour, behaviour.enabled);
        }

        private static void RestoreBehaviours(Dictionary<Behaviour, bool> states)
        {
            List<Behaviour> keys = new List<Behaviour>(states.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                Behaviour behaviour = keys[i];
                if (behaviour != null)
                    behaviour.enabled = states[behaviour];
            }
            states.Clear();
        }

        private static void RestoreRenderers(Dictionary<Renderer, bool> states)
        {
            List<Renderer> keys = new List<Renderer>(states.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                Renderer renderer = keys[i];
                if (renderer != null)
                    renderer.enabled = states[renderer];
            }
            states.Clear();
        }

        private void RestoreSkyboxes()
        {
            foreach (KeyValuePair<Skybox, bool> pair in skyboxStates)
            {
                if (pair.Key != null)
                    pair.Key.enabled = pair.Value;
            }
            skyboxStates.Clear();
        }

        private sealed class RenderSettingsSceneState
        {
            public readonly string SceneName;
            public bool FogCaptured;
            public bool OriginalFog;
            public bool SkyCaptured;
            public Material OriginalSkybox;

            public RenderSettingsSceneState(string sceneName)
            {
                SceneName = sceneName ?? string.Empty;
            }
        }
    }
}
