using System;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// Owns plugin lifetime and startup sequencing. Plugin.cs intentionally stays tiny.
    /// Unity-heavy work is still delayed until Update so early chainloader startup remains crash-safe.
    /// </summary>
    internal sealed class OptiRuntime
    {
        private readonly ConfigFile config;
        private readonly ManualLogSource logger;
        private readonly OptiLog log;
        private readonly RuntimeState state = new RuntimeState();

        private OptiSettings settings;
        private RuntimeCapabilities capabilities;
        private OptimizationManager optimizationManager;
        private HardcoreOptimizer optimizerFacade;
        private PresetManager presetManager;
        private MenuInputGuard inputGuard;
        private MenuHotkey hotkey;
        private OptiMenu menu;
        private StartupToast startupToast;
        private FpsOverlay fpsOverlay;
        private bool disposed;
        private int lastMenuToggleFrame = -1;
        private int lastUpdateFrame = -1;

        public OptiRuntime(ConfigFile config, ManualLogSource logger)
        {
            this.config = config;
            this.logger = logger;
            log = new OptiLog(logger);
        }

        public void Initialize()
        {
            state.Reset();
            log.Info("OptiBep 2.1.10 Mono backend loading...");

            log.Debug("Startup stage 1/8: config");
            settings = new OptiSettings(config);

            log.Debug("Startup stage 2/8: runtime capabilities");
            capabilities = RuntimeCapabilities.Detect();
            log.Debug("Detected capabilities: " + capabilities.Summary);

            log.Debug("Startup stage 3/8: optimization manager");
            optimizationManager = new OptimizationManager(settings, logger, capabilities);
            optimizerFacade = new HardcoreOptimizer(optimizationManager);

            log.Debug("Startup stage 4/8: preset manager");
            presetManager = new PresetManager(settings, logger);

            log.Debug("Startup stage 5/8: input guard");
            inputGuard = new MenuInputGuard(settings, logger);

            log.Debug("Startup stage 6/8: hotkey backend");
            hotkey = new MenuHotkey(settings.MenuKey, logger);

            log.Debug("Startup stage 7/8: menu object (theme is lazy)");
            menu = new OptiMenu(settings, optimizerFacade, inputGuard, presetManager, logger);

            log.Debug("Startup stage 8/8: startup hint object");
            startupToast = new StartupToast(settings);
            fpsOverlay = new FpsOverlay(settings);

            log.Info("OptiBep core loaded. Runtime optimizations initialize after Unity starts updating.");
            log.Info("Press " + settings.MenuKey.Value + " to open OptiBep.");
        }

        public void Update()
        {
            if (disposed)
                return;

            // Plugin and secondary driver can both be alive. Only advance the
            // runtime once per rendered frame.
            int frame = Time.frameCount;
            if (frame == lastUpdateFrame)
                return;
            lastUpdateFrame = frame;
            if (fpsOverlay != null) fpsOverlay.Update(frame, Time.realtimeSinceStartup);

            if (hotkey != null && hotkey.IsPressed())
                ToggleMenuFromHotkey("poll");

            if (inputGuard != null)
                inputGuard.Update();

            if (settings != null)
                settings.Display.Tick(Time.realtimeSinceStartup);

            if (!state.RuntimeInitialized)
            {
                state.StartupFrames++;

                if (state.StartupFrames == 1 && startupToast != null)
                    startupToast.Begin();

                if (state.StartupFrames >= 5)
                    InitializeRuntimeModules();

                return;
            }

            if (!state.SceneScanningEnabled && state.StartupFrames < 120)
            {
                state.StartupFrames++;
                if (state.StartupFrames >= 120)
                    EnableSceneScanning();
            }

            if (optimizationManager != null)
                optimizationManager.Update();
        }

        public void LateUpdate()
        {
            if (disposed)
                return;

            // Intentionally not de-duplicated. The cursor lease is cheap and
            // idempotent, while a game can change cursor state in its own
            // LateUpdate after another OptiBep host has already run. A later
            // camera/pre-render host then gets one final chance to repair it.
            if (inputGuard != null)
                inputGuard.LateUpdate();
        }

        public void OnGUI()
        {
            if (disposed)
                return;

            if (hotkey != null && hotkey.IsOnGUIEventPressed())
                ToggleMenuFromHotkey("IMGUI");

            if (startupToast != null && (menu == null || !menu.IsOpen))
                startupToast.OnGUI();
            if (menu != null)
                menu.OnGUI();
            if (fpsOverlay != null)
                fpsOverlay.OnGUI();
        }

        private void ToggleMenuFromHotkey(string backend)
        {
            int frame = Time.frameCount;
            if (frame == lastMenuToggleFrame)
                return;

            lastMenuToggleFrame = frame;

            if (startupToast != null)
                startupToast.Dismiss();

            if (menu == null)
                return;

            try
            {
                menu.Toggle();
                log.Info("OptiBep menu " + (menu.IsOpen ? "opened" : "closed") + " via " + backend + " hotkey backend.");
            }
            catch (Exception ex)
            {
                log.Error("OptiBep menu toggle failed: " + ex);
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;

            if (settings != null) settings.Display.Cancel();

            try
            {
                if (menu != null)
                    menu.Dispose();
            }
            catch (Exception ex)
            {
                log.Warning("Menu dispose failed: " + ex.Message);
            }

            try
            {
                if (inputGuard != null)
                    inputGuard.ForceRelease();
            }
            catch (Exception ex)
            {
                log.Warning("Input restore failed: " + ex.Message);
            }

            if (optimizationManager != null)
                optimizationManager.RestoreAll();
        }

        private void InitializeRuntimeModules()
        {
            state.RuntimeInitialized = true;
            log.Info("OptiBep runtime initialization started.");

            try
            {
                settings.Display.Initialize(Time.realtimeSinceStartup);
                if (settings.Display.AwaitingConfirmation && menu != null && !menu.IsOpen) menu.Toggle();
                presetManager.EnsureStorage();
                if (settings.AutoLoadDefaultPreset.Value)
                    presetManager.LoadDefault();

                optimizationManager.InitializeRuntimeHooks();
                optimizationManager.ApplyFast();
                log.Info("OptiBep runtime initialization complete.");
            }
            catch (Exception ex)
            {
                log.Error("OptiBep runtime initialization failed: " + ex);
            }
        }

        private void EnableSceneScanning()
        {
            state.SceneScanningEnabled = true;
            optimizationManager.EnableSceneScanning();
            log.Info("OptiBep scene scanning enabled (central scheduler; staggered modules)." );
        }
    }
}
