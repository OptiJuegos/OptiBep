using System;
using System.Runtime.InteropServices;
using BepInEx.Configuration;
#if BEPINEX6_MONO
using BepInEx.Unity.Mono.Configuration;
#endif
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// Multi-backend menu hotkey reader.
    /// 1) BepInEx KeyboardShortcut / Unity input
    /// 2) Win32 GetAsyncKeyState fallback (important for games using the new Input System only)
    /// 3) IMGUI Event fallback, polled by OptiRuntime.OnGUI
    /// </summary>
    public sealed class MenuHotkey
    {
        private readonly ConfigEntry<KeyboardShortcut> shortcut;
        private readonly ManualLogSource logger;

        private bool previousWin32MainDown;
        private int previousVirtualKey;
        private bool warnedUnityInput;
        private bool warnedWin32Input;

        public MenuHotkey(ConfigEntry<KeyboardShortcut> shortcut, ManualLogSource logger)
        {
            this.shortcut = shortcut;
            this.logger = logger;
        }

        public bool IsPressed()
        {
            bool unityPressed = false;

            try
            {
                unityPressed = shortcut.Value.IsDown();
            }
            catch (Exception ex)
            {
                if (!warnedUnityInput)
                {
                    warnedUnityInput = true;
                    logger.LogWarning("Unity hotkey backend unavailable; native/IMGUI fallbacks remain enabled. " + ex.Message);
                }
            }

            bool nativePressed = PollWin32Shortcut();
            return unityPressed || nativePressed;
        }

        public bool IsOnGUIEventPressed()
        {
            Event current = Event.current;
            if (current == null || current.type != EventType.KeyDown)
                return false;

            KeyboardShortcut configured = shortcut.Value;
            if (configured.MainKey == KeyCode.None || current.keyCode != configured.MainKey)
                return false;

            foreach (KeyCode modifier in configured.Modifiers)
            {
                if (!IsEventModifierPressed(current, modifier))
                    return false;
            }

            return true;
        }

        private bool PollWin32Shortcut()
        {
            int virtualKey = KeyCodeToVirtualKey(shortcut.Value.MainKey);
            if (virtualKey == 0)
            {
                previousWin32MainDown = false;
                previousVirtualKey = 0;
                return false;
            }

            try
            {
                if (previousVirtualKey != virtualKey)
                {
                    previousVirtualKey = virtualKey;
                    previousWin32MainDown = false;
                }

                bool modifiersDown = true;
                foreach (KeyCode modifier in shortcut.Value.Modifiers)
                {
                    int modifierVk = KeyCodeToVirtualKey(modifier);
                    if (modifierVk == 0 || (GetAsyncKeyState(modifierVk) & 0x8000) == 0)
                    {
                        modifiersDown = false;
                        break;
                    }
                }

                bool down = (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
                bool pressed = down && !previousWin32MainDown && modifiersDown;
                previousWin32MainDown = down;
                return pressed;
            }
            catch (Exception ex)
            {
                if (!warnedWin32Input)
                {
                    warnedWin32Input = true;
                    logger.LogDebug("Native hotkey backend unavailable: " + ex.Message);
                }

                return false;
            }
        }

        private static bool IsEventModifierPressed(Event current, KeyCode modifier)
        {
            switch (modifier)
            {
                case KeyCode.LeftShift:
                case KeyCode.RightShift:
                    return current.shift;
                case KeyCode.LeftControl:
                case KeyCode.RightControl:
                    return current.control;
                case KeyCode.LeftAlt:
                case KeyCode.RightAlt:
                    return current.alt;
                case KeyCode.None:
                    return true;
                default:
                    return false;
            }
        }

        private static int KeyCodeToVirtualKey(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.F1: return 0x70;
                case KeyCode.F2: return 0x71;
                case KeyCode.F3: return 0x72;
                case KeyCode.F4: return 0x73;
                case KeyCode.F5: return 0x74;
                case KeyCode.F6: return 0x75;
                case KeyCode.F7: return 0x76;
                case KeyCode.F8: return 0x77;
                case KeyCode.F9: return 0x78;
                case KeyCode.F10: return 0x79;
                case KeyCode.F11: return 0x7A;
                case KeyCode.F12: return 0x7B;

                case KeyCode.Alpha0: return 0x30;
                case KeyCode.Alpha1: return 0x31;
                case KeyCode.Alpha2: return 0x32;
                case KeyCode.Alpha3: return 0x33;
                case KeyCode.Alpha4: return 0x34;
                case KeyCode.Alpha5: return 0x35;
                case KeyCode.Alpha6: return 0x36;
                case KeyCode.Alpha7: return 0x37;
                case KeyCode.Alpha8: return 0x38;
                case KeyCode.Alpha9: return 0x39;

                case KeyCode.A: return 0x41;
                case KeyCode.B: return 0x42;
                case KeyCode.C: return 0x43;
                case KeyCode.D: return 0x44;
                case KeyCode.E: return 0x45;
                case KeyCode.F: return 0x46;
                case KeyCode.G: return 0x47;
                case KeyCode.H: return 0x48;
                case KeyCode.I: return 0x49;
                case KeyCode.J: return 0x4A;
                case KeyCode.K: return 0x4B;
                case KeyCode.L: return 0x4C;
                case KeyCode.M: return 0x4D;
                case KeyCode.N: return 0x4E;
                case KeyCode.O: return 0x4F;
                case KeyCode.P: return 0x50;
                case KeyCode.Q: return 0x51;
                case KeyCode.R: return 0x52;
                case KeyCode.S: return 0x53;
                case KeyCode.T: return 0x54;
                case KeyCode.U: return 0x55;
                case KeyCode.V: return 0x56;
                case KeyCode.W: return 0x57;
                case KeyCode.X: return 0x58;
                case KeyCode.Y: return 0x59;
                case KeyCode.Z: return 0x5A;

                case KeyCode.Backspace: return 0x08;
                case KeyCode.Tab: return 0x09;
                case KeyCode.Return: return 0x0D;
                case KeyCode.Escape: return 0x1B;
                case KeyCode.Space: return 0x20;
                case KeyCode.PageUp: return 0x21;
                case KeyCode.PageDown: return 0x22;
                case KeyCode.End: return 0x23;
                case KeyCode.Home: return 0x24;
                case KeyCode.Insert: return 0x2D;
                case KeyCode.Delete: return 0x2E;

                case KeyCode.LeftShift: return 0xA0;
                case KeyCode.RightShift: return 0xA1;
                case KeyCode.LeftControl: return 0xA2;
                case KeyCode.RightControl: return 0xA3;
                case KeyCode.LeftAlt: return 0xA4;
                case KeyCode.RightAlt: return 0xA5;
                default: return 0;
            }
        }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);
    }
}
