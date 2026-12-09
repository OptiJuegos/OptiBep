using System;
using UnityEngine;

namespace OptiBep
{
    // OptiProjects: dark green panels and the site's #3B7572 accent.
    internal static class ThemeColors
    {
        public static readonly Color Window = new Color(20f / 255f, 31f / 255f, 30f / 255f, 0.50f);
        public static readonly Color Panel = new Color(0f, 0f, 0f, 0.33f);
        public static readonly Color Accent = new Color(59f / 255f, 117f / 255f, 114f / 255f, 0.67f);
        public static readonly Color Hover = new Color(59f / 255f, 117f / 255f, 114f / 255f, 0.39f);
        public static readonly Color Button = new Color(85f / 255f, 85f / 255f, 85f / 255f, 0.25f);
        public static readonly Color Field = new Color(0f, 0f, 0f, 0.29f);
        public static readonly Color Danger = new Color(0.42f, 0.19f, 0.17f, 0.67f);
        public static readonly Color Muted = new Color(1f, 1f, 1f, 0.65f);
        public static readonly Color Text = Color.white;
        public static readonly Color Highlight = Color.white;
        public static readonly Color Outline = new Color(0f, 0f, 0f, 0.29f);
        public static readonly Color Dimmer = new Color(0f, 0f, 0f, 0.20f);
        public static readonly Color HintBackground = new Color(20f / 255f, 31f / 255f, 30f / 255f, 0.94f);
    }

    internal static class ThemeTextures
    {
        // Created once when the menu is first opened. GUIStyle.border slices
        // these small textures, keeping corners round at every window size.
        public static Texture2D Create(Color fill, int radius, Color outline)
        {
            int size = radius == 0 ? 1 : 32;
            return Create(fill, radius, outline, size, size, 0);
        }

        public static Texture2D CreateSliderTrack(Color fill, Color outline)
        {
            // A six-pixel rail centered inside the slider's 22-pixel hit target.
            return Create(fill, 3, outline, 32, 6, 8);
        }

        private static Texture2D Create(Color fill, int radius, Color outline, int width, int contentHeight, int verticalInset)
        {
            int height = contentHeight + verticalInset * 2;
            // A mip chain lets masterTextureLimit/globalTextureMipmapLimit
            // shrink these UI textures to 4x4 at Eighth quality. Keep only the
            // full-resolution level so nine-slice borders remain crisp.
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < height; y++)
            {
                int localY = y - verticalInset;
                for (int x = 0; x < width; x++)
                {
                    Color pixel = fill;
                    if (localY < 0 || localY >= contentHeight)
                        pixel.a = 0f;
                    else if (radius > 0)
                    {
                        double dx = Math.Max(0, Math.Max(radius - (x + 0.5), x + 0.5 - (width - radius)));
                        double dy = Math.Max(0, Math.Max(radius - (localY + 0.5), localY + 0.5 - (contentHeight - radius)));
                        double distance = Math.Sqrt(dx * dx + dy * dy);
                        float coverage = (float)Math.Max(0, Math.Min(1, radius + 0.5 - distance));
                        if (distance > radius - 1.0) pixel = outline;
                        pixel.a *= coverage;
                    }
                    texture.SetPixel(x, y, pixel);
                }
            }
            texture.Apply(false, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }
    }
}
