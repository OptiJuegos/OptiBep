using BepInEx.Logging;

namespace OptiBep
{
    public sealed class MenuContext
    {
        public readonly OptiSettings Settings;
        public readonly HardcoreOptimizer Optimizer;
        public readonly PresetManager Presets;
        public readonly OptiTheme Theme;
        public readonly ManualLogSource Logger;

        public bool Changed { get; private set; }
        public bool FullRefresh { get; private set; }

        public MenuContext(OptiSettings settings, HardcoreOptimizer optimizer, PresetManager presets, OptiTheme theme, ManualLogSource logger)
        {
            Settings = settings;
            Optimizer = optimizer;
            Presets = presets;
            Theme = theme;
            Logger = logger;
        }

        public void BeginFrame()
        {
            Changed = false;
            FullRefresh = false;
        }

        public void MarkChanged(bool fullRefresh)
        {
            Changed = true;
            if (fullRefresh)
                FullRefresh = true;
            Presets.MarkModified();
        }

        public void MarkPresetApplied()
        {
            Changed = true;
            FullRefresh = true;
        }

        public void Commit()
        {
            if (!Changed)
                return;

            if (FullRefresh)
                Optimizer.ApplyFullRefresh();
            else
                Optimizer.ApplyFast();

            Plugin.Instance.Config.Save();
        }
    }
}
