using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }
    public struct Matrix4x4 { public static Matrix4x4 identity { get { return new Matrix4x4(); } } }
    public static class Mathf
    {
        public static float Clamp(float value, float min, float max) { return Math.Max(min, Math.Min(value, max)); }
        public static float Min(float a, float b) { return Math.Min(a, b); }
        public static float Max(float a, float b) { return Math.Max(a, b); }
    }
    public enum EventType { Layout, Repaint, Used, KeyDown, MouseDown, MouseDrag, MouseUp, ScrollWheel }
    public class Event
    {
        public static Event current = new Event();
        public EventType type;
        public char character;
        public int button;
        public Vector2 mousePosition, delta;
        public void Use() { type = EventType.Used; }
    }
    public static class Application { public static string unityVersion = "test"; }
    public static class Time { public static float realtimeSinceStartup; }
    public static partial class GUI
    {
        public static bool enabled = true;
        public static Color backgroundColor, contentColor;
        public static Matrix4x4 matrix;
        public static int depth;
        public static readonly Stack<Rect> Clips = new Stack<Rect>();
        public static bool TranslateMouseInGroups = true;
        public static string ClickButton;
        public static bool Button(Rect rect, string text, GUIStyle style)
        {
            GUILayout.FailAt("button");
            if (!enabled || ClickButton != text) return false;
            ClickButton = null;
            return true;
        }
        public static void BeginGroup(Rect rect)
        {
            GUILayout.FailAt("clip");
            Clips.Push(rect);
            if (TranslateMouseInGroups)
            {
                Event.current.mousePosition.x -= rect.x;
                Event.current.mousePosition.y -= rect.y;
            }
        }
        public static void EndGroup()
        {
            Rect rect = Clips.Pop();
            if (TranslateMouseInGroups)
            {
                Event.current.mousePosition.x += rect.x;
                Event.current.mousePosition.y += rect.y;
            }
        }
#if !MISSING_SCROLL
        public static Vector2 BeginScrollView(Rect rect, Vector2 position, Rect content, bool horizontal, bool vertical,
            GUIStyle horizontalStyle, GUIStyle verticalStyle, GUIStyle background)
        {
#if STRIPPED_SCROLL
            throw new NotSupportedException("Method unstripping failed");
#else
            return position;
#endif
        }
#endif
        public static void EndScrollView(bool handleWheel)
        {
#if STRIPPED_SCROLL_END
            throw new NotSupportedException("Method unstripping failed");
#endif
        }
    }
    public class GUILayoutOption { }
    public static class GUILayout
    {
        public static readonly Stack<string> Groups = new Stack<string>();
        public static string Failure;
        public static Exception AreaFailure;
        public static Exception VerticalFailure;
        public static int AreaAttempts;
        public static string ClickButton;
        public static void FailAt(string operation)
        { if (Failure == operation) throw new NotSupportedException("Method unstripping failed: " + operation); }
        private static void Begin(string kind)
        {
            FailAt(kind);
            if (kind == "vertical" && VerticalFailure != null) throw VerticalFailure;
            Groups.Push(kind);
        }
        private static void End(string kind)
        {
            if (Groups.Count == 0 || Groups.Pop() != kind)
                throw new Exception("Mismatched layout group: " + kind);
        }
        public static Rect LastArea;
        public static void BeginArea(Rect rect, GUIStyle style)
        {
            AreaAttempts++;
            if (AreaFailure != null) throw AreaFailure;
            if (Groups.Contains("area")) throw new Exception("Nested GUILayout areas are unsupported.");
            LastArea = rect; Begin("area"); GUI.BeginGroup(rect);
        }
        public static void EndArea() { End("area"); GUI.EndGroup(); }
        public static void BeginHorizontal(params GUILayoutOption[] options) { Begin("horizontal"); }
        public static void EndHorizontal() { End("horizontal"); }
        public static void BeginVertical(params GUILayoutOption[] options) { Begin("vertical"); }
        public static void BeginVertical(GUIStyle style, params GUILayoutOption[] options) { Begin("vertical"); }
        public static void EndVertical() { End("vertical"); }
        public static Vector2 BeginScrollView(Vector2 pos, bool a, bool b, params GUILayoutOption[] options)
        {
            Begin("scroll");
#if MISSING_SCROLL
            throw new MissingMethodException("GUI.BeginScrollView");
#else
            return GUI.BeginScrollView(new Rect(), pos, new Rect(), a, b, null, null, null);
#endif
        }
        public static void EndScrollView() { End("scroll"); GUI.EndScrollView(true); }
        public static void Label(string text, GUIStyle style) { FailAt("label"); }
        public static float HorizontalSlider(float value, float left, float right, GUIStyle slider, GUIStyle thumb)
        { return value; }
        public static string TextField(string value, GUIStyle style) { return value; }
        public static string TextArea(string value, GUIStyle style) { return value; }
        public static bool Button(string text, GUIStyle style, params GUILayoutOption[] options)
        {
            FailAt("button");
            if (!GUI.enabled || ClickButton != text) return false;
            ClickButton = null;
            return true;
        }
        public static void Space(float size) { FailAt("space"); }
        public static void FlexibleSpace() { }
        public static GUILayoutOption Width(float width) { FailAt("option"); return new GUILayoutOption(); }
        public static GUILayoutOption Height(float height) { FailAt("option"); return new GUILayoutOption(); }
        public static GUILayoutOption ExpandWidth(bool expand) { FailAt("option"); return new GUILayoutOption(); }
        public static GUILayoutOption ExpandHeight(bool expand) { FailAt("option"); return new GUILayoutOption(); }
    }
    public static class GUILayoutUtility
    {
        public static float LastWidth, LastHeight;
        public static int MarkerReservations;
        public static Rect ContentRect = new Rect(0, 0, 200, 1200);
        public static Rect GetLastRect()
        {
#if STRIPPED_LAST_RECT
            throw new NotSupportedException("Method unstripping failed");
#else
            return ContentRect;
#endif
        }
        public static Rect GetRect(float width, float height, GUIStyle style, params GUILayoutOption[] options)
        {
            LastWidth = width; LastHeight = height;
            // A zero-height marker after the controls sits at their lower edge.
            if (width == 0f && height == 0f)
            {
                MarkerReservations++;
                return new Rect(0f, ContentRect.y + ContentRect.height, 0f, 0f);
            }
            return new Rect(0, 0, width, height);
        }
    }
}
namespace BepInEx.Logging
{
    public class ManualLogSource
    {
        public int Errors, Warnings;
        public int Infos;
        public void LogDebug(string text) { }
        public void LogInfo(string text) { Infos++; }
        public void LogWarning(string text) { Warnings++; }
        public void LogError(string text) { Errors++; }
    }
}
namespace OptiBep
{
    public class FakeSetting<T>
    {
        public T Value;
        public FakeSetting(T value) { Value = value; }
    }
    public class OptiSettings
    {
        public DisplayController Display;
        public readonly FakeSetting<bool> ShowStartupHint = new FakeSetting<bool>(true);
        public readonly FakeSetting<bool> ShowFpsCounter = new FakeSetting<bool>(true);
        public readonly FakeSetting<float> StartupHintSeconds = new FakeSetting<float>(10f);
    }
    public class HardcoreOptimizer { }
    public class MenuInputGuard
    {
        public bool Captured;
        public void Capture() { Captured = true; }
        public void Release() { Captured = false; }
    }
    public class PresetManager
    {
        public string ActivePresetName = "test";
        public void ReloadCustomPresets() { }
    }
    public class Plugin
    {
        public static Plugin Instance;
        public FakeConfig Config = new FakeConfig();
    }
    public class FakeConfig { public void Save() { } }
    public class MenuContext
    {
        public readonly OptiSettings Settings;
        public readonly OptiTheme Theme;
        public MenuContext(OptiSettings s, HardcoreOptimizer o, PresetManager p,
            OptiTheme t, BepInEx.Logging.ManualLogSource l) { Settings = s; Theme = t; }
        public void BeginFrame() { }
        public void Commit() { }
    }
    public interface IMenuPage { string Label { get; } void Draw(MenuContext c); }
    public class HomePage : IMenuPage
    {
        public string Label { get { return "HOME"; } }
        public void Draw(MenuContext c) { UnityEngine.GUILayout.FailAt("page"); }
    }
    public class GraphicsPage : HomePage { }
    public class WorldPage : HomePage { }
    public class EffectsPage : HomePage { }
    public class Effects2DPage : HomePage { }
    public class CpuPage : HomePage { }
    public class AdvancedPage : HomePage { }
    public class PresetsPage : HomePage { }
}
