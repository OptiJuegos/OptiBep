using System;

namespace OptiBep
{
    [Serializable]
    internal sealed class LegacyPresetData
    {
        public int schemaVersion = 5;
        public string name = "Default";
        public bool enabled = true;
        public bool disableVSync = true;
        public int targetFPS = -1;
        public float renderScale = 0.75f;
        public bool smartResourceCleanup = true;
        public bool memoryAwareCleanup = true;
        public bool throttleExplicitGC = true;
        public float gcQuietSeconds = 2.5f;
        public float resourceUnloadMinIntervalSeconds = 10f;
        public int memoryLoadThreshold = 80;
        public int minimumAvailableMemoryMB = 1024;
        public bool disableResourceUnload = false;
        public float lodBias = 0.60f;
        public int maximumLODLevel = 0;
        public int textureMipmapLimit = 1;
        public bool disableAnisotropicFiltering = true;
        public int maxSkinWeights = 2;
        public bool noShadows = true;
        public bool noAntiAliasing = true;
        public bool disableHDR = true;
        public int dynamicLights = 1;
        public float cameraFarClip = 600f;
        public float distanceCullingDistance = 450f;
        public float distanceCullingHysteresis = 35f;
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
        public bool disableDepthTexture = false;
        public bool disableOpaqueTexture = false;
        public float vegetationPercent = 50f;
        public float terrainQualityPercent = 65f;
        public float particlePercent = 50f;
        public int particleRaycastBudget = 64;
        public bool disableVFXGraph = false;
        public bool cullOffscreenAnimations = true;
        public bool noBloom = true;
        public bool noClouds = true;
        public bool noSky = false;
        public bool noFog = false;
        public bool noRealtimeReflections = true;
        public bool noSoftParticles = true;
        public bool noPostProcessing = false;

        public PresetDefinition ToDefinition(string fallbackId)
        {
            PresetDefinition d = new PresetDefinition();
            d.schemaVersion = PresetManager.CurrentSchema;
            d.id = string.IsNullOrEmpty(fallbackId) ? "legacy" : fallbackId;
            d.name = string.IsNullOrEmpty(name) ? "Legacy Preset" : name;
            d.description = "Imported from an OptiBep 1.4-1.7 flat preset.";
            d.builtIn = false;
            d.values = new PresetValues();

            d.values.enabled = enabled;
            d.values.disableVSync = disableVSync;
            d.values.targetFPS = targetFPS;
            d.values.renderScale = renderScale;
            d.values.smartResourceCleanup = schemaVersion >= 4 ? smartResourceCleanup : true;
            d.values.memoryAwareCleanup = schemaVersion >= 4 ? memoryAwareCleanup : true;
            d.values.throttleExplicitGC = schemaVersion >= 4 ? throttleExplicitGC : true;
            d.values.gcQuietSeconds = schemaVersion >= 4 ? gcQuietSeconds : 2.5f;
            d.values.resourceUnloadMinIntervalSeconds = schemaVersion >= 4 ? resourceUnloadMinIntervalSeconds : 10f;
            d.values.memoryLoadThreshold = schemaVersion >= 4 ? memoryLoadThreshold : 80;
            d.values.minimumAvailableMemoryMB = schemaVersion >= 4 ? minimumAvailableMemoryMB : 1024;
            d.values.disableResourceUnload = schemaVersion >= 4 && disableResourceUnload;
            d.values.lodBias = lodBias;
            d.values.maximumLODLevel = schemaVersion >= 2 ? maximumLODLevel : -1;
            d.values.textureMipmapLimit = schemaVersion >= 2 ? textureMipmapLimit : -1;
            d.values.disableAnisotropicFiltering = disableAnisotropicFiltering;
            d.values.maxSkinWeights = schemaVersion >= 2 ? maxSkinWeights : 0;
            d.values.noShadows = noShadows;
            d.values.noAntiAliasing = noAntiAliasing;
            d.values.disableHDR = disableHDR;
            d.values.dynamicLights = schemaVersion >= 2 ? dynamicLights : 0;
            d.values.cameraFarClip = schemaVersion >= 2 ? cameraFarClip : 0f;
            d.values.distanceCullingDistance = schemaVersion >= 4 ? distanceCullingDistance : 0f;
            d.values.distanceCullingHysteresis = schemaVersion >= 4 ? distanceCullingHysteresis : 25f;
            d.values.distanceCullingBatchSize = schemaVersion >= 4 ? distanceCullingBatchSize : 64;
            d.values.distanceCullingMaxRenderers = schemaVersion >= 4 ? distanceCullingMaxRenderers : 4096;
            d.values.distanceCullingRescanSeconds = schemaVersion >= 4 ? distanceCullingRescanSeconds : 30f;
            d.values.distanceCullSkinnedMeshes = schemaVersion >= 4 ? distanceCullSkinnedMeshes : true;
            d.values.animationDistanceOptimization = schemaVersion >= 5 && animationDistanceOptimization;
            d.values.animationFullRateDistance = schemaVersion >= 5 ? animationFullRateDistance : 75f;
            d.values.animationFreezeDistance = schemaVersion >= 5 ? animationFreezeDistance : 150f;
            d.values.hardFreezeFarAnimations = schemaVersion >= 5 && hardFreezeFarAnimations;
            d.values.protectRootMotionAnimations = schemaVersion >= 5 ? protectRootMotionAnimations : true;
            d.values.animationUpdateBatchSize = schemaVersion >= 5 ? animationUpdateBatchSize : 32;
            d.values.animationMaxAnimators = schemaVersion >= 5 ? animationMaxAnimators : 1024;
            d.values.disableDepthTexture = disableDepthTexture;
            d.values.disableOpaqueTexture = disableOpaqueTexture;
            d.values.vegetationPercent = schemaVersion >= 2 ? vegetationPercent : 100f;
            d.values.terrainQualityPercent = schemaVersion >= 3 ? terrainQualityPercent : 100f;
            d.values.particlePercent = schemaVersion >= 2 ? particlePercent : 100f;
            d.values.particleRaycastBudget = schemaVersion >= 2 ? particleRaycastBudget : -1;
            d.values.disableVFXGraph = disableVFXGraph;
            d.values.cullOffscreenAnimations = cullOffscreenAnimations;
            d.values.noBloom = noBloom;
            d.values.noClouds = noClouds;
            d.values.noSky = noSky;
            d.values.noFog = noFog;
            d.values.noRealtimeReflections = noRealtimeReflections;
            d.values.noSoftParticles = noSoftParticles;
            d.values.noPostProcessing = noPostProcessing;
            return d;
        }
    }
}
