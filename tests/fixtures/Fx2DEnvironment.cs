using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityEngine
{
    public class Object { public string name = ""; }
    public class Behaviour : Object { public bool enabled = true; }
    public class SpriteRenderer : Behaviour { }
    public enum FilterMode { Point, Bilinear, Trilinear }
    public class Texture : Object
    {
        public FilterMode filterMode = FilterMode.Trilinear;
        public int width;
        public int height;
        public string format = "RGBA32";
    }
    public class Material : Object { }
    public class MeshRenderer : Behaviour { }
    public class TrailRenderer : Behaviour { }
    public class LineRenderer : Behaviour { }
    public class SkinnedMeshRenderer : Behaviour { }
    public class Canvas : Behaviour { }
    public enum Culling { Automatic = 0, PauseAndCatchup = 1, Pause = 2 }
    public class MainModule
    {
        public bool loop = true;
        public Culling cullingMode = Culling.Automatic;
        public int maxParticles = 100;
    }
    public class OtherModule { public bool enabled; }
    public class EmissionModule { public float rateOverTimeMultiplier = 12f; }
    public class ParticleSystem : Object
    {
        public MainModule main = new MainModule();
        public OtherModule collision = new OtherModule();
        public OtherModule trigger = new OtherModule();
        public OtherModule subEmitters = new OtherModule();
        public OtherModule trails = new OtherModule { enabled = true };
        public EmissionModule emission = new EmissionModule();
    }
    public static class Mathf
    {
        public static float Clamp(float v, float a, float b) { return Math.Max(a, Math.Min(v, b)); }
        public static int Clamp(int v, int a, int b) { return Math.Max(a, Math.Min(v, b)); }
        public static int Max(int a, int b) { return Math.Max(a, b); }
        public static int RoundToInt(float a) { return (int)Math.Round(a); }
    }
    public static class Time
    {
        public static float unscaledTime;
        public static float unscaledDeltaTime;
    }
}
namespace UnityEngine.Rendering.Universal
{
    public enum LightType { Global, Point }
    public class Light2D : UnityEngine.Behaviour
    {
        public LightType lightType = LightType.Point;
        public float volumeIntensity = .7f;
        public float shadowIntensity = .8f;
    }
}
public class tk2dSprite : UnityEngine.Object { }
namespace UnityEngine.Tilemaps { public class TilemapRenderer : UnityEngine.Object { } }
namespace Spine.Unity
{
    public class SkeletonAnimation : UnityEngine.Object { public bool visible = true; }
    public class SkeletonGraphic : UnityEngine.Object { }
}
namespace DragonBones { public class UnityArmatureComponent : UnityEngine.Object { } }
namespace UnityEngine.U2D.Animation { public class SpriteSkin : UnityEngine.Object { } }
namespace UnityEngine.U2D { public class PixelPerfectCamera : UnityEngine.Object { } }
public class UISprite : UnityEngine.Object { }
public class UIPanel : UnityEngine.Object { }
// Rain World's render tree uses managed Futile nodes, not Unity components.
public class FNode { public bool touched; }
public class FContainer : FNode
{
    public List<FNode> children = new List<FNode>();
    public int GetChildCount() { return children.Count; }
    public FNode GetChildAt(int index) { return children[index]; }
}
public class FStage : FContainer { public FRenderer _renderer = new FRenderer(); }
public class FRenderer
{
    public List<FFacetRenderLayer> _allLayers = new List<FFacetRenderLayer>();
    public List<FFacetRenderLayer> _liveLayers = new List<FFacetRenderLayer>();
    public List<FFacetRenderLayer> _cachedLayers = new List<FFacetRenderLayer>();
}
public class FShader { public string name; }
public class FFacetRenderLayer
{
    public UnityEngine.Material _material;
    public FShader _shader;
    public FAtlas _atlas;
}
public class FSprite : FNode { }
public class FLabel : FNode { }
public class FParticleSystem : FNode { }
public class CosmeticSprite { }
public class Spark : CosmeticSprite { }
public class Dust : CosmeticSprite { }
public class Futile
{
    public static List<FStage> stages = new List<FStage>();
    public static FAtlasManager atlasManager = new FAtlasManager();
    public static int GetStageCount() { return stages.Count; }
    public static FStage GetStageAt(int index) { return stages[index]; }
}
public class FAtlasManager { public List<FAtlas> _atlases = new List<FAtlas>(); }
public class FAtlas
{
    public string _name;
    public UnityEngine.Texture _texture;
    public List<object> _elements = new List<object>();
}
public class RainWorld : UnityEngine.Object
{
    public ProcessManager processManager = new ProcessManager();
}
public class ProcessManager { public object currentMainLoop; }
public class RainWorldGame { public RoomCamera[] cameras = new RoomCamera[0]; }
public class RoomCamera
{
    public Room room;
    public List<SpriteLeaser> spriteLeasers = new List<SpriteLeaser>();
}
public class SpriteLeaser { public FSprite[] sprites; }
public class Room
{
    public List<object> drawableObjects = new List<object>();
    public List<object> lightSources = new List<object>();
    public List<object> cosmeticLightSources = new List<object>();
    public RoomSettings roomSettings = new RoomSettings();
}
public class RoomSettings { public List<object> effects = new List<object>(); }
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
    public enum Light2DQuality { Original, Low, DisableDecorative }
    public enum FutileAtlasFilter { Original, Point, Bilinear }
    public class OptiSettings
    {
        public FakeEntry<bool> Enabled = new FakeEntry<bool>(true);
        public FakeEntry<bool> Fx2DEnabled = new FakeEntry<bool>(false);
        public FakeEntry<float> Fx2DEmissionPercent = new FakeEntry<float>(100f);
        public FakeEntry<bool> Fx2DDisableTrails = new FakeEntry<bool>(false);
        public FakeEntry<bool> Fx2DOffscreenCulling = new FakeEntry<bool>(false);
        public FakeEntry<bool> Fx2DShortBursts = new FakeEntry<bool>(false);
        public FakeEntry<float> ParticlePercent = new FakeEntry<float>(100f);
        public FakeEntry<Light2DQuality> Fx2DLightQuality = new FakeEntry<Light2DQuality>(Light2DQuality.Original);
        public FakeEntry<bool> Fx2DAdaptive = new FakeEntry<bool>(false);
        public FakeEntry<int> Fx2DTargetFPS = new FakeEntry<int>(60);
        public FakeEntry<FutileAtlasFilter> FutileAtlasFiltering =
            new FakeEntry<FutileAtlasFilter>(FutileAtlasFilter.Original);
    }
    public static class ReflectionUtil
    {
        public static readonly List<UnityEngine.Object> Items = new List<UnityEngine.Object>();
        public static Type FindType(string name)
        {
            if (name == "tk2dSprite") return typeof(tk2dSprite);
            if (name == "UnityEngine.MeshRenderer") return typeof(UnityEngine.MeshRenderer);
            if (name == "UnityEngine.TrailRenderer") return typeof(UnityEngine.TrailRenderer);
            if (name == "UnityEngine.LineRenderer") return typeof(UnityEngine.LineRenderer);
            if (name == "UnityEngine.SkinnedMeshRenderer") return typeof(UnityEngine.SkinnedMeshRenderer);
            if (name == "UnityEngine.Tilemaps.TilemapRenderer") return typeof(UnityEngine.Tilemaps.TilemapRenderer);
            if (name == "UnityEngine.U2D.Animation.SpriteSkin") return typeof(UnityEngine.U2D.Animation.SpriteSkin);
            if (name == "UnityEngine.U2D.PixelPerfectCamera") return typeof(UnityEngine.U2D.PixelPerfectCamera);
            if (name == "Spine.Unity.SkeletonAnimation") return typeof(Spine.Unity.SkeletonAnimation);
            if (name == "Spine.Unity.SkeletonGraphic") return typeof(Spine.Unity.SkeletonGraphic);
            if (name == "DragonBones.UnityArmatureComponent") return typeof(DragonBones.UnityArmatureComponent);
            if (name == "UISprite") return typeof(UISprite);
            if (name == "UIPanel") return typeof(UIPanel);
            if (name == "Futile") return typeof(Futile);
            if (name == "FSprite") return typeof(FSprite);
            if (name == "FContainer") return typeof(FContainer);
            if (name == "FLabel") return typeof(FLabel);
            if (name == "FParticleSystem") return typeof(FParticleSystem);
            if (name == "CosmeticSprite") return typeof(CosmeticSprite);
            if (name == "RainWorld") return typeof(RainWorld);
            if (name == "UnityEngine.SpriteRenderer") return typeof(UnityEngine.SpriteRenderer);
            if (name == "UnityEngine.Canvas") return typeof(UnityEngine.Canvas);
            if (name == "UnityEngine.ParticleSystem") return typeof(UnityEngine.ParticleSystem);
            if (name == "UnityEngine.Rendering.Universal.Light2D")
                return typeof(UnityEngine.Rendering.Universal.Light2D);
            return null;
        }
        public static UnityEngine.Object[] FindObjects(Type type)
        {
            List<UnityEngine.Object> matches = new List<UnityEngine.Object>();
            foreach (UnityEngine.Object item in Items) if (type.IsInstanceOfType(item)) matches.Add(item);
            return matches.ToArray();
        }
        public static object GetMember(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name);
            return field == null ? null : field.GetValue(target);
        }
        public static bool SetMember(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name);
            if (field == null) return false;
            field.SetValue(target, value);
            return true;
        }
    }
}
