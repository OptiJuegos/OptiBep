using UnityEngine;

namespace OptiBep
{
    public sealed class AdvancedPage : IMenuPage
    {
        public string Id { get { return "advanced"; } }
        public string Label { get { return "ADVANCED"; } }

        public void Draw(MenuContext c)
        {
            bool changed = false;
            bool spatialChanged = false;
            bool pipelineChanged = false;

            GUILayout.Label("SPATIAL SCHEDULER", c.Theme.Section);
            spatialChanged |= OptiControls.FloatSlider(c, "Culling hysteresis", c.Settings.DistanceCullingHysteresis, 0f, 200f, 5f, "m");
            spatialChanged |= OptiControls.IntStepSlider(c, "Renderer update batch", c.Settings.DistanceCullingBatchSize, 8, 256, 8, "per frame");
            spatialChanged |= OptiControls.IntStepSlider(c, "Maximum tracked renderers", c.Settings.DistanceCullingMaxRenderers, 256, 8192, 256, "");
            spatialChanged |= OptiControls.FloatSlider(c, "Renderer rescan interval", c.Settings.DistanceCullingRescanSeconds, 5f, 120f, 5f, "s");
            spatialChanged |= OptiControls.IntStepSlider(c, "Animator bounds update batch", c.Settings.AnimationUpdateBatchSize, 4, 128, 4, "per frame");
            spatialChanged |= OptiControls.IntStepSlider(c, "Maximum tracked Animators", c.Settings.AnimationMaxAnimators, 64, 2048, 64, "");

            GUILayout.Space(10f);
            GUILayout.Label("PIPELINE - EXPERIMENTAL", c.Theme.Section);
            pipelineChanged |= OptiControls.Toggle(c, "No URP Depth Texture", c.Settings.DisableDepthTexture);
            pipelineChanged |= OptiControls.Toggle(c, "No URP Opaque Texture", c.Settings.DisableOpaqueTexture);
            GUILayout.Label("These options can break shaders that sample scene depth or scene color.", c.Theme.SubtitleLeft);

            GUILayout.Space(10f);
            GUILayout.Label("CPU - EXPERIMENTAL", c.Theme.Section);
            changed |= OptiControls.Toggle(c, "Disable Resource Unload", c.Settings.DisableResourceUnload);
            GUILayout.Label("Can increase RAM usage until the game becomes unstable. Not used by built-in presets except none.", c.Theme.SubtitleLeft);

            GUILayout.Space(10f);
            GUILayout.Label("MENU CAPTURE", c.Theme.Section);
            changed |= OptiControls.Toggle(c, "Block gameplay input while menu is open", c.Settings.BlockGameInput);
            GUILayout.Label("F6 is live: simulation, networking and audio keep running while the menu is open.", c.Theme.SubtitleLeft);

            if (spatialChanged)
                c.Optimizer.ApplySpatialNow();
            if (pipelineChanged)
                c.Optimizer.ApplyPipelineNow();

            changed |= spatialChanged || pipelineChanged;
            if (changed)
                c.MarkChanged(false);
        }
    }
}
