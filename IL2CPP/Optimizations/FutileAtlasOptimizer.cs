using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    // Opt-in visual adjustment only: Futile atlas textures' sampling mode.
    // Never changes sprites, their transforms, game objects, shaders, or physics.
    internal sealed class FutileAtlasOptimizer
    {
        private const int MaxAtlases = 2048;
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly OptiSettings settings;
        private readonly ManualLogSource log;
        private readonly Dictionary<Texture, FilterMode> original =
            new Dictionary<Texture, FilterMode>();
        private float nextApply;
        private bool warned;
        internal string Status { get; private set; }
        internal int ModifiedTextures { get { return original.Count; } }

        internal FutileAtlasOptimizer(OptiSettings settings, ManualLogSource log)
        {
            this.settings = settings;
            this.log = log;
            Status = "Original (no changes)";
        }

        internal void Update()
        {
            if (!settings.Enabled.Value || settings.FutileAtlasFiltering.Value == FutileAtlasFilter.Original)
            {
                if (original.Count != 0) Restore();
                return;
            }
            if (Time.unscaledTime < nextApply) return;
            ApplyNow();
        }

        internal void ApplyNow()
        {
            nextApply = Time.unscaledTime + 5f;
            if (!settings.Enabled.Value || settings.FutileAtlasFiltering.Value == FutileAtlasFilter.Original)
            {
                Restore();
                return;
            }
            try
            {
                Type futile = ReflectionUtil.FindType("Futile");
                if (futile == null) { Status = "Futile not detected"; return; }
                FieldInfo managerField = futile.GetField("atlasManager", Static);
                object manager = managerField == null ? null : managerField.GetValue(null);
                if (manager == null) { Status = "Futile atlas manager not initialized"; return; }
                IEnumerable atlases = ReflectionUtil.GetMember(manager, "_atlases") as IEnumerable;
                if (atlases == null) { Status = "Futile atlas collection unavailable"; return; }

                FilterMode requested = settings.FutileAtlasFiltering.Value == FutileAtlasFilter.Point
                    ? FilterMode.Point : FilterMode.Bilinear;
                int inspected = 0;
                foreach (object atlas in atlases)
                {
                    if (inspected++ >= MaxAtlases)
                    {
                        Status = "Atlas scan capped (2048); " + original.Count + " textures controlled";
                        return;
                    }
                    if (atlas == null) continue;
                    Texture texture = ReflectionUtil.GetMember(atlas, "_texture") as Texture;
                    if (texture == null) continue;
                    try
                    {
                        FilterMode baseline;
                        if (!original.TryGetValue(texture, out baseline))
                            original.Add(texture, texture.filterMode);
                        if (texture.filterMode != requested) texture.filterMode = requested;
                    }
                    catch (Exception ex) { WarnOnce(ex); }
                }
                Status = (requested == FilterMode.Point ? "Pixelated" : "Smooth") +
                    " - " + original.Count + " atlas textures; reversible";
            }
            catch (Exception ex)
            {
                WarnOnce(ex);
                Status = "Unavailable: " + ex.GetType().Name;
            }
        }

        internal void Restore()
        {
            foreach (KeyValuePair<Texture, FilterMode> entry in original)
            {
                try
                {
                    if (entry.Key != null) entry.Key.filterMode = entry.Value;
                }
                catch (Exception ex) { WarnOnce(ex); }
            }
            original.Clear();
            nextApply = 0f;
            Status = "Original (game texture settings restored)";
        }

        private void WarnOnce(Exception ex)
        {
            if (warned) return;
            warned = true;
            log.LogWarning("OptiBep Futile atlas filtering: " + ex.Message);
        }
    }
}
