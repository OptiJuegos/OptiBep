using UnityEngine;

namespace OptiBep
{
    public sealed class CpuPage : IMenuPage
    {
        public string Id { get { return "cpu"; } }
        public string Label { get { return "CPU"; } }

        public void Draw(MenuContext c)
        {
            bool changed = false;
            GUILayout.Label("GC / RESOURCE CLEANUP", c.Theme.Section);
            changed |= OptiControls.Toggle(c, "Smart Resource Cleanup", c.Settings.SmartResourceCleanup);
            changed |= OptiControls.Toggle(c, "Memory-Aware Cleanup", c.Settings.MemoryAwareCleanup);
            changed |= OptiControls.Toggle(c, "Throttle explicit GC.Collect", c.Settings.ThrottleExplicitGC);
            changed |= OptiControls.FloatSlider(c, "GC quiet delay", c.Settings.GCQuietSeconds, 0.25f, 10f, 0.25f, "s");
            changed |= OptiControls.FloatSlider(c, "Resource unload minimum interval", c.Settings.ResourceUnloadMinIntervalSeconds, 0f, 60f, 1f, "s");
            changed |= OptiControls.IntStepSlider(c, "Memory pressure threshold", c.Settings.MemoryLoadThreshold, 50, 95, 1, "% RAM");
            changed |= OptiControls.IntStepSlider(c, "Minimum available RAM", c.Settings.MinimumAvailableMemoryMB, 256, 8192, 256, "MB");

            GUILayout.Space(8f);
            GUILayout.Label(c.Optimizer.CpuStatus, c.Theme.SubtitleLeft);
            GUILayout.Label("These hooks coalesce forced full GC and repeated Resources.UnloadUnusedAssets calls while memory has headroom.", c.Theme.SubtitleLeft);

            if (changed)
                c.MarkChanged(false);
        }
    }
}
