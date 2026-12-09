using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityEngine
{
    public class Object
    {
        public string name = "";
        public static readonly List<Object> Scene = new List<Object>();
        public static T[] FindObjectsOfType<T>() where T : Object
        {
            List<T> found = new List<T>();
            foreach (Object item in Scene) { T match = item as T; if (match != null) found.Add(match); }
            return found.ToArray();
        }
    }
    public class GameObject : Object { public bool activeInHierarchy = true; }
    public class Component : Object
    {
        public GameObject gameObject = new GameObject();
        public string tag = "Untagged";
        public bool CompareTag(string value) { return tag == value; }
    }
    public class Behaviour : Component { public bool enabled = true; }
    public class MonoBehaviour : Behaviour { }
    public class Camera : Behaviour
    {
        public static Camera main;
        public RenderTexture targetTexture;
        public float depth;
        public readonly List<MonoBehaviour> Components = new List<MonoBehaviour>();
        public void GetComponents<T>(List<T> results) where T : Component
        {
            results.Clear();
            foreach (MonoBehaviour item in Components) { T match = item as T; if (match != null) results.Add(match); }
        }
    }
    public class RenderTexture : Object
    {
        public int width, height;
        public int Recreated;
        public Rendering.TextureDimension dimension = Rendering.TextureDimension.Tex2D;
        public RenderTexture(int width, int height) { this.width = width; this.height = height; }
        public void Release() { }
        public bool Create() { Recreated++; return true; }
    }
    public static class Mathf
    {
        public static float Clamp(float v, float a, float b) { return Math.Max(a, Math.Min(v, b)); }
        public static int Clamp(int v, int a, int b) { return Math.Max(a, Math.Min(v, b)); }
    }
    public static class Time
    {
        public static float unscaledTime;
        public static int frameCount;
    }
}
namespace UnityEngine.Rendering
{
    public enum TextureDimension { Tex2D = 2, Cube = 4 }
}
namespace UnityStandardAssets.ImageEffects
{
    using UnityEngine;
    public class Bloom : MonoBehaviour
    {
        public float bloomIntensity = .5f;
        void OnRenderImage(RenderTexture source, RenderTexture destination) { }
    }
    public class FastNoise : MonoBehaviour
    {
        public float intensityMultiplier = .25f;
        void OnRenderImage(RenderTexture source, RenderTexture destination) { }
    }
    public class BloomOptimized : MonoBehaviour
    {
        public enum Resolution { Low = 0, High = 1 }
        public float intensity = .75f;
        public int blurIterations = 3;
        public Resolution resolution = Resolution.High;
        void OnRenderImage(RenderTexture source, RenderTexture destination) { }
    }
    public class ColorCorrectionCurves : MonoBehaviour
    {
        void OnRenderImage(RenderTexture source, RenderTexture destination) { }
    }
}
public class BrightnessEffect : UnityEngine.MonoBehaviour
{
    public float _Brightness = 1f;
    public float _Contrast = 1f;
    void OnRenderImage(UnityEngine.RenderTexture source, UnityEngine.RenderTexture destination) { }
}
public class LightBlur : UnityEngine.MonoBehaviour
{
    public int passGroupCount = 2;
    public int downsample = 0;
    void OnRenderImage(UnityEngine.RenderTexture source, UnityEngine.RenderTexture destination) { }
}
public class CameraController : UnityEngine.MonoBehaviour { public int iterations = 9; }
namespace BepInEx.Logging
{
    public class ManualLogSource
    {
        public int Warnings;
        public int Infos;
        public void LogWarning(string message) { Warnings++; }
        public void LogInfo(string message) { Infos++; }
    }
}
namespace OptiBep
{
    public class FakeEntry<T>
    {
        public T Value;
        public FakeEntry(T value) { Value = value; }
    }
    public class OptiSettings
    {
        public FakeEntry<bool> Enabled = new FakeEntry<bool>(true);
        public FakeEntry<bool> NoBloom = new FakeEntry<bool>(false);
        public FakeEntry<bool> Render2DEnabled = new FakeEntry<bool>(false);
        public FakeEntry<bool> Render2DDisableFilmGrain = new FakeEntry<bool>(false);
        public FakeEntry<bool> Render2DDisableLensEffects = new FakeEntry<bool>(false);
        public FakeEntry<bool> Render2DDisableBlurEffects = new FakeEntry<bool>(false);
        public FakeEntry<bool> Render2DDisableColorGrading = new FakeEntry<bool>(false);
        public FakeEntry<bool> Render2DSkipIdentityEffects = new FakeEntry<bool>(true);
        public FakeEntry<int> Render2DMaxEffectIterations = new FakeEntry<int>(0);
        public FakeEntry<bool> Render2DCheapEffectQuality = new FakeEntry<bool>(false);
        public FakeEntry<float> Render2DOffscreenCameraScale = new FakeEntry<float>(1f);
        public FakeEntry<int> Render2DOffscreenCameraInterval = new FakeEntry<int>(1);
    }
    internal static class LegacyRenderTextureBackend
    {
        public static bool IsOptiBepTarget(UnityEngine.RenderTexture texture)
        {
            return texture != null && texture.name == "OptiBep_LegacyRenderScale";
        }
    }
    internal static class EffectsOptimizer
    {
        internal static bool IsBloomType(string fullName)
        {
            return !string.IsNullOrEmpty(fullName) && fullName.EndsWith(".Bloom", StringComparison.Ordinal);
        }
    }
    internal static class Render2DInterop
    {
        // Simulates IL2CPP interop handing back a base wrapper whose derived proxy is a separate object.
        public static readonly Dictionary<UnityEngine.MonoBehaviour, object> Proxies =
            new Dictionary<UnityEngine.MonoBehaviour, object>();

        internal static List<UnityEngine.MonoBehaviour> GetBehaviours(UnityEngine.Camera camera)
        {
            return new List<UnityEngine.MonoBehaviour>(camera.Components);
        }

        internal static object ResolveTarget(UnityEngine.MonoBehaviour behaviour, out Type type)
        {
            object proxy;
            if (Proxies.TryGetValue(behaviour, out proxy))
            {
                type = proxy.GetType();
                return proxy;
            }
            type = behaviour.GetType();
            return behaviour;
        }
    }
    internal static class ReflectionUtil
    {
        public static object GetMember(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return field == null ? null : field.GetValue(target);
        }
        public static bool SetMember(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null) return false;
            field.SetValue(target, value);
            return true;
        }
    }
}
