using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    internal sealed class PerformanceOptimizer
    {
        private enum RenderScaleMode
        {
            None,
            Pipeline,
            ScalableBuffer,
            LegacyRenderTexture,
            Hdrp
        }

        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;
        private readonly LegacyRenderTextureBackend legacyRenderTexture;
        private readonly HdrpResolutionBackend hdrpResolution;
        private readonly ReflectedStateStore dynamicCameras = new ReflectedStateStore();
        private float nextDynamicCameraScan;
        private UnityEngine.Object activePipelineAsset;
        private bool captured;
        private int originalVSync;
        private int originalTargetFps;
        private readonly Dictionary<UnityEngine.Object, float> pipelineScales = new Dictionary<UnityEngine.Object, float>();
        private bool scalableUsed;
        private float scalableWidth = 1f;
        private float scalableHeight = 1f;
        private RenderScaleMode activeMode;
        private MethodInfo resizeBuffersMethod;
        private bool resizeBuffersResolved;

        public string RenderScaleBackend { get; private set; }

        public PerformanceOptimizer(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
            this.logger = logger;
            legacyRenderTexture = new LegacyRenderTextureBackend(logger);
            hdrpResolution = new HdrpResolutionBackend(logger);
            RenderScaleBackend = "Not applied yet";
        }

        public void Apply()
        {
            Capture();

            if (!settings.Enabled.Value)
            {
                QualitySettings.vSyncCount = originalVSync;
                Application.targetFrameRate = originalTargetFps;
                RestoreRenderScale();
                return;
            }

            QualitySettings.vSyncCount = settings.DisableVSync.Value ? 0 : originalVSync;
            Application.targetFrameRate = settings.TargetFPS.Value;
            ApplyRenderScale(Mathf.Clamp(settings.RenderScale.Value, 0.25f, 1f));
        }

        public void Update()
        {
            if (activeMode == RenderScaleMode.Hdrp)
                hdrpResolution.Update();
            if (activeMode == RenderScaleMode.ScalableBuffer)
                EnableDynamicCameras(false);
            legacyRenderTexture.Update();
            if (activeMode == RenderScaleMode.LegacyRenderTexture)
            {
                if (!legacyRenderTexture.Active)
                    activeMode = RenderScaleMode.None;
                RenderScaleBackend = legacyRenderTexture.Status;
            }
        }

        public void Restore()
        {
            if (!captured)
                return;

            QualitySettings.vSyncCount = originalVSync;
            Application.targetFrameRate = originalTargetFps;
            RestoreRenderScale();
        }

        private void Capture()
        {
            if (captured)
                return;

            captured = true;
            originalVSync = QualitySettings.vSyncCount;
            originalTargetFps = Application.targetFrameRate;
        }

        private void ApplyRenderScale(float scale)
        {
            if (scale >= 0.999f)
            {
                RestoreRenderScale();
                RenderScaleBackend = "Native / game default";
                return;
            }

            InternalResolutionMethod method = settings.RenderScaleMethod.Value;
            UnityEngine.Object asset = GetRenderPipelineAsset() as UnityEngine.Object;
            if (method == InternalResolutionMethod.Automatic)
            {
                if (asset != null)
                    method = IsHdrp(asset) ? InternalResolutionMethod.Hdrp : InternalResolutionMethod.Pipeline;
                else if (settings.LegacyRenderTextureFallback.Value)
                    method = InternalResolutionMethod.RenderTexture;
                else
                {
                    Unavailable("Automatic: Built-in RenderTexture is disabled in config.");
                    return;
                }
            }

            switch (method)
            {
                case InternalResolutionMethod.Pipeline:
                    SwitchMode(RenderScaleMode.Pipeline);
                    if (TryPipelineScale(scale)) return;
                    Unavailable("URP/LWRP renderScale is not writable on the active pipeline.");
                    return;
                case InternalResolutionMethod.Hdrp:
                    SwitchMode(RenderScaleMode.Hdrp);
                    if (asset != null && IsHdrp(asset) && hdrpResolution.TryApply(asset, scale))
                    {
                        activeMode = RenderScaleMode.Hdrp;
                        RenderScaleBackend = hdrpResolution.Status;
                        return;
                    }
                    Unavailable(asset == null || !IsHdrp(asset) ? "No HDRP pipeline detected." : hdrpResolution.Status);
                    return;
                case InternalResolutionMethod.RenderTexture:
                    SwitchMode(RenderScaleMode.LegacyRenderTexture);
                    if (asset != null)
                    {
                        Unavailable("Built-in RenderTexture cannot be used with an SRP pipeline.");
                        return;
                    }
                    if (TryLegacyRenderTexture(scale)) return;
                    Unavailable(legacyRenderTexture.Status);
                    return;
                case InternalResolutionMethod.DynamicResolution:
                    SwitchMode(RenderScaleMode.ScalableBuffer);
                    if (TryScalableBuffer(scale)) return;
                    Unavailable("Unity dynamic-resolution API is unavailable.");
                    return;
                default:
                    Unavailable("Unknown internal resolution method.");
                    return;
            }
        }

        private static bool IsHdrp(UnityEngine.Object asset)
        {
            for (Type type = asset.GetType(); type != null; type = type.BaseType)
                if (type.FullName == "UnityEngine.Rendering.HighDefinition.HDRenderPipelineAsset")
                    return true;
            return false;
        }

        private void Unavailable(string reason)
        {
            RestoreRenderScale();
            RenderScaleBackend = "Unavailable: " + reason;
        }

        private bool TryPipelineScale(float scale)
        {
            UnityEngine.Object asset = GetRenderPipelineAsset() as UnityEngine.Object;
            if (asset == null)
                return false;

            try
            {
                PropertyInfo property = asset.GetType().GetProperty(
                    "renderScale",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                if (property == null || !property.CanRead || !property.CanWrite || property.PropertyType != typeof(float))
                    return false;

                SwitchMode(RenderScaleMode.Pipeline);
                if (activePipelineAsset != null && activePipelineAsset != asset)
                    RestorePipelineScale();

                if (!pipelineScales.ContainsKey(asset))
                    pipelineScales.Add(asset, (float)property.GetValue(asset, null));

                property.SetValue(asset, scale, null);
                activePipelineAsset = asset;
                activeMode = RenderScaleMode.Pipeline;
                RenderScaleBackend = asset.GetType().Name + ".renderScale: " +
                    Mathf.RoundToInt((float)property.GetValue(asset, null) * 100f) + "% (configured)";
                return true;
            }
            catch (Exception ex)
            {
                logger.LogDebug("Pipeline render scale failed: " + ex.Message);
                return false;
            }
        }

        private object GetRenderPipelineAsset()
        {
            object qualityPipeline = ReflectionUtil.GetStaticMember(typeof(QualitySettings), "renderPipeline");
            if (qualityPipeline != null)
                return qualityPipeline;

            Type graphicsSettings = ReflectionUtil.FindType("UnityEngine.Rendering.GraphicsSettings");
            string[] names = new string[] { "currentRenderPipeline", "renderPipelineAsset", "defaultRenderPipeline" };

            for (int i = 0; i < names.Length; i++)
            {
                object value = ReflectionUtil.GetStaticMember(graphicsSettings, names[i]);
                if (value != null)
                    return value;
            }

            return null;
        }

        private bool TryLegacyRenderTexture(float scale)
        {
            SwitchMode(RenderScaleMode.LegacyRenderTexture);
            if (!legacyRenderTexture.TryApply(scale))
            {
                activeMode = RenderScaleMode.None;
                RenderScaleBackend = legacyRenderTexture.Status;
                return false;
            }

            activeMode = RenderScaleMode.LegacyRenderTexture;
            RenderScaleBackend = legacyRenderTexture.Status;
            return true;
        }

        private bool TryScalableBuffer(float scale)
        {
            Type type;
            MethodInfo resize = GetResizeBuffers(out type);
            if (resize == null)
                return false;

            try
            {
                SwitchMode(RenderScaleMode.ScalableBuffer);

                if (!scalableUsed)
                {
                    object width = ReflectionUtil.GetStaticMember(type, "widthScaleFactor");
                    object height = ReflectionUtil.GetStaticMember(type, "heightScaleFactor");
                    if (width is float) scalableWidth = (float)width;
                    if (height is float) scalableHeight = (float)height;
                }

                resize.Invoke(null, new object[] { scale, scale });
                scalableUsed = true;
                activeMode = RenderScaleMode.ScalableBuffer;
                EnableDynamicCameras(true);
                RenderScaleBackend = "Dynamic resolution: " + Mathf.RoundToInt(scale * 100f) +
                    "% requested (unverified; requires game / graphics API support)";
                return true;
            }
            catch (Exception ex)
            {
                logger.LogDebug("ScalableBufferManager failed: " + ex.Message);
                return false;
            }
        }

        private MethodInfo GetResizeBuffers(out Type type)
        {
            type = ReflectionUtil.FindType("UnityEngine.ScalableBufferManager");
            if (type == null)
                return null;

            if (!resizeBuffersResolved)
            {
                resizeBuffersResolved = true;
                try
                {
                    resizeBuffersMethod = type.GetMethod(
                        "ResizeBuffers",
                        BindingFlags.Static | BindingFlags.Public,
                        null,
                        new Type[] { typeof(float), typeof(float) },
                        null);
                }
                catch
                {
                    resizeBuffersMethod = null;
                }
            }

            return resizeBuffersMethod;
        }

        private void SwitchMode(RenderScaleMode next)
        {
            if (activeMode == next)
                return;

            if (activeMode == RenderScaleMode.Pipeline)
                RestorePipelineScale();
            else if (activeMode == RenderScaleMode.ScalableBuffer)
                RestoreScalableBuffer();
            else if (activeMode == RenderScaleMode.LegacyRenderTexture)
                legacyRenderTexture.Restore();
            else if (activeMode == RenderScaleMode.Hdrp)
                hdrpResolution.Restore();

            activeMode = RenderScaleMode.None;
        }

        private void RestoreRenderScale()
        {
            RestorePipelineScale();
            RestoreScalableBuffer();
            legacyRenderTexture.Restore();
            hdrpResolution.Restore();
            activeMode = RenderScaleMode.None;
            RenderScaleBackend = "Restored";
        }

        private void RestorePipelineScale()
        {
            foreach (KeyValuePair<UnityEngine.Object, float> pair in pipelineScales)
            {
                if (pair.Key == null)
                    continue;

                try
                {
                    PropertyInfo property = pair.Key.GetType().GetProperty(
                        "renderScale",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (property != null && property.CanWrite)
                        property.SetValue(pair.Key, pair.Value, null);
                }
                catch
                {
                }
            }
            pipelineScales.Clear();
            activePipelineAsset = null;
        }

        private void RestoreScalableBuffer()
        {
            dynamicCameras.RestoreAll();
            nextDynamicCameraScan = 0f;
            if (!scalableUsed)
                return;

            Type type;
            MethodInfo resize = GetResizeBuffers(out type);
            if (resize != null)
            {
                try
                {
                    resize.Invoke(null, new object[] { scalableWidth, scalableHeight });
                }
                catch
                {
                }
            }

            scalableUsed = false;
        }

        private void EnableDynamicCameras(bool force)
        {
            if (!force && Time.unscaledTime < nextDynamicCameraScan) return;
            nextDynamicCameraScan = Time.unscaledTime + 1f;
            UnityEngine.Object[] cameras = ReflectionUtil.FindObjects(typeof(Camera));
            for (int i = 0; i < cameras.Length; i++)
                dynamicCameras.Override(cameras[i], "allowDynamicResolution", true);
        }
    }
}
