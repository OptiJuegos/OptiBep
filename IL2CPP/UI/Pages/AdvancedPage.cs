using UnityEngine;
using GUILayout = OptiBep.CompatGUILayout;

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

            GUILayout.Label("IL2CPP SPATIAL SCHEDULER", c.Theme.Section);
            GUILayout.Label("This backend uses amortized distance batches instead of CullingGroup callbacks to avoid Il2CppInterop callback-marshalling differences.", c.Theme.SubtitleLeft);
            spatialChanged |= OptiControls.FloatSlider(c, "Culling hysteresis", c.Settings.DistanceCullingHysteresis, 0f, 200f, 5f, "m");
            spatialChanged |= OptiControls.IntStepSlider(c, "Renderer update batch", c.Settings.DistanceCullingBatchSize, 8, 256, 8, "per frame");
            spatialChanged |= OptiControls.IntStepSlider(c, "Maximum tracked renderers", c.Settings.DistanceCullingMaxRenderers, 256, 8192, 256, "");
            spatialChanged |= OptiControls.FloatSlider(c, "Renderer rescan interval", c.Settings.DistanceCullingRescanSeconds, 5f, 120f, 5f, "s");
            spatialChanged |= OptiControls.IntStepSlider(c, "Animator update batch", c.Settings.AnimationUpdateBatchSize, 4, 128, 4, "per frame");
            spatialChanged |= OptiControls.IntStepSlider(c, "Maximum tracked Animators", c.Settings.AnimationMaxAnimators, 64, 2048, 64, "");

            GuiLayout.VerticalSpace(10f);
            GUILayout.Label("PIPELINE - BEST EFFORT", c.Theme.Section);
            pipelineChanged |= OptiControls.Toggle(c, "No URP Depth Texture", c.Settings.DisableDepthTexture);
            pipelineChanged |= OptiControls.Toggle(c, "No URP Opaque Texture", c.Settings.DisableOpaqueTexture);
            GUILayout.Label("Uses Il2CppInterop proxy reflection when the SRP members are available. These options can break shaders that need scene depth/color.", c.Theme.SubtitleLeft);

            GuiLayout.VerticalSpace(10f);
            GUILayout.Label("CPU HOOKS", c.Theme.Section);
            GUILayout.Label("Disable Resource Unload is stored for preset compatibility but is NOT applied by IL2CPP.", c.Theme.SubtitleLeft);

            GuiLayout.VerticalSpace(10f);
            GUILayout.Label("MENU CAPTURE", c.Theme.Section);
            changed |= OptiControls.Toggle(c, "Request gameplay input block", c.Settings.BlockGameInput);
            GUILayout.Label("F6 is live: simulation, networking and audio keep running. IL2CPP gameplay-input blocking is best effort.", c.Theme.SubtitleLeft);
            GUILayout.Label("IL2CPP phase 1 only captures cursor/time/audio. Game-specific PlayerInput components are not disabled.", c.Theme.SubtitleLeft);

            if (spatialChanged) c.Optimizer.ApplySpatialNow();
            if (pipelineChanged) c.Optimizer.ApplyPipelineNow();
            changed |= spatialChanged || pipelineChanged;
            if (changed) c.MarkChanged(false);
        }
    }
}
