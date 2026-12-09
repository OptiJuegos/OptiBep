using System;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// Injected Unity component used by the BepInEx 6 IL2CPP host. BasePlugin itself has no Update/OnGUI.
    /// AddComponent&lt;T&gt; registers this type with Il2CppInterop and attaches it to BepInEx_Manager.
    /// </summary>
    public sealed class OptiBehaviour : MonoBehaviour
    {
        // Il2CppInterop injects this managed type into the IL2CPP type system.
        // The IntPtr constructor is the compatibility path used when Unity creates the native component.
        public OptiBehaviour(IntPtr ptr) : base(ptr) { }

        private OptiRuntime runtime;
        private bool shutDown;

        private void Start()
        {
            if (runtime != null || shutDown)
                return;

            try
            {
                runtime = new OptiRuntime(Il2CppHostContext.Config, Il2CppHostContext.Log);
                runtime.Initialize();
            }
            catch (Exception ex)
            {
                if (Il2CppHostContext.Log != null)
                    Il2CppHostContext.Log.LogError("OptiBep IL2CPP startup failed: " + ex);
            }
        }

        private void Update()
        {
            if (!shutDown && runtime != null)
                runtime.Update();
        }

        private void OnGUI()
        {
            if (!shutDown && runtime != null)
                runtime.OnGUI();
        }

        private void OnDestroy()
        {
            Shutdown();
        }

        public void Shutdown()
        {
            if (shutDown)
                return;

            shutDown = true;
            if (runtime != null)
            {
                try { runtime.Dispose(); }
                catch { }
                runtime = null;
            }
        }
    }
}
