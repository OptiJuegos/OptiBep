using UnityEngine;

namespace OptiBep
{
    public sealed class PresetMapper
    {
        private readonly OptiSettings settings;

        public PresetMapper(OptiSettings settings)
        {
            this.settings = settings;
        }

        public PresetValues Capture()
        {
            PresetValues v = new PresetValues();
            v.enabled = settings.Enabled.Value;
            v.disableVSync = settings.DisableVSync.Value;
            v.targetFPS = settings.TargetFPS.Value;
            v.renderScale = settings.RenderScale.Value;

            v.smartResourceCleanup = settings.SmartResourceCleanup.Value;
            v.memoryAwareCleanup = settings.MemoryAwareCleanup.Value;
            v.throttleExplicitGC = settings.ThrottleExplicitGC.Value;
            v.gcQuietSeconds = settings.GCQuietSeconds.Value;
            v.resourceUnloadMinIntervalSeconds = settings.ResourceUnloadMinIntervalSeconds.Value;
            v.memoryLoadThreshold = settings.MemoryLoadThreshold.Value;
            v.minimumAvailableMemoryMB = settings.MinimumAvailableMemoryMB.Value;
            v.disableResourceUnload = settings.DisableResourceUnload.Value;

            v.lodBias = settings.LodBias.Value;
            v.maximumLODLevel = settings.MaximumLODLevel.Value;
            v.textureMipmapLimit = settings.TextureMipmapLimit.Value;
            v.disableAnisotropicFiltering = settings.DisableAnisotropicFiltering.Value;
            v.maxSkinWeights = settings.MaxSkinWeights.Value;

            v.noShadows = settings.NoShadows.Value;
            v.noAntiAliasing = settings.NoAntiAliasing.Value;
            v.disableHDR = settings.DisableHDR.Value;
            v.dynamicLights = (int)settings.DynamicLights.Value;
            v.cameraFarClip = settings.CameraFarClip.Value;

            v.distanceCullingDistance = settings.DistanceCullingDistance.Value;
            v.distanceCullingHysteresis = settings.DistanceCullingHysteresis.Value;
            v.distanceCullingBatchSize = settings.DistanceCullingBatchSize.Value;
            v.distanceCullingMaxRenderers = settings.DistanceCullingMaxRenderers.Value;
            v.distanceCullingRescanSeconds = settings.DistanceCullingRescanSeconds.Value;
            v.distanceCullSkinnedMeshes = settings.DistanceCullSkinnedMeshes.Value;

            v.animationDistanceOptimization = settings.AnimationDistanceOptimization.Value;
            v.animationFullRateDistance = settings.AnimationFullRateDistance.Value;
            v.animationFreezeDistance = settings.AnimationFreezeDistance.Value;
            v.hardFreezeFarAnimations = settings.HardFreezeFarAnimations.Value;
            v.protectRootMotionAnimations = settings.ProtectRootMotionAnimations.Value;
            v.animationUpdateBatchSize = settings.AnimationUpdateBatchSize.Value;
            v.animationMaxAnimators = settings.AnimationMaxAnimators.Value;
            v.cullOffscreenAnimations = settings.CullOffscreenAnimations.Value;

            v.disableDepthTexture = settings.DisableDepthTexture.Value;
            v.disableOpaqueTexture = settings.DisableOpaqueTexture.Value;

            v.vegetationPercent = settings.VegetationPercent.Value;
            v.terrainQualityPercent = settings.TerrainQualityPercent.Value;
            v.particlePercent = settings.ParticlePercent.Value;
            v.particleRaycastBudget = settings.ParticleRaycastBudget.Value;
            v.disableVFXGraph = settings.DisableVFXGraph.Value;
            v.fx2DEnabled = settings.Fx2DEnabled.Value;
            v.fx2DEmissionPercent = settings.Fx2DEmissionPercent.Value;
            v.fx2DDisableTrails = settings.Fx2DDisableTrails.Value;
            v.fx2DOffscreenCulling = settings.Fx2DOffscreenCulling.Value;
            v.fx2DShortBursts = settings.Fx2DShortBursts.Value;
            v.fx2DLightQuality = (int)settings.Fx2DLightQuality.Value;
            v.fx2DAdaptive = settings.Fx2DAdaptive.Value;
            v.fx2DTargetFPS = settings.Fx2DTargetFPS.Value;
            v.futileAtlasFiltering = (int)settings.FutileAtlasFiltering.Value;
            v.render2DEnabled = settings.Render2DEnabled.Value;
            v.render2DDisableFilmGrain = settings.Render2DDisableFilmGrain.Value;
            v.render2DDisableLensEffects = settings.Render2DDisableLensEffects.Value;
            v.render2DDisableBlurEffects = settings.Render2DDisableBlurEffects.Value;
            v.render2DDisableColorGrading = settings.Render2DDisableColorGrading.Value;
            v.render2DSkipIdentityEffects = settings.Render2DSkipIdentityEffects.Value;
            v.render2DMaxEffectIterations = settings.Render2DMaxEffectIterations.Value;
            v.render2DCheapEffectQuality = settings.Render2DCheapEffectQuality.Value;
            v.render2DOffscreenCameraScale = settings.Render2DOffscreenCameraScale.Value;
            v.render2DOffscreenCameraInterval = settings.Render2DOffscreenCameraInterval.Value;

            v.noBloom = settings.NoBloom.Value;
            v.noClouds = settings.NoClouds.Value;
            v.noSky = settings.NoSky.Value;
            v.noFog = settings.NoFog.Value;
            v.noRealtimeReflections = settings.NoRealtimeReflections.Value;
            v.noSoftParticles = settings.NoSoftParticles.Value;
            v.noPostProcessing = settings.NoPostProcessing.Value;
            return v;
        }

