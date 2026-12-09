using System;
using UnityEngine;
using BepInEx.Logging;

namespace OptiBep.Tests
{
    public class PipelineFixture : UnityEngine.Object
    { public float renderScale { get; set; } }
    // A game can subclass HDRP's asset in its own namespace.
    public class CustomHdrpAsset : UnityEngine.Rendering.HighDefinition.HDRenderPipelineAsset { }

    public static class RenderScaleMethodTests
    {
        public static void Run()
        {
            OptiSettings settings = new OptiSettings();
            PerformanceOptimizer optimizer = new PerformanceOptimizer(settings, new ManualLogSource());
            optimizer.Apply();
            Require(ScalableBufferManager.widthScaleFactor == 1 &&
                optimizer.RenderScaleBackend.IndexOf("Game owns targetTexture") >= 0,
                "Automatic must explain a rejected game-owned target instead of claiming dynamic-resolution success.");

            settings.RenderScaleMethod.Value = InternalResolutionMethod.Pipeline;
            optimizer.Apply();
            Require(ScalableBufferManager.widthScaleFactor == 1 && optimizer.RenderScaleBackend.IndexOf("Unavailable") >= 0,
                "An unsupported manual pipeline must report unavailable without activating another method.");

            PipelineFixture pipeline = new PipelineFixture { renderScale = 0.8f };
            QualitySettings.renderPipeline = pipeline;
            optimizer.Apply();
            Require(pipeline.renderScale == 0.5f, "The selected pipeline method must apply its scale.");
            settings.RenderScaleMethod.Value = InternalResolutionMethod.Automatic;
            settings.RenderScale.Value = 0.25f;
            optimizer.Apply();
            Require(pipeline.renderScale == 0.25f, "Automatic must select a pipeline asset and follow slider changes.");

            settings.RenderScaleMethod.Value = InternalResolutionMethod.RenderTexture;
            optimizer.Apply();
            Require(pipeline.renderScale == 0.8f && optimizer.RenderScaleBackend.IndexOf("Unavailable") >= 0,
                "Changing methods must restore pipeline state, and the Built-in method must reject SRP.");

            QualitySettings.renderPipeline = null;
            Camera camera = new Camera();
            UnityEngine.Object.Scene = new UnityEngine.Object[] { camera };
            ScalableBufferManager.ResizeBuffers(0.9f, 0.85f);
            settings.RenderScaleMethod.Value = InternalResolutionMethod.DynamicResolution;
            optimizer.Apply();
            Require(ScalableBufferManager.widthScaleFactor == 0.25f && camera.allowDynamicResolution,
                "Manual dynamic resolution must request the scale and enable camera participation.");
            Require(optimizer.RenderScaleBackend.IndexOf("unverified") >= 0,
                "A dynamic-resolution request must not be presented as a verified effective render size.");
            Camera lateCamera = new Camera();
            UnityEngine.Object.Scene = new UnityEngine.Object[] { camera, lateCamera };
            Time.unscaledTime = 2;
            optimizer.Update();
            Require(lateCamera.allowDynamicResolution, "New scene cameras must join the selected dynamic-resolution method.");
            settings.RenderScaleMethod.Value = InternalResolutionMethod.Pipeline;
            optimizer.Apply();
            Require(ScalableBufferManager.widthScaleFactor == 0.9f &&
                ScalableBufferManager.heightScaleFactor == 0.85f && !camera.allowDynamicResolution && !lateCamera.allowDynamicResolution,
                "Leaving dynamic resolution must restore both original scale factors and camera state.");

            CheckHdrp(settings, optimizer);
            Console.WriteLine("PASS: manual/automatic selection, failures, pipeline transitions, dynamic-state restoration and HDRP settings.");
        }

