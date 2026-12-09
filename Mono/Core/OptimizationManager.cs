using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// Central owner for all optimization modules. It is responsible for scheduling,
    /// module lifetime, safe dispatch and restore order. UI compatibility lives in
    /// HardcoreOptimizer, not here.
    /// </summary>
    internal sealed class OptimizationManager
    {
        private const int SceneModuleCount = 8;

        private readonly OptiLog log;
        private readonly OptimizationScheduler scheduler;
        private readonly RuntimeCapabilities capabilities;

        private readonly PerformanceOptimizer performance;
        private readonly QualityOptimizer quality;
        private readonly LightingOptimizer lighting;
        private readonly CameraOptimizer cameras;
        private readonly PipelineOptimizer pipeline;
        private readonly EffectsOptimizer effects;
        private readonly ParticleOptimizer particles;
        private readonly Fx2DOptimizer fx2D;
        private readonly Render2DOptimizer render2D;
        private readonly FutileAtlasOptimizer futileAtlases;
        private readonly WorldOptimizer world;
        private readonly SpatialOptimizationManager spatial;
        private readonly CpuStutterOptimizer cpu;

        // Per-frame calls reuse cached delegates; a method-group argument allocates on every call.
        private readonly Action performanceUpdate;
        private readonly Action cpuUpdate;
        private readonly Action spatialUpdate;
        private readonly Action fx2DUpdate;
        private readonly Action render2DUpdate;
        private readonly Action futileAtlasUpdate;
        private readonly HashSet<string> failingModules = new HashSet<string>();

        private bool sceneScanningEnabled;
        private object lastSceneIdentity;
        private int lastSceneCount = -1;
        private float nextSceneCheck;

        public OptimizationManager(OptiSettings settings, ManualLogSource logger, RuntimeCapabilities capabilities)
        {
            this.capabilities = capabilities ?? RuntimeCapabilities.Detect();
            log = new OptiLog(logger);
            scheduler = new OptimizationScheduler(2.5f, 1.0f, SceneModuleCount);

            performance = new PerformanceOptimizer(settings, logger);
            quality = new QualityOptimizer(settings, logger);
            lighting = new LightingOptimizer(settings, logger);
            cameras = new CameraOptimizer(settings, logger);
            pipeline = new PipelineOptimizer(settings, logger);
            effects = new EffectsOptimizer(settings, logger);
            particles = new ParticleOptimizer(settings, logger);
            fx2D = new Fx2DOptimizer(settings, logger);
            render2D = new Render2DOptimizer(settings, logger);
            futileAtlases = new FutileAtlasOptimizer(settings, logger);
            world = new WorldOptimizer(settings, logger);
            spatial = new SpatialOptimizationManager(settings, logger);
            cpu = new CpuStutterOptimizer(settings, logger);

            performanceUpdate = performance.Update;
            cpuUpdate = cpu.Update;
            spatialUpdate = spatial.Update;
            fx2DUpdate = fx2D.Update;
            render2DUpdate = render2D.Update;
            futileAtlasUpdate = futileAtlases.Update;
        }

        public string RenderScaleBackend { get { return performance.RenderScaleBackend; } }
        public string CameraStatus { get { return cameras.Status; } }
        public string DistanceCullingStatus { get { return spatial.RendererStatus; } }
        public string AnimationStatus { get { return spatial.AnimationStatus; } }
        public string CpuStatus { get { return cpu.Status; } }
        public string CapabilityStatus { get { return capabilities.Summary; } }
        public string Fx2DStatus { get { return fx2D.Status; } }
        public string Render2DStatus { get { return render2D.Status; } }
        public string FutileAtlasStatus { get { return futileAtlases.Status; } }
        internal Fx2DOptimizer Fx2D { get { return fx2D; } }
        internal Render2DOptimizer Render2D { get { return render2D; } }

        public bool TryGetParticleRaycastBudget(out int value)
        {
            return particles.TryGetReferenceRaycastBudget(out value);
        }

        public void InitializeRuntimeHooks()
        {
            SafeCall("CPU runtime hooks", cpu.Initialize);
            scheduler.ResetAll(Time.unscaledTime);
        }

        public void EnableSceneScanning()
        {
            if (sceneScanningEnabled)
                return;

            sceneScanningEnabled = true;
            scheduler.ResetScene(Time.unscaledTime);
            SafeCall("camera live hook", cameras.EnableLiveHook);
            SafeCall("spatial manager enable", spatial.EnableSceneScanning);
            SafeCall("2D FX scanner enable", fx2D.EnableSceneScanning);
            SafeCall("2D render scanner enable", render2D.EnableSceneScanning);
        }

        public void Update()
        {
            // Lightweight runtime-owned modules get a per-frame tick.
            SafeCall("performance update", performanceUpdate);
            SafeCall("CPU update", cpuUpdate);
            SafeCall("spatial manager update", spatialUpdate);
            SafeCall("2D FX adaptive", fx2DUpdate);
            SafeCall("2D render update", render2DUpdate);
            SafeCall("Futile atlas filter update", futileAtlasUpdate);

            float now = Time.unscaledTime;
            if (sceneScanningEnabled && DetectSceneChange())
            {
                scheduler.ResetScene(now);
                SafeCall("spatial scene change", spatial.NotifySceneChanged);
            }

            if (scheduler.ConsumeGlobal(now))
                ApplyGlobals();

            int moduleIndex;
            if (scheduler.TryConsumeScene(now, sceneScanningEnabled, out moduleIndex))
                ApplySceneModule(moduleIndex);
        }

        public void ApplyFast()
        {
            ApplyGlobals();
        }

        public void ApplyFullRefresh()
        {
            ApplyGlobals();
            if (!sceneScanningEnabled)
                return;

            ApplyLightingNow();
            ApplyCameraNow();
            ApplyPipelineNow();
            ApplyEffectsNow();
            ApplyParticlesNow();
            ApplyWorldNow();
            ApplySpatialNow();
            ApplyFx2DNow();
            ApplyRender2DNow();
            ApplyFutileAtlasNow();
        }

        public void ApplyLightingNow()
        {
            if (sceneScanningEnabled)
                SafeCall("lighting", lighting.ApplyScene);
        }

        public void ApplyCameraNow()
        {
            if (sceneScanningEnabled)
                SafeCall("cameras", cameras.ApplyScene);
        }

        public void ApplyPipelineNow()
        {
            if (sceneScanningEnabled)
                SafeCall("pipeline", pipeline.ApplyScene);
        }

        public void ApplyEffectsNow()
        {
            if (sceneScanningEnabled)
                SafeCall("effects", effects.ApplyScene);
        }

        public void ApplyParticlesNow()
        {
            SafeCall("particle globals", particles.ApplyGlobal);
            if (sceneScanningEnabled)
                SafeCall("particles", particles.ApplyScene);
        }

        public void ApplyWorldNow()
        {
            if (sceneScanningEnabled)
                SafeCall("world", world.ApplyScene);
        }

        public void ApplySpatialNow()
        {
            if (sceneScanningEnabled)
                SafeCall("spatial manager", spatial.ApplySettingsNow);
        }

        public void ApplyFx2DNow()
        {
            if (sceneScanningEnabled)
                SafeCall("2D FX", fx2D.ApplyScene);
        }

        public void ApplyRender2DNow()
        {
            if (sceneScanningEnabled)
                SafeCall("2D render", render2D.ApplyScene);
        }

        public void ApplyFutileAtlasNow()
        {
            SafeCall("Futile atlas graphics", futileAtlases.ApplyNow);
        }

        // Menu-only probe so the 2D page can hide options with nothing to act on.
        public void Detect2DScene()
        {
            if (!sceneScanningEnabled)
                return;
            SafeCall("2D FX detect", fx2D.Detect);
            SafeCall("2D render detect", render2D.Detect);
        }

        // Explicit, read-only 2D discovery. This must not call ApplyScene:
        // optimizations may be off and manual scans must never change the game.
        public void Scan2DSceneNow()
        {
            SafeCall("2D FX manual scan", fx2D.ScanNow);
            SafeCall("2D render manual scan", render2D.ScanNow);
        }

        public void RestoreAll()
        {
            sceneScanningEnabled = false;

            // Hooks and spatial state first, then scene/global values in reverse dependency order.
            SafeCall("CPU hook restore", cpu.Dispose);
            SafeCall("spatial manager restore", spatial.Restore);
            SafeCall("2D FX restore", fx2D.RestoreAll);
            SafeCall("2D render restore", render2D.RestoreAll);
            SafeCall("Futile atlas restore", futileAtlases.Restore);
            SafeCall("camera live hook restore", cameras.DisableLiveHook);
            SafeCall("world restore", world.Restore);
            SafeCall("particles restore", particles.Restore);
            SafeCall("effects restore", effects.Restore);
            SafeCall("pipeline restore", pipeline.Restore);
            SafeCall("camera restore", cameras.Restore);
            SafeCall("lighting restore", lighting.Restore);
            SafeCall("quality restore", quality.Restore);
            SafeCall("performance restore", performance.Restore);
        }

        private void ApplyGlobals()
        {
            SafeCall("performance", performance.Apply);
            SafeCall("quality", quality.Apply);
            SafeCall("effects globals", effects.ApplyGlobal);
            SafeCall("particle globals", particles.ApplyGlobal);
        }

        private void ApplySceneModule(int moduleIndex)
        {
            switch (moduleIndex)
            {
                case 0: SafeCall("lighting", lighting.ApplyScene); break;
                case 1: SafeCall("cameras", cameras.ApplyScene); break;
                case 2: SafeCall("pipeline", pipeline.ApplyScene); break;
                case 3: SafeCall("effects", effects.ApplyScene); break;
                case 4: SafeCall("particles", particles.ApplyScene); break;
                case 5: SafeCall("world", world.ApplyScene); break;
                case 6: SafeCall("spatial manager", spatial.ApplyScene); break;
                default: SafeCall("2D FX", fx2D.ApplyScene); break;
            }
        }

        private void SafeCall(string name, Action action)
        {
            try
            {
                action();
                if (failingModules.Count > 0 && failingModules.Remove(name))
                    log.ClearWarning("module:" + name);
            }
            catch (Exception ex)
            {
                if (failingModules.Add(name))
                    log.WarningOnce("module:" + name, "OptiBep " + name + " module failed: " + ex.Message);
            }
        }

        // Poll through the version-compatible scene reader without delegate interop.
        private bool DetectSceneChange()
        {
            float now = Time.unscaledTime;
            if (now < nextSceneCheck) return false;
            nextSceneCheck = now + 0.25f;
            SceneSnapshot scene;
            if (!SceneAccess.TryGetActive(out scene)) return false;

            if (lastSceneIdentity == null)
            {
                lastSceneIdentity = scene.Identity;
                lastSceneCount = scene.Count;
                return false;
            }

            if (scene.Identity.Equals(lastSceneIdentity) && scene.Count == lastSceneCount)
                return false;

            lastSceneIdentity = scene.Identity;
            lastSceneCount = scene.Count;
            return true;
        }
    }
}
