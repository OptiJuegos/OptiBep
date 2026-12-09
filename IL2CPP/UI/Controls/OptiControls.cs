using BepInEx.Configuration;
using UnityEngine;
using GUILayout = OptiBep.CompatGUILayout;

namespace OptiBep
{
    public static class OptiControls
    {
        public static bool Toggle(MenuContext c, string label, ConfigEntry<bool> entry)
        {
            GUIStyle style = entry.Value ? c.Theme.ButtonOn : c.Theme.ButtonOff;
            string state = entry.Value ? "ON" : "OFF";
            if (!GUILayout.Button(state + "   " + label, style))
                return false;
            entry.Value = !entry.Value;
            return true;
        }

        public static bool FpsButtons(MenuContext c)
        {
            bool changed = false;
            ConfigEntry<int> entry = c.Settings.TargetFPS;
            GUILayout.Label("FPS limit: " + (entry.Value < 0 ? "Unlimited" : entry.Value.ToString()), c.Theme.Label);
            using (GuiLayout.Horizontal())
            {
                changed |= IntButton(c, "30", entry, 30);
                changed |= IntButton(c, "60", entry, 60);
                changed |= IntButton(c, "120", entry, 120);
                changed |= IntButton(c, "Unlimited", entry, -1);
            }
            return changed;
        }

        public static bool RenderScale(MenuContext c)
        {
            float oldValue = c.Settings.RenderScale.Value;
            float value = Mathf.Clamp(oldValue, 0.25f, 1f);
            GUILayout.Label("Internal resolution: " + Mathf.RoundToInt(value * 100f) + "%", c.Theme.Label);
            float newValue = GUILayout.HorizontalSlider(value, 0.25f, 1f, c.Theme.Slider, c.Theme.SliderThumb);
            newValue = Mathf.Clamp(Mathf.Round(newValue * 20f) / 20f, 0.25f, 1f);
            if (Mathf.Abs(newValue - oldValue) <= 0.001f) return false;
            c.Settings.RenderScale.Value = newValue;
            return true;
        }

        public static bool LodBias(MenuContext c)
        {
            float oldValue = c.Settings.LodBias.Value;
            float value = Mathf.Clamp(oldValue, 0.10f, 2f);
            GUILayout.Label("LOD quality: " + value.ToString("0.00") + "x", c.Theme.Label);
            float newValue = GUILayout.HorizontalSlider(value, 0.10f, 2f, c.Theme.Slider, c.Theme.SliderThumb);
            newValue = Mathf.Clamp(Mathf.Round(newValue * 20f) / 20f, 0.10f, 2f);
            if (Mathf.Abs(newValue - oldValue) <= 0.001f) return false;
            c.Settings.LodBias.Value = newValue;
            return true;
        }

        public static bool MaximumLod(MenuContext c)
        {
            int value = c.Settings.MaximumLODLevel.Value;
            GUILayout.Label("Maximum LOD level: " + (value < 0 ? "Original" : value.ToString()), c.Theme.Label);
            bool changed = false;
            using (GuiLayout.Horizontal())
            {
                if (GUILayout.Button("Original", value < 0 ? c.Theme.ButtonOn : c.Theme.Button))
                { c.Settings.MaximumLODLevel.Value = -1; changed = true; }
                for (int i = 0; i <= 3; i++)
                {
                    if (GUILayout.Button(i.ToString(), value == i ? c.Theme.ButtonOn : c.Theme.Button))
                    { c.Settings.MaximumLODLevel.Value = i; changed = true; }
                }
            }
            return changed;
        }

        public static bool TextureQuality(MenuContext c)
        {
            int value = c.Settings.TextureMipmapLimit.Value;
            string[] names = new string[] { "Full", "Half", "Quarter", "Eighth" };
            string current = value < 0 ? "Original" : names[Mathf.Clamp(value, 0, 3)];
            GUILayout.Label("Texture quality: " + current, c.Theme.Label);
            bool changed = false;
            using (GuiLayout.Horizontal())
            {
                if (GUILayout.Button("Original", value < 0 ? c.Theme.ButtonOn : c.Theme.Button))
                { c.Settings.TextureMipmapLimit.Value = -1; changed = true; }
                for (int i = 0; i < names.Length; i++)
                {
                    if (GUILayout.Button(names[i], value == i ? c.Theme.ButtonOn : c.Theme.Button))
                    { c.Settings.TextureMipmapLimit.Value = i; changed = true; }
                }
            }
            return changed;
        }

