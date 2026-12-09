using System;
using BepInEx.Logging;
using System.Reflection;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// GameObject-independent rescue driver for Mono games that disable the
    /// BepInEx manager before the first Update. Static Unity render callbacks
    /// remain subscribed even while the BaseUnityPlugin component is disabled.
    ///
    /// Runtime work is de-duplicated by OptiRuntime using Time.frameCount, so
    /// normal BaseUnityPlugin.Update and these callbacks can coexist safely.
    /// </summary>
    internal sealed class RenderEventBridge : IDisposable
    {
        private readonly OptiRuntime runtime;
        private readonly ManualLogSource logger;

        private bool installed;
        private bool disposed;
        private bool heartbeatLogged;
        private bool primaryGuiLogged;
        private int nextGuiHostCheckFrame;
        private OptiGuiBehaviour guiHost;
        private EventInfo onBeforeRenderEvent;
        private Delegate onBeforeRenderHandler;

        public bool IsInstalled { get { return installed; } }

        public RenderEventBridge(OptiRuntime runtime, ManualLogSource logger)
        {
            this.runtime = runtime;
            this.logger = logger;
        }

        public bool TryInstall()
        {
            if (disposed || installed)
                return installed;

            bool any = false;

            // OptiBep intentionally compiles against the Unity 5.6 API baseline so the
            // Mono DLL remains usable by old games. Application.onBeforeRender exists in
            // newer Unity players but is absent from those compile-time assemblies, so
            // bind it by reflection instead of referencing the event directly.
            if (TryInstallOnBeforeRender())
                any = true;

            try
            {
                Camera.onPreCull += OnCameraPreCull;
                any = true;
            }
            catch (Exception ex)
            {
                logger.LogDebug("Camera.onPreCull rescue unavailable: " + ex.Message);
            }

            installed = any;

            if (installed)
                logger.LogInfo("OptiBep static render-event rescue installed.");
            else
                logger.LogWarning("OptiBep static render-event rescue could not be installed; normal MonoBehaviour callbacks only.");

            return installed;
        }


        private bool TryInstallOnBeforeRender()
        {
            try
            {
                EventInfo eventInfo = typeof(Application).GetEvent(
                    "onBeforeRender",
                    BindingFlags.Public | BindingFlags.Static);

                if (eventInfo == null || eventInfo.EventHandlerType == null)
                {
                    logger.LogDebug("Application.onBeforeRender rescue unavailable on this Unity version.");
                    return false;
                }

                MethodInfo callback = typeof(RenderEventBridge).GetMethod(
                    "OnBeforeRender",
                    BindingFlags.Instance | BindingFlags.NonPublic);

                if (callback == null)
                    return false;

                Delegate handler = Delegate.CreateDelegate(eventInfo.EventHandlerType, this, callback);
                eventInfo.AddEventHandler(null, handler);

                onBeforeRenderEvent = eventInfo;
                onBeforeRenderHandler = handler;
                return true;
            }
            catch (Exception ex)
            {
                onBeforeRenderEvent = null;
                onBeforeRenderHandler = null;
                logger.LogDebug("Application.onBeforeRender rescue unavailable: " + ex.Message);
                return false;
            }
        }

        private void OnBeforeRender()
        {
            Tick(null, "Application.onBeforeRender");
        }

        private void OnCameraPreCull(Camera camera)
        {
            Tick(camera, "Camera.onPreCull");
        }

        private void Tick(Camera cameraHint, string source)
        {
            if (disposed || runtime == null)
                return;

            try
            {
                if (!heartbeatLogged)
                {
                    heartbeatLogged = true;
                    logger.LogInfo("OptiBep static render-event heartbeat OK via " + source + ".");
                }

                runtime.Update();
                runtime.LateUpdate();
                MaintainGuiHost(cameraHint);
            }
            catch (Exception ex)
            {
                logger.LogError("OptiBep static render-event tick failed: " + ex);
            }
        }

        private void MaintainGuiHost(Camera cameraHint)
        {
            int frame = Time.frameCount;

            // Never drive the same IMGUI window from two MonoBehaviours. Unity's
            // OnGUI is an event stream tied to a GUI container; splitting Layout,
            // Repaint and mouse events across the BaseUnityPlugin and a camera host
            // can render correctly yet make controls impossible to click. Use the
            // normal BepInEx component whenever it is alive, and reserve the camera
            // host strictly for the disabled-manager rescue case.
            Plugin plugin = Plugin.Instance;
            if (plugin != null && plugin.PrimaryGuiHostAvailable)
            {
                if (guiHost != null)
                {
                    try
                    {
                        guiHost.Detach(runtime);
                        guiHost.enabled = false;
                    }
                    catch
                    {
                    }
                    guiHost = null;
                }

                if (!primaryGuiLogged)
                {
                    primaryGuiLogged = true;
                    logger.LogInfo("OptiBep IMGUI host: using BaseUnityPlugin only; camera GUI fallback is parked.");
                }
                return;
            }

            primaryGuiLogged = false;

            if (guiHost != null)
            {
                try
                {
                    if (guiHost.enabled && guiHost.gameObject != null && guiHost.gameObject.activeInHierarchy)
                        return;
                }
                catch
                {
                    guiHost = null;
                }
            }

            if (frame < nextGuiHostCheckFrame)
                return;

            nextGuiHostCheckFrame = frame + 30;

            if (guiHost != null)
            {
                try
                {
                    if (guiHost.gameObject != null && guiHost.gameObject.activeInHierarchy)
                    {
                        guiHost.enabled = true;
                        if (guiHost.enabled)
                        {
                            logger.LogInfo("OptiBep GUI host was re-enabled.");
                            return;
                        }
                    }
                }
                catch
                {
                    guiHost = null;
                }
            }

            Camera camera = IsUsable(cameraHint) ? cameraHint : FindActiveCamera();
            if (camera == null)
                return;

            try
            {
                OptiGuiBehaviour existing = camera.gameObject.GetComponent<OptiGuiBehaviour>();
                if (existing == null)
                    existing = camera.gameObject.AddComponent<OptiGuiBehaviour>();

                existing.Configure(runtime, logger);
                existing.enabled = true;
                guiHost = existing;
                logger.LogInfo("OptiBep IMGUI host attached to active camera: " + camera.gameObject.name + ".");
            }
            catch (Exception ex)
            {
                logger.LogDebug("OptiBep could not attach IMGUI host yet: " + ex.Message);
            }
        }

        private static bool IsUsable(Camera camera)
        {
            try
            {
                return camera != null && camera.enabled && camera.gameObject != null && camera.gameObject.activeInHierarchy;
            }
            catch
            {
                return false;
            }
        }

        private static Camera FindActiveCamera()
        {
            try
            {
                Camera main = Camera.main;
                if (IsUsable(main))
                    return main;
            }
            catch
            {
            }

            try
            {
                Camera[] cameras = Camera.allCameras;
                if (cameras != null)
                {
                    for (int i = 0; i < cameras.Length; i++)
                    {
                        if (IsUsable(cameras[i]))
                            return cameras[i];
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            if (installed)
            {
                if (onBeforeRenderEvent != null && onBeforeRenderHandler != null)
                {
                    try { onBeforeRenderEvent.RemoveEventHandler(null, onBeforeRenderHandler); }
                    catch { }
                }

                onBeforeRenderEvent = null;
                onBeforeRenderHandler = null;

                try { Camera.onPreCull -= OnCameraPreCull; }
                catch { }
            }

            if (guiHost != null)
            {
                try { guiHost.Detach(runtime); }
                catch { }
                guiHost = null;
            }

            installed = false;
        }
    }
}