        private static void CheckHdrp(OptiSettings settings, PerformanceOptimizer optimizer)
        {
            var asset = new CustomHdrpAsset();
            QualitySettings.renderPipeline = asset;
            var data = new UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData();
            UnityEngine.Object.Scene = new UnityEngine.Object[] { data };
            settings.RenderScaleMethod.Value = InternalResolutionMethod.Automatic;
            optimizer.Apply();
            var dynamicSettings = asset.currentPlatformRenderPipelineSettings.dynamicResolutionSettings;
            Require(dynamicSettings.enabled && dynamicSettings.forceResolution && dynamicSettings.forcedPercentage == 25,
                "HDRP must enable its own dynamic-resolution settings with the selected percentage.");
            Require(data.allowDynamicResolution, "HDRP cameras must opt into dynamic resolution.");
            Require(dynamicSettings.dynResType == UnityEngine.Rendering.HighDefinition.ResolutionType.Software,
                "HDRP must use software scaling so hardware-only platform limitations do not silently ignore it.");
            int writes = asset.Writes;
            optimizer.Apply();
            Require(asset.Writes == writes, "Periodic application must not rebuild an unchanged HDRP asset.");
            // Other features may edit the same settings while resolution is active.
            var edited = asset.currentPlatformRenderPipelineSettings;
            edited.unrelatedSetting = 42;
            asset.currentPlatformRenderPipelineSettings = edited;
            settings.RenderScale.Value = 1;
            optimizer.Apply();
            dynamicSettings = asset.currentPlatformRenderPipelineSettings.dynamicResolutionSettings;
            Require(!dynamicSettings.enabled && !dynamicSettings.forceResolution && dynamicSettings.forcedPercentage == 77,
                "Native mode must restore original HDRP resolution settings.");
            Require(asset.currentPlatformRenderPipelineSettings.unrelatedSetting == 42 && !data.allowDynamicResolution,
                "Restoration must preserve unrelated game settings and restore camera participation.");
            settings.RenderScale.Value = 0.5f;
            settings.RenderScaleMethod.Value = InternalResolutionMethod.Hdrp;
            optimizer.Apply();
            settings.Enabled.Value = false;
            optimizer.Apply();
            Require(!asset.currentPlatformRenderPipelineSettings.dynamicResolutionSettings.enabled && !data.allowDynamicResolution,
                "Disabling OptiBep must restore HDRP state even when a non-native scale remains configured.");
            settings.Enabled.Value = true;
            // A public getter-only settings contract must fail cleanly.
            QualitySettings.renderPipeline = new UnityEngine.Rendering.HighDefinition.ReadOnlyHDRenderPipelineAsset();
            settings.RenderScale.Value = 0.5f;
            optimizer.Apply();
            Require(optimizer.RenderScaleBackend.IndexOf("Unavailable") >= 0,
                "An HDRP version without writable public settings must report unavailable.");
            optimizer.Restore();
            QualitySettings.renderPipeline = null;
        }

        private static void Require(bool value, string message)
        { if (!value) throw new Exception("FAIL: " + message); }
    }
}

namespace UnityEngine.Rendering.HighDefinition
{
    public enum ResolutionType { Hardware, Software }
    public struct DynamicSettings
    {
        public bool enabled, forceResolution;
        public float forcedPercentage;
        public ResolutionType dynResType;
    }
    public struct PipelineSettings
    {
        public DynamicSettings dynamicResolutionSettings;
        public int unrelatedSetting;
    }
    public class HDRenderPipelineAsset : UnityEngine.Object
    {
        public int Writes;
        private PipelineSettings settings = new PipelineSettings {
            dynamicResolutionSettings = new DynamicSettings { forcedPercentage = 77 }
        };
        public PipelineSettings currentPlatformRenderPipelineSettings
        {
            get { return settings; }
            set { settings = value; Writes++; }
        }
    }
    public class ReadOnlyHDRenderPipelineAsset : HDRenderPipelineAsset
    { public new PipelineSettings currentPlatformRenderPipelineSettings { get { return new PipelineSettings(); } } }
    public class HDAdditionalCameraData : UnityEngine.Object
    { public bool allowDynamicResolution; }
}
