using BepInEx.Logging;

namespace OptiBep
{
    /// <summary>
    /// Compatibility facade retained for the current UI/public surface.
    /// Scheduling and module ownership moved to Core/OptimizationManager in 2.0.0.
    /// </summary>
    public sealed class HardcoreOptimizer
    {
        private readonly OptimizationManager manager;

        public HardcoreOptimizer(OptiSettings settings, ManualLogSource logger)
            : this(new OptimizationManager(settings, logger, RuntimeCapabilities.Detect()))
        {
        }

        internal HardcoreOptimizer(OptimizationManager manager)
        {
            this.manager = manager;
        }

        public string RenderScaleBackend { get { return manager.RenderScaleBackend; } }
        public string CameraStatus { get { return manager.CameraStatus; } }
        public string DistanceCullingStatus { get { return manager.DistanceCullingStatus; } }
        public string AnimationStatus { get { return manager.AnimationStatus; } }
        public string CpuStatus { get { return manager.CpuStatus; } }
        public string CapabilityStatus { get { return manager.CapabilityStatus; } }
        public string Fx2DStatus { get { return manager.Fx2DStatus; } }
        public string Render2DStatus { get { return manager.Render2DStatus; } }
        public string FutileAtlasStatus { get { return manager.FutileAtlasStatus; } }
        internal Fx2DOptimizer Fx2D { get { return manager.Fx2D; } }
        internal Render2DOptimizer Render2D { get { return manager.Render2D; } }

        public bool TryGetParticleRaycastBudget(out int value)
        {
            return manager.TryGetParticleRaycastBudget(out value);
        }

        public void InitializeRuntimeHooks() { manager.InitializeRuntimeHooks(); }
        public void EnableSceneScanning() { manager.EnableSceneScanning(); }
        public void Update() { manager.Update(); }
        public void ApplyFast() { manager.ApplyFast(); }
        public void ApplyFullRefresh() { manager.ApplyFullRefresh(); }
        public void ApplyLightingNow() { manager.ApplyLightingNow(); }
        public void ApplyCameraNow() { manager.ApplyCameraNow(); }
        public void ApplyPipelineNow() { manager.ApplyPipelineNow(); }
        public void ApplyEffectsNow() { manager.ApplyEffectsNow(); }
        public void ApplyParticlesNow() { manager.ApplyParticlesNow(); }
        public void ApplyWorldNow() { manager.ApplyWorldNow(); }
        public void ApplyAnimationNow() { manager.ApplySpatialNow(); }
        public void ApplyDistanceCullingNow() { manager.ApplySpatialNow(); }
        public void ApplySpatialNow() { manager.ApplySpatialNow(); }
        public void ApplyFx2DNow() { manager.ApplyFx2DNow(); }
        public void ApplyRender2DNow() { manager.ApplyRender2DNow(); }
        public void ApplyFutileAtlasNow() { manager.ApplyFutileAtlasNow(); }
        public void Detect2DScene() { manager.Detect2DScene(); }
        public void Scan2DSceneNow() { manager.Scan2DSceneNow(); }
        public void RestoreAll() { manager.RestoreAll(); }
    }
}
