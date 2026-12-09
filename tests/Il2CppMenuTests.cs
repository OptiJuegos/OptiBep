using System;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep.Tests
{
    public static class Il2CppMenuTests
    {
        public static void Run(string scrollProfile, string areaProfile)
        {
            if (scrollProfile != "Native")
            {
                CheckScrollFallback(areaProfile);
                return;
            }
            foreach (string operation in new string[] { "label", "button", "page", "scroll", "vertical", "horizontal" })
                CheckFailure(operation);

            GuiLayout.VerticalSpace(9f);
            Require(GUILayoutUtility.LastWidth == 0f && GUILayoutUtility.LastHeight == 9f,
                "Vertical spacing must reserve only height.");
            GuiLayout.HorizontalSpace(12f);
            Require(GUILayoutUtility.LastWidth == 12f && GUILayoutUtility.LastHeight == 0f,
                "Horizontal spacing must reserve only width.");

            GUILayout.Failure = "space";
            ManualLogSource log = new ManualLogSource();
            MenuInputGuard guard = new MenuInputGuard();
            OptiMenu menu = Create(log, guard);
            menu.Toggle();
            menu.OnGUI();
            Require(menu.IsOpen && log.Errors == 0, "The menu must draw when GUILayout.Space is stripped.");
            Require(GUILayout.Groups.Count == 0, "Normal drawing must close every layout group.");
            menu.Dispose();

            menu = Create(log, guard);
            menu.Toggle();
            Event.current.type = EventType.KeyDown;
            GUILayout.Failure = "label";
            menu.OnGUI();
            Require(menu.IsOpen && log.Errors == 0, "Opening on KeyDown must wait for a layout event.");
            Event.current.type = EventType.Layout;
            GUILayout.Failure = null;
            menu.OnGUI();
            Require(menu.IsOpen && GUILayout.Groups.Count == 0, "The next Layout must draw normally.");
            menu.Dispose();

            Screen.width = 512;
            Screen.height = 384;
            menu = Create(log, guard);
            menu.Toggle();
            menu.OnGUI();
            Require(GUILayout.LastArea.width <= 512 && GUILayout.LastArea.height <= 384,
                "The low-resolution menu must fit on screen.");
            Require(menu.IsOpen && GUILayout.Groups.Count == 0, "Low-resolution layout must remain usable.");
            menu.Dispose();
            Screen.width = 1280;
            Screen.height = 720;
            if (areaProfile != "Native") CheckAreaFallback(areaProfile, false);
            CheckMissingGUILayoutGroup();
            CheckNativeMouseFallback();
            CheckSingleToggleActivation();
            CheckManualTextEditor();
            CheckPresetsPageWithoutGuiStateObjects();
            Console.WriteLine("PASS: low-resolution sizing, spacing, hotkey event ordering, and balanced draw failures" +
                (areaProfile == "Native" ? "." : ", including stripped BeginArea fallback."));
        }

        private static void CheckScrollFallback(string areaProfile)
        {
            // Regression: in some games GUILayoutOption construction throws
            // ObjectCollectedException before a single control can draw.
            GUILayout.Failure = "option";
            ManualLogSource log = new ManualLogSource();
            MenuInputGuard guard = new MenuInputGuard();
            OptiMenu menu = Create(log, guard);
            menu.Toggle();
            int markersBefore = GUILayoutUtility.MarkerReservations;
            menu.OnGUI();
            Require(menu.IsOpen && guard.Captured && log.Errors == 0,
                "Unavailable native scroll methods must not close the menu or release input.");
            int layoutMarkers = GUILayoutUtility.MarkerReservations - markersBefore;
            Require(layoutMarkers == 2, "Layout must reserve an end marker for both navigation and page content.");
            Require(GUILayout.Groups.Count == 0 && GUI.Clips.Count == 0,
                "Fallback rendering must balance layout groups and clips without nesting GUILayout areas.");
            Event.current.type = EventType.Repaint;
            markersBefore = GUILayoutUtility.MarkerReservations;
            menu.OnGUI();
            Require(menu.IsOpen && log.Errors == 0,
                "Fallback repaint must keep the menu open even when GetLastRect is stripped.");
            Require(log.Warnings == 1, "The scroll fallback must be logged only once.");
            Require(GUILayoutUtility.MarkerReservations - markersBefore == layoutMarkers,
                "Repaint must consume the same end markers that Layout reserved.");
            menu.Dispose();
            GUILayout.Failure = null;
            foreach (string operation in new string[] { "label", "button", "page", "vertical", "clip" })
                CheckFailure(operation);
            GUILayout.Failure = null;
            CheckManualScrolling();
            Screen.width = 512;
            Screen.height = 384;
            menu = Create(new ManualLogSource(), new MenuInputGuard());
            menu.Toggle();
            menu.OnGUI();
            Require(menu.IsOpen && GUILayout.Groups.Count == 0 && GUI.Clips.Count == 0,
                "The fallback must remain usable at low resolution.");
            GUI.ClickButton = "CLOSE (F6)";
            Event.current.type = EventType.MouseDown;
            menu.OnGUI();
            Require(!menu.IsOpen, "The fallback close button must still close the menu.");
            menu.Dispose();
            Screen.width = 1280;
            Screen.height = 720;
            CheckFallbackDisplayConfirmation();
            if (areaProfile != "Native") CheckAreaFallback(areaProfile, true);
            CheckMissingGUILayoutGroup();
            CheckNativeMouseFallback();
            CheckSingleToggleActivation();
            CheckManualTextEditor();
            CheckPresetsPageWithoutGuiStateObjects();
            Console.WriteLine("PASS: unavailable scroll APIs, wheel/arrows, scroll bounds, independent panels, close button and balanced draw failures" +
                (areaProfile == "Native" ? "." : ", including stripped BeginArea fallback."));
        }

        private static void CheckAreaFallback(string areaProfile, bool scrollFallback)
        {
            GUILayout.Failure = null;
            GUILayout.AreaAttempts = 0;
            GUILayout.AreaFailure = areaProfile == "Missing"
                ? (Exception)new MissingMethodException("GUILayout.BeginArea(Rect, GUIContent, GUIStyle)")
                : new NotSupportedException("Method unstripping failed");
            ManualLogSource log = new ManualLogSource();
            MenuInputGuard guard = new MenuInputGuard();
            OptiMenu menu = Create(log, guard);
            menu.Toggle();
            try
            {
                menu.OnGUI();
                Require(menu.IsOpen && guard.Captured && log.Errors == 0 && GuiLayout.UsesAreaFallback,
                    "Missing or stripped BeginArea must keep the menu open and capture the cursor.");
                Require(GUILayout.AreaAttempts == 1,
                    "The unsupported BeginArea call must be tried only once.");
                Require(GUILayout.Groups.Count == 0 && GUI.Clips.Count == 0,
                    "The area fallback must close every GUILayout and GUI clip group.");
                int warnings = log.Warnings;
                Require(warnings == (scrollFallback ? 2 : 1),
                    "The area fallback must log one warning in addition to an optional scroll warning.");
                Event.current.type = EventType.Repaint;
                menu.OnGUI();
                Require(menu.IsOpen && log.Errors == 0 && log.Warnings == warnings && GUILayout.AreaAttempts == 1,
                    "Subsequent repaint must reuse the fallback without repeating failed calls or warnings.");
                Require(GUILayout.Groups.Count == 0 && GUI.Clips.Count == 0,
                    "Repaint must leave area and clip groups balanced.");
                Event.current.type = EventType.MouseDown;
                if (scrollFallback || GuiLayout.UsesAreaFallback) GUI.ClickButton = "CLOSE (F6)";
                else GUILayout.ClickButton = "CLOSE (F6)";
                menu.OnGUI();
                Require(!menu.IsOpen && !guard.Captured && log.Errors == 0,
                    "The area fallback must preserve the close button and release the cursor.");
            }
            finally
            {
                GUILayout.AreaFailure = null;
                menu.Dispose();
            }
        }

        private static void CheckMissingGUILayoutGroup()
        {
            GUILayout.Failure = null;
            GUILayout.VerticalFailure = new MissingMethodException(
                "Method not found: Void UnityEngine.ExitGUIException..ctor(System.String)");
            GUILayout.AreaFailure = new NotSupportedException("Method unstripping failed");
            ManualLogSource log = new ManualLogSource();
            MenuInputGuard guard = new MenuInputGuard();
            OptiMenu menu = Create(log, guard);
            menu.Toggle();
            int labels = GUI.Labels;
            try
            {
                menu.OnGUI();
                Require(menu.IsOpen && guard.Captured && log.Errors == 0 && CompatGUILayout.ManualMode,
                    "A missing ExitGUIException constructor in GUILayoutUtility must switch to rect-based GUI.");
                Require(GUI.Labels > labels && GUILayout.Groups.Count == 0 && GUI.Clips.Count == 0,
                    "Manual GUI must draw labels and close all clips without native GUILayout groups.");
                Event.current.type = EventType.Repaint;
                menu.OnGUI();
                Require(menu.IsOpen && log.Errors == 0 && GUI.Clips.Count == 0,
                    "Manual GUI must remain usable during repaint.");
                // Exercise actual hit testing instead of the old fake
                // GUI.ClickButton lookup, which did not check mouse positions.
                Event.current.mousePosition = new Vector2(250f, 130f);
                Event.current.button = 0;
                Event.current.type = EventType.MouseDown;
                menu.OnGUI();
                int active = (int)typeof(OptiMenu).GetField("activePageIndex",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(menu);
                Require(active == 1 && menu.IsOpen && log.Errors == 0,
                    "Clicking the second navigation button must activate GRAPHICS.");
                Require(GUI.Clips.Count == 0 && GUILayout.Groups.Count == 0,
                    "A navigation click must leave all groups balanced.");
                GUI.TranslateMouseInGroups = false;
                Event.current.mousePosition = new Vector2(250f, 162f);
                Event.current.type = EventType.MouseDown;
                menu.OnGUI();
                active = (int)typeof(OptiMenu).GetField("activePageIndex",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(menu);
                Require(active == 2 && menu.IsOpen && log.Errors == 0,
                    "Navigation must also accept screen-space mouse coordinates on IL2CPP.");
                Event.current.mousePosition = new Vector2(500f, 162f);
                Event.current.type = EventType.MouseDown;
                menu.OnGUI();
                active = (int)typeof(OptiMenu).GetField("activePageIndex",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(menu);
                Require(active == 2 && GUI.Clips.Count == 0,
                    "Clicks outside the sidebar must not select a different page.");
                Event.current.mousePosition = new Vector2(250f, 230f);
                Event.current.type = EventType.MouseDown;
                menu.OnGUI();
                active = (int)typeof(OptiMenu).GetField("activePageIndex",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(menu);
                Require(active == 4 && menu.IsOpen && log.Errors == 0,
                    "New 2D page must remain clickable with the manual IL2CPP backend.");
                GUI.TranslateMouseInGroups = true;
                Screen.width = 512;
                Screen.height = 384;
                Event.current.mousePosition = new Vector2(30f, 130f);
                Event.current.type = EventType.MouseDown;
                menu.OnGUI();
                active = (int)typeof(OptiMenu).GetField("activePageIndex",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(menu);
                Require(active == 1 && menu.IsOpen && log.Errors == 0,
                    "Graphics navigation must also work at 512 x 384.");
                Screen.width = 1280;
                Screen.height = 720;
                Event.current.mousePosition = new Vector2(250f, 130f);
                Event.current.type = EventType.Repaint;
                menu.OnGUI();
                Require(menu.IsOpen && log.Errors == 0,
                    "Switching to GRAPHICS must not stop the next repaint.");
                Event.current.mousePosition = new Vector2(250f, 675f);
                Event.current.button = 0;
                Event.current.type = EventType.MouseDown;
                menu.OnGUI();
                Require(!menu.IsOpen && !guard.Captured, "Manual GUI must retain the close button.");
            }
            finally
            {
                GUILayout.Failure = null;
                Screen.width = 1280;
                Screen.height = 720;
                GUI.TranslateMouseInGroups = true;
                GUILayout.VerticalFailure = null;
                GUILayout.AreaFailure = null;
                menu.Dispose();
            }
        }

        private static void CheckNativeMouseFallback()
        {
            // MiSide can repaint the menu without delivering MouseDown events.
            // Simulate real Windows sampling while IMGUI only sees Repaint.
            NativeMenuMouse.Sample sample = new NativeMenuMouse.Sample
            {
                Valid = true,
                Position = new Vector2(0f, 0f),
                Down = false
            };
            NativeMenuMouse native = new NativeMenuMouse(delegate { return sample; });
            GUI.FailNativeSlider = true;
            int sliderCalls = GUI.NativeSliderAttempts;
            ManualLogSource log = new ManualLogSource();
            MenuInputGuard guard = new MenuInputGuard();
            OptiMenu menu = Create(log, guard);
            menu.SetNativeMouse(native);
            menu.Toggle();
            try
            {
                menu.PollNativeMouse();
                menu.OnGUI();
                Require(menu.IsOpen && CompatGUILayout.ManualMode,
                    "Missing GUILayout must use the rect-based backend.");

                sample.Position = new Vector2(250f, 130f);
                sample.Down = true;
                menu.PollNativeMouse();
                Event.current.type = EventType.Repaint;
                menu.OnGUI();
                int active = (int)typeof(OptiMenu).GetField("activePageIndex",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(menu);
                Require(active == 1 && log.Errors == 0,
                    "Native mouse press must activate GRAPHICS without Unity MouseDown.");

                // Holding the button across updates/repaints must not repeat.
                menu.PollNativeMouse();
                menu.OnGUI();
                Require(menu.IsOpen && log.Errors == 0, "Holding a mouse button must not close the menu.");

                sample.Down = false;
                menu.PollNativeMouse();
                sample.Down = true;
                sample.Position = new Vector2(250f, 162f);
                menu.PollNativeMouse();
                menu.OnGUI();
                active = (int)typeof(OptiMenu).GetField("activePageIndex",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(menu);
                Require(active == 2, "Second native click must select WORLD.");

                sample.Down = false;
                menu.PollNativeMouse();
                sample.Down = true;
                sample.Position = new Vector2(250f, 662f);
                menu.PollNativeMouse();
                menu.OnGUI();
                Require(!menu.IsOpen && !guard.Captured,
                    "Native click must also activate the direct CLOSE button.");

                // Slider interaction must work with Win32 polling even when
                // Unity delivers only Repaint and never MouseDown/MouseDrag.
                sample.Down = false;
                menu.PollNativeMouse(); // Closed menus intentionally do not poll.
                native.Poll();
                sample.Position = new Vector2(50f, 14f);
                sample.Down = true;
                native.Poll();
                GUI.enabled = true;
                Event.current.type = EventType.Repaint;
                CompatGUILayout.CaptureFrameMouse(Event.current, native);
                float value;
                using (GuiLayout.Area(new Rect(0f, 0f, 200f, 64f), GUIStyle.none))
                    value = CompatGUILayout.HorizontalSlider(0.5f, 0f, 1f,
                        GUI.skin.horizontalSlider, GUI.skin.horizontalSliderThumb);
                Require(Math.Abs(value - 0.25f) < 0.01f,
                    "Native mouse polling must start a slider drag at the cursor position.");
                native.FinishRepaint();

                sample.Position = new Vector2(150f, 14f);
                native.Poll();
                using (GuiLayout.Area(new Rect(0f, 0f, 200f, 64f), GUIStyle.none))
                    value = CompatGUILayout.HorizontalSlider(0.5f, 0f, 1f,
                        GUI.skin.horizontalSlider, GUI.skin.horizontalSliderThumb);
                Require(Math.Abs(value - 0.75f) < 0.01f,
                    "Native mouse fallback must continue dragging sliders while held.");
                Require(GUI.NativeSliderAttempts == sliderCalls,
                    "The manual slider must not call the stripped GUI.Slider backend.");

                // Also support regular IMGUI mouse events without the Win32 poller.
                Event.current.mousePosition = new Vector2(30f, 14f);
                Event.current.button = 0;
                Event.current.type = EventType.MouseDown;
                CompatGUILayout.CaptureFrameMouse(Event.current, null);
                using (GuiLayout.Area(new Rect(0f, 0f, 200f, 64f), GUIStyle.none))
                    value = CompatGUILayout.HorizontalSlider(0.5f, 0f, 1f,
                        GUI.skin.horizontalSlider, GUI.skin.horizontalSliderThumb);
                Require(Math.Abs(value - 0.15f) < 0.01f,
                    "Manual slider must support IMGUI MouseDown without GUI.Slider.");
                Event.current.mousePosition = new Vector2(170f, 14f);
                Event.current.type = EventType.MouseDrag;
                CompatGUILayout.CaptureFrameMouse(Event.current, null);
                using (GuiLayout.Area(new Rect(0f, 0f, 200f, 64f), GUIStyle.none))
                    value = CompatGUILayout.HorizontalSlider(0.5f, 0f, 1f,
                        GUI.skin.horizontalSlider, GUI.skin.horizontalSliderThumb);
                Require(Math.Abs(value - 0.85f) < 0.01f,
                    "Manual slider must support IMGUI MouseDrag without GUI.Slider.");
                Event.current.type = EventType.MouseUp;
                using (GuiLayout.Area(new Rect(0f, 0f, 200f, 64f), GUIStyle.none))
                    CompatGUILayout.HorizontalSlider(0.5f, 0f, 1f,
                        GUI.skin.horizontalSlider, GUI.skin.horizontalSliderThumb);
                Require(GUI.NativeSliderAttempts == sliderCalls,
                    "No GUI.Slider calls are allowed for the manual layout.");
            }
            finally
            {
                GUI.FailNativeSlider = false;
                GUI.ClickButton = null;
                GUI.enabled = false;
                menu.Dispose();
            }
        }

        private static void CheckSingleToggleActivation()
        {
            // A single physical click can be visible both through Win32
            // polling and through Unity's MouseDown/MouseUp control-ID path.
            // It must change a toggle once, never back to its original value.
            NativeMenuMouse.Sample sample = new NativeMenuMouse.Sample
            {
                Valid = true,
                Position = new Vector2(60f, 15f),
                Down = false
            };
            NativeMenuMouse mouse = new NativeMenuMouse(delegate { return sample; });
            mouse.Poll();
            sample.Down = true;
            mouse.Poll();
            bool shadowsOff = false;
            int toggleCount = 0;
            int drawnBoxes = GUI.Boxes;
            GUI.enabled = true;
            GUI.ClickButton = "OFF   No Shadows";
            try
            {
                Event.current.type = EventType.Repaint;
                CompatGUILayout.CaptureFrameMouse(Event.current, mouse);
                using (GuiLayout.Area(new Rect(0f, 0f, 200f, 60f), GUIStyle.none))
                {
                    if (CompatGUILayout.Button("OFF   No Shadows", GUI.skin.button))
                    {
                        shadowsOff = !shadowsOff;
                        toggleCount++;
                    }
                }
                mouse.FinishRepaint();
                // The same press also reaches Unity as MouseDown, then
                // MouseUp. Neither event must trigger a second activation.
                Event.current.mousePosition = new Vector2(60f, 15f);
                Event.current.button = 0;
                Event.current.type = EventType.MouseDown;
                CompatGUILayout.CaptureFrameMouse(Event.current, mouse);
                using (GuiLayout.Area(new Rect(0f, 0f, 200f, 60f), GUIStyle.none))
                {
                    if (CompatGUILayout.Button("ON   No Shadows", GUI.skin.button))
                    {
                        shadowsOff = !shadowsOff;
                        toggleCount++;
                    }
                }
                sample.Down = false;
                mouse.Poll();
                Event.current.type = EventType.MouseUp;
                CompatGUILayout.CaptureFrameMouse(Event.current, mouse);
                using (GuiLayout.Area(new Rect(0f, 0f, 200f, 60f), GUIStyle.none))
                {
                    if (CompatGUILayout.Button("ON   No Shadows", GUI.skin.button))
                    {
                        shadowsOff = !shadowsOff;
                        toggleCount++;
                    }
                }
                Require(toggleCount == 1 && shadowsOff,
                    "A single click must not flip No Shadows twice through Win32 and GUI.Button.");
                Require(GUI.Boxes >= drawnBoxes + 3 && GUI.Clips.Count == 0,
                    "Manual buttons must still draw normally and balance their clips.");
            }
            finally
            {
                GUI.ClickButton = null;
                GUI.enabled = false;
            }
        }

        private static void CheckManualTextEditor()
        {
            NativeMenuMouse.Sample sample = new NativeMenuMouse.Sample
            {
                Valid = true,
                Position = new Vector2(20f, 30f),
                Down = false
            };
            NativeMenuMouse mouse = new NativeMenuMouse(delegate { return sample; });
            NativeMenuKeyboard keyboard = new NativeMenuKeyboard();
            GUI.FailNativeText = true;
            int attempts = GUI.NativeTextCalls;
            GUI.enabled = true;
            CompatGUILayout.ClearTextFocus();
            string name = "My Preset";
            string description = "Details";
            try
            {
                Event.current.type = EventType.Repaint;
                mouse.Poll();
                sample.Down = true;
                mouse.Poll();
                CompatGUILayout.CaptureFrameMouse(Event.current, mouse);
                CompatGUILayout.CaptureKeyboard(keyboard);
                DrawManualTextPair(ref name, ref description);
                mouse.FinishRepaint();
                Require(CompatGUILayout.TextFocused, "Clicking the preset name must focus a manual text field.");

                keyboard.Push(new NativeMenuKeyboard.Stroke(NativeMenuKeyboard.Action.Character, " X"));
                DrawManualTextPair(ref name, ref description);
                Require(name == "My Preset X" && description == "Details",
                    "Text input must edit only the selected name.");

                keyboard.Push(new NativeMenuKeyboard.Stroke(NativeMenuKeyboard.Action.Backspace));
                keyboard.Push(new NativeMenuKeyboard.Stroke(NativeMenuKeyboard.Action.Backspace));
                keyboard.Push(new NativeMenuKeyboard.Stroke(NativeMenuKeyboard.Action.Left));
                keyboard.Push(new NativeMenuKeyboard.Stroke(NativeMenuKeyboard.Action.Character, "á"));
                DrawManualTextPair(ref name, ref description);
                Require(name == "My Preseát" && description == "Details",
                    "Manual text input must support Backspace, arrow navigation and Unicode.");

                sample.Down = false;
                mouse.Poll();
                sample.Position = new Vector2(20f, 65f);
                sample.Down = true;
                mouse.Poll();
                DrawManualTextPair(ref name, ref description);
                mouse.FinishRepaint();
                keyboard.Push(new NativeMenuKeyboard.Stroke(NativeMenuKeyboard.Action.Enter));
                keyboard.Push(new NativeMenuKeyboard.Stroke(NativeMenuKeyboard.Action.Character, "Más"));
                DrawManualTextPair(ref name, ref description);
                Require(description == "Details\nMás" && name == "My Preseát",
                    "Text area must accept multiline Unicode input without modifying the name.");

                keyboard.Push(new NativeMenuKeyboard.Stroke(NativeMenuKeyboard.Action.Character,
                    new string('x', 300)));
                DrawManualTextPair(ref name, ref description);
                Require(description.Length == 200 && name.Length <= 64,
                    "Manual input must obey the JSON preset field length limits.");
                Require(GUI.NativeTextCalls == attempts && GUI.Clips.Count == 0,
                    "Manual fields must never call stripped GUI.TextField or GUI.TextArea.");
            }
            finally
            {
                GUI.FailNativeText = false;
                GUI.enabled = false;
                CompatGUILayout.ClearTextFocus();
            }
        }

        private static void DrawManualTextPair(ref string name, ref string description)
        {
            using (GuiLayout.Area(new Rect(10f, 20f, 240f, 120f), GUIStyle.none))
            {
                name = CompatGUILayout.TextField("preset-name", name, GUI.skin.textField);
                description = CompatGUILayout.TextArea("preset-description", description, GUI.skin.textArea);
            }
        }

        private static void CheckPresetsPageWithoutGuiStateObjects()
        {
            GUI.FailNativeText = true;
            int attempts = GUI.NativeTextCalls;
            ManualLogSource log = new ManualLogSource();
            MenuInputGuard guard = new MenuInputGuard();
            OptiMenu menu = Create(log, guard);
            menu.Toggle();
            try
            {
                typeof(OptiMenu).GetField("activePageIndex",
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).SetValue(menu, 7);
                menu.OnGUI(); // Layout
                Event.current.type = EventType.Repaint;
                menu.OnGUI();
                Require(menu.IsOpen && guard.Captured && log.Errors == 0,
                    "PRESETS must remain open when GUIStateObjects.GetStateObject is stripped.");
                Require(GUI.NativeTextCalls == attempts &&
                    GUI.Clips.Count == 0 && GUILayout.Groups.Count == 0,
                    "PRESETS may not invoke GUI.TextField/TextArea in manual layout.");
            }
            finally
            {
                GUI.FailNativeText = false;
                menu.Dispose();
            }
        }

        private static void CheckManualScrolling()
        {
            GUI.enabled = true;
            GuiScrollView scroll = new GuiScrollView();
            GuiScrollView other = new GuiScrollView();
            Rect viewport = new Rect(10f, 20f, 200f, 100f);
            Action contents = delegate { GUILayout.Label("Long content", GUI.skin.label); };
            Event.current.type = EventType.Repaint;
            GUILayoutUtility.ContentRect = new Rect(0f, 0f, 174f, 1200f);
            scroll.Draw(viewport, GUI.skin.button, contents);

            Event.current.type = EventType.ScrollWheel;
            Event.current.mousePosition = new Vector2(50f, 50f);
            Event.current.delta = new Vector2(0f, 3f);
            scroll.Draw(viewport, GUI.skin.button, contents);
            Require(GUILayout.LastArea.y == -72f, "Wheel input must move content inside its clipped viewport.");
            Require(Event.current.type == EventType.ScrollWheel,
                "Wheel input must remain unconsumed until all menu layout areas have closed.");
            Event.current.type = EventType.Repaint;
            other.Draw(viewport, GUI.skin.button, contents);
            Require(GUILayout.LastArea.y == 0f, "Each panel/page must preserve its own scroll position.");

            Event.current.type = EventType.ScrollWheel;
            Event.current.mousePosition = new Vector2(500f, 500f);
            scroll.Draw(viewport, GUI.skin.button, contents);
            Require(GUILayout.LastArea.y == -72f, "Wheel input outside the panel must not move it.");
            Event.current.mousePosition = new Vector2(50f, 50f);
            Event.current.delta.y = 999f;
            scroll.Draw(viewport, GUI.skin.button, contents);
            Require(GUILayout.LastArea.y == -1100f, "Scrolling must stop at the bottom of the measured content.");
            Event.current.delta.y = -999f;
            scroll.Draw(viewport, GUI.skin.button, contents);
            Require(GUILayout.LastArea.y == 0f, "Scrolling must stop at the top of the content.");

            Event.current.type = EventType.MouseDown;
            GUI.ClickButton = "v";
            scroll.Draw(viewport, GUI.skin.button, contents);
            Event.current.type = EventType.Repaint;
            scroll.Draw(viewport, GUI.skin.button, contents);
            Require(GUILayout.LastArea.y == -96f, "The down arrow must reach content without a mouse wheel.");
            Event.current.type = EventType.MouseDown;
            GUI.ClickButton = "^";
            scroll.Draw(viewport, GUI.skin.button, contents);
            Event.current.type = EventType.Repaint;
            scroll.Draw(viewport, GUI.skin.button, contents);
            Require(GUILayout.LastArea.y == 0f, "The up arrow must return toward the start of the content.");

            Event.current.type = EventType.ScrollWheel;
            Event.current.delta.y = 99f;
            scroll.Draw(viewport, GUI.skin.button, contents);
            Event.current.type = EventType.Repaint;
            GUILayoutUtility.ContentRect = new Rect(0f, 0f, 174f, 40f);
            scroll.Draw(viewport, GUI.skin.button, contents);
            scroll.Draw(viewport, GUI.skin.button, contents);
            Require(GUILayout.LastArea.y == 0f, "Shorter content must clamp a previously scrolled position.");
            Require(GUILayout.Groups.Count == 0 && GUI.Clips.Count == 0,
                "Scrolling must leave every layout and clip group balanced.");
            GUILayoutUtility.ContentRect = new Rect(0f, 0f, 200f, 1200f);
        }

        private sealed class DisplayBackend : IDisplayBackend
        {
            public DisplaySelection Value = new DisplaySelection(1920, 1080, DisplayMode.Windowed);
            public DisplaySelection Current { get { return Value; } }
            public bool SupportsBorderless { get { return true; } }
            public DisplaySize[] SupportedSizes { get { return new DisplaySize[0]; } }
            public void Apply(DisplaySelection value) { Value = value; }
        }

        private sealed class DisplayPreferences : IDisplayPreferences
        {
            public bool Saved;
            public bool TryLoad(out DisplaySelection value) { value = new DisplaySelection(); return false; }
            public void Save(DisplaySelection value) { Saved = true; }
            public void Clear() { }
        }

        private static void CheckFallbackDisplayConfirmation()
        {
            DisplayBackend backend = new DisplayBackend();
            DisplayPreferences preferences = new DisplayPreferences();
            DisplayController display = new DisplayController(backend, preferences);
            display.Initialize(0);
            display.Preview(new DisplaySelection(512, 384, DisplayMode.Windowed), 0);
            OptiSettings settings = new OptiSettings();
            settings.Display = display;
            ManualLogSource log = new ManualLogSource();
            OptiMenu menu = Create(log, new MenuInputGuard(), settings);
            menu.Toggle();
            GUILayout.Failure = "page";
            menu.OnGUI();
            Require(menu.IsOpen && log.Errors == 0,
                "Pending display confirmation must replace the scrollable page.");
            GUILayout.ClickButton = "REVERT";
            Event.current.type = EventType.MouseDown;
            menu.OnGUI();
            Require(!display.AwaitingConfirmation && backend.Current.Width == 1920,
                "The fallback confirmation must let the user revert a display preview.");
            display.Preview(new DisplaySelection(640, 480, DisplayMode.Windowed), 2);
            Time.realtimeSinceStartup = 3;
            GUILayout.ClickButton = "KEEP";
            Event.current.type = EventType.MouseDown;
            menu.OnGUI();
            Require(!display.AwaitingConfirmation && preferences.Saved && menu.IsOpen && log.Errors == 0,
                "The fallback confirmation must let the user keep and save a settled display preview.");
            Require(GUILayout.Groups.Count == 0 && GUI.Clips.Count == 0,
                "Display confirmation must leave all layout and clip groups balanced.");
            menu.Dispose();
            GUILayout.Failure = null;
        }

        private static OptiMenu Create(ManualLogSource log, MenuInputGuard guard, OptiSettings settings = null)
        {
            GUILayout.Groups.Clear();
            Event.current.type = EventType.Layout;
            GUI.enabled = false;
            GUI.depth = 37;
            return new OptiMenu(settings ?? new OptiSettings(), new HardcoreOptimizer(), guard, new PresetManager(), log);
        }

        private static void CheckFailure(string operation)
        {
            GUILayout.Failure = operation;
            ManualLogSource log = new ManualLogSource();
            MenuInputGuard guard = new MenuInputGuard();
            OptiMenu menu = Create(log, guard);
            menu.Toggle();
            try { menu.OnGUI(); }
            catch (Exception ex) { throw new Exception("FAIL: draw failures must be contained after unwinding " + operation, ex); }
            Require(GUILayout.Groups.Count == 0 && GUI.Clips.Count == 0,
                "No layout or clip group may remain open after " + operation);
            Require(!menu.IsOpen && !guard.Captured, "A failed menu must close and release input.");
            Require(!GUI.enabled && GUI.depth == 37, "The game's GUI state must be restored.");
            menu.OnGUI();
            Require(log.Errors == 1, "A draw failure must be reported once, without per-frame spam.");
            menu.Dispose();
        }

        private static void Require(bool value, string message)
        { if (!value) throw new Exception("FAIL: " + message); }
    }
}
