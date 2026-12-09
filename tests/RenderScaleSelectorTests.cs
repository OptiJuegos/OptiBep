using System;
using UnityEngine;

namespace OptiBep.Tests
{
    public static class RenderScaleSelectorTests
    {
        public static void Run()
        {
            OptiTheme theme = new OptiTheme();
            try
            {
                InternalResolutionMethod selected = InternalResolutionMethod.Automatic;
                string[] labels = { "HDRP", "Built-in RT", "Dynamic res.", "URP / LWRP", "Automatic" };
                InternalResolutionMethod[] expected = {
                    InternalResolutionMethod.Hdrp, InternalResolutionMethod.RenderTexture,
                    InternalResolutionMethod.DynamicResolution, InternalResolutionMethod.Pipeline,
                    InternalResolutionMethod.Automatic
                };
                for (int i = 0; i < labels.Length; i++)
                {
                    GUILayout.Click = labels[i];
                    selected = RenderScaleSelector.Draw(selected, theme);
                    if (selected != expected[i]) throw new Exception("FAIL: the selected button must return its resolution method.");
                }
                if (RenderScaleSelector.Draw(InternalResolutionMethod.Hdrp, theme) != InternalResolutionMethod.Hdrp)
                    throw new Exception("FAIL: drawing without a click must preserve the selected method.");
                if (GUILayout.OpenRows != 0) throw new Exception("FAIL: selector layout groups must remain balanced.");
            }
            finally { theme.Dispose(); }
            Console.WriteLine("PASS: all five method buttons select correctly and preserve the selected mode between draws.");
        }
    }
}
namespace UnityEngine
{
    // Only the IMGUI event boundary is substituted; Draw and the real theme run.
    public static class GUILayout
    {
        public static string Click;
        public static int OpenRows;
        public static void Label(string text, GUIStyle style) { }
        public static void BeginHorizontal() { OpenRows++; }
        public static void EndHorizontal() { OpenRows--; }
        public static bool Button(string text, GUIStyle style)
        {
            if (Click != text) return false;
            Click = null;
            return true;
        }
    }
}
