using BepInEx.Configuration;
#if BEPINEX6_MONO
using BepInEx.Unity.Mono.Configuration;
#endif
using UnityEngine;

namespace OptiBep
{
    public enum DynamicLightMode
    {
        Normal = 0,
        MainOnly = 1,
        Off = 2
    }

    public enum Light2DQuality
    {
        Original = 0,
        Low = 1,
        DisableDecorative = 2
    }

    public enum FutileAtlasFilter { Original = 0, Point = 1, Bilinear = 2 }

    public sealed class OptiSettings
    {
        public readonly DisplayController Display;
        public readonly ConfigEntry<KeyboardShortcut> MenuKey;
        public readonly ConfigEntry<bool> Enabled;
        public readonly ConfigEntry<bool> BlockGameInput;
        public readonly ConfigEntry<bool> AutoLoadDefaultPreset;
        public readonly ConfigEntry<bool> ShowStartupHint;
        public readonly ConfigEntry<bool> ShowFpsCounter;
        public readonly ConfigEntry<float> StartupHintSeconds;

        public readonly ConfigEntry<bool> DisableVSync;
        public readonly ConfigEntry<int> TargetFPS;
        public readonly ConfigEntry<float> RenderScale;
        public readonly ConfigEntry<InternalResolutionMethod> RenderScaleMethod;
        public readonly ConfigEntry<bool> LegacyRenderTextureFallback;

        public readonly ConfigEntry<bool> SmartResourceCleanup;
        public readonly ConfigEntry<bool> MemoryAwareCleanup;
        public readonly ConfigEntry<bool> ThrottleExplicitGC;
        public readonly ConfigEntry<float> GCQuietSeconds;
        public readonly ConfigEntry<float> ResourceUnloadMinIntervalSeconds;
        public readonly ConfigEntry<int> MemoryLoadThreshold;
        public readonly ConfigEntry<int> MinimumAvailableMemoryMB;
        public readonly ConfigEntry<bool> DisableResourceUnload;

        public readonly ConfigEntry<float> LodBias;
        public readonly ConfigEntry<int> MaximumLODLevel;
        public readonly ConfigEntry<int> TextureMipmapLimit;
        public readonly ConfigEntry<bool> DisableAnisotropicFiltering;
        public readonly ConfigEntry<int> MaxSkinWeights;

        public readonly ConfigEntry<bool> NoShadows;
        public readonly ConfigEntry<bool> NoAntiAliasing;
        public readonly ConfigEntry<bool> DisableHDR;
        public readonly ConfigEntry<DynamicLightMode> DynamicLights;
        public readonly ConfigEntry<float> CameraFarClip;
        public readonly ConfigEntry<float> DistanceCullingDistance;
        public readonly ConfigEntry<float> DistanceCullingHysteresis;
        public readonly ConfigEntry<int> DistanceCullingBatchSize;
        public readonly ConfigEntry<int> DistanceCullingMaxRenderers;
        public readonly ConfigEntry<float> DistanceCullingRescanSeconds;
        public readonly ConfigEntry<bool> DistanceCullSkinnedMeshes;

        public readonly ConfigEntry<bool> AnimationDistanceOptimization;
        public readonly ConfigEntry<float> AnimationFullRateDistance;
        public readonly ConfigEntry<float> AnimationFreezeDistance;
        public readonly ConfigEntry<bool> HardFreezeFarAnimations;
        public readonly ConfigEntry<bool> ProtectRootMotionAnimations;
        public readonly ConfigEntry<int> AnimationUpdateBatchSize;
        public readonly ConfigEntry<int> AnimationMaxAnimators;