        public static bool SkinWeights(MenuContext c)
        {
            int value = c.Settings.MaxSkinWeights.Value;
            GUILayout.Label("Skin weights: " + (value <= 0 ? "Original" : value.ToString()), c.Theme.Label);
            bool changed = false;
            using (GuiLayout.Horizontal())
            {
                changed |= IntButton(c, "Original", c.Settings.MaxSkinWeights, 0);
                changed |= IntButton(c, "1 bone", c.Settings.MaxSkinWeights, 1);
                changed |= IntButton(c, "2 bones", c.Settings.MaxSkinWeights, 2);
                changed |= IntButton(c, "4 bones", c.Settings.MaxSkinWeights, 4);
            }
            return changed;
        }

        public static bool DynamicLights(MenuContext c)
        {
            DynamicLightMode mode = c.Settings.DynamicLights.Value;
            GUILayout.Label("Dynamic lights: " + mode.ToString(), c.Theme.Label);
            bool changed = false;
            using (GuiLayout.Horizontal())
            {
                if (GUILayout.Button("Normal", mode == DynamicLightMode.Normal ? c.Theme.ButtonOn : c.Theme.Button))
                { c.Settings.DynamicLights.Value = DynamicLightMode.Normal; changed = true; }
                if (GUILayout.Button("Main Only", mode == DynamicLightMode.MainOnly ? c.Theme.ButtonOn : c.Theme.Button))
                { c.Settings.DynamicLights.Value = DynamicLightMode.MainOnly; changed = true; }
                if (GUILayout.Button("Off", mode == DynamicLightMode.Off ? c.Theme.ButtonOff : c.Theme.Button))
                { c.Settings.DynamicLights.Value = DynamicLightMode.Off; changed = true; }
            }
            return changed;
        }

        public static bool FarClip(MenuContext c)
        {
            float oldValue = Mathf.Clamp(c.Settings.CameraFarClip.Value, 0f, 2000f);
            string label = oldValue < 1f ? "Original" : Mathf.RoundToInt(oldValue) + "m";
            GUILayout.Label("Render distance / far clip: " + label, c.Theme.Label);
            float newValue = GUILayout.HorizontalSlider(oldValue, 0f, 2000f, c.Theme.Slider, c.Theme.SliderThumb);
            newValue = Mathf.Round(newValue / 25f) * 25f;
            if (newValue < 25f) newValue = 0f;
            if (Mathf.Abs(newValue - oldValue) <= 0.1f) return false;
            c.Settings.CameraFarClip.Value = newValue;
            return true;
        }

        public static bool DistanceCulling(MenuContext c)
        {
            float oldValue = Mathf.Clamp(c.Settings.DistanceCullingDistance.Value, 0f, 2000f);
            string label = oldValue < 1f ? "Off" : Mathf.RoundToInt(oldValue) + "m";
            GUILayout.Label("Object distance culling: " + label, c.Theme.Label);
            float newValue = GUILayout.HorizontalSlider(oldValue, 0f, 2000f, c.Theme.Slider, c.Theme.SliderThumb);
            newValue = Mathf.Round(newValue / 25f) * 25f;
            if (newValue < 25f) newValue = 0f;
            if (Mathf.Abs(newValue - oldValue) <= 0.1f) return false;
            c.Settings.DistanceCullingDistance.Value = newValue;
            return true;
        }

        public static bool AnimationDistance(MenuContext c, string label, ConfigEntry<float> entry, float min, float max, float step)
        {
            float oldValue = Mathf.Clamp(entry.Value, min, max);
            GUILayout.Label(label + ": " + Mathf.RoundToInt(oldValue) + "m", c.Theme.Label);
            float newValue = GUILayout.HorizontalSlider(oldValue, min, max, c.Theme.Slider, c.Theme.SliderThumb);
            newValue = Mathf.Round(newValue / step) * step;
            newValue = Mathf.Clamp(newValue, min, max);
            if (Mathf.Abs(newValue - oldValue) <= 0.1f) return false;
            entry.Value = newValue;
            return true;
        }

