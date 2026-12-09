using UnityEngine;
using GUILayout = OptiBep.CompatGUILayout;

namespace OptiBep
{
    public sealed class EffectsPage : IMenuPage
    {
        public string Id { get { return "effects"; } }
        public string Label { get { return "EFFECTS"; } }

        public void Draw(MenuContext c)
        {
            bool particlesChanged = false;
            bool effectsChanged = false;
            bool skyChanged = false;
            bool postChanged = false;

            GUILayout.Label("PARTICLES", c.Theme.Section);
            particlesChanged |= OptiControls.PercentSlider(c, "Particle Budget", c.Settings.ParticlePercent);
            particlesChanged |= OptiControls.ParticleRaycastBudget(c);
            particlesChanged |= OptiControls.Toggle(c, "Disable VFX Graph", c.Settings.DisableVFXGraph);
            GUILayout.Label("Lower raycast budget reduces CPU used by approximate particle collisions.", c.Theme.SubtitleLeft);

            GuiLayout.VerticalSpace(10f);
            GUILayout.Label("VISUAL EFFECTS", c.Theme.Section);
            effectsChanged |= OptiControls.Toggle(c, "No Bloom", c.Settings.NoBloom);
            effectsChanged |= OptiControls.Toggle(c, "No Clouds", c.Settings.NoClouds);
            skyChanged = OptiControls.Toggle(c, "No Sky / Skybox", c.Settings.NoSky);
            effectsChanged |= skyChanged;
            effectsChanged |= OptiControls.Toggle(c, "No Fog", c.Settings.NoFog);
            effectsChanged |= OptiControls.Toggle(c, "No Realtime Reflections", c.Settings.NoRealtimeReflections);
            effectsChanged |= OptiControls.Toggle(c, "No Soft Particles", c.Settings.NoSoftParticles);
            postChanged = OptiControls.Toggle(c, "No Post Processing", c.Settings.NoPostProcessing);
            effectsChanged |= postChanged;

            if (particlesChanged)
                c.Optimizer.ApplyParticlesNow();
            if (effectsChanged)
                c.Optimizer.ApplyEffectsNow();
            if (skyChanged)
                c.Optimizer.ApplyCameraNow();
            if (postChanged)
                c.Optimizer.ApplyPipelineNow();

            if (particlesChanged || effectsChanged)
                c.MarkChanged(false);
        }
    }
}
