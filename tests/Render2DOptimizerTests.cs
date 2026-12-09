using System;
using System.Collections.Generic;
using OptiBep;
using UnityEngine;
using UnityStandardAssets.ImageEffects;
using BepInEx.Logging;

public static class Render2DOptimizerTests
{
    static void Require(bool pass, string message)
    {
        if (!pass) throw new Exception("FAIL: " + message);
    }

    static object Read(object target, string member)
    {
        Dictionary<string, object> values = (Dictionary<string, object>)target;
        object value;
        return values.TryGetValue(member, out value) ? value : null;
    }

    public static void Run()
    {
        RunPolicy();
        RunOptimizer();
        Console.WriteLine("PASS: 2D render policy, image effects, identity skip, pass caps, offscreen scale/interval and restore");
    }

    static void RunPolicy()
    {
        Require(Render2DPolicy.Classify("BloomOptimized") == ImageEffectKind.Bloom, "Bloom kind");
        Require(Render2DPolicy.Classify("FastNoise") == ImageEffectKind.Grain, "Grain kind");
        Require(Render2DPolicy.Classify("VignetteAndChromaticAberration") == ImageEffectKind.Lens, "Lens kind");
        Require(Render2DPolicy.Classify("LightBlur") == ImageEffectKind.Blur, "Blur kind");
        Require(Render2DPolicy.Classify("ColorCorrectionCurves") == ImageEffectKind.Grading, "Grading kind");
        Require(Render2DPolicy.Classify("BrightnessEffect") == ImageEffectKind.Adjustment,
            "Brightness is a player setting, never a grading toggle");
        Require(Render2DPolicy.Classify("CameraShake") == ImageEffectKind.Other, "Unknown kind");

        Func<object, string, object> read = Read;
        Dictionary<string, object> neutral = new Dictionary<string, object> { { "_Brightness", 1f }, { "_Contrast", 1f } };
        Dictionary<string, object> brighter = new Dictionary<string, object> { { "_Brightness", 1.2f }, { "_Contrast", 1f } };
        Dictionary<string, object> partial = new Dictionary<string, object> { { "_Brightness", 1f } };
        Require(Render2DPolicy.IsIdentity("BrightnessEffect", neutral, read), "Neutral brightness is a no-op");
        Require(!Render2DPolicy.IsIdentity("BrightnessEffect", brighter, read), "Changed brightness must render");
        Require(!Render2DPolicy.IsIdentity("BrightnessEffect", partial, read), "Missing members never count as no-op");
        Require(!Render2DPolicy.IsIdentity("CameraShake", neutral, read), "No rule, no identity");

        Require(Render2DPolicy.IsOffscreenCandidate("BlurCamera", false, true, -5f, 0f), "Feeder camera");
        Require(!Render2DPolicy.IsOffscreenCandidate("BlurCamera", true, true, -5f, 0f), "Main camera protected");
        Require(!Render2DPolicy.IsOffscreenCandidate("HudCamera", false, true, -5f, 0f), "HUD camera protected");
        Require(!Render2DPolicy.IsOffscreenCandidate("UI Camera", false, true, -5f, 0f), "UI camera protected");
        Require(!Render2DPolicy.IsOffscreenCandidate("Composite", false, true, 5f, 0f), "Cameras after main protected");
        Require(Render2DPolicy.IsOffscreenCandidate("Minimap", false, false, 5f, 0f), "No main camera: allow by name");

        int w, h;
        Require(Render2DPolicy.TryScaledSize(1280, 720, .5f, out w, out h) && w == 640 && h == 360, "Half scale");
        Require(!Render2DPolicy.TryScaledSize(32, 32, .5f, out w, out h), "Tiny lookup textures untouched");
        Require(!Render2DPolicy.TryScaledSize(1280, 720, 1f, out w, out h), "Native scale untouched");
        Require(Render2DPolicy.TryScaledSize(1280, 720, .1f, out w, out h) && w == 320, "Scale floor 0.25");

        Require(Render2DPolicy.ShouldRender(7, 1, 0), "Interval 1 renders every frame");
        Require(Render2DPolicy.ShouldRender(4, 2, 0) && !Render2DPolicy.ShouldRender(5, 2, 0), "Interval 2");
        Require(Render2DPolicy.ShouldRender(5, 2, 1), "Phase staggers cameras");
        Require(Render2DPolicy.ClampIterations(4, 1) == 1 && Render2DPolicy.ClampIterations(1, 2) == 1, "Pass cap");
        Require(Render2DPolicy.ClampIterations(4, 0) == 4, "Cap 0 keeps game value");
        Require(Render2DPolicy.CheapDownsample(0) == 2 && Render2DPolicy.CheapDownsample(3) == 3, "Downsample never increases cost");
        Require(Render2DPolicy.CheapEnumName(new[] { "High", "Low" }) == "Low", "Cheap enum");
        Require(Render2DPolicy.CheapEnumName(new[] { "Normal", "High" }) == null, "No cheap enum value");
    }

