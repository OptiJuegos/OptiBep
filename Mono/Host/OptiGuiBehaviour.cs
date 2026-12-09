using System;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// IMGUI-only host attached lazily to an active game camera.
    /// It never owns/disposes OptiRuntime. If a scene destroys the camera,
    /// RenderEventBridge simply attaches a new host to the next active camera.
    /// </summary>
    public sealed class OptiGuiBehaviour : MonoBehaviour
    {
        private OptiRuntime runtime;
        private ManualLogSource logger;
        private bool configured;
        private bool firstGuiLogged;

        internal void Configure(OptiRuntime runtime, ManualLogSource logger)
        {
            this.runtime = runtime;
            this.logger = logger;
            configured = runtime != null;
        }

        internal void Detach(OptiRuntime owner)
        {
            if (runtime == owner)
            {
                runtime = null;
                configured = false;
            }
        }

        private void LateUpdate()
        {
            if (!configured || runtime == null)
                return;

            try { runtime.LateUpdate(); }
            catch (Exception ex)
            {
                if (logger != null)
                    logger.LogError("OptiBep camera LateUpdate host failed: " + ex);
            }
        }

        private void OnGUI()
        {
            if (!configured || runtime == null)
                return;

            if (!firstGuiLogged)
            {
                firstGuiLogged = true;
                if (logger != null)
                    logger.LogDebug("OptiBep camera IMGUI heartbeat OK.");
            }

            try
            {
                runtime.OnGUI();
            }
            catch (Exception ex)
            {
                if (logger != null)
                    logger.LogError("OptiBep camera IMGUI host failed: " + ex);
            }
        }

        private void OnDisable()
        {
            if (configured && logger != null)
                logger.LogDebug("OptiBep camera IMGUI host disabled; the static render bridge will relocate it if needed.");
        }

        private void OnDestroy()
        {
            if (configured && logger != null)
                logger.LogDebug("OptiBep camera IMGUI host destroyed with its camera; runtime remains active.");

            runtime = null;
            configured = false;
        }
    }
}
