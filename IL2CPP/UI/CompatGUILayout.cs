using System;
using System.Collections.Generic;
using UnityEngine;

namespace OptiBep
{
    // Rect-based layout for IL2CPP games whose GUILayoutUtility cannot create groups.
    internal static class CompatGUILayout
    {
        internal static bool ManualMode { get; private set; }
        private sealed class Flow
        {
            internal float Width, X, Y, LineHeight, BaseX, BaseY;
            internal bool Horizontal;
        }
        private static readonly Stack<Flow> groups = new Stack<Flow>();
        private static Vector2 frameMousePosition;
        private static bool hasFrameMousePosition;
        private static NativeMenuMouse nativeMouse;
        private static NativeMenuKeyboard nativeKeyboard;
        private static bool manualSliderDragging;
        private static Rect manualSliderRect;
        private static string focusedTextId;
        private static int caret;
        internal static bool TextFocused { get { return focusedTextId != null; } }
        internal static void ClearTextFocus() { focusedTextId = null; caret = 0; }
        internal static void CaptureKeyboard(NativeMenuKeyboard keyboard) { nativeKeyboard = keyboard; }
        internal static void Activate() { ManualMode = true; groups.Clear(); }
        internal static void CaptureFrameMouse(Event current, NativeMenuMouse mouse)
        {
            nativeMouse = mouse;
            hasFrameMousePosition = current != null;
            if (current != null) frameMousePosition = current.mousePosition;
        }
        internal static void BeginArea(float width) { groups.Push(new Flow { Width = Mathf.Max(1f, width) }); }
        internal static void EndArea() { groups.Pop(); }
        internal static float ContentHeight
        {
            get { return groups.Count == 0 ? 0f : groups.Peek().Y + groups.Peek().LineHeight; }
        }
        internal static void Space(float pixels, bool horizontal)
        {
            if (!ManualMode || groups.Count == 0) return;
            Flow f = groups.Peek();
            if (horizontal && f.Horizontal) f.X += pixels;
            if (!horizontal && !f.Horizontal) f.Y += pixels;
        }
        private static Rect Next(float height, float preferredWidth)
        {
            Flow f = groups.Peek();
            float width = f.Horizontal ? Mathf.Min(Mathf.Max(36f, preferredWidth),
                Mathf.Max(36f, f.Width - f.X)) : f.Width;
            Rect result = new Rect(f.BaseX + (f.Horizontal ? f.X : 0f), f.BaseY + f.Y, width, height);
            if (f.Horizontal) { f.X += width + 4f; f.LineHeight = Mathf.Max(f.LineHeight, height); }
            else f.Y += height + 4f;
            return result;
        }
        private static void Begin(bool horizontal)
        {
            if (groups.Count == 0) throw new InvalidOperationException("Missing manual GUI area.");
            Flow parent = groups.Peek();
            groups.Push(new Flow { Width = Mathf.Max(1f, parent.Width - (parent.Horizontal ? parent.X : 0f)),
                BaseX = parent.BaseX + (parent.Horizontal ? parent.X : 0f),
                BaseY = parent.BaseY + parent.Y, Horizontal = horizontal });
        }
        private static void End()
        {
            Flow child = groups.Pop();
            Flow parent = groups.Peek();
            float height = child.Y + child.LineHeight;
            if (parent.Horizontal) { parent.X += (child.Horizontal ? child.X : child.Width) + 4f;
                parent.LineHeight = Mathf.Max(parent.LineHeight, height); }
            else parent.Y += height + 4f;
        }
        public static void BeginHorizontal(params GUILayoutOption[] options)
        {
            if (ManualMode) Begin(true); else UnityEngine.GUILayout.BeginHorizontal(options);
        }
        public static void EndHorizontal()
        {
            if (ManualMode) End(); else UnityEngine.GUILayout.EndHorizontal();
        }
        internal static void BeginVertical(GUIStyle style)
        {
            if (ManualMode) Begin(false); else UnityEngine.GUILayout.BeginVertical(style);
        }
        internal static void EndVertical()
        {
            if (ManualMode) End(); else UnityEngine.GUILayout.EndVertical();
        }
        public static void Label(string text, GUIStyle style)
        {
            if (!ManualMode) { UnityEngine.GUILayout.Label(text, style); return; }
            float width = groups.Peek().Width;
            float height = style.fixedHeight > 0f ? style.fixedHeight :
                style.wordWrap ? Mathf.Max(22f, (float)Math.Ceiling((text ?? "").Length /
                    Mathf.Max(1f, (width - 12f) / 7f)) * 18f + 6f) : 23f;
            GUI.Label(Next(height, width), text, style);
        }
        public static bool Button(string text, GUIStyle style, params GUILayoutOption[] options)
        {
            if (!ManualMode) return UnityEngine.GUILayout.Button(text, style, options);
            Rect rect = Next(style.fixedHeight > 0f ? style.fixedHeight : 30f,
                (text ?? "").Length * 7f + 24f);
            return Button(rect, text, style);
        }

