using System.Collections.Generic;
using UnityEngine;

namespace OptiBep
{
    public sealed class Effects2DPage : IMenuPage
    {
        private readonly List<string> missing = new List<string>();

        public string Id { get { return "effects-2d"; } }
        public string Label { get { return "2D"; } }

        // Detect available capabilities, but keep section switches accessible in
        // scenes that use custom 2D backends instead of standard Unity effects.
        public void Draw(MenuContext c)
        {
            c.Optimizer.Detect2DScene();
            missing.Clear();
            Fx2DOptimizer fx = c.Optimizer.Fx2D;
            Render2DOptimizer render = c.Optimizer.Render2D;
            OptiSettings s = c.Settings;

            DrawFutileGraphics(c, fx.FutileTypePresent);

            bool particles = fx.DetectedParticles > 0 || s.Fx2DEmissionPercent.Value < 99.9f ||
                s.Fx2DDisableTrails.Value || s.Fx2DOffscreenCulling.Value || s.Fx2DShortBursts.Value || s.Fx2DAdaptive.Value;
            // Without the URP 2D package a non-default light mode can never act, so it stays hidden too.
            bool lights = fx.Light2DTypePresent &&
                (fx.DetectedLights > 0 || s.Fx2DLightQuality.Value != Light2DQuality.Original);
            if (!particles) missing.Add("particles");
            if (!lights) missing.Add("URP 2D lights");

            bool grain = Shows(render, ImageEffectKind.Grain, s.Render2DDisableFilmGrain.Value, "film grain");
            bool lens = Shows(render, ImageEffectKind.Lens, s.Render2DDisableLensEffects.Value, "lens effects");
            bool blur = Shows(render, ImageEffectKind.Blur, s.Render2DDisableBlurEffects.Value, "camera blur");
            bool grading = Shows(render, ImageEffectKind.Grading, s.Render2DDisableColorGrading.Value, "color grading");
            bool identity = Shows(render.DetectedIdentityEffects, !s.Render2DSkipIdentityEffects.Value, null);
            bool passes = Shows(render.DetectedPassEffects, s.Render2DMaxEffectIterations.Value != 0, "multi-pass effects");
            bool quality = Shows(render.DetectedQualityEffects, s.Render2DCheapEffectQuality.Value, null);
            bool offscreen = Shows(render.DetectedOffscreenCameras,
                s.Render2DOffscreenCameraScale.Value < 0.999f || s.Render2DOffscreenCameraInterval.Value > 1, "offscreen cameras");
            bool effects = grain || lens || blur || grading || identity || passes || quality;

            GUILayout.Label("2D SCENE DIAGNOSTICS (READ-ONLY)", c.Theme.Section);
            GUILayout.Label("Unity cameras: " + render.DetectedCameras +
                "  |  Sprites: " + fx.DetectedSpriteRenderers +
                "  |  Canvas: " + fx.DetectedCanvases, c.Theme.SubtitleLeft);
            GUILayout.Label("Unity particles: " + fx.DetectedParticles +
                "  |  URP lights: " + fx.DetectedLights +
                "  |  Image FX: " + render.DetectedImageEffects, c.Theme.SubtitleLeft);
            if (fx.FutileTypePresent)
            {
                FutileSceneScanner.Result f = fx.FutileScene;
                GUILayout.Space(5f);
                GUILayout.Label("FUTILE / RAIN WORLD SCENE", c.Theme.Section);
                if (f.TreeAccessible)
                {
                    GUILayout.Label("Stages: " + f.Stages + "  |  Nodes: " + f.Nodes +
                        "  |  Sprites: " + f.Sprites, c.Theme.SubtitleLeft);
                    GUILayout.Label("Futile particles: " + f.ParticleSystems +
                        "  |  Text: " + f.Labels + "  |  Containers: " + f.Containers,
                        c.Theme.SubtitleLeft);
                }
                else GUILayout.Label("Futile stage tree unavailable" +
                    (f.TreeError != null ? " (" + f.TreeError + ")" : "") + ".",
                    c.Theme.SubtitleLeft);
                if (f.Cameras > 0)
                {
                    GUILayout.Label("Room cameras: " + f.Cameras + "  |  Rooms: " + f.Rooms +
                        "  |  Drawables: " + f.RoomDrawables, c.Theme.SubtitleLeft);
                    GUILayout.Label("Cosmetic sprites: " + f.CosmeticSprites +
                        "  |  Room FX: " + f.RoomEffects, c.Theme.SubtitleLeft);
                    if (f.CosmeticTypeSummary.Length > 0)
                        GUILayout.Label("Cosmetic classes (top 5): " +
                            f.CosmeticTypeSummary, c.Theme.SubtitleLeft);
                    GUILayout.Label("Lights: " + f.Lights +
                        "  |  Cosmetic lights: " + f.CosmeticLights, c.Theme.SubtitleLeft);
                    GUILayout.Label("Sprite leasers: " + f.SpriteLeasers +
                        "  |  Leased sprites: " + f.LeasedSprites, c.Theme.SubtitleLeft);
                }
                if (f.Truncated) GUILayout.Label("Scan capped to protect frame time.", c.Theme.SubtitleLeft);
                GUILayout.Space(6f);
                GUILayout.Label("FUTILE RENDER LAYERS", c.Theme.Section);
                if (f.LayerDataAccessible)
                {
                    GUILayout.Label("Live: " + f.LiveRenderLayers +
                        "  |  All: " + f.TotalRenderLayers +
                        "  |  Cached: " + f.CachedRenderLayers, c.Theme.SubtitleLeft);
                    GUILayout.Label("Materials: " + f.UniqueLayerMaterials +
                        "  |  Shaders: " + f.UniqueLayerShaders +
                        "  |  Used atlases: " + f.UsedLayerAtlases, c.Theme.SubtitleLeft);
                    if (f.TopLayerShaders.Length > 0)
                        GUILayout.Label("Shader layers (top 4): " + f.TopLayerShaders, c.Theme.SubtitleLeft);
                    GUILayout.Label("Render layers are not measured GPU draw calls.", c.Theme.SubtitleLeft);
                }
                else GUILayout.Label("Renderer layer lists unavailable" +
                    (f.LayerError == null ? "" : " (" + f.LayerError + ")") + ".", c.Theme.SubtitleLeft);
                if (f.LayerTruncated) GUILayout.Label("Layer inspection capped.", c.Theme.SubtitleLeft);
                GUILayout.Space(6f);
                GUILayout.Label("FUTILE ATLAS INSPECTOR", c.Theme.Section);
                if (f.AtlasDataAccessible)
                {
                    GUILayout.Label("Atlases: " + f.AtlasCount +
                        "  |  Textures: " + f.UniqueAtlasTextures +
                        "  |  Elements: " + f.AtlasElements, c.Theme.SubtitleLeft);
                    GUILayout.Label("RGBA32 equivalent: " +
                        (f.AtlasRgba32EquivalentBytes / 1048576.0).ToString("0.0") +
                        " MiB (reference only; not actual VRAM).", c.Theme.SubtitleLeft);
                    if (f.TopAtlasTextures.Length > 0)
                        GUILayout.Label("Largest atlas textures: " + f.TopAtlasTextures, c.Theme.SubtitleLeft);
                }
                else GUILayout.Label("Atlas data unavailable" +
                    (f.AtlasError == null ? "" : " (" + f.AtlasError + ")") + ".", c.Theme.SubtitleLeft);
                if (f.AtlasTruncated) GUILayout.Label("Atlas inspection capped.", c.Theme.SubtitleLeft);
                GUILayout.Label("Scene scan is read-only; Futile atlas appearance is controlled separately.", c.Theme.SubtitleLeft);
            }
            if (fx.Tk2dTypePresent)
                GUILayout.Label("tk2d sprite components: " + fx.DetectedTk2dSprites +
                    " (diagnostic only; not optimized).", c.Theme.SubtitleLeft);

            Framework2DScanner.Snapshot scan = fx.FrameworkScene;
            GUILayout.Space(6f);
            GUILayout.Label("2D FRAMEWORKS / RENDER INVENTORY", c.Theme.Section);
            if (scan.LoadedFrameworks == 0)
                GUILayout.Label("No recognized framework classes loaded yet.", c.Theme.SubtitleLeft);
            for (int i = 0; i < scan.Entries.Length; i++)
            {
                Framework2DScanner.Entry e = scan.Entries[i];
                if (e.LoadedTypes == 0) continue;
                GUILayout.Label(e.Name + " (" + e.Role + "): " + e.SceneComponents +
                    " components; " + e.LoadedTypes + " types loaded" +
                    (e.UncountableTypes > 0 ? " (managed nodes not enumerable)" : ""),
                    c.Theme.SubtitleLeft);
            }
            if (scan.HighComponentCount)
                GUILayout.Label("High component count: check frame times before optimizing. Count alone does not measure GPU load.", c.Theme.SubtitleLeft);
            GUILayout.Label("Detection only: listed frameworks are not automatically optimized.", c.Theme.SubtitleLeft);

            DrawFx2D(c, particles, lights);
            DrawRender2D(c, grain, lens, blur, grading, identity, passes, quality, effects, offscreen);

            GUILayout.Space(8f);
            if (!particles && !lights && !effects && !offscreen)
                GUILayout.Label(fx.FutileTypePresent
                    ? "Unity FX controls do not affect Futile sprites. See scene counts above."
                    : "No compatible Unity effects found. Custom shaders may still render.",
                    c.Theme.SubtitleLeft);
            else if (missing.Count > 0)
                GUILayout.Label("Hidden, not found in this scene: " + string.Join(", ", missing.ToArray()) + ".",
                    c.Theme.SubtitleLeft);
            if (GUILayout.Button("Scan this scene now", c.Theme.Button))
            {
                c.Optimizer.Scan2DSceneNow();
            }
        }