    static void RunOptimizer()
    {
        OptiSettings settings = new OptiSettings();
        ManualLogSource log = new ManualLogSource();

        Camera main = new Camera { name = "tk2dCamera", depth = 0f, tag = "MainCamera" };
        FastNoise noise = new FastNoise();
        BloomOptimized bloom = new BloomOptimized();
        Bloom exactBloom = new Bloom();
        BrightnessEffect brightness = new BrightnessEffect();
        ColorCorrectionCurves grading = new ColorCorrectionCurves();
        CameraController controller = new CameraController();
        // IL2CPP-style wrapper: enable state lives on the wrapper, fields on the derived proxy.
        MonoBehaviour wrapped = new MonoBehaviour();
        LightBlur wrappedProxy = new LightBlur { passGroupCount = 3 };
        Render2DInterop.Proxies[wrapped] = wrappedProxy;
        main.Components.AddRange(new MonoBehaviour[] { noise, bloom, exactBloom, brightness, grading, controller, wrapped });

        RenderTexture blurTexture = new RenderTexture(1280, 720);
        Camera blurCamera = new Camera { name = "BlurCamera", depth = -5f, targetTexture = blurTexture };
        LightBlur lightBlur = new LightBlur();
        blurCamera.Components.Add(lightBlur);

        RenderTexture hudTexture = new RenderTexture(1280, 720);
        Camera hud = new Camera { name = "HudCamera", depth = -2f, targetTexture = hudTexture };

        Camera.main = main;
        UnityEngine.Object.Scene.AddRange(new UnityEngine.Object[] { main, blurCamera, hud });

        Render2DOptimizer optimizer = new Render2DOptimizer(settings, log);
        optimizer.EnableSceneScanning();
        optimizer.ApplyScene();
        Require(noise.enabled && bloom.enabled && brightness.enabled && blurTexture.width == 1280,
            "Disabled by default");
        Require(optimizer.Status.StartsWith("Off"), "Off status by default");

        // The menu hides options with nothing to act on, so detection must work while off.
        optimizer.Detect();
        Require(optimizer.DetectedCameras == 3 && optimizer.DetectedImageEffects == 7,
            "Read-only camera and image-effect counts");
        Require(optimizer.DetectedEffects(ImageEffectKind.Grain) == 1 &&
            optimizer.DetectedEffects(ImageEffectKind.Lens) == 0, "Detect effect kinds while off");
        Require(optimizer.DetectedIdentityEffects == 4, "Detect no-op capable effects: " + optimizer.DetectedIdentityEffects);
        Require(optimizer.DetectedEffects(ImageEffectKind.Blur) == 2, "Detect effects behind interop wrappers");
        Require(optimizer.DetectedPassEffects == 3 && optimizer.DetectedQualityEffects == 3,
            "Detect tunable pass and quality members");
        Require(optimizer.DetectedOffscreenCameras == 1, "Detect offscreen cameras, excluding HUD");
        Require(noise.enabled && blurTexture.width == 1280 && lightBlur.passGroupCount == 2, "Detection never writes");

        // Manual button must bypass the 2-second throttle and remain read-only.
        Camera transient = new Camera { name = "TransientCamera" };
        FastNoise transientNoise = new FastNoise();
        transient.Components.Add(transientNoise);
        UnityEngine.Object.Scene.Add(transient);
        optimizer.ScanNow();
        Require(optimizer.DetectedCameras == 4 &&
            optimizer.DetectedEffects(ImageEffectKind.Grain) == 2,
            "Manual camera scan sees newly spawned effects immediately while disabled");
        Require(transientNoise.enabled && noise.enabled && blurTexture.width == 1280,
            "Manual scan has no scene writes");
        UnityEngine.Object.Scene.Remove(transient);
        optimizer.ScanNow();
        Require(optimizer.DetectedCameras == 3 &&
            optimizer.DetectedEffects(ImageEffectKind.Grain) == 1,
            "Manual camera scan clears stale effect counts");

        settings.NoBloom.Value = true;
        optimizer.ApplyScene();
        Require(!bloom.enabled, "NoBloom covers Standard Assets BloomOptimized");
        Require(exactBloom.enabled, "Exact .Bloom types stay owned by EffectsOptimizer");
        Require(noise.enabled && brightness.enabled, "NoBloom alone leaves other effects alone");

        settings.Render2DEnabled.Value = true;
        settings.Render2DDisableFilmGrain.Value = true;
        settings.Render2DMaxEffectIterations.Value = 1;
        settings.Render2DCheapEffectQuality.Value = true;
        settings.Render2DOffscreenCameraScale.Value = .5f;
        optimizer.ApplyScene();
        Require(!noise.enabled, "Film grain disabled");
        Require(!brightness.enabled, "Neutral brightness skipped");
        Require(grading.enabled && controller.enabled, "Grading and non-effect behaviours untouched");
        Require(lightBlur.passGroupCount == 1, "Blur passes capped");
        Require(wrappedProxy.passGroupCount == 1 && wrapped.enabled, "Tune the derived proxy, not the wrapper");
        Require(lightBlur.downsample == 2, "Blur downsample raised");
        Require(bloom.blurIterations == 3 && bloom.resolution == BloomOptimized.Resolution.High,
            "Disabled effects are not tuned");
        Require(controller.iterations == 9, "Non-OnRenderImage members untouched");
        Require(blurTexture.width == 640 && blurTexture.height == 360, "Offscreen texture halved in place");
        Require(hudTexture.width == 1280, "HUD texture untouched");

        // Games re-enable their camera effects on scene loads.
        noise.enabled = true;
        Time.unscaledTime = .1f;
        optimizer.Update();
        Require(!noise.enabled, "Override held every frame");

        // Player changes brightness: the effect must render again.
        brightness._Brightness = 1.3f;
        Time.unscaledTime = .5f;
        optimizer.Update();
        Require(brightness.enabled, "Brightness effect restored when it changes the image");

        // Game rewrites its own pass count (quality change): adopt it as the new baseline.
        lightBlur.passGroupCount = 3;
        optimizer.ApplyScene();
        Require(lightBlur.passGroupCount == 1, "Cap reapplied after game write");

        // Game recreates the texture at a new size (aspect change).
        blurTexture.width = 1000;
        blurTexture.height = 500;
        optimizer.ApplyScene();
        Require(blurTexture.width == 500 && blurTexture.height == 250, "Resized from the game's new baseline");

        settings.Render2DOffscreenCameraInterval.Value = 2;
        int rendered = 0;
        for (int frame = 0; frame < 8; frame++)
        {
            Time.frameCount = frame;
            optimizer.Update();
            if (blurCamera.enabled) rendered++;
            Require(main.enabled && hud.enabled, "Main and HUD cameras never throttled");
        }
        Require(rendered == 4, "Offscreen camera draws every other frame: " + rendered);

        // The game turns the camera off itself after a drawn frame: leave it off.
        Time.frameCount = 10;
        optimizer.Update();
        Require(blurCamera.enabled, "Even frame draws");
        blurCamera.enabled = false;
        Time.frameCount = 11;
        optimizer.Update();
        Time.frameCount = 12;
        optimizer.Update();
        Require(!blurCamera.enabled, "Game-disabled camera stays off");
        blurCamera.enabled = true;
        Time.frameCount = 13;
        optimizer.Update();
        Time.frameCount = 14;
        optimizer.Update();
        Require(blurCamera.enabled, "Game re-enabled camera is throttled again");

        settings.Render2DOffscreenCameraInterval.Value = 1;
        Time.frameCount = 15;
        optimizer.Update();
        Require(blurCamera.enabled, "Interval 1 restores camera");

        settings.Render2DEnabled.Value = false;
        settings.NoBloom.Value = false;
        optimizer.Update();
        Require(noise.enabled && bloom.enabled && brightness.enabled, "Restore effect enabled states");
        Require(lightBlur.passGroupCount == 3 && lightBlur.downsample == 0, "Restore tuned members to game values");
        Require(wrappedProxy.passGroupCount == 3 && wrappedProxy.downsample == 0, "Restore members on the derived proxy");
        Require(blurTexture.width == 1000 && blurTexture.height == 500, "Restore texture size");
        Require(blurCamera.enabled, "Restore camera");
        Require(log.Warnings == 0, "No engine errors");
    }
}