        internal static bool Button(Rect rect, string text, GUIStyle style)
        {
            if (!ManualMode) return GUI.Button(rect, text, style);
            Event current = Event.current;
            Rect screenRect = GuiLayout.ToScreenRect(rect);
            bool nativePressed = GUI.enabled && ManualMode && nativeMouse != null &&
                current != null && current.type == EventType.Repaint &&
                nativeMouse.TryPress(screenRect);
            // Use exactly one input source per physical press. In games that
            // provide Win32 input and IMGUI events together, MouseDown/MouseUp
            // may arrive after Repaint already handled the native press.
            bool eventPressed = GUI.enabled && ManualMode &&
                (nativeMouse == null || !nativeMouse.Available) &&
                current != null && current.type == EventType.MouseDown &&
                current.button == 0 &&
                (hasFrameMousePosition
                    ? Contains(screenRect, frameMousePosition) &&
                        GuiLayout.MouseWithinClips(frameMousePosition)
                    : Contains(rect, current.mousePosition));
            if (eventPressed)
                current.Use();
            if (eventPressed && nativeMouse != null)
                nativeMouse.CancelPress();
            if (nativePressed || eventPressed) ClearTextFocus();
            // GUI.Button has its own MouseUp/control-ID activation and can
            // toggle an option for a second time after our manual click.
            // GUI.Box draws the same style without registering a control.
            GUI.Box(rect, text, style);
            return nativePressed || eventPressed;
        }

        private static bool Contains(Rect rect, Vector2 point)
        {
            return point.x >= rect.x && point.x < rect.x + rect.width &&
                point.y >= rect.y && point.y < rect.y + rect.height;
        }
        public static float HorizontalSlider(float value, float left, float right, GUIStyle slider, GUIStyle thumb)
        {
            if (!ManualMode) return UnityEngine.GUILayout.HorizontalSlider(value, left, right, slider, thumb);
            Rect rect = Next(24f, groups.Peek().Width);
            Rect screenRect = GuiLayout.ToScreenRect(rect);
            Event current = Event.current;
            float newValue = value;
            // Never call GUI.HorizontalSlider in manual mode: stripped IL2CPP
            // builds may expose its wrapper but not the internal GUI.Slider.
            float nativeValue;
            if (GUI.enabled && nativeMouse != null && current != null &&
                current.type == EventType.Repaint &&
                nativeMouse.TrySlider(screenRect, left, right, out nativeValue))
                newValue = nativeValue;

            if (current != null)
            {
                if (current.type == EventType.MouseUp && current.button == 0)
                    manualSliderDragging = false;
                else if (GUI.enabled && current.button == 0)
                {
                    if (current.type == EventType.MouseDown &&
                        Contains(screenRect, frameMousePosition) &&
                        GuiLayout.MouseWithinClips(frameMousePosition))
                    {
                        manualSliderDragging = true;
                        manualSliderRect = screenRect;
                    }
                    if (manualSliderDragging && SameRect(manualSliderRect, screenRect) &&
                        (current.type == EventType.MouseDown || current.type == EventType.MouseDrag))
                    {
                        newValue = ValueAtX(frameMousePosition.x, screenRect, left, right);
                        current.Use();
                        if (nativeMouse != null) nativeMouse.CancelPress();
                    }
                }
            }

            // Draw the track and thumb with the widely supported GUI.Box API.
            float range = right - left;
            float fraction = Math.Abs(range) < 0.000001f ? 0f :
                Mathf.Clamp((newValue - left) / range, 0f, 1f);
            float trackHeight = slider.fixedHeight > 0f ? slider.fixedHeight : 10f;
            float thumbWidth = thumb.fixedWidth > 0f ? thumb.fixedWidth : 12f;
            float thumbHeight = thumb.fixedHeight > 0f ? thumb.fixedHeight : 18f;
            trackHeight = Mathf.Min(rect.height, trackHeight);
            thumbHeight = Mathf.Min(rect.height, thumbHeight);
            thumbWidth = Mathf.Min(rect.width, thumbWidth);
            GUI.Box(new Rect(rect.x, rect.y + (rect.height - trackHeight) * 0.5f,
                rect.width, trackHeight), string.Empty, slider);
            GUI.Box(new Rect(rect.x + fraction * (rect.width - thumbWidth),
                rect.y + (rect.height - thumbHeight) * 0.5f,
                thumbWidth, thumbHeight), string.Empty, thumb);
            return newValue;
        }

        private static bool SameRect(Rect a, Rect b)
        {
            return a.x == b.x && a.y == b.y && a.width == b.width && a.height == b.height;
        }

