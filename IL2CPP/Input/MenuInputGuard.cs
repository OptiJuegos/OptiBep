using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// Conservative IL2CPP live menu capture. The F6 menu never changes
    /// Time.timeScale or AudioListener.pause, so simulation/networking/audio
    /// continue normally in the background. Cursor capture is guaranteed;
    /// gameplay PlayerInput suppression remains backend/game dependent.
    /// </summary>
    public sealed class MenuInputGuard
    {
        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;
        private bool active;
        private bool warnedInputBlock;
        private CursorLockMode previousCursorLock;
        private bool previousCursorVisible;

        public bool Active { get { return active; } }

        public MenuInputGuard(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
            this.logger = logger;
        }

        public void Capture()
        {
            if (active)
                return;

            active = true;
            previousCursorLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            LogInputBlockLimitationOnce();
            logger.LogInfo("OptiBep IL2CPP menu captured cursor without pausing simulation or audio.");
        }

        public void Release()
        {
            if (!active)
                return;

            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisible;
            active = false;
        }

        public void ForceRelease()
        {
            if (active)
                Release();
        }

        public void Update()
        {
            if (!active)
                return;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            LogInputBlockLimitationOnce();
        }

        private void LogInputBlockLimitationOnce()
        {
            if (!settings.BlockGameInput.Value || warnedInputBlock)
                return;

            warnedInputBlock = true;
            logger.LogDebug("IL2CPP live menu keeps the game running. Generic game-specific PlayerInput suppression is not guaranteed by this backend yet.");
        }
    }
}