        public static bool FloatSlider(MenuContext c, string label, ConfigEntry<float> entry, float min, float max, float step, string suffix)
        {
            float oldValue = Mathf.Clamp(entry.Value, min, max);
            string valueText = oldValue.ToString(step < 1f ? "0.00" : "0") + (string.IsNullOrEmpty(suffix) ? string.Empty : " " + suffix);
            GUILayout.Label(label + ": " + valueText, c.Theme.Label);
            float newValue = GUILayout.HorizontalSlider(oldValue, min, max, c.Theme.Slider, c.Theme.SliderThumb);
            if (step > 0f)
                newValue = Mathf.Round(newValue / step) * step;
            newValue = Mathf.Clamp(newValue, min, max);
            if (Mathf.Abs(newValue - oldValue) <= 0.001f) return false;
            entry.Value = newValue;
            return true;
        }

        public static bool IntStepSlider(MenuContext c, string label, ConfigEntry<int> entry, int min, int max, int step, string suffix)
        {
            int oldValue = Mathf.Clamp(entry.Value, min, max);
            GUILayout.Label(label + ": " + oldValue + (string.IsNullOrEmpty(suffix) ? string.Empty : " " + suffix), c.Theme.Label);
            int newValue = Mathf.RoundToInt(GUILayout.HorizontalSlider(oldValue, min, max, c.Theme.Slider, c.Theme.SliderThumb));
            if (step > 1)
                newValue = Mathf.RoundToInt(newValue / (float)step) * step;
            newValue = Mathf.Clamp(newValue, min, max);
            if (newValue == oldValue) return false;
            entry.Value = newValue;
            return true;
        }

        public static bool PercentSlider(MenuContext c, string label, ConfigEntry<float> entry)
        {
            float oldValue = Mathf.Clamp(entry.Value, 0f, 100f);
            GUILayout.Label(label + ": " + Mathf.RoundToInt(oldValue) + "%", c.Theme.Label);
            float newValue = GUILayout.HorizontalSlider(oldValue, 0f, 100f, c.Theme.Slider, c.Theme.SliderThumb);
            newValue = Mathf.Round(newValue / 5f) * 5f;
            if (Mathf.Abs(newValue - oldValue) <= 0.1f) return false;
            entry.Value = newValue;
            return true;
        }

        public static bool ParticleRaycastBudget(MenuContext c)
        {
            int stored = c.Settings.ParticleRaycastBudget.Value;
            int originalBudget;
            bool supported = c.Optimizer.TryGetParticleRaycastBudget(out originalBudget);
            if (!supported)
            {
                GUILayout.Label("Particle Raycast Budget: unsupported by this Unity build", c.Theme.Label);
                return false;
            }

            originalBudget = Mathf.Max(0, originalBudget);
            string mode = stored < 0 ? "Original (" + originalBudget + ")" : "Custom (" + stored + ")";
            GUILayout.Label("Particle Raycast Budget: " + mode, c.Theme.Label);

            bool changed = false;
            if (GUILayout.Button("Use Original Game Budget (" + originalBudget + ")", stored < 0 ? c.Theme.ButtonOn : c.Theme.Button))
            {
                if (stored >= 0)
                {
                    c.Settings.ParticleRaycastBudget.Value = -1;
                    stored = -1;
                    changed = true;
                }
            }

            int maxBudget = Mathf.Max(4096, Mathf.CeilToInt(originalBudget / 256f) * 256);
            int sourceValue = stored < 0 ? originalBudget : Mathf.Clamp(stored, 0, maxBudget);
            int sliderValue = Mathf.RoundToInt(sourceValue / 16f) * 16;
            sliderValue = Mathf.Clamp(sliderValue, 0, maxBudget);
            int newValue = Mathf.RoundToInt(GUILayout.HorizontalSlider(sliderValue, 0, maxBudget, c.Theme.Slider, c.Theme.SliderThumb));
            newValue = Mathf.RoundToInt(newValue / 16f) * 16;
            newValue = Mathf.Clamp(newValue, 0, maxBudget);
            if (newValue != sliderValue)
            {
                c.Settings.ParticleRaycastBudget.Value = newValue;
                changed = true;
            }
            return changed;
        }

        private static bool IntButton(MenuContext c, string label, ConfigEntry<int> entry, int value)
        {
            if (!GUILayout.Button(label, entry.Value == value ? c.Theme.ButtonOn : c.Theme.Button))
                return false;
            entry.Value = value;
            return true;
        }
    }
}
