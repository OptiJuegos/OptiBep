using System;

namespace OptiBep
{
    internal enum ImageEffectKind
    {
        Other = 0,
        Bloom = 1,
        Grain = 2,
        Lens = 3,
        Blur = 4,
        Grading = 5,
        Adjustment = 6
    }

    // Pure, testable rules; the engine access lives in Render2DOptimizer.
    internal static class Render2DPolicy
    {
        internal const int KindCount = 7;

        // Int members that set how many blur/bloom passes an effect runs (Standard Assets and common custom names).
        internal static readonly string[] IterationMembers =
        {
            "iterations", "blurIterations", "bloomBlurIterations", "hollywoodFlareBlurIterations",
            "passes", "blurPasses", "passGroupCount"
        };

        // Enum members whose cheapest value is named Low/Cheap/Fast (BloomOptimized.resolution, Bloom.quality).
        internal static readonly string[] QualityEnumMembers = { "resolution", "quality" };
        private static readonly string[] CheapEnumNames = { "Low", "Cheap", "Fast" };

        private static readonly IdentityRule[] IdentityRules =
        {
            new IdentityRule("BrightnessEffect", new[] { "_Brightness", "_Contrast" }, new[] { 1f, 1f }),
            new IdentityRule("BloomOptimized", new[] { "intensity" }, new[] { 0f }),
            new IdentityRule("Bloom", new[] { "bloomIntensity", "lensflareIntensity" }, new[] { 0f, 0f }),
            new IdentityRule("NoiseAndGrain", new[] { "intensityMultiplier" }, new[] { 0f }),
            new IdentityRule("FastNoise", new[] { "intensityMultiplier" }, new[] { 0f }),
            new IdentityRule("VignetteAndChromaticAberration",
                new[] { "intensity", "chromaticAberration", "axialAberration", "blur" }, new[] { 0f, 0f, 0f, 0f })
        };

        internal static ImageEffectKind Classify(string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return ImageEffectKind.Other;
            string n = typeName.ToLowerInvariant();
            if (Has(n, "bloom") || Has(n, "glow") || Has(n, "flare")) return ImageEffectKind.Bloom;
            if (Has(n, "noise") || Has(n, "grain") || Has(n, "scratch")) return ImageEffectKind.Grain;
            if (Has(n, "vignet") || Has(n, "chromatic") || Has(n, "aberration") ||
                Has(n, "fisheye") || Has(n, "lensdistortion"))
                return ImageEffectKind.Lens;
            if (Has(n, "blur") || Has(n, "depthoffield") || Has(n, "tiltshift")) return ImageEffectKind.Blur;
            // Brightness/gamma usually back a player setting; only identity skipping may touch them.
            if (Has(n, "brightness") || Has(n, "gamma")) return ImageEffectKind.Adjustment;
            if (Has(n, "colorcorrection") || Has(n, "colorgrading") || Has(n, "tonemap") ||
                Has(n, "contrast") || Has(n, "sepia") || Has(n, "grayscale") ||
                Has(n, "lookup") || Has(n, "saturation"))
                return ImageEffectKind.Grading;
            return ImageEffectKind.Other;
        }

        internal static bool HasIdentityRule(string shortTypeName)
        {
            return FindRule(shortTypeName) != null;
        }

        // True only when every known member exists and sits at its no-op value.
        internal static bool IsIdentity(string shortTypeName, object target, Func<object, string, object> read)
        {
            IdentityRule rule = FindRule(shortTypeName);
            if (rule == null || target == null || read == null) return false;
            for (int i = 0; i < rule.Members.Length; i++)
            {
                object value = read(target, rule.Members[i]);
                if (value == null) return false;
                float f;
                try { f = Convert.ToSingle(value); }
                catch { return false; }
                if (Math.Abs(f - rule.Values[i]) > 0.0001f) return false;
            }
            return true;
        }

        // Cameras drawing into a texture before the main camera feed it: backgrounds, blur, minimaps.
        internal static bool IsOffscreenCandidate(string cameraName, bool isMain, bool hasMain,
            float depth, float mainDepth)
        {
            if (isMain || IsInterfaceName(cameraName)) return false;
            return !hasMain || depth < mainDepth;
        }

        internal static bool IsInterfaceName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            return n.StartsWith("ui") || Has(n, " ui") || Has(n, "_ui") || Has(n, "uicam") ||
                Has(n, "hud") || Has(n, "menu") || Has(n, "canvas") || Has(n, "gui") || Has(n, "overlay");
        }

        internal static bool TryScaledSize(int width, int height, float scale, out int scaledWidth, out int scaledHeight)
        {
            scaledWidth = width;
            scaledHeight = height;
            // Tiny targets are usually lookups or data textures, never resize them.
            if (width < 64 || height < 64 || scale >= 0.999f) return false;
            scale = Math.Max(0.25f, scale);
            scaledWidth = Math.Max(16, (int)Math.Round(width * scale));
            scaledHeight = Math.Max(16, (int)Math.Round(height * scale));
            return scaledWidth != width || scaledHeight != height;
        }

        internal static bool ShouldRender(int frame, int interval, int phase)
        {
            if (interval <= 1) return true;
            int slot = (frame + phase) % interval;
            return slot == 0;
        }

        internal static int ClampIterations(int baseline, int max)
        {
            if (max <= 0 || baseline <= max) return baseline;
            return Math.Max(1, max);
        }

        // Standard Assets downsample is a power-of-two divider; 2 is valid for both Bloom and Blur ranges.
        internal static int CheapDownsample(int baseline)
        {
            return Math.Max(baseline, 2);
        }

        internal static string CheapEnumName(string[] names)
        {
            if (names == null) return null;
            for (int i = 0; i < CheapEnumNames.Length; i++)
                for (int j = 0; j < names.Length; j++)
                    if (string.Equals(names[j], CheapEnumNames[i], StringComparison.Ordinal))
                        return names[j];
            return null;
        }

        private static IdentityRule FindRule(string shortTypeName)
        {
            if (string.IsNullOrEmpty(shortTypeName)) return null;
            for (int i = 0; i < IdentityRules.Length; i++)
                if (string.Equals(IdentityRules[i].TypeName, shortTypeName, StringComparison.Ordinal))
                    return IdentityRules[i];
            return null;
        }

        private static bool Has(string value, string token)
        {
            return value.IndexOf(token, StringComparison.Ordinal) >= 0;
        }

        private sealed class IdentityRule
        {
            internal readonly string TypeName;
            internal readonly string[] Members;
            internal readonly float[] Values;

            internal IdentityRule(string typeName, string[] members, float[] values)
            {
                TypeName = typeName;
                Members = members;
                Values = values;
            }
        }
    }
}
