using System;
using UnityEngine;
namespace OptiBep.Tests
{
    public static class FpsOverlayTests
    {
        public static void Run(bool simulateMissingCopyConstructor)
        {
            if (simulateMissingCopyConstructor)
                GUIStyle.CopyConstructorFailure = new MissingMethodException("GUIStyle(GUIStyle)");
            OptiSettings settings = new OptiSettings();
            FpsOverlay overlay = new FpsOverlay(settings);
            overlay.Update(100, 0);
            overlay.Update(160, 1);
            GUI.enabled = false;
            GUI.depth = 42;
            Color before = new Color(0.1f, 0.2f, 0.3f, 0.4f);
            GUI.color = before;
            Event.current.type = EventType.Repaint;
            overlay.OnGUI();
            if (GUI.LastLabel != "60 FPS") throw new Exception("FAIL: the overlay must display the real-time sampled FPS.");
            if (simulateMissingCopyConstructor && GUIStyle.CopyConstructorAttempts != 0)
                throw new Exception("FAIL: IL2CPP FPS overlay must not use GUIStyle(GUIStyle).");
            if (GUI.enabled || GUI.depth != 42 || !GUI.color.Equals(before))
                throw new Exception("FAIL: the overlay must preserve the game's GUI state.");
            int labels = GUI.Labels;
            Event.current.type = EventType.MouseDown;
            overlay.OnGUI();
            if (GUI.Labels != labels || Event.current.type != EventType.MouseDown)
                throw new Exception("FAIL: the FPS overlay must not consume input events.");
            settings.ShowFpsCounter.Value = false;
            Event.current.type = EventType.Repaint;
            overlay.OnGUI();
            if (GUI.Labels != labels) throw new Exception("FAIL: disabling the FPS option must hide the overlay.");
            GUIStyle.CopyConstructorFailure = null;
            Console.WriteLine("PASS: FPS display, visibility toggle, GUI state restoration and input preservation.");
        }
    }
}