        public void Apply(PresetValues v)
        {
            if (v == null)
                return;

            settings.Enabled.Value = v.enabled;
            settings.DisableVSync.Value = v.disableVSync;
            settings.TargetFPS.Value = v.targetFPS;
            settings.RenderScale.Value = Mathf.Clamp(v.renderScale, 0.25f, 1f);

            settings.SmartResourceCleanup.Value = v.smartResourceCleanup;
            settings.MemoryAwareCleanup.Value = v.memoryAwareCleanup;
            settings.ThrottleExplicitGC.Value = v.throttleExplicitGC;
            settings.GCQuietSeconds.Value = Mathf.Clamp(v.gcQuietSeconds, 0.25f, 15f);
            settings.ResourceUnloadMinIntervalSeconds.Value = Mathf.Clamp(v.resourceUnloadMinIntervalSeconds, 0f, 120f);
            settings.MemoryLoadThreshold.Value = Mathf.Clamp(v.memoryLoadThreshold, 50, 98);
            settings.MinimumAvailableMemoryMB.Value = Mathf.Clamp(v.minimumAvailableMemoryMB, 128, 16384);
            settings.DisableResourceUnload.Value = v.disableResourceUnload;

            settings.LodBias.Value = Mathf.Clamp(v.lodBias, 0.10f, 2f);
            settings.MaximumLODLevel.Value = v.maximumLODLevel < 0 ? -1 : Mathf.Clamp(v.maximumLODLevel, 0, 3);
            settings.TextureMipmapLimit.Value = v.textureMipmapLimit < 0 ? -1 : Mathf.Clamp(v.textureMipmapLimit, 0, 3);
            settings.DisableAnisotropicFiltering.Value = v.disableAnisotropicFiltering;
            settings.MaxSkinWeights.Value = NormalizeSkinWeights(v.maxSkinWeights);

            settings.NoShadows.Value = v.noShadows;
            settings.NoAntiAliasing.Value = v.noAntiAliasing;
            settings.DisableHDR.Value = v.disableHDR;
            settings.DynamicLights.Value = NormalizeLightMode(v.dynamicLights);
            settings.CameraFarClip.Value = Mathf.Max(0f, v.cameraFarClip);

            settings.DistanceCullingDistance.Value = Mathf.Max(0f, v.distanceCullingDistance);
            settings.DistanceCullingHysteresis.Value = Mathf.Clamp(v.distanceCullingHysteresis, 0f, 500f);
            settings.DistanceCullingBatchSize.Value = Mathf.Clamp(v.distanceCullingBatchSize, 8, 512);
            settings.DistanceCullingMaxRenderers.Value = Mathf.Clamp(v.distanceCullingMaxRenderers, 128, 20000);
            settings.DistanceCullingRescanSeconds.Value = Mathf.Clamp(v.distanceCullingRescanSeconds, 5f, 120f);
            settings.DistanceCullSkinnedMeshes.Value = v.distanceCullSkinnedMeshes;

            settings.AnimationDistanceOptimization.Value = v.animationDistanceOptimization;
            settings.AnimationFullRateDistance.Value = Mathf.Clamp(v.animationFullRateDistance, 10f, 3000f);
            settings.AnimationFreezeDistance.Value = Mathf.Clamp(v.animationFreezeDistance, 25f, 5000f);
            settings.HardFreezeFarAnimations.Value = v.hardFreezeFarAnimations;
            settings.ProtectRootMotionAnimations.Value = v.protectRootMotionAnimations;
            settings.AnimationUpdateBatchSize.Value = Mathf.Clamp(v.animationUpdateBatchSize, 4, 256);
            settings.AnimationMaxAnimators.Value = Mathf.Clamp(v.animationMaxAnimators, 32, 4096);
            settings.CullOffscreenAnimations.Value = v.cullOffscreenAnimations;

            settings.DisableDepthTexture.Value = v.disableDepthTexture;
            settings.DisableOpaqueTexture.Value = v.disableOpaqueTexture;

            settings.VegetationPercent.Value = Mathf.Clamp(v.vegetationPercent, 0f, 100f);
            settings.TerrainQualityPercent.Value = Mathf.Clamp(v.terrainQualityPercent, 0f, 100f);
            settings.ParticlePercent.Value = Mathf.Clamp(v.particlePercent, 0f, 100f);
            settings.ParticleRaycastBudget.Value = v.particleRaycastBudget < 0 ? -1 : Mathf.Max(0, v.particleRaycastBudget);
            settings.DisableVFXGraph.Value = v.disableVFXGraph;
            settings.Fx2DEnabled.Value = v.fx2DEnabled;
            settings.Fx2DEmissionPercent.Value = Mathf.Clamp(v.fx2DEmissionPercent, 0f, 100f);
            settings.Fx2DDisableTrails.Value = v.fx2DDisableTrails;
            settings.Fx2DOffscreenCulling.Value = v.fx2DOffscreenCulling;
            settings.Fx2DShortBursts.Value = v.fx2DShortBursts;
            settings.Fx2DLightQuality.Value = v.fx2DLightQuality == 1 ? Light2DQuality.Low :
                v.fx2DLightQuality == 2 ? Light2DQuality.DisableDecorative : Light2DQuality.Original;
            settings.Fx2DAdaptive.Value = v.fx2DAdaptive;
            settings.Fx2DTargetFPS.Value = Mathf.Clamp(v.fx2DTargetFPS, 30, 120);
            settings.FutileAtlasFiltering.Value = v.futileAtlasFiltering == 1
                ? FutileAtlasFilter.Point : v.futileAtlasFiltering == 2
                    ? FutileAtlasFilter.Bilinear : FutileAtlasFilter.Original;
            settings.Render2DEnabled.Value = v.render2DEnabled;
            settings.Render2DDisableFilmGrain.Value = v.render2DDisableFilmGrain;
            settings.Render2DDisableLensEffects.Value = v.render2DDisableLensEffects;
            settings.Render2DDisableBlurEffects.Value = v.render2DDisableBlurEffects;
            settings.Render2DDisableColorGrading.Value = v.render2DDisableColorGrading;
            settings.Render2DSkipIdentityEffects.Value = v.render2DSkipIdentityEffects;
            settings.Render2DMaxEffectIterations.Value = Mathf.Clamp(v.render2DMaxEffectIterations, 0, 8);
            settings.Render2DCheapEffectQuality.Value = v.render2DCheapEffectQuality;
            settings.Render2DOffscreenCameraScale.Value = Mathf.Clamp(v.render2DOffscreenCameraScale, 0.25f, 1f);
            settings.Render2DOffscreenCameraInterval.Value = Mathf.Clamp(v.render2DOffscreenCameraInterval, 1, 4);

            settings.NoBloom.Value = v.noBloom;
            settings.NoClouds.Value = v.noClouds;
            settings.NoSky.Value = v.noSky;
            settings.NoFog.Value = v.noFog;
            settings.NoRealtimeReflections.Value = v.noRealtimeReflections;
            settings.NoSoftParticles.Value = v.noSoftParticles;
            settings.NoPostProcessing.Value = v.noPostProcessing;
        }

        private static int NormalizeSkinWeights(int value)
        {
            if (value <= 0) return 0;
            if (value <= 1) return 1;
            if (value <= 2) return 2;
            return 4;
        }

        private static DynamicLightMode NormalizeLightMode(int value)
        {
            if (value == 1) return DynamicLightMode.MainOnly;
            if (value == 2) return DynamicLightMode.Off;
            return DynamicLightMode.Normal;
        }
    }
}
