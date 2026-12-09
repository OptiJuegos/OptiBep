using System;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    // Uses HDRP's public settings contract. No game types or delegate injection.
    internal sealed class HdrpResolutionBackend
    {
        private readonly ManualLogSource logger;
        private readonly ReflectedStateStore cameras = new ReflectedStateStore();
        private UnityEngine.Object asset;
        private PropertyInfo settingsProperty;
        private object originalEnabled, originalForce, originalPercentage, originalType;
        private float nextCameraScan;
        public string Status { get; private set; }

        public HdrpResolutionBackend(ManualLogSource logger) { this.logger = logger; }

        public bool TryApply(UnityEngine.Object target, float scale)
        {
            if (asset != null && asset != target) Restore();
            try
            {
                PropertyInfo property = target.GetType().GetProperty("currentPlatformRenderPipelineSettings");
                if (property == null || !property.CanRead || property.GetSetMethod() == null)
                    return Fail("HDRP has no writable public pipeline settings in this version.");

                object settings = property.GetValue(target, null);
                object dynamicSettings = ReflectionUtil.GetMember(settings, "dynamicResolutionSettings");
                if (settings == null || dynamicSettings == null || !settings.GetType().IsValueType || !dynamicSettings.GetType().IsValueType)
                    return Fail("HDRP resolution settings contract is unsupported.");

                object enabled = ReflectionUtil.GetMember(dynamicSettings, "enabled");
                object force = ReflectionUtil.GetMember(dynamicSettings, "forceResolution");
                object percentage = ReflectionUtil.GetMember(dynamicSettings, "forcedPercentage");
                object resolutionType = ReflectionUtil.GetMember(dynamicSettings, "dynResType");
                if (!(enabled is bool) || !(force is bool) || !(percentage is float) ||
                    resolutionType == null || !resolutionType.GetType().IsEnum ||
                    !Enum.IsDefined(resolutionType.GetType(), "Software"))
                    return Fail("HDRP does not expose the supported forced software-resolution contract.");

                object software = Enum.Parse(resolutionType.GetType(), "Software");
                float requested = scale * 100f;
                if (asset == null)
                {
                    asset = target;
                    settingsProperty = property;
                    originalEnabled = enabled; originalForce = force;
                    originalPercentage = percentage; originalType = resolutionType;
                }
                // The public setter rebuilds HDRP: never call it for unchanged settings.
                if (!(bool)enabled || !(bool)force || Math.Abs((float)percentage - requested) > 0.01f || !software.Equals(resolutionType))
                {
                    if (!ReflectionUtil.SetMember(dynamicSettings, "enabled", true) ||
                        !ReflectionUtil.SetMember(dynamicSettings, "forceResolution", true) ||
                        !ReflectionUtil.SetMember(dynamicSettings, "forcedPercentage", requested) ||
                        !ReflectionUtil.SetMember(dynamicSettings, "dynResType", software) ||
                        !ReflectionUtil.SetMember(settings, "dynamicResolutionSettings", dynamicSettings))
                        return Fail("HDRP resolution settings could not be written.");
                    property.SetValue(target, settings, null);
                }
                UpdateCameras(true);
                Status = "HDRP software: " + Mathf.RoundToInt(requested) + "% (configured)";
                return true;
            }
            catch (Exception ex)
            {
                logger.LogDebug("HDRP resolution failed: " + ex.Message);
                return Fail("HDRP settings API failed: " + ex.GetType().Name);
            }
        }

        public void Update() { if (asset != null) UpdateCameras(false); }

        private void UpdateCameras(bool force)
        {
            if (!force && Time.unscaledTime < nextCameraScan) return;
            nextCameraScan = Time.unscaledTime + 1f;
            Type dataType = ReflectionUtil.FindType("UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData");
            UnityEngine.Object[] found = ReflectionUtil.FindObjects(dataType);
            for (int i = 0; i < found.Length; i++)
                cameras.Override(found[i], "allowDynamicResolution", true);
        }

        private bool Fail(string reason)
        {
            Restore();
            Status = reason;
            return false;
        }

        public void Restore()
        {
            cameras.RestoreAll();
            if (asset != null && settingsProperty != null)
            {
                try
                {
                    // Merge only our four fields, preserving unrelated game settings.
                    object settings = settingsProperty.GetValue(asset, null);
                    object dynamicSettings = ReflectionUtil.GetMember(settings, "dynamicResolutionSettings");
                    ReflectionUtil.SetMember(dynamicSettings, "enabled", originalEnabled);
                    ReflectionUtil.SetMember(dynamicSettings, "forceResolution", originalForce);
                    ReflectionUtil.SetMember(dynamicSettings, "forcedPercentage", originalPercentage);
                    ReflectionUtil.SetMember(dynamicSettings, "dynResType", originalType);
                    if (ReflectionUtil.SetMember(settings, "dynamicResolutionSettings", dynamicSettings))
                        settingsProperty.SetValue(asset, settings, null);
                }
                catch (Exception ex) { logger.LogDebug("HDRP resolution restore failed: " + ex.Message); }
            }
            asset = null;
            settingsProperty = null;
            nextCameraScan = 0f;
        }
    }
}
