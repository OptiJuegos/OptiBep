using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
#if BEPINEX6_PRE1
using BepInEx.IL2CPP;
#else
using BepInEx.Unity.IL2CPP;
#endif

namespace OptiBep
{
    [BepInPlugin("net.optijuegos.optibep.il2cpp", "OptiBep IL2CPP", "2.1.3")]
    public sealed class Plugin : BasePlugin
    {
        internal static Plugin Instance { get; private set; }
        private OptiBehaviour behaviour;

        public override void Load()
        {
            Instance = this;
            Il2CppHostContext.Configure(Config, Log);
            behaviour = AddComponent<OptiBehaviour>();
            Log.LogInfo("OptiBep 2.1.3 IL2CPP bootstrap loaded. Runtime initialization is delayed until Unity starts updating.");
        }

        public override bool Unload()
        {
            try
            {
                if (behaviour != null)
                    behaviour.Shutdown();
            }
            catch
            {
            }

            behaviour = null;
            Instance = null;
            return true;
        }
    }

    internal static class Il2CppHostContext
    {
        public static ConfigFile Config { get; private set; }
        public static ManualLogSource Log { get; private set; }

        public static void Configure(ConfigFile config, ManualLogSource log)
        {
            Config = config;
            Log = log;
        }
    }
}