        private static float ValueAtX(float x, Rect screenRect, float left, float right)
        {
            return left + (right - left) *
                Mathf.Clamp((x - screenRect.x) / Mathf.Max(1f, screenRect.width), 0f, 1f);
        }
        public static string TextField(string text, GUIStyle style)
        {
            return TextField("default-field", text, style);
        }
        internal static string TextField(string id, string text, GUIStyle style)
        {
            if (!ManualMode) return UnityEngine.GUILayout.TextField(text, style);
            return ManualText(id, text, style, false, 64);
        }
        public static string TextArea(string text, GUIStyle style)
        {
            return TextArea("default-area", text, style);
        }
        internal static string TextArea(string id, string text, GUIStyle style)
        {
            if (!ManualMode) return UnityEngine.GUILayout.TextArea(text, style);
            return ManualText(id, text, style, true, 200);
        }
        private static string ManualText(string id, string value, GUIStyle style, bool multiline, int maxLength)
        {
            if (value == null) value = string.Empty;
            Rect rect = Next(style.fixedHeight > 0f ? style.fixedHeight : (multiline ? 58f : 28f),
                groups.Peek().Width);
            Rect screenRect = GuiLayout.ToScreenRect(rect);
            Event current = Event.current;
            bool nativeFocus = GUI.enabled && nativeMouse != null &&
                current != null && current.type == EventType.Repaint &&
                nativeMouse.TryPress(screenRect);
            bool eventFocus = GUI.enabled && (nativeMouse == null || !nativeMouse.Available) &&
                current != null && current.type == EventType.MouseDown && current.button == 0 &&
                Contains(screenRect, frameMousePosition) &&
                GuiLayout.MouseWithinClips(frameMousePosition);
            if (nativeFocus || eventFocus)
            {
                focusedTextId = id;
                caret = value.Length;
                if (eventFocus) current.Use();
            }
            if (focusedTextId == id)
            {
                caret = Math.Max(0, Math.Min(caret, value.Length));
                if (current != null && current.type == EventType.Repaint && nativeKeyboard != null)
                {
                    NativeMenuKeyboard.Stroke[] strokes = nativeKeyboard.Take();
                    for (int i = 0; i < strokes.Length; i++)
                        ApplyTextStroke(ref value, ref caret, strokes[i], multiline, maxLength);
                }
                else if (current != null && current.type == EventType.KeyDown &&
                    (nativeKeyboard == null || !nativeKeyboard.Available) && current.character != '\0')
                {
                    char typed = current.character;
                    if (typed == '\b')
                        ApplyTextStroke(ref value, ref caret,
                            new NativeMenuKeyboard.Stroke(NativeMenuKeyboard.Action.Backspace), multiline, maxLength);
                    else if (typed == '\n' || typed == '\r')
                        ApplyTextStroke(ref value, ref caret,
                            new NativeMenuKeyboard.Stroke(NativeMenuKeyboard.Action.Enter), multiline, maxLength);
                    else if (!char.IsControl(typed))
                        ApplyTextStroke(ref value, ref caret,
                            new NativeMenuKeyboard.Stroke(NativeMenuKeyboard.Action.Character, typed.ToString()),
                            multiline, maxLength);
                    current.Use();
                }
            }
            string display = value;
            if (focusedTextId == id)
            {
                // GUI.Box is stateless and cannot call the stripped GUIStateObjects.
                display = value.Insert(Math.Max(0, Math.Min(caret, value.Length)), "|");
            }
            if (!multiline && display.Length > 64)
                display = display.Substring(display.Length - 64);
            GUI.Box(rect, display, style);
            return value;
        }

        private static void ApplyTextStroke(ref string value, ref int position,
            NativeMenuKeyboard.Stroke stroke, bool multiline, int maxLength)
        {
            switch (stroke.Kind)
            {
                case NativeMenuKeyboard.Action.Backspace:
                    if (position > 0)
                    {
                        value = value.Remove(position - 1, 1);
                        position--;
                    }
                    break;
                case NativeMenuKeyboard.Action.Delete:
                    if (position < value.Length) value = value.Remove(position, 1);
                    break;
                case NativeMenuKeyboard.Action.Left:
                    position = Math.Max(0, position - 1); break;
                case NativeMenuKeyboard.Action.Right:
                    position = Math.Min(value.Length, position + 1); break;
                case NativeMenuKeyboard.Action.Home: position = 0; break;
                case NativeMenuKeyboard.Action.End: position = value.Length; break;
                case NativeMenuKeyboard.Action.Enter:
                    if (multiline && value.Length < maxLength)
                    {
                        value = value.Insert(position, "\n");
                        position++;
                    }
                    break;
                case NativeMenuKeyboard.Action.Character:
                    if (string.IsNullOrEmpty(stroke.Text)) break;
                    string inserted = stroke.Text.Replace("\r", "").Replace("\n", "");
                    if (inserted.Length > maxLength - value.Length)
                        inserted = inserted.Substring(0, Math.Max(0, maxLength - value.Length));
                    value = value.Insert(position, inserted);
                    position += inserted.Length;
                    break;
            }
        }
        public static void FlexibleSpace()
        {
            if (!ManualMode) UnityEngine.GUILayout.FlexibleSpace();
        }
    }
}