        public readonly ConfigEntry<float> VegetationPercent;
        public readonly ConfigEntry<float> TerrainQualityPercent;
        public readonly ConfigEntry<float> ParticlePercent;
        public readonly ConfigEntry<int> ParticleRaycastBudget;
        public readonly ConfigEntry<bool> CullOffscreenAnimations;
        public readonly ConfigEntry<bool> DisableVFXGraph;
        public readonly ConfigEntry<bool> Fx2DEnabled;
        public readonly ConfigEntry<float> Fx2DEmissionPercent;
        public readonly ConfigEntry<bool> Fx2DDisableTrails;
        public readonly ConfigEntry<bool> Fx2DOffscreenCulling;
        public readonly ConfigEntry<bool> Fx2DShortBursts;
        public readonly ConfigEntry<Light2DQuality> Fx2DLightQuality;
        public readonly ConfigEntry<bool> Fx2DAdaptive;
        public readonly ConfigEntry<int> Fx2DTargetFPS;
        public readonly ConfigEntry<FutileAtlasFilter> FutileAtlasFiltering;
        public readonly ConfigEntry<bool> Render2DEnabled;
        public readonly ConfigEntry<bool> Render2DDisableFilmGrain;
        public readonly ConfigEntry<bool> Render2DDisableLensEffects;
        public readonly ConfigEntry<bool> Render2DDisableBlurEffects;
        public readonly ConfigEntry<bool> Render2DDisableColorGrading;
        public readonly ConfigEntry<bool> Render2DSkipIdentityEffects;
        public readonly ConfigEntry<int> Render2DMaxEffectIterations;
        public readonly ConfigEntry<bool> Render2DCheapEffectQuality;
        public readonly ConfigEntry<float> Render2DOffscreenCameraScale;
        public readonly ConfigEntry<int> Render2DOffscreenCameraInterval;
        public readonly ConfigEntry<bool> DisableDepthTexture;
        public readonly ConfigEntry<bool> DisableOpaqueTexture;

        public readonly ConfigEntry<bool> NoBloom;
        public readonly ConfigEntry<bool> NoClouds;
        public readonly ConfigEntry<bool> NoSky;
        public readonly ConfigEntry<bool> NoFog;
        public readonly ConfigEntry<bool> NoRealtimeReflections;
        public readonly ConfigEntry<bool> NoSoftParticles;
        public readonly ConfigEntry<bool> NoPostProcessing;
        public readonly ConfigEntry<bool> DisableRetroPsxEffects;
        public readonly ConfigEntry<bool> ReplacePsxMaterialShaders;

