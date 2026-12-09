using System;
using System.Reflection;
using UnityEngine;

namespace OptiBep
{
    internal sealed class RuntimeCapabilities
    {
        public string UnityVersion { get; private set; }
        public string RenderPipeline { get; private set; }
        public bool HasRendererForceRenderingOff { get; private set; }
        public bool HasAnimatorKeepStateOnDisable { get; private set; }
        public bool HasGarbageCollectorApi { get; private set; }
        public bool HasIncrementalGarbageCollectionApi { get; private set; }

        private RuntimeCapabilities()
        {
        }

        public static RuntimeCapabilities Detect()
        {
            RuntimeCapabilities result = new RuntimeCapabilities();
            result.UnityVersion = SafeUnityVersion();
            result.RenderPipeline = DetectRenderPipeline();

            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            result.HasRendererForceRenderingOff = typeof(Renderer).GetProperty("forceRenderingOff", flags) != null;
            result.HasAnimatorKeepStateOnDisable =
                typeof(Animator).GetProperty("keepAnimatorControllerStateOnDisable", flags) != null ||
                typeof(Animator).GetProperty("keepAnimatorStateOnDisable", flags) != null;

            Type gcType = ReflectionUtil.FindType("UnityEngine.Scripting.GarbageCollector");
            result.HasGarbageCollectorApi = gcType != null;
            result.HasIncrementalGarbageCollectionApi =
                gcType != null &&
                (gcType.GetMethod("CollectIncremental", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) != null ||
                 gcType.GetProperty("incrementalTimeSliceNanoseconds", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) != null);

            return result;
        }

        public string Summary
        {
            get
            {
#if BEPINEX6_MONO
                const string backend = "Mono / BepInEx 6";
#else
                const string backend = "Mono / BepInEx 5";
#endif
                return backend + " | Unity " + UnityVersion +
                       " | pipeline " + RenderPipeline +
                       " | renderer force-off " + (HasRendererForceRenderingOff ? "yes" : "fallback") +
                       " | GC API " + (HasGarbageCollectorApi ? "yes" : "legacy");
            }
        }

        private static string SafeUnityVersion()
        {
            try
            {
                return Application.unityVersion;
            }
            catch
            {
                return "unknown";
            }
        }

        private static string DetectRenderPipeline()
        {
            Type graphicsSettings = ReflectionUtil.FindType("UnityEngine.Rendering.GraphicsSettings");
            if (graphicsSettings == null)
                return "Built-in/unknown";

            object pipeline = ReflectionUtil.GetStaticMember(graphicsSettings, "currentRenderPipeline");
            if (pipeline == null)
                pipeline = ReflectionUtil.GetStaticMember(graphicsSettings, "renderPipelineAsset");

            if (pipeline == null)
                return "Built-in";

            try
            {
                return pipeline.GetType().Name;
            }
            catch
            {
                return "SRP";
            }
        }
    }
}
