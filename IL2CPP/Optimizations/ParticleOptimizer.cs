using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    internal sealed class ParticleOptimizer
    {
        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;
        private readonly Dictionary<UnityEngine.Object, int> maxParticleStates = new Dictionary<UnityEngine.Object, int>();
        private readonly Dictionary<Renderer, bool> rendererStates = new Dictionary<Renderer, bool>();
        private readonly Dictionary<Behaviour, bool> vfxStates = new Dictionary<Behaviour, bool>();
        private bool raycastCaptured;
        private object originalRaycastBudget;

        public ParticleOptimizer(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
            this.logger = logger;
        }

        public bool TryGetReferenceRaycastBudget(out int value)
        {
            value = 0;

            object source = raycastCaptured && originalRaycastBudget != null
                ? originalRaycastBudget
                : ReflectionUtil.GetStaticMember(typeof(QualitySettings), "particleRaycastBudget");

            if (source == null)
                return false;

            try
            {
                value = Convert.ToInt32(source);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void ApplyGlobal()
        {
            bool active = settings.Enabled.Value && settings.ParticleRaycastBudget.Value >= 0;
            if (!active)
            {
                if (raycastCaptured && originalRaycastBudget != null)
                {
                    ReflectionUtil.SetStaticMember(typeof(QualitySettings), "particleRaycastBudget", originalRaycastBudget);
                    raycastCaptured = false;
                    originalRaycastBudget = null;
                }
                return;
            }

            object current = ReflectionUtil.GetStaticMember(typeof(QualitySettings), "particleRaycastBudget");
            if (current == null)
                return;

            if (!raycastCaptured)
            {
                raycastCaptured = true;
                originalRaycastBudget = current;
            }

            ReflectionUtil.SetStaticMember(
                typeof(QualitySettings),
                "particleRaycastBudget",
                Mathf.Max(0, settings.ParticleRaycastBudget.Value));
        }

        public void ApplyScene()
        {
            ApplyParticles();
            ApplyVfxGraph();
            RemoveDestroyedEntries();
        }

        public void Restore()
        {
            RestoreParticles();
            RestoreVfx();

            if (raycastCaptured && originalRaycastBudget != null)
                ReflectionUtil.SetStaticMember(typeof(QualitySettings), "particleRaycastBudget", originalRaycastBudget);
            raycastCaptured = false;
            originalRaycastBudget = null;
        }

        private void ApplyParticles()
        {
            float multiplier = Mathf.Clamp(settings.ParticlePercent.Value, 0f, 100f) / 100f;
            if (!settings.Enabled.Value || multiplier >= 0.999f)
            {
                RestoreParticles();
                return;
            }

            Type particleType = ReflectionUtil.FindType("UnityEngine.ParticleSystem");
            if (particleType == null)
                return;

            UnityEngine.Object[] particles = ReflectionUtil.FindObjects(particleType);

            for (int i = 0; i < particles.Length; i++)
            {
                UnityEngine.Object particle = particles[i];
                if (particle == null)
                    continue;

                int original;
                if (!maxParticleStates.TryGetValue(particle, out original))
                {
                    if (!TryGetMaxParticles(particle, out original))
                        continue;
                    maxParticleStates.Add(particle, original);
                }

                Renderer renderer = GetParticleRenderer(particle);
                if (renderer != null && !rendererStates.ContainsKey(renderer))
                    rendererStates.Add(renderer, renderer.enabled);

                if (multiplier <= 0.001f)
                {
                    // Keep the ParticleSystem component alive so gameplay scripts/events are less likely
                    // to break, but stop drawing it and cap its simulation storage to the minimum.
                    SetMaxParticles(particle, 1);
                    if (renderer != null)
                        renderer.enabled = false;
                    continue;
                }

                RestoreRenderer(renderer);
                int target = Mathf.Max(1, Mathf.RoundToInt(original * multiplier));
                SetMaxParticles(particle, target);
            }
        }

        private void ApplyVfxGraph()
        {
            if (!settings.Enabled.Value || !settings.DisableVFXGraph.Value)
            {
                RestoreVfx();
                return;
            }

            Type vfxType = ReflectionUtil.FindType("UnityEngine.VFX.VisualEffect");
            if (vfxType == null)
                return;

            UnityEngine.Object[] objects = ReflectionUtil.FindObjects(vfxType);
            for (int i = 0; i < objects.Length; i++)
            {
                Behaviour behaviour = objects[i] as Behaviour;
                if (behaviour == null)
                    continue;

                bool original;
                if (!vfxStates.TryGetValue(behaviour, out original))
                {
                    original = behaviour.enabled;
                    vfxStates.Add(behaviour, original);
                }

                behaviour.enabled = false;
            }
        }

        private void RestoreParticles()
        {
            foreach (KeyValuePair<UnityEngine.Object, int> pair in maxParticleStates)
            {
                if (pair.Key != null)
                    SetMaxParticles(pair.Key, pair.Value);
            }
            maxParticleStates.Clear();

            foreach (KeyValuePair<Renderer, bool> pair in rendererStates)
            {
                if (pair.Key != null)
                    pair.Key.enabled = pair.Value;
            }
            rendererStates.Clear();
        }

        private void RestoreVfx()
        {
            foreach (KeyValuePair<Behaviour, bool> pair in vfxStates)
            {
                if (pair.Key != null)
                    pair.Key.enabled = pair.Value;
            }
            vfxStates.Clear();
        }

        private void RestoreRenderer(Renderer renderer)
        {
            if (renderer == null)
                return;

            bool original;
            if (rendererStates.TryGetValue(renderer, out original))
                renderer.enabled = original;
        }

        private static Renderer GetParticleRenderer(UnityEngine.Object particle)
        {
            Component component = particle as Component;
            if (component == null)
                return null;

            try { return component.GetComponent<Renderer>(); }
            catch { return null; }
        }

        private void RemoveDestroyedEntries()
        {
            RemoveDeadObjectKeys(maxParticleStates);
            RemoveDeadObjectKeys(rendererStates);
            RemoveDeadObjectKeys(vfxStates);
        }

        private static void RemoveDeadObjectKeys<TObject, TValue>(Dictionary<TObject, TValue> dictionary) where TObject : UnityEngine.Object
        {
            List<TObject> dead = null;
            foreach (KeyValuePair<TObject, TValue> pair in dictionary)
            {
                if (pair.Key != null)
                    continue;
                if (dead == null)
                    dead = new List<TObject>();
                dead.Add(pair.Key);
            }

            if (dead == null)
                return;

            for (int i = 0; i < dead.Count; i++)
                dictionary.Remove(dead[i]);
        }

        private static bool TryGetMaxParticles(UnityEngine.Object particle, out int value)
        {
            value = 0;
            object main = ReflectionUtil.GetMember(particle, "main");
            if (main == null)
                return false;

            object max = ReflectionUtil.GetMember(main, "maxParticles");
            if (max == null)
                return false;

            try
            {
                value = Convert.ToInt32(max);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void SetMaxParticles(UnityEngine.Object particle, int value)
        {
            object main = ReflectionUtil.GetMember(particle, "main");
            if (main != null)
                ReflectionUtil.SetMember(main, "maxParticles", value);
        }
    }
}