        public OptiSettings(ConfigFile config)
        {
            Display = new DisplayController(new UnityDisplayBackend(), new ConfigDisplayPreferences(config));
            MenuKey = config.Bind("Interface", "MenuKey", new KeyboardShortcut(KeyCode.F6),
                "Open or close the OptiBep menu. Win32 F6 fallback is also used on Windows.");
            ShowStartupHint = config.Bind("Interface", "ShowStartupHint", true,
                "Show 'Press F6 to open Opti Menu!' at startup.");
            ShowFpsCounter = config.Bind("Interface", "ShowFpsCounter", true,
                "Show a real-time FPS counter in the top-right corner, including when the menu is closed.");
            StartupHintSeconds = config.Bind("Interface", "StartupHintSeconds", 10.0f,
                "How many seconds the startup OptiBep hint remains visible.");
            BlockGameInput = config.Bind("Interface", "BlockGameInput", true,
                "Temporarily mute common Unity gameplay PlayerInput while the menu is open without pausing simulation.");

            Enabled = config.Bind("General", "Enabled", true, "Master switch for OptiBep optimizations.");
            AutoLoadDefaultPreset = config.Bind("General", "AutoLoadDefaultPreset", false,
                "Load BepInEx/config/OptiBep/default.json when OptiBep initializes.");

            DisableVSync = config.Bind("Performance", "DisableVSync", true, "Disable Unity VSync.");
            TargetFPS = config.Bind("Performance", "TargetFPS", -1, "Target framerate. -1 means unlimited.");
            RenderScale = config.Bind("Performance", "RenderScale", 1.0f,
                "Internal rendering scale. 1.0 = native. Best effort depending on render pipeline.");
            RenderScaleMethod = config.Bind("Performance", "RenderScaleMethod", InternalResolutionMethod.Automatic,
                "Automatic, Pipeline (URP/LWRP), Hdrp, RenderTexture (Built-in), or DynamicResolution (unverified hardware request). Manual methods never fall back to a different method.");
            LegacyRenderTextureFallback = config.Bind("Performance", "LegacyRenderTextureFallback", true,
                "Use a RenderTexture + camera blit fallback on old Built-in renderer games when no pipeline renderScale is available.");

            SmartResourceCleanup = config.Bind("CPU", "SmartResourceCleanup", true,
                "Throttle repeated Resources.UnloadUnusedAssets calls to reduce cleanup stutter.");
            MemoryAwareCleanup = config.Bind("CPU", "MemoryAwareCleanup", true,
                "Use Windows memory pressure information before skipping or deferring expensive cleanup.");
            ThrottleExplicitGC = config.Bind("CPU", "ThrottleExplicitGC", true,
                "Delay repeated parameterless GC.Collect calls and coalesce them into one cleanup pass.");
            GCQuietSeconds = config.Bind("CPU", "GCQuietSeconds", 2.5f,
                "Wait this many seconds after the last intercepted GC.Collect request before allowing a deferred collection.");
            ResourceUnloadMinIntervalSeconds = config.Bind("CPU", "ResourceUnloadMinIntervalSeconds", 10.0f,
                "Minimum interval between completed Resources.UnloadUnusedAssets passes while memory has headroom.");
            MemoryLoadThreshold = config.Bind("CPU", "MemoryLoadThreshold", 80,
                "When physical memory use reaches this percent, cleanup is allowed immediately.");
            MinimumAvailableMemoryMB = config.Bind("CPU", "MinimumAvailableMemoryMB", 1024,
                "If available physical memory falls below this value, cleanup is allowed immediately.");
            DisableResourceUnload = config.Bind("CPU", "DisableResourceUnload", false,
                "EXPERIMENTAL: block resource unloading completely. Can significantly increase memory use and cause crashes.");

            LodBias = config.Bind("Performance", "LodBias", 1.0f,
                "Global Unity LOD bias. Lower values switch to cheaper LODs sooner.");
            MaximumLODLevel = config.Bind("Performance", "MaximumLODLevel", -1,
                "Minimum LOD index Unity may use. -1 restores the game value; 0 allows LOD0, 1 skips LOD0.");
            TextureMipmapLimit = config.Bind("Performance", "TextureMipmapLimit", -1,
                "Global texture mip limit. -1 restores game value; 0=full, 1=half, 2=quarter, 3=eighth.");
            DisableAnisotropicFiltering = config.Bind("Performance", "DisableAnisotropicFiltering", false,
                "Disable anisotropic texture filtering globally.");
            MaxSkinWeights = config.Bind("Performance", "MaxSkinWeights", 0,
                "Best-effort global skin weights limit. 0 restores game value; supported limits: 1, 2, 4.");

            NoShadows = config.Bind("Graphics", "NoShadows", false, "Disable Unity shadows globally and on active lights.");
            NoAntiAliasing = config.Bind("Graphics", "NoAntiAliasing", false, "Disable MSAA and pipeline camera anti-aliasing.");
            DisableHDR = config.Bind("Graphics", "DisableHDR", false, "Disable HDR on game cameras where possible.");
            DynamicLights = config.Bind("Graphics", "DynamicLights", DynamicLightMode.Normal,
                "Dynamic light policy: Normal, MainOnly, or Off.");
            CameraFarClip = config.Bind("Graphics", "CameraFarClip", 0f,
                "Limit game camera far clip distance. 0 restores the game's original value.");
            DistanceCullingDistance = config.Bind("Graphics", "DistanceCullingDistance", 0f,
                "Cull MeshRenderer objects farther than this distance. 0 disables per-object distance culling.");
            DistanceCullingHysteresis = config.Bind("Graphics", "DistanceCullingHysteresis", 25f,
                "Extra distance band used to prevent objects rapidly toggling around the culling threshold.");
            DistanceCullingBatchSize = config.Bind("Graphics", "DistanceCullingBatchSize", 64,
                "How many tracked renderer bounds are refreshed per frame.");
            DistanceCullingMaxRenderers = config.Bind("Graphics", "DistanceCullingMaxRenderers", 4096,
                "Maximum number of renderers tracked by distance culling.");
            DistanceCullingRescanSeconds = config.Bind("Graphics", "DistanceCullingRescanSeconds", 30f,
                "Seconds between full renderer rescans. Higher values reduce CPU scanning overhead.");
            DistanceCullSkinnedMeshes = config.Bind("Graphics", "DistanceCullSkinnedMeshes", true,
                "Include SkinnedMeshRenderer objects in distance culling.");

            AnimationDistanceOptimization = config.Bind("Animation", "AnimationDistanceOptimization", false,
                "Use shared spatial distance bands to reduce far Animator CPU work.");
            AnimationFullRateDistance = config.Bind("Animation", "AnimationFullRateDistance", 75f,
                "Distance where tracked character animation remains in the near/full-quality band.");
            AnimationFreezeDistance = config.Bind("Animation", "AnimationFreezeDistance", 150f,
                "Distance where safe tracked Animators may be hard-frozen when HardFreezeFarAnimations is enabled.");
            HardFreezeFarAnimations = config.Bind("Animation", "HardFreezeFarAnimations", false,
                "Aggressive CPU optimization: disable safe far Animators. Player/UI/camera/root-motion animators are protected.");
            ProtectRootMotionAnimations = config.Bind("Animation", "ProtectRootMotionAnimations", true,
                "Never hard-freeze Animators that use or report root motion.");
            AnimationUpdateBatchSize = config.Bind("Animation", "AnimationUpdateBatchSize", 32,
                "How many tracked Animator bounds are refreshed per frame.");
            AnimationMaxAnimators = config.Bind("Animation", "AnimationMaxAnimators", 1024,
                "Maximum number of visual Animators tracked by the spatial manager.");

            DisableDepthTexture = config.Bind("Graphics", "DisableDepthTexture", false,
                "Best-effort disable URP camera depth texture support. May break shaders that sample scene depth.");
            DisableOpaqueTexture = config.Bind("Graphics", "DisableOpaqueTexture", false,
                "Best-effort disable URP opaque texture/copy color. May break refraction or scene-color shaders.");

            VegetationPercent = config.Bind("World", "VegetationPercent", 100f,
                "Best-effort terrain vegetation/detail distance and density multiplier, 0-100 percent.");
            TerrainQualityPercent = config.Bind("World", "TerrainQualityPercent", 100f,
                "Terrain geometry quality, 0-100 percent. Lower raises heightmap pixel error and shortens basemap distance.");
            ParticlePercent = config.Bind("Effects", "ParticlePercent", 100f,
                "Particle max-particle budget multiplier, 0-100 percent.");
            ParticleRaycastBudget = config.Bind("Effects", "ParticleRaycastBudget", -1,
                "Global particle collision raycast budget when supported. -1 restores game value; lower saves CPU.");
            DisableVFXGraph = config.Bind("Effects", "DisableVFXGraph", false,
                "Disable Visual Effect Graph components where present.");
            Fx2DEnabled = config.Bind("Effects2D", "Enabled", false,
                "Opt-in visual-only particle and URP Light2D optimizations. Original game values are restored when disabled.");
            Fx2DEmissionPercent = config.Bind("Effects2D", "EmissionPercent", 100f,
                "Emission for looping decorative ParticleSystems (0-100). Collision, trigger and sub-emitter systems are excluded.");
            Fx2DDisableTrails = config.Bind("Effects2D", "DisableTrails", false,
                "Disable trails on eligible decorative particles.");
            Fx2DOffscreenCulling = config.Bind("Effects2D", "OffscreenCulling", false,
                "Use ParticleSystem PauseAndCatchup on eligible looping decorative particles.");
            Fx2DShortBursts = config.Bind("Effects2D", "OptimizeShortBursts", false,
                "Experimental: reduce maxParticles on explicitly named one-shot impact, smoke, spark and dust effects. Requires global ParticlePercent at 100 to avoid overrides.");
            Fx2DLightQuality = config.Bind("Effects2D", "LightQuality", Light2DQuality.Original,
                "URP Light2D: Original, Low, or DisableDecorative (only effect-named lights).");
            Fx2DAdaptive = config.Bind("Effects2D", "Adaptive", false,
                "Gradually reduce decorative particle emission during sustained low FPS.");
            Fx2DTargetFPS = config.Bind("Effects2D", "TargetFPS", 45,
                "Adaptive 2D effects FPS target, 30-120. Does not change physics or rendering resolution.");
            FutileAtlasFiltering = config.Bind("Effects2D", "FutileAtlasFiltering", FutileAtlasFilter.Original,
                "Futile sprite atlas texture sampling. Original restores captured values; Point is pixelated; Bilinear smooths.");
            Render2DEnabled = config.Bind("Render2D", "Enabled", false,
                "Opt-in Built-in renderer camera optimizations for 2D games: OnRenderImage effects and offscreen cameras. Original values are restored when disabled.");
            Render2DDisableFilmGrain = config.Bind("Render2D", "DisableFilmGrain", false,
                "Disable camera noise, grain and scratch image effects.");
            Render2DDisableLensEffects = config.Bind("Render2D", "DisableLensEffects", false,
                "Disable camera vignette, chromatic aberration and lens distortion image effects.");
            Render2DDisableBlurEffects = config.Bind("Render2D", "DisableBlurEffects", false,
                "Disable camera blur, depth of field and tilt-shift image effects. Blurred backgrounds become sharp.");
            Render2DDisableColorGrading = config.Bind("Render2D", "DisableColorGrading", false,
                "Disable camera color correction, grading and tonemapping image effects. Changes the game's look.");
            Render2DSkipIdentityEffects = config.Bind("Render2D", "SkipIdentityEffects", true,
                "Skip known image effects while their values leave the image unchanged (for example brightness and contrast at 1).");
            Render2DMaxEffectIterations = config.Bind("Render2D", "MaxEffectIterations", 0,
                "Cap blur/bloom pass counts on camera image effects. 0 keeps the game value.");
            Render2DCheapEffectQuality = config.Bind("Render2D", "CheapEffectQuality", false,
                "Use the cheapest downsample/resolution/quality setting on camera image effects that expose one.");
            Render2DOffscreenCameraScale = config.Bind("Render2D", "OffscreenCameraScale", 1.0f,
                "Resolution scale (0.25-1) for auxiliary cameras that render into textures before the main camera, such as blurred backgrounds.");
            Render2DOffscreenCameraInterval = config.Bind("Render2D", "OffscreenCameraInterval", 1,
                "Render auxiliary texture cameras every N frames (1-4). Skipped frames reuse the previous image.");
            CullOffscreenAnimations = config.Bind("Animation", "CullOffscreenAnimations", false,
                "Use Animator culling and disable updateWhenOffscreen on tracked skinned renderers.");

            NoBloom = config.Bind("Hardcore", "NoBloom", false, "Try to disable Bloom components from built-in post-processing, URP and HDRP.");
            NoClouds = config.Bind("Hardcore", "NoClouds", false, "Best-effort disabling of known cloud components/renderers.");
            NoSky = config.Bind("Hardcore", "NoSky", false, "Remove skybox and force game cameras to a solid background.");
            NoFog = config.Bind("Hardcore", "NoFog", false, "Disable RenderSettings fog.");
            NoRealtimeReflections = config.Bind("Hardcore", "NoRealtimeReflections", false, "Disable realtime reflection probes.");
            NoSoftParticles = config.Bind("Hardcore", "NoSoftParticles", false, "Disable soft particles.");
            NoPostProcessing = config.Bind("Hardcore", "NoPostProcessing", false,
                "Best-effort disabling of common post-processing layers/camera switches.");
            DisableRetroPsxEffects = config.Bind("Effects", "DisableRetroPsxEffects", false,
                "Disable compatible PSX retro shader post-processing components when supported.");
            ReplacePsxMaterialShaders = config.Bind("Effects", "ReplacePsxMaterialShaders", false,
                "Replace supported PSX material shaders with built-in fallbacks when enabled.");
        }

        // Built-in and custom preset values live in Presets/ from 1.8.0 onward.

    }
}
