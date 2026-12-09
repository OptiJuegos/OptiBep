using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public class Object
    {
        public string name = "fixture";
        public static Object[] Scene = new Object[0];
        public static Object[] FindObjectsOfType(Type type)
        {
            List<Object> found = new List<Object>();
            foreach (Object item in Scene)
                if (type.IsInstanceOfType(item)) found.Add(item);
            return found.ToArray();
        }
    }
    public static class Screen { public static int width = 1920, height = 1080; }
    public static class Resources
    { public static Object[] FindObjectsOfTypeAll(Type type) { return Object.FindObjectsOfType(type); } }
    public static class Time { public static float unscaledTime; }
    public static class Mathf
    {
        public static float Clamp(float value, float min, float max)
        { return Math.Max(min, Math.Min(max, value)); }
        public static int RoundToInt(float value) { return (int)Math.Round(value); }
    }
    public class Camera : Object { public bool allowDynamicResolution; }
    public static class QualitySettings
    {
        public static int vSyncCount = 1;
        public static Object renderPipeline;
    }
    public static class Application { public static int targetFrameRate = 60; }
    public static class ScalableBufferManager
    {
        public static float widthScaleFactor = 1, heightScaleFactor = 1;
        public static void ResizeBuffers(float width, float height)
        { widthScaleFactor = width; heightScaleFactor = height; }
    }
}
namespace Il2CppInterop.Runtime
{
    // Only the native type conversion boundary is substituted; the IL2CPP
    // ReflectionUtil, state stores and resolution code remain under test.
    public static class Il2CppType
    { public static Type From(Type type) { return type; } }
}
namespace BepInEx.Logging
{
    public class ManualLogSource
    {
        public void LogInfo(object value) { }
        public void LogDebug(object value) { }
    }
}
namespace OptiBep
{
    public class Entry<T>
    {
        public T Value;
        public Entry(T value) { Value = value; }
    }
    public class OptiSettings
    {
        public Entry<bool> Enabled = new Entry<bool>(true);
        public Entry<bool> DisableVSync = new Entry<bool>(true);
        public Entry<bool> LegacyRenderTextureFallback = new Entry<bool>(true);
        public Entry<int> TargetFPS = new Entry<int>(-1);
        public Entry<float> RenderScale = new Entry<float>(0.5f);
        public Entry<InternalResolutionMethod> RenderScaleMethod = new Entry<InternalResolutionMethod>(InternalResolutionMethod.Automatic);
    }
    // No graphics device in this harness: model a generic backend declining
    // a game-owned camera target while testing selection and state restoration.
    internal class LegacyRenderTextureBackend
    {
        public LegacyRenderTextureBackend(BepInEx.Logging.ManualLogSource logger) { }
        public bool Active { get { return false; } }
        public string Status { get { return "Game owns targetTexture"; } }
        public bool TryApply(float scale) { return false; }
        public void Update() { }
        public void Restore() { }
    }
}
