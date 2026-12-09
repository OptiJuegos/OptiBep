using System;
using OptiBep;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using BepInEx.Logging;

public static class Fx2DOptimizerTests
{
    static void Require(bool pass, string message)
    {
        if (!pass) throw new Exception("FAIL: " + message);
    }
    static bool Near(float a, float b) { return Math.Abs(a - b) < 0.001f; }
    static Framework2DScanner.Entry FindFramework(Framework2DScanner.Snapshot snapshot, string name)
    {
        foreach (Framework2DScanner.Entry entry in snapshot.Entries)
            if (entry.Name == name) return entry;
        throw new Exception("Missing framework entry: " + name);
    }

    public static void Run()
    {
        Require(Fx2DPolicy.IsDecorativeLoop(true, false, false, false), "Safe loop");
        Require(!Fx2DPolicy.IsDecorativeLoop(true, true, false, false), "Collision protection");
        Require(!Fx2DPolicy.IsDecorativeLoop(true, false, true, false), "Trigger protection");
        Require(!Fx2DPolicy.IsDecorativeLoop(true, false, false, true), "Sub-emitter protection");
        Require(!Fx2DPolicy.IsDecorativeLoop(false, false, false, false), "One-shot protection");
        Require(Fx2DPolicy.IsDecorativeBurst("Slash Impact R", false, false, false, false),
            "Opt-in name-based impact effects");
        Require(!Fx2DPolicy.IsDecorativeBurst("Hero Damage", false, false, false, false),
            "No arbitrary one-shot gameplay effects");
        Require(!Fx2DPolicy.IsDecorativeBurst("Impact", true, false, false, false),
            "Burst filter only applies to one-shots");
        Require(!Fx2DPolicy.IsDecorativeBurst("Slash Impact R", false, true, false, false),
            "Burst collision protection");
        Require(!Fx2DPolicy.IsDecorativeLight("player", "Point"), "Gameplay light protection");
        Require(!Fx2DPolicy.IsDecorativeLight("fx_star", "Global"), "Global light protection");
        Require(Fx2DPolicy.IsDecorativeLight("fx_glow", "Point"), "Decorative light detection");
        Require(Fx2DPolicy.NextLevel(0, 30f, 60, 1f) == 0, "Minimum duration");
        Require(Fx2DPolicy.NextLevel(0, 30f, 60, 3f) == 1, "Downshift");
        Require(Fx2DPolicy.NextLevel(1, 58f, 60, 3f) == 1, "Hysteresis");
        Require(Fx2DPolicy.NextLevel(1, 72f, 60, 3f) == 0, "Recovery");
        Require(Fx2DPolicy.NextLevel(3, 20f, 60, 3f) == 3, "Reduction bound");

        OptiSettings settings = new OptiSettings();
        ManualLogSource log = new ManualLogSource();
        ParticleSystem decorative = new ParticleSystem { name = "waterfall loop" };
        ParticleSystem gameplay = new ParticleSystem { name = "collision effect" };
        gameplay.collision.enabled = true;
        ParticleSystem oneShot = new ParticleSystem { name = "one shot" };
        oneShot.main.loop = false;
        ParticleSystem impact = new ParticleSystem { name = "Slash Impact R" };
        impact.main.loop = false;
        ParticleSystem harmfulImpact = new ParticleSystem { name = "impact trigger" };
        harmfulImpact.main.loop = false;
        harmfulImpact.trigger.enabled = true;
        Light2D fxLight = new Light2D { name = "fx_glow" };
        Light2D gameLight = new Light2D { name = "player_torch" };
        Light2D global = new Light2D { name = "fx_global", lightType = LightType.Global };
        tk2dSprite sprite = new tk2dSprite { name = "player sprite" };
        FSprite futileSprite = new FSprite();
        FParticleSystem futileParticle = new FParticleSystem();
        FStage stage = new FStage();
        FAtlas atlasA = new FAtlas { _name = "terrain",
            _texture = new Texture { width = 1024, height = 512 } };
        atlasA._elements.Add(new object());
        atlasA._elements.Add(new object());
        FAtlas atlasB = new FAtlas { _name = "effects",
            _texture = new Texture { width = 256, height = 256 } };
        atlasB._elements.Add(new object());
        FAtlas duplicateTexture = new FAtlas { _name = "effects-alias", _texture = atlasB._texture };
        Futile.atlasManager._atlases.Add(atlasA);
        Futile.atlasManager._atlases.Add(atlasB);
        Futile.atlasManager._atlases.Add(duplicateTexture);
        Material sharedMaterial = new Material();
        FShader fxShader = new FShader { name = "Basic" };
        FFacetRenderLayer layerA = new FFacetRenderLayer
            { _material = sharedMaterial, _shader = fxShader, _atlas = atlasA };
        FFacetRenderLayer layerB = new FFacetRenderLayer
            { _material = sharedMaterial, _shader = fxShader, _atlas = atlasA };
        FFacetRenderLayer layerC = new FFacetRenderLayer
            { _material = new Material(), _shader = new FShader { name = "Additive" }, _atlas = atlasB };
        stage._renderer._allLayers.Add(layerA);
        stage._renderer._allLayers.Add(layerB);
        stage._renderer._allLayers.Add(layerC);
        stage._renderer._liveLayers.Add(layerA);
        stage._renderer._liveLayers.Add(layerC);
        stage._renderer._cachedLayers.Add(layerB);
        FContainer container = new FContainer();
        container.children.Add(futileSprite);
        container.children.Add(new FLabel());
        stage.children.Add(container);
        stage.children.Add(futileParticle);
        Futile.stages.Add(stage);
        Room room = new Room();
        room.drawableObjects.Add(new CosmeticSprite());
        room.drawableObjects.Add(new object());
        room.lightSources.Add(new object());
        room.cosmeticLightSources.Add(new object());
        room.roomSettings.effects.Add(new object());
        RoomCamera camera = new RoomCamera { room = room };
        camera.spriteLeasers.Add(new SpriteLeaser { sprites = new FSprite[] { futileSprite, new FSprite() } });
        RainWorld rainWorld = new RainWorld();
        rainWorld.processManager.currentMainLoop = new RainWorldGame { cameras = new RoomCamera[] { camera } };
        SpriteRenderer unitySprite = new SpriteRenderer { name = "background sprite" };
        MeshRenderer mesh = new MeshRenderer { name = "custom 2D mesh" };
        UnityEngine.Tilemaps.TilemapRenderer tiles = new UnityEngine.Tilemaps.TilemapRenderer();
        Spine.Unity.SkeletonAnimation spine = new Spine.Unity.SkeletonAnimation();
        UISprite ngui = new UISprite();
        DragonBones.UnityArmatureComponent dragon = new DragonBones.UnityArmatureComponent();
        Canvas canvas = new Canvas { name = "HUD" };
        ReflectionUtil.Items.AddRange(new UnityEngine.Object[]
            { decorative, gameplay, oneShot, impact, harmfulImpact, fxLight, gameLight, global, sprite,
              unitySprite, canvas, rainWorld, mesh, tiles, spine, ngui, dragon });
        Fx2DOptimizer optimizer = new Fx2DOptimizer(settings, log);
        // Manual scans operate with both the global option and the 2D optimizer off,
        // even before periodic scene scanning starts. No visual state may be written.
        settings.Enabled.Value = false;
        optimizer.ScanNow();
        Require(optimizer.DetectedParticles == 5 && optimizer.DetectedLights == 3,
            "Read-only default-off manual scan finds particle and URP light components");
        Require(optimizer.DetectedSpriteRenderers == 1 && optimizer.DetectedCanvases == 1 &&
            optimizer.DetectedTk2dSprites == 1 && optimizer.Tk2dTypePresent,
            "Manual scan finds standard and tk2d sprite backends");
        Require(optimizer.FutileTypePresent, "Manual scan identifies Futile managed backend without enumerating nodes");
        Framework2DScanner.Snapshot frameworks = optimizer.FrameworkScene;
        Require(frameworks.LoadedFrameworks >= 6 && frameworks.SceneRendererComponents == 3,
            "Framework scan sees Unity mesh, sprite and tilemap renderers");
        Require(frameworks.ThirdPartyComponents >= 4,
            "Framework scan sees tk2d, Spine, NGUI and DragonBones components");
        Require(!frameworks.HighComponentCount,
            "Small 2D scene is not flagged as a large component inventory");
        frameworks.SceneRendererComponents = 750;
        Require(frameworks.HighComponentCount, "High component inventory is a diagnostic threshold only");
        Require(FindFramework(frameworks, "Spine").SceneComponents == 1 &&
            FindFramework(frameworks, "NGUI").SceneComponents == 1 &&
            FindFramework(frameworks, "DragonBones").SceneComponents == 1 &&
            FindFramework(frameworks, "Futile").UncountableTypes == 1,
            "Framework-specific counts distinguish scene objects and managed draw nodes");
        Require(optimizer.FutileScene.TreeAccessible && optimizer.FutileScene.Stages == 1 &&
            optimizer.FutileScene.Nodes == 5 && optimizer.FutileScene.Sprites == 1 &&
            optimizer.FutileScene.ParticleSystems == 1 && optimizer.FutileScene.Labels == 1,
            "Manual scan traverses actual Futile stage tree");
        Require(optimizer.FutileScene.LayerDataAccessible &&
            optimizer.FutileScene.TotalRenderLayers == 3 &&
            optimizer.FutileScene.LiveRenderLayers == 2 &&
            optimizer.FutileScene.CachedRenderLayers == 1 &&
            optimizer.FutileScene.UniqueLayerMaterials == 2 &&
            optimizer.FutileScene.UniqueLayerShaders == 2 &&
            optimizer.FutileScene.UsedLayerAtlases == 2 &&
            optimizer.FutileScene.TopLayerShaders.StartsWith("Basic: 2"),
            "Render inventory distinguishes live, cached, materials, atlas references and shader groupings");
        Require(optimizer.FutileScene.AtlasDataAccessible &&
            optimizer.FutileScene.AtlasCount == 3 &&
            optimizer.FutileScene.UniqueAtlasTextures == 2 &&
            optimizer.FutileScene.AtlasElements == 3 &&
            optimizer.FutileScene.AtlasRgba32EquivalentBytes == 2359296L &&
            optimizer.FutileScene.TopAtlasTextures.StartsWith("terrain 1024x512"),
            "Atlas inspector deduplicates textures, counts atlas sprites and reports pixel reference bytes");
        Require(atlasA._texture.filterMode == FilterMode.Trilinear &&
            atlasB._texture.filterMode == FilterMode.Trilinear,
            "Read-only render inventory never changes texture filtering");
        stage._renderer._liveLayers.Remove(layerA);
        Futile.atlasManager._atlases.Remove(duplicateTexture);
        optimizer.ScanNow();
        Require(optimizer.FutileScene.LiveRenderLayers == 1 &&
            optimizer.FutileScene.AtlasCount == 2 && optimizer.FutileScene.UniqueAtlasTextures == 2,
            "Manual inventory rescan discards stale live layers and atlases");
        stage._renderer._liveLayers.Add(layerA);
        Futile.atlasManager._atlases.Add(duplicateTexture);
        optimizer.ScanNow();
        Require(optimizer.FutileScene.Cameras == 1 && optimizer.FutileScene.Rooms == 1 &&
            optimizer.FutileScene.RoomDrawables == 2 && optimizer.FutileScene.CosmeticSprites == 1 &&
            optimizer.FutileScene.RoomEffects == 1 &&
            optimizer.FutileScene.Lights == 1 && optimizer.FutileScene.CosmeticLights == 1 &&
            optimizer.FutileScene.LeasedSprites == 2,
            "Manual scan reads Rain World room visuals and effects");
        Spark spark1 = new Spark();
        Spark spark2 = new Spark();
        Dust dust = new Dust();
        room.drawableObjects.Add(spark1);
        room.drawableObjects.Add(spark2);
        room.drawableObjects.Add(dust);
        optimizer.ScanNow();
        Require(optimizer.FutileScene.CosmeticSprites == 4 &&
            optimizer.FutileScene.CosmeticTypeSummary.StartsWith("Spark: 2") &&
            optimizer.FutileScene.CosmeticTypeSummary.Contains("Dust: 1"),
            "Cosmetic effect class ranking reports live subclasses, not just base type");
        room.drawableObjects.Remove(spark1);
        room.drawableObjects.Remove(spark2);
        room.drawableObjects.Remove(dust);
        optimizer.ScanNow();
        Require(optimizer.FutileScene.CosmeticSprites == 1 &&
            !optimizer.FutileScene.CosmeticTypeSummary.Contains("Spark"),
            "Manual rescans clear stale cosmetic class counts");
        Require(Near(decorative.emission.rateOverTimeMultiplier, 12f) &&
            Near(fxLight.shadowIntensity, .8f) && unitySprite.enabled && canvas.enabled &&
            !futileSprite.touched && !futileParticle.touched && spine.visible,
            "Manual discovery never writes game state");
        ReflectionUtil.Items.Remove(spine);
        optimizer.ScanNow();
        Require(FindFramework(optimizer.FrameworkScene, "Spine").LoadedTypes > 0 &&
            FindFramework(optimizer.FrameworkScene, "Spine").SceneComponents == 0,
            "Loaded framework without active components is not falsely counted as present in scene");
        ReflectionUtil.Items.Add(spine);
        optimizer.ScanNow();
        Require(FindFramework(optimizer.FrameworkScene, "Spine").SceneComponents == 1,
            "Manual scan refreshes cached framework counts");
        FSprite lateFutileSprite = new FSprite();
        container.children.Add(lateFutileSprite);
        optimizer.ScanNow();
        Require(optimizer.FutileScene.Sprites == 2 && optimizer.FutileScene.Nodes == 6,
            "Manual scan catches Futile changes even during detection throttle");
        container.children.Remove(lateFutileSprite);
        optimizer.ScanNow();
        Require(optimizer.FutileScene.Sprites == 1, "Manual scan discards stale Futile nodes");
        settings.Enabled.Value = true;
        optimizer.EnableSceneScanning();
        optimizer.ApplyScene();
        Require(Near(decorative.emission.rateOverTimeMultiplier, 12f), "Disabled by default");
        ParticleSystem transient = new ParticleSystem { name = "transient pool sprite fx" };
        ReflectionUtil.Items.Add(transient);
        optimizer.ScanNow(); // Deliberately inside the Detect() throttle window.
        Require(optimizer.DetectedParticles == 6, "Manual scan bypasses automatic throttle");
        ReflectionUtil.Items.Remove(transient);
        optimizer.ScanNow();
        Require(optimizer.DetectedParticles == 5, "Manual refresh clears stale objects");

        settings.Fx2DEnabled.Value = true;
        settings.Fx2DEmissionPercent.Value = 50f;
        settings.Fx2DDisableTrails.Value = true;
        settings.Fx2DOffscreenCulling.Value = true;
        settings.Fx2DLightQuality.Value = Light2DQuality.Low;
        optimizer.ApplyScene();
        Require(Near(decorative.emission.rateOverTimeMultiplier, 6f), "Emission 50%");
        Require(!decorative.trails.enabled, "Disable trails");
        Require(decorative.main.cullingMode == Culling.PauseAndCatchup, "Offscreen mode");
        Require(Near(gameplay.emission.rateOverTimeMultiplier, 12f) && gameplay.trails.enabled,
            "Collision particles unchanged");
        Require(Near(oneShot.emission.rateOverTimeMultiplier, 12f), "One shot unchanged");
        Require(impact.main.maxParticles == 100, "One-shots must remain unchanged by default");
        settings.Fx2DShortBursts.Value = true;
        optimizer.ApplyScene();
        Require(impact.main.maxParticles == 50, "Opt-in pooled impact reduced by particle cap: " +
            impact.main.maxParticles + ", " + optimizer.Status);
        Require(oneShot.main.maxParticles == 100 && harmfulImpact.main.maxParticles == 100,
            "Unmatched / trigger one-shots unchanged");
        Require(optimizer.Status.Contains("short FX 1"), "Report eligible one-shot effects");
        Require(optimizer.Status.Contains("confirmed writes"), "Report successful setter readbacks");
        settings.Fx2DShortBursts.Value = false;
        optimizer.ApplyScene();
        Require(impact.main.maxParticles == 100, "One-shot cap restored on feature disable");
        settings.Fx2DShortBursts.Value = true;
        settings.ParticlePercent.Value = 80f;
        optimizer.ApplyScene();
        Require(impact.main.maxParticles == 100, "Avoid conflicting global particle-budget writes");
        settings.ParticlePercent.Value = 100f;
        Require(Near(fxLight.shadowIntensity, 0f) && Near(fxLight.volumeIntensity, 0f),
            "Low light uses cheap shadows and volume");
        Require(Near(global.shadowIntensity, .8f) && Near(global.volumeIntensity, .7f),
            "Global light preserved");
        Require(optimizer.Status.Contains("tk2d sprites 1 (not modified)"),
            "Clearly report unsupported sprite-backed effects: " + optimizer.Status);

        decorative.collision.enabled = true;
        optimizer.ApplyScene();
        Require(Near(decorative.emission.rateOverTimeMultiplier, 12f) &&
            decorative.trails.enabled && decorative.main.cullingMode == Culling.Automatic,
            "Restore particle when it becomes gameplay-sensitive.");
        decorative.collision.enabled = false;
        optimizer.ApplyScene();
        Require(Near(decorative.emission.rateOverTimeMultiplier, 6f) &&
            !decorative.trails.enabled, "Reapply when particle is safe again.");
        fxLight.lightType = LightType.Global;
        optimizer.ApplyScene();
        Require(Near(fxLight.shadowIntensity, .8f) && Near(fxLight.volumeIntensity, .7f),
            "Restore light when it becomes global.");
        fxLight.lightType = LightType.Point;
        optimizer.ApplyScene();
        Require(Near(fxLight.shadowIntensity, 0f), "Reapply when light is local again.");

        settings.Fx2DEmissionPercent.Value = 80f;
        optimizer.ApplyScene();
        Require(Near(decorative.emission.rateOverTimeMultiplier, 9.6f),
            "Changes use original baseline, not repeated reductions");
        // Objects created by pools after the initial scan must be discovered by
        // the optional short-lived effects scanner, without a scene transition.
        ParticleSystem lateImpact = new ParticleSystem { name = "Dust Puff R" };
        lateImpact.main.loop = false;
        ReflectionUtil.Items.Add(lateImpact);
        Time.unscaledTime = 2f;
        optimizer.Update();
        Require(lateImpact.main.maxParticles == 80,
            "Poll newly spawned decorative one-shots between scene rescans");

        settings.Fx2DLightQuality.Value = Light2DQuality.DisableDecorative;
        optimizer.ApplyScene();
        Require(!fxLight.enabled && gameLight.enabled && global.enabled,
            "Disable only effect-named local lights");
        Require(Near(gameLight.shadowIntensity, .8f) &&
            Near(fxLight.shadowIntensity, .8f), "Restore light quality on mode switch");

        settings.Fx2DAdaptive.Value = true;
        settings.Fx2DEmissionPercent.Value = 100f;
        settings.Fx2DTargetFPS.Value = 60;
        Time.unscaledDeltaTime = .05f;
        for (int i = 0; i < 65; i++)
        {
            Time.unscaledTime += .05f;
            optimizer.Update();
        }
        Require(decorative.emission.rateOverTimeMultiplier < 12f,
            "Adaptive decreases visual emission after sustained low FPS");
        settings.Fx2DEnabled.Value = false;
        optimizer.Update();
        Require(Near(decorative.emission.rateOverTimeMultiplier, 12f) &&
            decorative.trails.enabled && decorative.main.cullingMode == Culling.Automatic,
            "Restore all particle fields");
        Require(fxLight.enabled && Near(fxLight.volumeIntensity, .7f) &&
            Near(fxLight.shadowIntensity, .8f), "Restore 2D light");
        Require(impact.main.maxParticles == 100, "Restore one-shot budget");
        Require(lateImpact.main.maxParticles == 100, "Restore newly pooled one-shot budget");
        Require(log.Warnings == 0, "No engine errors");
        Console.WriteLine("PASS: 2D policy, scene protection, emission/trail/culling, URP lights, adaptive FPS and restore");
    }
}
