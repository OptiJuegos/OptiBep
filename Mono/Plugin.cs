using System;
using BepInEx;
#if BEPINEX6_MONO
using BepInEx.Unity.Mono;
#endif
using UnityEngine;

namespace OptiBep
{
    [BepInPlugin("net.optijuegos.optibep", "OptiBep", "2.1.10")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static Plugin Instance { get; private set; }

        internal bool PrimaryGuiHostAvailable
        {
            get
            {
                try
                {
                    return runtime != null && enabled && gameObject != null && gameObject.activeInHierarchy;
                }
                catch
                {
                    return false;
                }
            }
        }

        private OptiRuntime runtime;
        private RenderEventBridge renderEventBridge;
        private bool pluginUpdateLogged;
        private bool pluginOnGuiLogged;
        private bool pluginDisableLogged;

        private void Awake()
        {
            Instance = this;

            try
            {
                runtime = new OptiRuntime(Config, Logger);
                runtime.Initialize();

                // REPO 0.4.4.3 disables BepInEx_Manager before the first Update.
                // A static Unity render callback does not depend on this component
                // or GameObject staying active, so it can keep the runtime alive.
                renderEventBridge = new RenderEventBridge(runtime, Logger);
                bool installed = renderEventBridge.TryInstall();

                if (installed)
                    Logger.LogInfo("OptiBep runtime has a static render-event fallback plus normal MonoBehaviour callbacks.");
                else
                    Logger.LogInfo("OptiBep runtime is using normal MonoBehaviour callbacks only.");
            }
            catch (Exception ex)
            {
                Logger.LogError("OptiBep Mono bootstrap failed: " + ex);

                if (renderEventBridge != null)
                {
                    try { renderEventBridge.Dispose(); }
                    catch { }
                    renderEventBridge = null;
                }

                if (runtime != null)
                {
                    try { runtime.Dispose(); }
                    catch { }
                    runtime = null;
                }
            }
        }

        // Normal BepInEx/Unity path. RenderEventBridge calls the same runtime in
        // games where BepInEx_Manager is disabled. OptiRuntime de-duplicates per frame.
        private void Update()
        {
            if (runtime == null)
                return;

            if (!pluginUpdateLogged)
            {
                pluginUpdateLogged = true;
                Logger.LogInfo("OptiBep BaseUnityPlugin Update heartbeat OK.");
            }

            runtime.Update();
        }

        private void LateUpdate()
        {
            if (runtime != null)
                runtime.LateUpdate();
        }

        private void OnGUI()
        {
            if (runtime == null)
                return;

            if (!pluginOnGuiLogged)
            {
                pluginOnGuiLogged = true;
                Logger.LogDebug("OptiBep BaseUnityPlugin IMGUI heartbeat OK.");
            }

            runtime.OnGUI();
        }

        private void OnDisable()
        {
            if (!pluginDisableLogged)
            {
                pluginDisableLogged = true;
                Logger.LogWarning(
                    "OptiBep BaseUnityPlugin was disabled. Static render-event fallback remains subscribed if installed. " +
                    "GameObject activeSelf=" + gameObject.activeSelf +
                    ", activeInHierarchy=" + gameObject.activeInHierarchy +
                    ", componentEnabled=" + enabled + ".");
            }
        }

        private void OnEnable()
        {
            if (pluginDisableLogged)
            {
                pluginDisableLogged = false;
                Logger.LogInfo("OptiBep BaseUnityPlugin was re-enabled.");
            }
        }

        private void OnDestroy()
        {
            if (renderEventBridge != null)
            {
                try { renderEventBridge.Dispose(); }
                catch { }
                renderEventBridge = null;
            }

            if (runtime != null)
            {
                try { runtime.Dispose(); }
                catch { }
                runtime = null;
            }

            Instance = null;
        }
    }
}
