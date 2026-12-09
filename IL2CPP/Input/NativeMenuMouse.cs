using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace OptiBep
{
    // Fallback for games whose UI/EventSystem consumes IMGUI MouseDown events.
    // Poll from Update; apply a pending press once during OnGUI repaint.
    internal sealed class NativeMenuMouse
    {
        internal struct Sample
        {
            internal bool Valid;
            internal bool Down;
            internal Vector2 Position;
        }

        private readonly Func<Sample> reader;
        private bool previousDown;
        private bool down;
        private bool valid;
        private bool pendingPress;
        private Vector2 pressPosition;
        private Vector2 position;
        private bool sliderActive;
        private Rect activeSlider;
        internal bool UsedNativeInput { get; private set; }
        internal bool Available { get { return valid; } }

        internal NativeMenuMouse() : this(ReadWindowMouse) { }

        internal NativeMenuMouse(Func<Sample> reader)
        {
            this.reader = reader;
        }

        internal void Poll()
        {
            Sample sample;
            try { sample = reader(); }
            catch (DllNotFoundException) { sample = default(Sample); }
            catch (EntryPointNotFoundException) { sample = default(Sample); }

            valid = sample.Valid;
            down = valid && sample.Down;
            if (!valid) pendingPress = false;
            if (down && !previousDown)
            {
                pendingPress = true;
                pressPosition = sample.Position;
            }
            if (!down) sliderActive = false;
            position = sample.Position;
            previousDown = down;
        }

        internal bool TryPress(Rect screenRect)
        {
            if (!pendingPress || !Contains(screenRect, pressPosition) ||
                !GuiLayout.MouseWithinClips(pressPosition))
                return false;
            pendingPress = false;
            UsedNativeInput = true;
            return true;
        }

        internal bool TrySlider(Rect screenRect, float min, float max, out float value)
        {
            value = 0f;
            if (pendingPress && Contains(screenRect, pressPosition) &&
                GuiLayout.MouseWithinClips(pressPosition))
            {
                pendingPress = false;
                activeSlider = screenRect;
                sliderActive = true;
                UsedNativeInput = true;
            }
            if (!sliderActive || !down || !valid || !SameRect(activeSlider, screenRect))
                return false;
            float t = Mathf.Clamp((position.x - screenRect.x) /
                Mathf.Max(1f, screenRect.width), 0f, 1f);
            value = min + (max - min) * t;
            return true;
        }

        internal void FinishRepaint() { pendingPress = false; }
        internal void CancelPress() { pendingPress = false; }
        internal void Reset()
        {
            pendingPress = false;
            sliderActive = false;
            // Treat a held button during menu opening as already pressed.
            previousDown = down;
        }

        private static bool SameRect(Rect a, Rect b)
        {
            return a.x == b.x && a.y == b.y &&
                a.width == b.width && a.height == b.height;
        }

        private static bool Contains(Rect rect, Vector2 point)
        {
            return point.x >= rect.x && point.x < rect.x + rect.width &&
                point.y >= rect.y && point.y < rect.y + rect.height;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Point { internal int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect { internal int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ScreenToClient(IntPtr hwnd, ref Point point);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetClientRect(IntPtr hwnd, out NativeRect rect);
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);
        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        private static Sample ReadWindowMouse()
        {
            IntPtr window = GetForegroundWindow();
            uint pid;
            if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out pid) == 0 ||
                pid != GetCurrentProcessId())
                return default(Sample);

            Point point;
            NativeRect client;
            if (!GetCursorPos(out point) || !ScreenToClient(window, ref point) ||
                !GetClientRect(window, out client))
                return default(Sample);

            int width = client.Right - client.Left;
            int height = client.Bottom - client.Top;
            if (width <= 0 || height <= 0)
                return default(Sample);

            return new Sample
            {
                Valid = point.X >= 0 && point.Y >= 0 && point.X < width && point.Y < height,
                Down = (GetAsyncKeyState(0x01) & 0x8000) != 0,
                Position = new Vector2(point.X * (float)Screen.width / width,
                    point.Y * (float)Screen.height / height)
            };
        }
    }
}
