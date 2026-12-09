using System;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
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
        private bool warnedTextureDrawing;

        public OptiRuntime(ConfigFile config, ManualLogSource logger)
        {
            this.config = config;
            this.logger = logger;
            log = new OptiLog(logger);
        }

        public void Initialize()
        {
            state.Reset();
            log.Info("OptiBep 2.1.3 IL2CPP loading...");

            settings = new OptiSettings(config);
            capabilities = RuntimeCapabilities.Detect();
            log.Info("Runtime: " + capabilities.Summary);

            optimizationManager = new OptimizationManager(settings, logger, capabilities);
            optimizerFacade = new HardcoreOptimizer(optimizationManager);
            presetManager = new PresetManager(settings, logger);
            inputGuard = new MenuInputGuard(settings, logger);
            hotkey = new MenuHotkey(settings.MenuKey, logger);
            menu = new OptiMenu(settings, optimizerFacade, inputGuard, presetManager, logger);
            startupToast = new StartupToast(settings);
            fpsOverlay = new FpsOverlay(settings);

            log.Info("OptiBep IL2CPP core loaded. Press " + settings.MenuKey.Value + " to open OptiBep.");
        }

        public void Update()
        {
            if (disposed)
                return;

            if (fpsOverlay != null) fpsOverlay.Update(Time.frameCount, Time.realtimeSinceStartup);

            if (hotkey != null && hotkey.IsPressed())
                ToggleMenuFromHotkey("poll");

            if (menu != null)
                menu.PollNativeMouse();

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

            if (GuiDrawing.TextureDrawingUnavailable && !warnedTextureDrawing)
            {
                warnedTextureDrawing = true;
                log.Warning("GUI.DrawTexture is unavailable in this game's interop; using a Unity skin startup hint and skipping the screen dimmer.");
            }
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

            try { if (menu != null) menu.Dispose(); }
            catch (Exception ex) { log.Warning("Menu dispose failed: " + ex.Message); }

            try { if (inputGuard != null) inputGuard.ForceRelease(); }
            catch (Exception ex) { log.Warning("Input restore failed: " + ex.Message); }

            if (optimizationManager != null)
                optimizationManager.RestoreAll();
        }

        private void InitializeRuntimeModules()
        {
            state.RuntimeInitialized = true;
            try
            {
                settings.Display.Initialize(Time.realtimeSinceStartup);
                if (settings.Display.AwaitingConfirmation && menu != null && !menu.IsOpen) menu.Toggle();
                presetManager.EnsureStorage();
                if (settings.AutoLoadDefaultPreset.Value)
                    presetManager.LoadDefault();

                optimizationManager.InitializeRuntimeHooks();
                optimizationManager.ApplyFast();
                log.Info("OptiBep IL2CPP runtime initialization complete.");
            }
            catch (Exception ex)
            {
                log.Error("OptiBep IL2CPP runtime initialization failed: " + ex);
            }
        }

        private void EnableSceneScanning()
        {
            state.SceneScanningEnabled = true;
            optimizationManager.EnableSceneScanning();
            log.Info("OptiBep IL2CPP scene scanning enabled.");
        }
    }
}
