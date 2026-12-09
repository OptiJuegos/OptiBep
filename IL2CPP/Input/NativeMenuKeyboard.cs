using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace OptiBep
{
    // Keyboard input independent of Unity's GUIStateObjects and legacy Input.
    // Only polls while a manual text field is focused and the game is foreground.
    internal sealed class NativeMenuKeyboard
    {
        internal enum Action { Character, Backspace, Delete, Left, Right, Home, End, Enter }
        internal struct Stroke
        {
            internal Action Kind;
            internal string Text;
            internal Stroke(Action kind, string text = null) { Kind = kind; Text = text; }
        }

        private readonly bool[] previous = new bool[256];
        private readonly List<Stroke> pending = new List<Stroke>();
        internal bool Available { get; private set; }

        internal void Reset()
        {
            Array.Clear(previous, 0, previous.Length);
            pending.Clear();
            Available = false;
        }

        internal void Push(Stroke stroke) { pending.Add(stroke); } // also supports deterministic tests

        internal void Poll(bool focused)
        {
            if (!focused)
            {
                Reset();
                return;
            }
            try { PollWindows(); }
            catch (DllNotFoundException) { Available = false; }
            catch (EntryPointNotFoundException) { Available = false; }
        }

        internal Stroke[] Take()
        {
            Stroke[] strokes = pending.ToArray();
            pending.Clear();
            return strokes;
        }

        internal void FinishRepaint() { pending.Clear(); }

        private void PollWindows()
        {
            IntPtr window = GetForegroundWindow();
            uint pid = 0;
            uint thread = window == IntPtr.Zero ? 0u : GetWindowThreadProcessId(window, out pid);
            if (thread == 0u || pid != GetCurrentProcessId())
            {
                Available = false;
                pending.Clear();
                Array.Clear(previous, 0, previous.Length);
                return;
            }
            Available = true;
            byte[] state = new byte[256];
            if (!GetKeyboardState(state)) return;
            for (int key = 0; key < 256; key++)
            {
                if (!IsEditableKey(key)) continue;
                bool down = (GetAsyncKeyState(key) & 0x8000) != 0;
                bool pressed = down && !previous[key];
                previous[key] = down;
                if (!pressed) continue;

                switch (key)
                {
                    case 0x08: pending.Add(new Stroke(Action.Backspace)); break;
                    case 0x2E: pending.Add(new Stroke(Action.Delete)); break;
                    case 0x25: pending.Add(new Stroke(Action.Left)); break;
                    case 0x27: pending.Add(new Stroke(Action.Right)); break;
                    case 0x24: pending.Add(new Stroke(Action.Home)); break;
                    case 0x23: pending.Add(new Stroke(Action.End)); break;
                    case 0x0D: pending.Add(new Stroke(Action.Enter)); break;
                    default:
                        if ((GetAsyncKeyState(0x11) & 0x8000) != 0 &&
                            (GetAsyncKeyState(0x12) & 0x8000) == 0)
                            break; // Avoid treating Ctrl shortcuts as literal characters.
                        state[key] |= 0x80;
                        SetModifier(state, 0x10); // Shift
                        SetModifier(state, 0x11); // Ctrl, including AltGr
                        SetModifier(state, 0x12); // Alt, including AltGr
                        char[] chars = new char[8];
                        int count = ToUnicodeEx((uint)key, MapVirtualKey((uint)key, 0),
                            state, chars, chars.Length, 4u, GetKeyboardLayout(thread));
                        if (count > 0)
                        {
                            string value = new string(chars, 0, Math.Min(count, chars.Length));
                            if (!string.IsNullOrEmpty(value) && !char.IsControl(value[0]))
                                pending.Add(new Stroke(Action.Character, value));
                        }
                        break;
                }
            }
        }

        private static bool IsEditableKey(int key)
        {
            return key == 0x08 || key == 0x0D || key == 0x20 ||
                key == 0x23 || key == 0x24 || key == 0x25 || key == 0x27 ||
                key == 0x2E || (key >= 0x30 && key <= 0x5A) ||
                (key >= 0x60 && key <= 0x6F) ||
                (key >= 0xBA && key <= 0xC0) ||
                (key >= 0xDB && key <= 0xDF) || key == 0xE2;
        }

        private static void SetModifier(byte[] state, int key)
        {
            if ((GetAsyncKeyState(key) & 0x8000) != 0) state[key] |= 0x80;
            else state[key] &= 0x7F;
        }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetKeyboardState([Out] byte[] state);
        [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint key, uint type);
        [DllImport("user32.dll")] private static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int ToUnicodeEx(uint key, uint scan, byte[] state,
            [Out] char[] result, int count, uint flags, IntPtr layout);
    }
}
