using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OptiBep.Tests
{
    public static class SceneCompatibilityTests
    {
        public static void Run()
        {
            OptimizationManager manager = new OptimizationManager(new OptiSettings(), new BepInEx.Logging.ManualLogSource(), null);
            manager.EnableSceneScanning();
            SceneManager.sceneCount = 1;
            manager.Update();
            SceneManager.Active = new Scene(2);
            Time.unscaledTime = 1;
            manager.Update();
            Require(SpatialOptimizationManager.SceneChanges == 1,
                "A missing/incompatible int Scene.handle getter must not disable scene change detection.");
            SceneManager.Active = new Scene(new SceneHandle { Value = 5000000000L });
            Time.unscaledTime = 2;
            manager.Update();
            Require(SpatialOptimizationManager.SceneChanges == 2,
                "Unity 6 struct scene handles must retain their identity without narrowing to int.");
            SceneManager.Active = new Scene(new SceneHandle { Value = 5000000000L });
            Time.unscaledTime = 3;
            manager.Update();
            Require(SpatialOptimizationManager.SceneChanges == 2,
                "New boxes containing the same native handle must not report a scene change every frame.");
            SceneManager.sceneCount = 2;
            Time.unscaledTime = 4;
            manager.Update();
            Require(SpatialOptimizationManager.SceneChanges == 3, "Additive scene count changes must still be detected.");
            SceneManager.Unavailable = true;
            Time.unscaledTime = 8;
            manager.Update();
            Require(PerformanceOptimizer.Applied >= 3,
                "An unavailable scene API must not interrupt recurring global optimizations.");
            manager.RestoreAll();
            Console.WriteLine("PASS: missing getter, Unity 6 struct handles, stable identity, additive scenes and continued global scheduling.");
        }
        private static void Require(bool value, string message)
        { if (!value) throw new Exception("FAIL: " + message); }
    }
}
