using UnityEngine;
using GUILayout = OptiBep.CompatGUILayout;

namespace OptiBep
{
    public sealed class HomePage : IMenuPage
    {
        public string Id { get { return "home"; } }
        public string Label { get { return "HOME"; } }

        public void Draw(MenuContext c)
        {
            GUILayout.Label("OVERVIEW", c.Theme.Section);
            if (OptiControls.Toggle(c, "Optimizations", c.Settings.Enabled))
                c.MarkChanged(true);
            OptiControls.Toggle(c, "FPS counter", c.Settings.ShowFpsCounter);

            GuiLayout.VerticalSpace(8f);
            GUILayout.Label("Backend: IL2CPP / BepInEx 6", c.Theme.SubtitleLeft);
            GUILayout.Label("Current preset: " + c.Presets.ActivePresetName, c.Theme.Label);
            GUILayout.Label("Unity " + Application.unityVersion, c.Theme.SubtitleLeft);
            GUILayout.Label("GPU: " + SystemInfo.graphicsDeviceName, c.Theme.SubtitleLeft);
            GUILayout.Label("System RAM: " + SystemInfo.systemMemorySize + " MB", c.Theme.SubtitleLeft);
            GUILayout.Label("Render scale backend: " + c.Optimizer.RenderScaleBackend, c.Theme.SubtitleLeft);
            GUILayout.Label("Runtime: " + c.Optimizer.CapabilityStatus, c.Theme.SubtitleLeft);

            GuiLayout.VerticalSpace(10f);
            GUILayout.Label("QUICK PRESETS", c.Theme.Section);
            GUILayout.Label("The same schema-6 JSON presets can be shared with the Mono build. CPU-hook fields are preserved but staged on IL2CPP.", c.Theme.SubtitleLeft);
            DrawPresetRow(c, "original", "high");
            DrawPresetRow(c, "balanced", "low-end");
            DrawSinglePreset(c, "ultra-low-end", true);

            GuiLayout.VerticalSpace(10f);
            GUILayout.Label("LIVE STATUS", c.Theme.Section);
            GUILayout.Label("Camera: " + c.Optimizer.CameraStatus, c.Theme.SubtitleLeft);
            GUILayout.Label("Spatial: " + c.Optimizer.DistanceCullingStatus, c.Theme.SubtitleLeft);
            GUILayout.Label("Animations: " + c.Optimizer.AnimationStatus, c.Theme.SubtitleLeft);
            GUILayout.Label("CPU: " + c.Optimizer.CpuStatus, c.Theme.SubtitleLeft);
        }

        private static void DrawPresetRow(MenuContext c, string leftId, string rightId)
        {
            using (GuiLayout.Horizontal())
            {
                DrawPresetButton(c, leftId, false);
                DrawPresetButton(c, rightId, false);
            }
        }

        private static void DrawSinglePreset(MenuContext c, string id, bool danger)
        {
            PresetDefinition preset = c.Presets.FindBuiltIn(id);
            if (preset == null) return;
            GUIStyle style = danger ? c.Theme.DangerButton : c.Theme.Button;
            if (GUILayout.Button(preset.name.ToUpperInvariant(), style))
            {
                if (c.Presets.ApplyPreset(preset)) c.MarkPresetApplied();
            }
            GUILayout.Label(preset.description, c.Theme.SubtitleLeft);
        }

        private static void DrawPresetButton(MenuContext c, string id, bool danger)
        {
            PresetDefinition preset = c.Presets.FindBuiltIn(id);
            if (preset == null) return;
            GUIStyle style = danger ? c.Theme.DangerButton : c.Theme.Button;
            if (GUILayout.Button(preset.name.ToUpperInvariant(), style))
            {
                if (c.Presets.ApplyPreset(preset)) c.MarkPresetApplied();
            }
        }
    }
}
