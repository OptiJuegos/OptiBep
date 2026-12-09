using System;

namespace UnityEngine
{
    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a)
        { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white { get { return new Color(1, 1, 1, 1); } }
    }
    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float w, float h)
        { this.x = x; this.y = y; width = w; height = h; }
    }
    public enum FontStyle { Normal, Bold }
    public enum TextAnchor { MiddleLeft, MiddleCenter }
    public enum HideFlags { HideAndDontSave }
    public enum TextureFormat { RGBA32 }
    public enum TextureWrapMode { Repeat, Clamp }
    public enum FilterMode { Point, Bilinear, Trilinear }
    public class Object
    {
        public bool Destroyed;
        public static void Destroy(Object value) { value.Destroyed = true; }
    }
    public class Texture2D : Object
    {
        public static readonly Texture2D whiteTexture = new Texture2D(1, 1);
        public static Exception ShortConstructorFailure;
        public static int ShortConstructorAttempts, ExplicitConstructorAttempts;
        public HideFlags hideFlags;
        public readonly int width, height;
        public readonly int mipmapCount;
        public TextureWrapMode wrapMode;
        public FilterMode filterMode = FilterMode.Bilinear;
        public bool UpdateMipmapsOnApply;
        private readonly Color[,] pixels;
        public Texture2D(int width, int height) : this(width, height, true)
        {
            ShortConstructorAttempts++;
            if (ShortConstructorFailure != null) throw ShortConstructorFailure;
        }
        public Texture2D(int width, int height, TextureFormat format, bool mipChain) : this(width, height, mipChain)
        { ExplicitConstructorAttempts++; }
        private Texture2D(int width, int height, bool mipChain)
        {
            this.width = width; this.height = height; pixels = new Color[width, height];
            mipmapCount = mipChain ? 1 + (int)Math.Log(Math.Max(width, height), 2) : 1;
        }
        public void SetPixel(int x, int y, Color color) { pixels[x, y] = color; }
        public Color GetPixel(int x, int y) { return pixels[x, y]; }
        public void Apply() { Apply(true, false); }
        public void Apply(bool updateMipmaps, bool makeNoLongerReadable) { UpdateMipmapsOnApply = updateMipmaps; }
    }
    public class RectOffset
    {
        public int left, right, top, bottom;
        public RectOffset() { }
        public RectOffset(int left, int right, int top, int bottom)
        { this.left = left; this.right = right; this.top = top; this.bottom = bottom; }
    }
    public class GUIStyleState
    {
        public static Exception BackgroundFailure;
        public static int BackgroundAttempts;
        private Texture2D texture;
        public Color textColor;
        public GUIStyleState(Texture2D texture) { this.texture = texture; }
        public GUIStyleState(GUIStyleState other)
        { texture = other.texture; textColor = other.textColor; }
        public Texture2D background
        {
            get { return texture; }
            set
            {
                BackgroundAttempts++;
                if (BackgroundFailure != null) throw BackgroundFailure;
                texture = value;
            }
        }
    }
    public class GUIStyle
    {
        public static readonly GUIStyle none = new GUIStyle();
        public static Exception CopyConstructorFailure;
        public static int CopyConstructorAttempts;
        public GUIStyleState normal, hover, active, focused;
        public RectOffset padding = new RectOffset(), margin = new RectOffset(), border = new RectOffset();
        public int fontSize;
        public FontStyle fontStyle;
        public TextAnchor alignment;
        public bool wordWrap;
        public float fixedHeight, fixedWidth;
        public GUIStyle() : this((Texture2D)null) { }
        public GUIStyle(Texture2D background)
        {
            normal = new GUIStyleState(background);
            hover = new GUIStyleState(background);
            active = new GUIStyleState(background);
            focused = new GUIStyleState(background);
        }
        public GUIStyle(GUIStyle other)
        {
            CopyConstructorAttempts++;
            if (CopyConstructorFailure != null) throw CopyConstructorFailure;
            normal = new GUIStyleState(other.normal);
            hover = new GUIStyleState(other.hover);
            active = new GUIStyleState(other.active);
            focused = new GUIStyleState(other.focused);
            padding.left = other.padding.left; padding.right = other.padding.right;
            padding.top = other.padding.top; padding.bottom = other.padding.bottom;
            margin.left = other.margin.left; margin.right = other.margin.right;
            margin.top = other.margin.top; margin.bottom = other.margin.bottom;
            border.left = other.border.left; border.right = other.border.right;
            border.top = other.border.top; border.bottom = other.border.bottom;
            fontSize = other.fontSize; fontStyle = other.fontStyle;
            alignment = other.alignment; wordWrap = other.wordWrap;
            fixedHeight = other.fixedHeight; fixedWidth = other.fixedWidth;
        }
    }
    public class GUISkin
    {
        public GUIStyle label = new GUIStyle(new Texture2D(2, 2));
        public GUIStyle box = new GUIStyle(new Texture2D(2, 2));
        public GUIStyle button = new GUIStyle(new Texture2D(2, 2));
        public GUIStyle textField = new GUIStyle(new Texture2D(2, 2));
        public GUIStyle textArea = new GUIStyle(new Texture2D(2, 2));
        public GUIStyle horizontalSlider = new GUIStyle(new Texture2D(2, 2));
        public GUIStyle horizontalSliderThumb = new GUIStyle(new Texture2D(2, 2));
    }
    public static partial class GUI
    {
        public static GUISkin skin = new GUISkin();
        public static Color color;
        public static Exception DrawTextureFailure;
        public static Texture2D LastDrawnTexture;
        public static int DrawTextureAttempts, Boxes, Labels;
        public static string LastLabel;
        public static void DrawTexture(Rect rect, Texture2D texture)
        {
            DrawTextureAttempts++;
            if (DrawTextureFailure != null) throw DrawTextureFailure;
            LastDrawnTexture = texture;
        }
        public static void Box(Rect rect, string text, GUIStyle style) { Boxes++; }
        public static void Label(Rect rect, string text, GUIStyle style) { Labels++; LastLabel = text; }
        public static bool FailNativeSlider;
        public static int NativeSliderAttempts;
        public static float HorizontalSlider(Rect rect, float value, float left, float right, GUIStyle slider, GUIStyle thumb)
        {
            NativeSliderAttempts++;
            if (FailNativeSlider) throw new NotSupportedException("Method unstripping failed: GUI.Slider");
            return value;
        }
        public static bool FailNativeText;
        public static int NativeTextCalls;
        public static string TextField(Rect rect, string value, GUIStyle style)
        {
            NativeTextCalls++;
            if (FailNativeText) throw new NotSupportedException("Method unstripping failed: GUIStateObjects.GetStateObject");
            return value;
        }
        public static string TextArea(Rect rect, string value, GUIStyle style)
        {
            NativeTextCalls++;
            if (FailNativeText) throw new NotSupportedException("Method unstripping failed: GUIStateObjects.GetStateObject");
            return value;
        }
    }
    public static class Screen { public static int width = 1280, height = 720; }
}
