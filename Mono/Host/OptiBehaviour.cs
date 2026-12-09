using System;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// Legacy secondary host kept for source compatibility with 2.1.1-2.1.3.
    /// 2.1.4 no longer instantiates it. Importantly, this component no longer
    /// owns/disposes OptiRuntime when Unity disables or destroys the host.
    /// </summary>
    public sealed class OptiBehaviour : MonoBehaviour
    {
        private OptiRuntime runtime;
        private ManualLogSource logger;
        private bool configured;
        private bool firstUpdateLogged;
        private bool firstOnGuiLogged;

        internal void Configure(OptiRuntime runtime, ManualLogSource logger)
        {
            this.runtime = runtime;
            this.logger = logger;
            configured = runtime != null;
        }

        private void Update()
        {
            if (!configured || runtime == null)
                return;

            if (!firstUpdateLogged)
            {
                firstUpdateLogged = true;
                if (logger != null)
                    logger.LogDebug("OptiBep legacy secondary Update heartbeat OK.");
            }

            try { runtime.Update(); }
            catch (Exception ex)
            {
                if (logger != null)
                    logger.LogError("OptiBep legacy secondary Update failed: " + ex);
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
                    logger.LogError("OptiBep legacy secondary LateUpdate failed: " + ex);
            }
        }

        private void OnGUI()
        {
            if (!configured || runtime == null)
                return;

            if (!firstOnGuiLogged)
            {
                firstOnGuiLogged = true;
                if (logger != null)
                    logger.LogDebug("OptiBep legacy secondary IMGUI heartbeat OK.");
            }

            try { runtime.OnGUI(); }
            catch (Exception ex)
            {
                if (logger != null)
                    logger.LogError("OptiBep legacy secondary OnGUI failed: " + ex);
            }
        }

        private void OnDisable()
        {
            if (configured && logger != null)
                logger.LogDebug("OptiBep legacy secondary host disabled; runtime remains owned by Plugin.");
        }

        private void OnDestroy()
        {
            runtime = null;
            configured = false;
        }

        public void Shutdown()
        {
            runtime = null;
            configured = false;
        }
    }
}
