using System;

namespace UnityEngine
{
    public static class Time { public static float unscaledTime; }
}
namespace UnityEngine.SceneManagement
{
    public struct SceneHandle
    {
        public long Value;
        public override int GetHashCode() { return Value.GetHashCode(); }
        public override bool Equals(object other) { return other is SceneHandle && ((SceneHandle)other).Value == Value; }
    }
    public struct Scene
    {
        private object m_Handle;
        public string name { get { return "Same scene name"; } }
        public Scene(object identity) { m_Handle = identity; }
        // Models a getter incompatible with the old compiled int signature.
        public int handle { get { throw new MissingMethodException("Scene.get_handle"); } }
    }
    public static class SceneManager
    {
        public static Scene Active = new Scene(1);
        public static bool Unavailable;
        public static int sceneCount { get; set; }
        public static Scene GetActiveScene()
        {
            if (Unavailable) throw new NotSupportedException();
            return Active;
        }
    }
}
namespace BepInEx.Logging
{
    public class ManualLogSource
    {
        public void LogInfo(object text) { }
        public void LogDebug(object text) { }
        public void LogWarning(object text) { }
        public void LogError(object text) { }
    }
}
namespace OptiBep
{
    public class OptiSettings { }
    internal class RuntimeCapabilities
    {
        public static RuntimeCapabilities Detect() { return new RuntimeCapabilities(); }
        public string Summary { get { return "test"; } }
    }
    internal class TestModule
    {
        public void Apply() { }
        public void ApplyScene() { }
        public void ApplyGlobal() { }
        public void Restore() { }
        public void Update() { }
    }
    internal class PerformanceOptimizer : TestModule
    {
        public static int Applied;
        public PerformanceOptimizer(OptiSettings s, BepInEx.Logging.ManualLogSource l) { }
        public string RenderScaleBackend { get { return "fixture"; } }
        public new void Apply() { Applied++; }
    }
    internal class QualityOptimizer : TestModule
    { public QualityOptimizer(OptiSettings s, BepInEx.Logging.ManualLogSource l) { } }
    internal class LightingOptimizer : TestModule
    { public LightingOptimizer(OptiSettings s, BepInEx.Logging.ManualLogSource l) { } }
    internal class CameraOptimizer : TestModule
    {
        public CameraOptimizer(OptiSettings s, BepInEx.Logging.ManualLogSource l) { }
        public string Status { get { return "fixture"; } }
        public void EnableLiveHook() { }
        public void DisableLiveHook() { }
        public void UpdateLive() { }
    }
    internal class PipelineOptimizer : TestModule
    { public PipelineOptimizer(OptiSettings s, BepInEx.Logging.ManualLogSource l) { } }
    internal class EffectsOptimizer : TestModule
    { public EffectsOptimizer(OptiSettings s, BepInEx.Logging.ManualLogSource l) { } }
    internal class ParticleOptimizer : TestModule
    {
        public ParticleOptimizer(OptiSettings s, BepInEx.Logging.ManualLogSource l) { }
        public bool TryGetReferenceRaycastBudget(out int result) { result = 0; return false; }
    }
    internal class WorldOptimizer : TestModule
    { public WorldOptimizer(OptiSettings s, BepInEx.Logging.ManualLogSource l) { } }
    internal class SpatialOptimizationManager : TestModule
    {
        public static int SceneChanges;
        public SpatialOptimizationManager(OptiSettings s, BepInEx.Logging.ManualLogSource l) { }
        public string RendererStatus { get { return "fixture"; } }
        public string AnimationStatus { get { return "fixture"; } }
        public void EnableSceneScanning() { }
        public void NotifySceneChanged() { SceneChanges++; }
        public void ApplySettingsNow() { }
    }
    internal class CpuStutterOptimizer : TestModule
    {
        public CpuStutterOptimizer(OptiSettings s, BepInEx.Logging.ManualLogSource l) { }
        public string Status { get { return "fixture"; } }
        public void Initialize() { }
        public void Dispose() { }
    }
}
