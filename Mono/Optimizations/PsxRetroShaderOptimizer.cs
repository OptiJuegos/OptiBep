using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// Optional compatibility/performance cuts for dsoft20-style PSX retro shaders.
    /// Keeps every change reversible: disabled behaviours and replaced Material shaders
    /// are restored to the exact values captured before OptiBep touched them.
    /// </summary>
    internal sealed class PsxRetroShaderOptimizer
    {
        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;
        private readonly Dictionary<Behaviour, bool> behaviourStates = new Dictionary<Behaviour, bool>();
        private readonly Dictionary<Material, MaterialShaderState> materialShaderStates = new Dictionary<Material, MaterialShaderState>();

        private Shader opaqueFallback;
        private Shader transparentFallback;
        private Shader cutoutFallback;
        private Shader additiveFallback;
        private Shader multiplyFallback;
        private bool fallbackLookupDone;
        private bool warnedNoFallback;

        public PsxRetroShaderOptimizer(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
            this.logger = logger;
        }

        public void ApplyScene()
        {
            ApplyRetroBehaviours();
            ApplyMaterialShaders();
            RemoveDestroyedEntries();
        }

        public void Restore()
        {
            RestoreBehaviours();
            RestoreMaterialShaders();
        }

        private void ApplyRetroBehaviours()
        {
            if (!settings.Enabled.Value || !settings.DisableRetroPsxEffects.Value)
            {
                RestoreBehaviours();
                return;
            }

            Behaviour[] behaviours;
            try { behaviours = UnityEngine.Object.FindObjectsOfType<Behaviour>(); }
            catch { return; }

            for (int i = 0; i < behaviours.Length; i++)
            {
                Behaviour behaviour = behaviours[i];
                if (behaviour == null || !IsPsxRetroBehaviour(behaviour.GetType().FullName))
                    continue;

                if (!behaviourStates.ContainsKey(behaviour))
                    behaviourStates.Add(behaviour, behaviour.enabled);

                behaviour.enabled = false;
            }
        }

        private void ApplyMaterialShaders()
        {
            if (!settings.Enabled.Value || !settings.ReplacePsxMaterialShaders.Value)
            {
                RestoreMaterialShaders();
                return;
            }

            EnsureFallbackShaders();
            if (opaqueFallback == null && transparentFallback == null)
            {
                if (!warnedNoFallback)
                {
                    warnedNoFallback = true;
                    logger.LogWarning("PSX shader replacement requested, but no compatible built-in fallback shader was found.");
                }
                return;
            }

            UnityEngine.Object[] materials;
            try { materials = Resources.FindObjectsOfTypeAll(typeof(Material)); }
            catch { return; }

            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i] as Material;
                if (material == null || material.shader == null)
                    continue;

                MaterialShaderState captured;
                if (materialShaderStates.TryGetValue(material, out captured))
                {
                    if (material.shader == captured.ReplacementShader)
                        continue;

                    // The game changed this material while the option was active. If it changed
                    // to another PSX shader, adopt the new original and replace that one. If it
                    // changed to a non-PSX shader, release ownership and leave the game alone.
                    if (material.shader != null && IsPsxMaterialShader(material.shader.name))
                    {
                        Shader nextFallback = ChooseFallback(material.shader.name);
                        if (nextFallback != null && nextFallback != material.shader)
                        {
                            captured.OriginalShader = material.shader;
                            captured.ReplacementShader = nextFallback;
                            material.shader = nextFallback;
                        }
                    }
                    else
                    {
                        materialShaderStates.Remove(material);
                    }
                    continue;
                }

                string shaderName = material.shader.name;
                if (!IsPsxMaterialShader(shaderName))
                    continue;

                Shader fallback = ChooseFallback(shaderName);
                if (fallback == null || fallback == material.shader)
                    continue;

                MaterialShaderState state = new MaterialShaderState();
                state.OriginalShader = material.shader;
                state.ReplacementShader = fallback;
                materialShaderStates.Add(material, state);
                material.shader = fallback;
            }
        }

        private void EnsureFallbackShaders()
        {
            if (fallbackLookupDone)
                return;

            fallbackLookupDone = true;
            opaqueFallback = FindFirstShader("Unlit/Texture", "Legacy Shaders/Diffuse", "Diffuse");
            transparentFallback = FindFirstShader("Unlit/Transparent", "Legacy Shaders/Transparent/Diffuse", "Sprites/Default", "Unlit/Texture");
            cutoutFallback = FindFirstShader("Unlit/Transparent Cutout", "Legacy Shaders/Transparent/Cutout/Diffuse", "Unlit/Transparent", "Unlit/Texture");
            additiveFallback = FindFirstShader("Particles/Additive", "Legacy Shaders/Particles/Additive", "Unlit/Transparent", "Unlit/Texture");
            multiplyFallback = FindFirstShader("Particles/Multiply", "Legacy Shaders/Particles/Multiply", "Unlit/Transparent", "Unlit/Texture");
        }

        private Shader ChooseFallback(string shaderName)
        {
            string lower = string.IsNullOrEmpty(shaderName) ? string.Empty : shaderName.ToLowerInvariant();

            if (lower.Contains("cutout"))
                return cutoutFallback ?? transparentFallback ?? opaqueFallback;
            if (lower.Contains("-add") || lower.EndsWith("/add") || lower.Contains("additive"))
                return additiveFallback ?? transparentFallback ?? opaqueFallback;
            if (lower.Contains("-mult") || lower.EndsWith("/mult") || lower.Contains("multiply"))
                return multiplyFallback ?? transparentFallback ?? opaqueFallback;
            if (lower.Contains("transparent") || lower.Contains("trasparent") || lower.Contains("alpha"))
                return transparentFallback ?? opaqueFallback;

            return opaqueFallback ?? transparentFallback;
        }

        private static Shader FindFirstShader(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    Shader shader = Shader.Find(names[i]);
                    if (shader != null)
                        return shader;
                }
                catch
                {
                }
            }
            return null;
        }

        private static bool IsPsxRetroBehaviour(string fullName)
        {
            if (string.IsNullOrEmpty(fullName))
                return false;

            // psx_retroshader's fullscreen color precision component.
            return string.Equals(fullName, "cPrecision", StringComparison.Ordinal) ||
                   fullName.EndsWith(".cPrecision", StringComparison.Ordinal);
        }

        private static bool IsPsxMaterialShader(string shaderName)
        {
            if (string.IsNullOrEmpty(shaderName))
                return false;

            // Covers the upstream names (psx/unlit, psx/vertexlit, psx/reflective/*,
            // psx/trasparent/*) and game-specific nested variants such as
            // psx/vertexlit/vertexlit without hard-coding one game.
            return shaderName.StartsWith("psx/", StringComparison.OrdinalIgnoreCase);
        }

        private void RestoreBehaviours()
        {
            if (behaviourStates.Count == 0)
                return;

            List<Behaviour> keys = new List<Behaviour>(behaviourStates.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                Behaviour behaviour = keys[i];
                if (behaviour != null)
                    behaviour.enabled = behaviourStates[behaviour];
            }
            behaviourStates.Clear();
        }

        private void RestoreMaterialShaders()
        {
            if (materialShaderStates.Count == 0)
                return;

            List<Material> keys = new List<Material>(materialShaderStates.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                Material material = keys[i];
                MaterialShaderState state = materialShaderStates[material];
                if (material != null && state != null && state.OriginalShader != null &&
                    material.shader == state.ReplacementShader)
                    material.shader = state.OriginalShader;
            }
            materialShaderStates.Clear();
        }

        private sealed class MaterialShaderState
        {
            public Shader OriginalShader;
            public Shader ReplacementShader;
        }

        private void RemoveDestroyedEntries()
        {
            RemoveDeadKeys(behaviourStates);
            RemoveDeadKeys(materialShaderStates);
        }

        private static void RemoveDeadKeys<T, TValue>(Dictionary<T, TValue> states) where T : UnityEngine.Object
        {
            List<T> dead = null;
            foreach (KeyValuePair<T, TValue> pair in states)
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
    }
}
