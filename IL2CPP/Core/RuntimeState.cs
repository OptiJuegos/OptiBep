namespace OptiBep
{
    internal sealed class RuntimeState
    {
        public bool RuntimeInitialized;
        public bool SceneScanningEnabled;
        public int StartupFrames;

        public void Reset()
        {
            RuntimeInitialized = false;
            SceneScanningEnabled = false;
            StartupFrames = 0;
        }
    }
}
