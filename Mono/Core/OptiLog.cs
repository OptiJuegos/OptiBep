using System.Collections.Generic;
using BepInEx.Logging;

namespace OptiBep
{
    internal sealed class OptiLog
    {
        private readonly ManualLogSource logger;
        private readonly HashSet<string> warnedKeys = new HashSet<string>();

        public OptiLog(ManualLogSource logger)
        {
            this.logger = logger;
        }

        public void Info(string message)
        {
            logger.LogInfo(message);
        }

        public void Debug(string message)
        {
            logger.LogDebug(message);
        }

        public void Warning(string message)
        {
            logger.LogWarning(message);
        }

        public void WarningOnce(string key, string message)
        {
            if (string.IsNullOrEmpty(key))
            {
                logger.LogWarning(message);
                return;
            }

            if (warnedKeys.Add(key))
                logger.LogWarning(message);
        }

        public void Error(string message)
        {
            logger.LogError(message);
        }

        public void ClearWarning(string key)
        {
            if (!string.IsNullOrEmpty(key))
                warnedKeys.Remove(key);
        }
    }
}
