using System;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    internal sealed class PipelineOptimizer
    {
        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;
        private readonly ReflectedStateStore assetStates = new ReflectedStateStore();
        private readonly ReflectedStateStore cameraDataStates = new ReflectedStateStore();

        public PipelineOptimizer(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
            this.logger = logger;
        }

        public void ApplyScene()
        {
            if (!settings.Enabled.Value)
            {
                Restore();
                return;
            }

            ApplyRenderPipelineAsset();
            ApplyAdditionalCameraData();
        }

        public void Restore()
        {
            assetStates.RestoreAll();
            cameraDataStates.RestoreAll();
        }

        private void ApplyRenderPipelineAsset()
        {
            UnityEngine.Object asset = GetCurrentRenderPipelineAsset() as UnityEngine.Object;
            if (asset == null)
                return;

            if (settings.DisableDepthTexture.Value)
            {
                assetStates.Override(asset, "supportsCameraDepthTexture", false);
                assetStates.Override(asset, "requireDepthTexture", false);
            }
            else
            {
                assetStates.Restore(asset, "supportsCameraDepthTexture");
                assetStates.Restore(asset, "requireDepthTexture");
            }

            if (settings.DisableOpaqueTexture.Value)
            {
                assetStates.Override(asset, "supportsCameraOpaqueTexture", false);
                assetStates.Override(asset, "requireOpaqueTexture", false);
            }
            else
            {
                assetStates.Restore(asset, "supportsCameraOpaqueTexture");
                assetStates.Restore(asset, "requireOpaqueTexture");
            }

            if (settings.DisableHDR.Value)
            {
                assetStates.Override(asset, "supportsHDR", false);
                assetStates.Override(asset, "supportHDR", false);
            }
            else
            {
                assetStates.Restore(asset, "supportsHDR");
                assetStates.Restore(asset, "supportHDR");
            }
        }

        private void ApplyAdditionalCameraData()
        {
            MonoBehaviour[] behaviours;
            try { behaviours = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>(); }
            catch { return; }

            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (behaviour == null)
                    continue;

                string fullName = behaviour.GetType().FullName;
                if (string.IsNullOrEmpty(fullName))
                    continue;

                bool urp = fullName == "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData";
                bool hdrp = fullName == "UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData";
                if (!urp && !hdrp)
                    continue;

                if (settings.NoAntiAliasing.Value)
                    cameraDataStates.Override(behaviour, "antialiasing", 0);
                else
                    cameraDataStates.Restore(behaviour, "antialiasing");

                if (settings.NoPostProcessing.Value && urp)
                    cameraDataStates.Override(behaviour, "renderPostProcessing", false);
                else
                    cameraDataStates.Restore(behaviour, "renderPostProcessing");

                if (settings.DisableDepthTexture.Value && urp)
                    cameraDataStates.Override(behaviour, "requiresDepthTexture", false);
                else
                    cameraDataStates.Restore(behaviour, "requiresDepthTexture");

                if (settings.DisableOpaqueTexture.Value && urp)
                    cameraDataStates.Override(behaviour, "requiresColorTexture", false);
                else
                    cameraDataStates.Restore(behaviour, "requiresColorTexture");
            }
        }

        private static object GetCurrentRenderPipelineAsset()
        {
            object value = ReflectionUtil.GetStaticMember(typeof(QualitySettings), "renderPipeline");
            if (value != null)
                return value;

            Type graphicsSettings = ReflectionUtil.FindType("UnityEngine.Rendering.GraphicsSettings");
            string[] names = new string[] { "currentRenderPipeline", "renderPipelineAsset", "defaultRenderPipeline" };
            for (int i = 0; i < names.Length; i++)
            {
                value = ReflectionUtil.GetStaticMember(graphicsSettings, names[i]);
                if (value != null)
                    return value;
            }
            return null;
        }
    }
}
