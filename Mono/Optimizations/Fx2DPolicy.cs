using System;

namespace OptiBep
{
    // Pure, testable rules; the renderer-specific engine access lives in Fx2DOptimizer.
    internal static class Fx2DPolicy
    {
        internal static bool IsDecorativeLoop(bool loop, bool collision, bool triggers, bool subEmitters)
        {
            return loop && !collision && !triggers && !subEmitters;
        }

        // One-shot effects are common in sprite-based games. Only opt-in named
        // visual effects with no particle collision/trigger/sub-emitter events.
        internal static bool IsDecorativeBurst(string name, bool loop,
            bool collision, bool triggers, bool subEmitters)
        {
            if (loop || collision || triggers || subEmitters || string.IsNullOrEmpty(name))
                return false;
            string n = name.ToLowerInvariant();
            return n.Contains("impact") || n.Contains("spark") ||
                n.Contains("dust") || n.Contains("smoke") ||
                n.Contains("debris") || n.Contains("puff") ||
                n.Contains("splash") || n.Contains("particle");
        }

        internal static bool IsDecorativeLight(string name, string lightType)
        {
            if (string.IsNullOrEmpty(name) ||
                (!string.IsNullOrEmpty(lightType) &&
                    lightType.IndexOf("Global", StringComparison.OrdinalIgnoreCase) >= 0))
                return false;
            string n = name.ToLowerInvariant();
            return n.Contains("particle") || n.Contains("vfx") || n.Contains("effect") ||
                n.Contains("decor") || n.StartsWith("fx_") || n.StartsWith("fx-");
        }

        // Three reductions at most; restore only after sufficient headroom.
        internal static int NextLevel(int current, float fps, int target, float elapsed)
        {
            if (elapsed < 3f || fps <= 0f) return current;
            if (fps < target * 0.88f) return Math.Min(3, current + 1);
            if (fps > target * 1.12f) return Math.Max(0, current - 1);
            return current;
        }

        internal static float AdaptiveFactor(int level)
        {
            return level <= 0 ? 1f : level == 1 ? 0.80f : level == 2 ? 0.60f : 0.40f;
        }
    }
}
