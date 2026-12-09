using System;
using UnityEngine;

namespace OptiBep.Tests
{
    public static class SliderThemeTests
    {
        public static void Run()
        {
            GUI.skin = new GUISkin();
            // IL2CPP copies the game's skin, whose offsets must not move our thumb.
            GUI.skin.horizontalSlider.padding.top = 9;
            GUI.skin.horizontalSliderThumb.margin.top = 7;
            GUI.skin.horizontalSliderThumb.margin.left = 11;
            OptiTheme theme = new OptiTheme();
            try
            {
                float thumbTop = theme.Slider.padding.top + theme.SliderThumb.margin.top;
                Require(thumbTop >= 0 && thumbTop + theme.SliderThumb.fixedHeight <= theme.Slider.fixedHeight,
                    "The visible thumb must fit inside the slider's layout/click rectangle without overlapping the next control.");
                Require(theme.Slider.fixedHeight >= 20,
                    "Clicks above and below the thin rail need a usable target over the full track width.");
                Require(Math.Abs(thumbTop + theme.SliderThumb.fixedHeight / 2 - theme.Slider.fixedHeight / 2) < 0.1f,
                    "The thumb must be vertically centered on the track.");
                Require(theme.SliderThumb.margin.left == 0 && theme.SliderThumb.margin.right == 0,
                    "The game's thumb margins must not offset the slider endpoints.");
                Texture2D track = theme.Slider.normal.background;
                Require(track.GetPixel(track.width / 2, 0).a == 0 &&
                    track.GetPixel(track.width / 2, track.height - 1).a == 0 &&
                    track.GetPixel(track.width / 2, track.height / 2).a > 0,
                    "The enlarged click target must retain a thin, centered visible rail.");
            }
            finally { theme.Dispose(); }
            Console.WriteLine("PASS: slider target encloses the centered thumb and preserves a thin track.");
        }

        private static void Require(bool condition, string message)
        { if (!condition) throw new Exception("FAIL: " + message); }
    }
}
