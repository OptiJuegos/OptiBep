using System;
using System.Collections.Generic;

namespace OptiBep
{
    public static class BuiltInPresets
    {
        public static List<PresetDefinition> CreateAll()
        {
            List<PresetDefinition> presets = new List<PresetDefinition>();
            presets.Add(CreateOriginal());
            presets.Add(CreateHigh());
            presets.Add(CreateBalanced());
            presets.Add(CreateLowEnd());
            presets.Add(CreateUltraLowEnd());
            return presets;
        }

        public static PresetDefinition CreateOriginal()
        {
            PresetValues v = BaseValues();
            v.enabled = false;
            return Create("original", "Original", "Restore the game's captured settings and disable OptiBep optimizations.", v);
        }

        public static PresetDefinition CreateHigh()
        {
            PresetValues v = BaseValues();
            v.enabled = true;
            v.disableVSync = true;
            v.smartResourceCleanup = true;
            v.memoryAwareCleanup = true;
            v.throttleExplicitGC = true;
            v.cullOffscreenAnimations = true;
            return Create("high", "High", "Mostly original visuals with safe optimizations. GC/resource cleanup hooks are active on Mono and staged on IL2CPP 2.0.", v);
        }

        public static PresetDefinition CreateBalanced()
        {
            PresetValues v = BaseValues();
            v.renderScale = 0.90f;
            v.lodBias = 0.80f;
            v.noBloom = true;
            v.noRealtimeReflections = true;
            v.noSoftParticles = true;
            v.particlePercent = 75f;
            v.particleRaycastBudget = 128;
            v.vegetationPercent = 80f;
            v.terrainQualityPercent = 85f;
            v.distanceCullingDistance = 800f;
            v.distanceCullingHysteresis = 50f;
            v.animationDistanceOptimization = true;
            v.animationFullRateDistance = 150f;
            v.animationFreezeDistance = 350f;
            v.cullOffscreenAnimations = true;
            return Create("balanced", "Balanced", "Moderate visual reductions with distance and animation CPU savings.", v);
        }

        public static PresetDefinition CreateLowEnd()
        {
            PresetValues v = BaseValues();
            v.renderScale = 0.70f;
            v.lodBias = 0.50f;
            v.maximumLODLevel = 0;
            v.textureMipmapLimit = 1;
            v.disableAnisotropicFiltering = true;
            v.maxSkinWeights = 2;
            v.noShadows = true;
            v.noAntiAliasing = true;
            v.disableHDR = true;
            v.dynamicLights = 1;
            v.cameraFarClip = 500f;
            v.distanceCullingDistance = 350f;
            v.distanceCullingHysteresis = 35f;
            v.animationDistanceOptimization = true;
            v.animationFullRateDistance = 70f;
            v.animationFreezeDistance = 160f;
            v.hardFreezeFarAnimations = false;
            v.cullOffscreenAnimations = true;
            v.vegetationPercent = 40f;
            v.terrainQualityPercent = 50f;
            v.particlePercent = 35f;
            v.particleRaycastBudget = 48;
            v.noBloom = true;
            v.noClouds = true;
            v.noRealtimeReflections = true;
            v.noSoftParticles = true;
            return Create("low-end", "Low End", "Aggressive settings for integrated and older GPUs without the riskiest cuts.", v);
        }

        public static PresetDefinition CreateUltraLowEnd()
        {
            PresetValues v = BaseValues();
            v.renderScale = 0.50f;
            v.lodBias = 0.25f;
            v.maximumLODLevel = 1;
            v.textureMipmapLimit = 2;
            v.disableAnisotropicFiltering = true;
            v.maxSkinWeights = 1;
            v.noShadows = true;
            v.noAntiAliasing = true;
            v.disableHDR = true;
            v.dynamicLights = 1;
            v.cameraFarClip = 250f;
            v.distanceCullingDistance = 180f;
            v.distanceCullingHysteresis = 25f;
            v.distanceCullingBatchSize = 64;
            v.distanceCullingMaxRenderers = 4096;
            v.animationDistanceOptimization = true;
            v.animationFullRateDistance = 35f;
            v.animationFreezeDistance = 80f;
            v.hardFreezeFarAnimations = true;
            v.protectRootMotionAnimations = true;
            v.cullOffscreenAnimations = true;
            v.disableDepthTexture = true;
            v.disableOpaqueTexture = true;
            v.vegetationPercent = 15f;
            v.terrainQualityPercent = 20f;
            v.particlePercent = 10f;
            v.particleRaycastBudget = 16;
            v.disableVFXGraph = true;
            v.noBloom = true;
            v.noClouds = true;
            v.noSky = true;
            v.noFog = true;
            v.noRealtimeReflections = true;
            v.noSoftParticles = true;
            v.noPostProcessing = true;
            return Create("ultra-low-end", "Ultra Low End", "Potato mode: heavy GPU and CPU cuts, including hard animation freeze and pipeline reductions.", v);
        }

        private static PresetValues BaseValues()
        {
            PresetValues v = new PresetValues();
            v.enabled = true;
            v.disableVSync = true;
            v.targetFPS = -1;
            v.renderScale = 1f;
            v.smartResourceCleanup = true;
            v.memoryAwareCleanup = true;
            v.throttleExplicitGC = true;
            v.gcQuietSeconds = 2.5f;
            v.resourceUnloadMinIntervalSeconds = 10f;
            v.memoryLoadThreshold = 80;
            v.minimumAvailableMemoryMB = 1024;
            v.disableResourceUnload = false;
            v.lodBias = 1f;
            v.maximumLODLevel = -1;
            v.textureMipmapLimit = -1;
            v.disableAnisotropicFiltering = false;
            v.maxSkinWeights = 0;
            v.noShadows = false;
            v.noAntiAliasing = false;
            v.disableHDR = false;
            v.dynamicLights = 0;
            v.cameraFarClip = 0f;
            v.distanceCullingDistance = 0f;
            v.distanceCullingHysteresis = 25f;
            v.distanceCullingBatchSize = 64;
            v.distanceCullingMaxRenderers = 4096;
            v.distanceCullingRescanSeconds = 30f;
            v.distanceCullSkinnedMeshes = true;
            v.animationDistanceOptimization = false;
            v.animationFullRateDistance = 75f;
            v.animationFreezeDistance = 150f;
            v.hardFreezeFarAnimations = false;
            v.protectRootMotionAnimations = true;
            v.animationUpdateBatchSize = 32;
            v.animationMaxAnimators = 1024;
            v.cullOffscreenAnimations = false;
            v.disableDepthTexture = false;
            v.disableOpaqueTexture = false;
            v.vegetationPercent = 100f;
            v.terrainQualityPercent = 100f;
            v.particlePercent = 100f;
            v.particleRaycastBudget = -1;
            v.disableVFXGraph = false;
            v.noBloom = false;
            v.noClouds = false;
            v.noSky = false;
            v.noFog = false;
            v.noRealtimeReflections = false;
            v.noSoftParticles = false;
            v.noPostProcessing = false;
            return v;
        }

        private static PresetDefinition Create(string id, string name, string description, PresetValues values)
        {
            PresetDefinition d = new PresetDefinition();
            d.schemaVersion = PresetManager.CurrentSchema;
            d.id = id;
            d.name = name;
            d.description = description;
            d.builtIn = true;
            d.createdUtc = string.Empty;
            d.modifiedUtc = string.Empty;
            d.values = values;
            return d;
        }
    }
}