        private static void DrawFutileGraphics(MenuContext c, bool futilePresent)
        {
            if (!futilePresent) return;
            GUILayout.Label("FUTILE SPRITE APPEARANCE", c.Theme.Section);
            FutileAtlasFilter selected = c.Settings.FutileAtlasFiltering.Value;
            bool changed = false;
            using (BeginHorizontal())
            {
                if (GUILayout.Button("Original", selected == FutileAtlasFilter.Original ? c.Theme.ButtonOn : c.Theme.Button))
                { c.Settings.FutileAtlasFiltering.Value = FutileAtlasFilter.Original; changed = true; }
                if (GUILayout.Button("Pixelated", selected == FutileAtlasFilter.Point ? c.Theme.ButtonOn : c.Theme.Button))
                { c.Settings.FutileAtlasFiltering.Value = FutileAtlasFilter.Point; changed = true; }
                if (GUILayout.Button("Smooth", selected == FutileAtlasFilter.Bilinear ? c.Theme.ButtonOn : c.Theme.Button))
                { c.Settings.FutileAtlasFiltering.Value = FutileAtlasFilter.Bilinear; changed = true; }
            }
            GUILayout.Label("Changes Futile sprite atlas filtering, not sprite count. Original restores the game's values. Visual effect only; no guaranteed FPS improvement.",
                c.Theme.SubtitleLeft);
            GUILayout.Label("Atlas status: " + c.Optimizer.FutileAtlasStatus, c.Theme.SubtitleLeft);
            if (changed)
            {
                c.Optimizer.ApplyFutileAtlasNow();
                c.MarkChanged(false);
            }
            GUILayout.Space(8f);
        }

