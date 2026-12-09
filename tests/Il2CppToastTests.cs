using System;
using UnityEngine;

namespace OptiBep.Tests
{
    public static class Il2CppToastTests
    {
        // Run each failure profile in a fresh process: API availability is cached
        // for the lifetime of the game, shared by the toast and menu dimmer.
        public static void Run(string failure)
        {
            bool unavailable = failure != "None";
            GUI.DrawTextureFailure = failure == "NotSupported"
                ? (Exception)new NotSupportedException("Method unstripping failed")
                : failure == "MissingMethod" ? new MissingMethodException("DrawTexture") : null;
            GUI.enabled = false;
            GUI.depth = 37;
            GUI.color = new Color(0.2f, 0.3f, 0.4f, 0.5f);
            Color originalColor = GUI.color;
            StartupToast toast = new StartupToast(new OptiSettings());
            toast.Begin();
            try { toast.OnGUI(); toast.OnGUI(); }
            catch (Exception ex) { throw new Exception("FAIL: a stripped texture API must not prevent the startup hint from drawing.", ex); }
            Require(GUI.Labels == 2, "The startup hint text must remain visible on both draws.");
            Require(!GUI.enabled && GUI.depth == 37 && GUI.color.Equals(originalColor),
                "Drawing the hint must restore the game's GUI state.");
            if (unavailable)
            {
                Require(GUI.Boxes == 2, "A skin box must replace the unavailable texture backgrounds.");
                Require(GUI.DrawTextureAttempts == 1, "A stripped texture API must be attempted only once.");
            }
            else
            {
                Require(GUI.Boxes == 0 && GUI.DrawTextureAttempts == 4,
                    "Supported games must retain both custom rectangles on each draw.");
            }

            OptiTheme theme = new OptiTheme();
            theme.DrawScreenDimmer();
            Require(GUI.color.Equals(originalColor), "The screen dimmer must restore the game's GUI color.");
            Require(GUI.DrawTextureAttempts == (unavailable ? 1 : 5),
                "The menu dimmer must reuse the texture capability discovered by the hint.");
            theme.Dispose();
            toast.Dismiss();
            toast.OnGUI();
            Require(GUI.Labels == 2, "A dismissed hint must stop drawing.");
            Console.WriteLine("PASS: startup hint and menu dimmer with texture profile " + failure + ".");
        }

        private static void Require(bool value, string message)
        { if (!value) throw new Exception("FAIL: " + message); }
    }
}
