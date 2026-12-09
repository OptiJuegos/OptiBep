using BepInEx.Logging;

namespace OptiBep
{
    /// <summary>
    /// Phase-1 IL2CPP backend intentionally leaves GC/Resources detours disabled. Those calls are
    /// native/runtime-bound under IL2CPP and need backend-specific validation before being enabled
    /// universally. Preset/config fields remain shared with the Mono backend for portability.
    /// </summary>
    internal sealed class CpuStutterOptimizer
    {
        private readonly ManualLogSource logger;
        private bool initialized;

        public CpuStutterOptimizer(OptiSettings settings, ManualLogSource logger)
        {
            this.logger = logger;
        }

        public string Status
        {
            get { return "IL2CPP phase 1: GC / Resources cleanup hooks staged (not active)"; }
        }

        public void Initialize()
        {
            if (initialized) return;
            initialized = true;
            logger.LogInfo("OptiBep IL2CPP: CPU cleanup hooks are intentionally disabled in this IL2CPP backend; settings are preserved for cross-backend presets.");
        }

        public void Update() { }
        public void Dispose() { initialized = false; }
    }
}
