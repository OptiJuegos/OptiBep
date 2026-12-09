using UnityEngine;
using GUILayout = OptiBep.CompatGUILayout;

namespace OptiBep
{
    public sealed class CpuPage : IMenuPage
    {
        public string Id { get { return "cpu"; } }
        public string Label { get { return "CPU"; } }

        public void Draw(MenuContext c)
        {
            GUILayout.Label("IL2CPP CPU / MEMORY", c.Theme.Section);
            GUILayout.Label(c.Optimizer.CpuStatus, c.Theme.SubtitleLeft);
            GuiLayout.VerticalSpace(6f);
            GUILayout.Label("The Mono build can throttle forced GC.Collect and Resources.UnloadUnusedAssets. In the first IL2CPP backend those detours are deliberately not installed until they are validated across IL2CPP/Unity versions.", c.Theme.SubtitleLeft);
            GuiLayout.VerticalSpace(6f);
            GUILayout.Label("CPU fields remain in the shared JSON schema, so a preset saved here can be loaded by the Mono backend without losing those values.", c.Theme.SubtitleLeft);

            GuiLayout.VerticalSpace(10f);
            GUILayout.Label("STORED SHARED SETTINGS (NOT ACTIVE HERE)", c.Theme.Section);
            GUILayout.Label("Smart cleanup: " + (c.Settings.SmartResourceCleanup.Value ? "ON" : "OFF"), c.Theme.SubtitleLeft);
            GUILayout.Label("Memory-aware cleanup: " + (c.Settings.MemoryAwareCleanup.Value ? "ON" : "OFF"), c.Theme.SubtitleLeft);
            GUILayout.Label("Explicit GC throttle: " + (c.Settings.ThrottleExplicitGC.Value ? "ON" : "OFF"), c.Theme.SubtitleLeft);
            GUILayout.Label("GC quiet delay: " + c.Settings.GCQuietSeconds.Value.ToString("0.00") + "s", c.Theme.SubtitleLeft);
        }
    }
}
