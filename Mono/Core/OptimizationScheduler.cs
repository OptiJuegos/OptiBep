namespace OptiBep
{
    /// <summary>
    /// Owns recurring optimization cadence so individual modules do not each grow their own timers.
    /// </summary>
    internal sealed class OptimizationScheduler
    {
        private readonly float globalApplyInterval;
        private readonly float sceneModuleInterval;
        private readonly int sceneModuleCount;

        private float nextGlobalApply;
        private float nextSceneModule;
        private int sceneModuleIndex;

        public OptimizationScheduler(float globalApplyInterval, float sceneModuleInterval, int sceneModuleCount)
        {
            this.globalApplyInterval = globalApplyInterval;
            this.sceneModuleInterval = sceneModuleInterval;
            this.sceneModuleCount = sceneModuleCount < 1 ? 1 : sceneModuleCount;
        }

        public bool ConsumeGlobal(float now)
        {
            if (now < nextGlobalApply)
                return false;

            nextGlobalApply = now + globalApplyInterval;
            return true;
        }

        public bool TryConsumeScene(float now, bool sceneScanningEnabled, out int moduleIndex)
        {
            moduleIndex = -1;
            if (!sceneScanningEnabled || now < nextSceneModule)
                return false;

            nextSceneModule = now + sceneModuleInterval;
            moduleIndex = sceneModuleIndex;
            sceneModuleIndex++;
            if (sceneModuleIndex >= sceneModuleCount)
                sceneModuleIndex = 0;
            return true;
        }

        public void ResetScene(float now)
        {
            nextSceneModule = now;
            sceneModuleIndex = 0;
        }

        public void ResetAll(float now)
        {
            nextGlobalApply = now;
            ResetScene(now);
        }
    }
}