        private bool Shows(Render2DOptimizer render, ImageEffectKind kind, bool nonDefault, string label)
        {
            return Shows(render.DetectedEffects(kind), nonDefault, label);
        }

        private bool Shows(int detected, bool nonDefault, string label)
        {
            if (detected > 0 || nonDefault) return true;
            if (label != null) missing.Add(label);
            return false;
        }

        private static void DrawFx2D(MenuContext c, bool particles, bool lights)
        {
            bool changed = false;
            GUILayout.Label("2D EFFECTS OPTIMIZER", c.Theme.Section);
            changed |= OptiControls.Toggle(c, "Enable 2D effects optimizations", c.Settings.Fx2DEnabled);
            GUILayout.Label("Unity particle/URP effects only; Futile and tk2d untouched.",
                c.Theme.SubtitleLeft);

            if (particles)
            {
                GUILayout.Space(8f);
                GUILayout.Label("PARTICLES / TRAILS", c.Theme.Section);
                changed |= OptiControls.PercentSlider(c, "Decorative particle emission", c.Settings.Fx2DEmissionPercent);
                changed |= OptiControls.Toggle(c, "Disable decorative trails", c.Settings.Fx2DDisableTrails);
                changed |= OptiControls.Toggle(c, "Offscreen FX culling (PauseAndCatchup)", c.Settings.Fx2DOffscreenCulling);
                // Fx2D skips short FX while the global particle budget owns maxParticles.
                if (c.Settings.ParticlePercent.Value >= 99.9f)
                {
                    changed |= OptiControls.Toggle(c, "Experimental: short impact / spark / smoke FX", c.Settings.Fx2DShortBursts);
                    GUILayout.Label("Short FX uses a particle-count limit, not emission rate. May affect timed visuals; disable if particles look incorrect.",
                        c.Theme.SubtitleLeft);
                }
                else
                {
                    GUILayout.Label("Short impact / spark / smoke FX: inactive, requires EFFECTS Particle Budget = 100%.",
                        c.Theme.SubtitleLeft);
                }
            }

            if (lights)
            {
                GUILayout.Space(8f);
                GUILayout.Label("URP 2D LIGHTING", c.Theme.Section);
                Light2DQuality mode = c.Settings.Fx2DLightQuality.Value;
                using (BeginHorizontal())
                {
                    if (GUILayout.Button("Original", mode == Light2DQuality.Original ? c.Theme.ButtonOn : c.Theme.Button))
                    {
                        c.Settings.Fx2DLightQuality.Value = Light2DQuality.Original;
                        changed = true;
                    }
                    if (GUILayout.Button("Low", mode == Light2DQuality.Low ? c.Theme.ButtonOn : c.Theme.Button))
                    {
                        c.Settings.Fx2DLightQuality.Value = Light2DQuality.Low;
                        changed = true;
                    }
                    if (GUILayout.Button("Decor FX Off", mode == Light2DQuality.DisableDecorative ? c.Theme.ButtonOn : c.Theme.Button))
                    {
                        c.Settings.Fx2DLightQuality.Value = Light2DQuality.DisableDecorative;
                        changed = true;
                    }
                }
                GUILayout.Label("URP Light2D only. Low removes shadow/volume contribution; Decor FX Off skips global lights and disables only effect-named lights.",
                    c.Theme.SubtitleLeft);
            }

            if (particles)
            {
                GUILayout.Space(8f);
                GUILayout.Label("ADAPTIVE PARTICLE FX", c.Theme.Section);
                changed |= OptiControls.Toggle(c, "Adaptive emission based on FPS", c.Settings.Fx2DAdaptive);
                changed |= OptiControls.IntStepSlider(c, "Target FPS", c.Settings.Fx2DTargetFPS, 30, 120, 5, "");
                GUILayout.Label("Slow adjustments every few seconds. Does not change physics or screen resolution.",
                    c.Theme.SubtitleLeft);
                string adaptive = AdaptiveNote(c);
                if (adaptive != null) GUILayout.Label(adaptive, c.Theme.SubtitleLeft);
            }

            GUILayout.Label("Status: " + c.Optimizer.Fx2DStatus, c.Theme.SubtitleLeft);
            if (changed)
            {
                c.Optimizer.ApplyFx2DNow();
                c.MarkChanged(false);
            }
        }

