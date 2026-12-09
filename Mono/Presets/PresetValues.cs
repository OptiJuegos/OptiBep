using System;

namespace OptiBep
{
    [Serializable]
    public sealed class PresetValues
    {
        public bool enabled = true;
        public bool disableVSync = true;
        public int targetFPS = -1;
        public float renderScale = 1.0f;

        public bool smartResourceCleanup = true;
        public bool memoryAwareCleanup = true;
        public bool throttleExplicitGC = true;
        public float gcQuietSeconds = 2.5f;
        public float resourceUnloadMinIntervalSeconds = 10f;
        public int memoryLoadThreshold = 80;
        public int minimumAvailableMemoryMB = 1024;
        public bool disableResourceUnload = false;

        public float lodBias = 1.0f;
        public int maximumLODLevel = -1;
        public int textureMipmapLimit = -1;
        public bool disableAnisotropicFiltering = false;
        public int maxSkinWeights = 0;

        public bool noShadows = false;
        public bool noAntiAliasing = false;
        public bool disableHDR = false;
        public int dynamicLights = 0;
        public float cameraFarClip = 0f;

        public float distanceCullingDistance = 0f;
        public float distanceCullingHysteresis = 25f;
        public int distanceCullingBatchSize = 64;
        public int distanceCullingMaxRenderers = 4096;
        public float distanceCullingRescanSeconds = 30f;
        public bool distanceCullSkinnedMeshes = true;

        public bool animationDistanceOptimization = false;
        public float animationFullRateDistance = 75f;
        public float animationFreezeDistance = 150f;
        public bool hardFreezeFarAnimations = false;
        public bool protectRootMotionAnimations = true;
        public int animationUpdateBatchSize = 32;
        public int animationMaxAnimators = 1024;
        public bool cullOffscreenAnimations = false;

        public bool disableDepthTexture = false;
        public bool disableOpaqueTexture = false;

        public float vegetationPercent = 100f;
        public float terrainQualityPercent = 100f;
        public float particlePercent = 100f;
        public int particleRaycastBudget = -1;
        public bool disableVFXGraph = false;
        public bool fx2DEnabled = false;
        public float fx2DEmissionPercent = 100f;
        public bool fx2DDisableTrails = false;
        public bool fx2DOffscreenCulling = false;
        public bool fx2DShortBursts = false;
        public int fx2DLightQuality = 0;
        public bool fx2DAdaptive = false;
        public int fx2DTargetFPS = 45;
        public int futileAtlasFiltering = 0;
        public bool render2DEnabled = false;
        public bool render2DDisableFilmGrain = false;
        public bool render2DDisableLensEffects = false;
        public bool render2DDisableBlurEffects = false;
        public bool render2DDisableColorGrading = false;
        public bool render2DSkipIdentityEffects = true;
        public int render2DMaxEffectIterations = 0;
        public bool render2DCheapEffectQuality = false;
        public float render2DOffscreenCameraScale = 1f;
        public int render2DOffscreenCameraInterval = 1;

        public bool noBloom = false;
        public bool noClouds = false;
        public bool noSky = false;
        public bool noFog = false;
        public bool noRealtimeReflections = false;
        public bool noSoftParticles = false;
        public bool noPostProcessing = false;

        public PresetValues Copy()
        {
            return (PresetValues)MemberwiseClone();
        }
    }
}
