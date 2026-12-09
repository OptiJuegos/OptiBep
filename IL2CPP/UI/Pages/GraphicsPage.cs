using UnityEngine;
using GUILayout = OptiBep.CompatGUILayout;

namespace OptiBep
{
    public sealed class GraphicsPage : IMenuPage
    {
        private readonly DisplayPanel displayPanel = new DisplayPanel();
        public string Id { get { return "graphics"; } }
        public string Label { get { return "GRAPHICS"; } }

        public void Draw(MenuContext c)
        {
            bool changed = false;

            displayPanel.Draw(c);

            GUILayout.Label("PERFORMANCE / TEXTURES", c.Theme.Section);
            changed |= OptiControls.Toggle(c, "Disable VSync", c.Settings.DisableVSync);
            changed |= OptiControls.FpsButtons(c);
            changed |= OptiControls.RenderScale(c);
            InternalResolutionMethod method = RenderScaleSelector.Draw(c.Settings.RenderScaleMethod.Value, c.Theme);
            if (method != c.Settings.RenderScaleMethod.Value)
            {
                c.Settings.RenderScaleMethod.Value = method;
                changed = true;
            }
            GUILayout.Label("Render scale backend: " + c.Optimizer.RenderScaleBackend, c.Theme.SubtitleLeft);
            changed |= OptiControls.LodBias(c);
            changed |= OptiControls.MaximumLod(c);
            changed |= OptiControls.TextureQuality(c);
            changed |= OptiControls.Toggle(c, "Disable Anisotropic Filtering", c.Settings.DisableAnisotropicFiltering);
            changed |= OptiControls.SkinWeights(c);

            GuiLayout.VerticalSpace(10f);
            GUILayout.Label("LIGHTING / CAMERA", c.Theme.Section);
            bool lightingChanged = false;
            bool cameraChanged = false;

            lightingChanged |= OptiControls.Toggle(c, "No Shadows", c.Settings.NoShadows);
            cameraChanged |= OptiControls.Toggle(c, "No Anti-Aliasing", c.Settings.NoAntiAliasing);
            cameraChanged |= OptiControls.Toggle(c, "No HDR", c.Settings.DisableHDR);
            lightingChanged |= OptiControls.DynamicLights(c);
            cameraChanged |= OptiControls.FarClip(c);

            if (lightingChanged)
                c.Optimizer.ApplyLightingNow();
            if (cameraChanged)
            {
                c.Optimizer.ApplyCameraNow();
                c.Optimizer.ApplyPipelineNow();
            }

            changed |= lightingChanged || cameraChanged;
            GUILayout.Label("Camera: " + c.Optimizer.CameraStatus, c.Theme.SubtitleLeft);
            GUILayout.Label("Far clip is a cap and does not increase beyond the captured game value.", c.Theme.SubtitleLeft);

            if (changed)
                c.MarkChanged(false);
        }
    }
}
