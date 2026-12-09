using System;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    internal sealed class PipelineOptimizer
    {
        private readonly OptiSettings settings;
        private readonly ReflectedStateStore assetStates = new ReflectedStateStore();
        private readonly ReflectedStateStore cameraDataStates = new ReflectedStateStore();

        public PipelineOptimizer(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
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

            SetOrRestore(assetStates, asset, "supportsCameraDepthTexture", settings.DisableDepthTexture.Value, false);
            SetOrRestore(assetStates, asset, "requireDepthTexture", settings.DisableDepthTexture.Value, false);
            SetOrRestore(assetStates, asset, "supportsCameraOpaqueTexture", settings.DisableOpaqueTexture.Value, false);
            SetOrRestore(assetStates, asset, "requireOpaqueTexture", settings.DisableOpaqueTexture.Value, false);
            SetOrRestore(assetStates, asset, "supportsHDR", settings.DisableHDR.Value, false);
            SetOrRestore(assetStates, asset, "supportHDR", settings.DisableHDR.Value, false);
        }

        private void ApplyAdditionalCameraData()
        {
            UnityEngine.Object[] objects = ReflectionUtil.FindObjects(typeof(MonoBehaviour));
            for (int i = 0; i < objects.Length; i++)
            {
                MonoBehaviour behaviour = objects[i] as MonoBehaviour;
                if (behaviour == null)
                    continue;

                string fullName = behaviour.GetType().FullName;
                if (string.IsNullOrEmpty(fullName))
                    continue;

                bool urp = fullName == "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData";
                bool hdrp = fullName == "UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData";
                if (!urp && !hdrp)
                    continue;

                SetOrRestore(cameraDataStates, behaviour, "antialiasing", settings.NoAntiAliasing.Value, 0);
                SetOrRestore(cameraDataStates, behaviour, "renderPostProcessing", settings.NoPostProcessing.Value && urp, false);
                SetOrRestore(cameraDataStates, behaviour, "requiresDepthTexture", settings.DisableDepthTexture.Value && urp, false);
                SetOrRestore(cameraDataStates, behaviour, "requiresColorTexture", settings.DisableOpaqueTexture.Value && urp, false);
            }
        }

        private static void SetOrRestore(ReflectedStateStore store, UnityEngine.Object target, string member, bool enabled, object value)
        {
            if (enabled) store.Override(target, member, value);
            else store.Restore(target, member);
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