        private static string AdaptiveNote(MenuContext c)
        {
            OptiSettings s = c.Settings;
            if (!s.Fx2DEnabled.Value || !s.Fx2DAdaptive.Value) return null;
            if (s.Fx2DEmissionPercent.Value <= 0f)
                return "Adaptive: inactive, decorative emission is already 0%.";
            Fx2DOptimizer fx = c.Optimizer.Fx2D;
            if (fx.AdaptiveLevel > 0)
                return "Adaptive: reducing emission, level " + fx.AdaptiveLevel + " of 3.";
            int target = Mathf.Clamp(s.Fx2DTargetFPS.Value, 30, 120);
            float fps = fx.AverageFps;
            if (fps > target * 1.12f)
                return "Adaptive: inactive right now, " + Mathf.RoundToInt(fps) + " FPS is above the " + target + " FPS target.";
            return null;
        }

        private static void DrawRender2D(MenuContext c, bool grain, bool lens, bool blur, bool grading,
            bool identity, bool passes, bool quality, bool effects, bool offscreen)
        {
            bool changed = false;
            GUILayout.Space(12f);
            GUILayout.Label("2D RENDER / CAMERA EFFECTS", c.Theme.Section);
            changed |= OptiControls.Toggle(c, "Enable 2D render optimizations", c.Settings.Render2DEnabled);
            GUILayout.Label("Built-in renderer camera effects (OnRenderImage) and offscreen cameras. Bloom follows EFFECTS No Bloom.",
                c.Theme.SubtitleLeft);

            if (effects)
            {
                GUILayout.Space(8f);
                GUILayout.Label("CAMERA IMAGE EFFECTS", c.Theme.Section);
                if (grain) changed |= OptiControls.Toggle(c, "Disable film grain / noise", c.Settings.Render2DDisableFilmGrain);
                if (lens) changed |= OptiControls.Toggle(c, "Disable vignette / chromatic aberration", c.Settings.Render2DDisableLensEffects);
                if (blur) changed |= OptiControls.Toggle(c, "Disable camera blur / depth of field", c.Settings.Render2DDisableBlurEffects);
                if (grading) changed |= OptiControls.Toggle(c, "Disable color grading (changes look)", c.Settings.Render2DDisableColorGrading);
                if (identity) changed |= OptiControls.Toggle(c, "Skip effects that do not change the image", c.Settings.Render2DSkipIdentityEffects);
                if (passes) changed |= OptiControls.IntStepSlider(c, "Max blur/bloom passes (0 = game)", c.Settings.Render2DMaxEffectIterations, 0, 4, 1, "");
                if (quality) changed |= OptiControls.Toggle(c, "Cheapest effect downsample / quality", c.Settings.Render2DCheapEffectQuality);
            }

            if (offscreen)
            {
                GUILayout.Space(8f);
                GUILayout.Label("OFFSCREEN CAMERAS", c.Theme.Section);
                changed |= OptiControls.FloatSlider(c, "Offscreen texture scale", c.Settings.Render2DOffscreenCameraScale, 0.25f, 1f, 0.05f, "x");
                changed |= OptiControls.IntStepSlider(c, "Render offscreen cameras every N frames", c.Settings.Render2DOffscreenCameraInterval, 1, 4, 1, "");
                GUILayout.Label("Cameras that draw into a texture before the main camera (blurred backgrounds, minimaps). Main and UI cameras are never touched.",
                    c.Theme.SubtitleLeft);
            }

            GUILayout.Label("Status: " + c.Optimizer.Render2DStatus, c.Theme.SubtitleLeft);
            if (changed)
            {
                c.Optimizer.ApplyRender2DNow();
                c.MarkChanged(false);
            }
        }

        private static System.IDisposable BeginHorizontal()
        {
            GUILayout.BeginHorizontal();
            return new HorizontalScope();
        }

        private sealed class HorizontalScope : System.IDisposable
        {
            public void Dispose() { GUILayout.EndHorizontal(); }
        }
    }
}
