using System;
using UnityEngine;
using GUILayout = OptiBep.CompatGUILayout;

namespace OptiBep
{
    public sealed class DisplayPanel
    {
        private DisplaySelection selection;
        private DisplaySize[] sizes;
        private bool selected, expanded;
        private int aspect;
        private static readonly string[] Aspects = { "All", "4:3", "16:9", "16:10", "Ultrawide" };

        public void Draw(MenuContext c)
        {
            DisplayController display = c.Settings.Display;
            GUILayout.Label("RESOLUTION / DISPLAY", c.Theme.Section);
            if (display == null || !display.Initialized)
            { GUILayout.Label("Waiting for display initialization...", c.Theme.Label); return; }
            try
            {
                DisplaySelection current = display.Backend.Current;
                if (!selected) { selection = current; selected = true; }
                GUILayout.Label("Current: " + current.Width + " x " + current.Height + " | " + current.Mode, c.Theme.Label);
                if (GUILayout.Button("Resolution: " + selection.Width + " x " + selection.Height + (expanded ? "  [-]" : "  [+]"), c.Theme.Button))
                {
                    expanded = !expanded;
                    if (expanded) sizes = DisplayCatalog.GetSizes(display.Backend);
                }
                if (expanded && sizes != null)
                {
                    if (GUILayout.Button("Aspect ratio: " + Aspects[aspect] + " (change)", c.Theme.Button))
                        aspect = (aspect + 1) % Aspects.Length;
                    int columns = Screen.width < 800 ? 2 : 3;
                    int column = 0;
                    bool rowOpen = false;
                    try
                    {
                        foreach (DisplaySize size in sizes)
                        {
                            if (!MatchesAspect(size)) continue;
                            if (column == 0) { GUILayout.BeginHorizontal(); rowOpen = true; }
                            bool active = size.Width == selection.Width && size.Height == selection.Height;
                            if (GUILayout.Button(size.ToString(), active ? c.Theme.ButtonOn : c.Theme.Button))
                            {
                                selection = new DisplaySelection(size.Width, size.Height, selection.Mode);
                                expanded = false;
                            }
                            column++;
                            if (column == columns) { rowOpen = false; GUILayout.EndHorizontal(); column = 0; }
                        }
                    }
                    finally { if (rowOpen) GUILayout.EndHorizontal(); }
                }
                if (GUILayout.Button("Mode: " + ModeLabel(selection.Mode) + " (change)", c.Theme.Button))
                {
                    DisplayMode next = selection.Mode == DisplayMode.Windowed ? DisplayMode.Fullscreen :
                        selection.Mode == DisplayMode.Fullscreen && display.Backend.SupportsBorderless ? DisplayMode.Borderless : DisplayMode.Windowed;
                    selection = new DisplaySelection(selection.Width, selection.Height, next);
                }
                if (GUILayout.Button("APPLY RESOLUTION", c.Theme.ButtonOn))
                    display.Preview(selection, Time.realtimeSinceStartup);
                GUILayout.Label("Fullscreen may use the closest supported mode. Borderless uses a desktop-sized window.", c.Theme.SubtitleLeft);
                if (!string.IsNullOrEmpty(display.Status)) GUILayout.Label(display.Status, c.Theme.Label);
            }
            catch (Exception ex)
            {
                GUILayout.Label("Display controls unavailable: " + ex.Message, c.Theme.Label);
            }
        }

        private bool MatchesAspect(DisplaySize size)
        {
            double ratio = (double)size.Width / size.Height;
            switch (aspect)
            {
                case 1: return Math.Abs(ratio - 4.0 / 3.0) < 0.02;
                case 2: return Math.Abs(ratio - 16.0 / 9.0) < 0.02;
                case 3: return Math.Abs(ratio - 1.6) < 0.02;
                case 4: return ratio > 2;
                default: return true;
            }
        }

        private static string ModeLabel(DisplayMode mode)
        { return mode == DisplayMode.Fullscreen ? "Fullscreen" : mode == DisplayMode.Borderless ? "Borderless" : "Windowed"; }

        // A pending change replaces the menu body so confirmation stays visible
        // on every page and at low resolutions, outside the page's scroll view.
        public static bool DrawConfirmation(OptiSettings settings, OptiTheme theme)
        {
            DisplayController display = settings.Display;
            if (display == null || !display.AwaitingConfirmation) return false;
            GUILayout.Label("KEEP THIS DISPLAY SETTING?", theme.Section);
            try
            {
                DisplaySelection current = display.Backend.Current;
                GUILayout.Label(current.Width + " x " + current.Height + " | " + ModeLabel(current.Mode), theme.Label);
            }
            catch { /* The revert button and deadline must remain available. */ }
            GUILayout.Label("Reverting in " + display.SecondsRemaining(Time.realtimeSinceStartup) + " seconds.", theme.Label);
            GUILayout.BeginHorizontal();
            try
            {
                if (GUILayout.Button("KEEP", theme.ButtonOn)) display.Confirm(Time.realtimeSinceStartup);
                if (GUILayout.Button("REVERT", theme.DangerButton)) display.Cancel();
            }
            finally { GUILayout.EndHorizontal(); }
            if (!string.IsNullOrEmpty(display.Status)) GUILayout.Label(display.Status, theme.Label);
            return true;
        }
    }
}
