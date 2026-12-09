using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    internal sealed class QualityOptimizer
    {
        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;

        private bool shadowsCaptured;
        private ShadowQuality originalShadows;
        private bool antiAliasingCaptured;
        private int originalAntiAliasing;
        private bool reflectionsCaptured;
        private bool originalRealtimeReflections;
        private bool softParticlesCaptured;
        private bool originalSoftParticles;
        private bool lodBiasCaptured;
        private float originalLodBias;
        private bool anisotropicCaptured;
        private AnisotropicFiltering originalAnisotropic;

        private readonly Dictionary<string, object> reflectedOriginals = new Dictionary<string, object>();

        public QualityOptimizer(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
            this.logger = logger;
        }

        public void Apply()
        {
            if (!settings.Enabled.Value)
            {
                Restore();
                return;
            }

            ApplyShadows();
            ApplyAntiAliasing();
            ApplyRealtimeReflections();
            ApplySoftParticles();
            ApplyLodBias();
            ApplyAnisotropicFiltering();
            ApplyTextureMipmapLimit();
            ApplyMaximumLodLevel();
            ApplySkinWeights();
        }

        public void Restore()
        {
            RestoreShadows();
            RestoreAntiAliasing();
            RestoreRealtimeReflections();
            RestoreSoftParticles();
            RestoreLodBias();
            RestoreAnisotropicFiltering();

            List<string> names = new List<string>(reflectedOriginals.Keys);
            for (int i = 0; i < names.Count; i++)
                RestoreQualityMember(names[i]);
        }

        private void ApplyShadows()
        {
            if (!settings.NoShadows.Value)
            {
                RestoreShadows();
                return;
            }

            if (!shadowsCaptured)
            {
                originalShadows = QualitySettings.shadows;
                shadowsCaptured = true;
            }

            QualitySettings.shadows = ShadowQuality.Disable;
        }

        private void RestoreShadows()
        {
            if (!shadowsCaptured)
                return;
            QualitySettings.shadows = originalShadows;
            shadowsCaptured = false;
        }

        private void ApplyAntiAliasing()
        {
            if (!settings.NoAntiAliasing.Value)
            {
                RestoreAntiAliasing();
                return;
            }

            if (!antiAliasingCaptured)
            {
                originalAntiAliasing = QualitySettings.antiAliasing;
                antiAliasingCaptured = true;
            }

            QualitySettings.antiAliasing = 0;
        }

        private void RestoreAntiAliasing()
        {
            if (!antiAliasingCaptured)
                return;
            QualitySettings.antiAliasing = originalAntiAliasing;
            antiAliasingCaptured = false;
        }

        private void ApplyRealtimeReflections()
        {
            if (!settings.NoRealtimeReflections.Value)
            {
                RestoreRealtimeReflections();
                return;
            }

            if (!reflectionsCaptured)
            {
                originalRealtimeReflections = QualitySettings.realtimeReflectionProbes;
                reflectionsCaptured = true;
            }

            QualitySettings.realtimeReflectionProbes = false;
        }

        private void RestoreRealtimeReflections()
        {
            if (!reflectionsCaptured)
                return;
            QualitySettings.realtimeReflectionProbes = originalRealtimeReflections;
            reflectionsCaptured = false;
        }

        private void ApplySoftParticles()
        {
            if (!settings.NoSoftParticles.Value)
            {
                RestoreSoftParticles();
                return;
            }

            if (!softParticlesCaptured)
            {
                originalSoftParticles = QualitySettings.softParticles;
                softParticlesCaptured = true;
            }

            QualitySettings.softParticles = false;
        }

        private void RestoreSoftParticles()
        {
            if (!softParticlesCaptured)
                return;
            QualitySettings.softParticles = originalSoftParticles;
            softParticlesCaptured = false;
        }

        private void ApplyLodBias()
        {
            if (!lodBiasCaptured)
            {
                originalLodBias = QualitySettings.lodBias;
                lodBiasCaptured = true;
            }

            QualitySettings.lodBias = Mathf.Clamp(settings.LodBias.Value, 0.10f, 2.0f);
        }

        private void RestoreLodBias()
        {
            if (!lodBiasCaptured)
                return;
            QualitySettings.lodBias = originalLodBias;
            lodBiasCaptured = false;
        }

        private void ApplyAnisotropicFiltering()
        {
            if (!settings.DisableAnisotropicFiltering.Value)
            {
                RestoreAnisotropicFiltering();
                return;
            }

            if (!anisotropicCaptured)
            {
                originalAnisotropic = QualitySettings.anisotropicFiltering;
                anisotropicCaptured = true;
            }

            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
        }

        private void RestoreAnisotropicFiltering()
        {
            if (!anisotropicCaptured)
                return;
            QualitySettings.anisotropicFiltering = originalAnisotropic;
            anisotropicCaptured = false;
        }

        private void ApplyTextureMipmapLimit()
        {
            if (settings.TextureMipmapLimit.Value < 0)
            {
                RestoreQualityMember("globalTextureMipmapLimit");
                RestoreQualityMember("masterTextureLimit");
                return;
            }

            int value = Mathf.Clamp(settings.TextureMipmapLimit.Value, 0, 3);
            if (HasQualityMember("globalTextureMipmapLimit"))
                SetQualityMember("globalTextureMipmapLimit", value);
            else
                SetQualityMember("masterTextureLimit", value);
        }

        private void ApplyMaximumLodLevel()
        {
            if (settings.MaximumLODLevel.Value < 0)
            {
                RestoreQualityMember("maximumLODLevel");
                return;
            }

            SetQualityMember("maximumLODLevel", Mathf.Clamp(settings.MaximumLODLevel.Value, 0, 3));
        }

        private bool HasQualityMember(string name)
        {
            return ReflectionUtil.GetStaticMember(typeof(QualitySettings), name) != null;
        }

        private void SetQualityMember(string name, object value)
        {
            object current = ReflectionUtil.GetStaticMember(typeof(QualitySettings), name);
            if (current == null)
                return;

            if (!reflectedOriginals.ContainsKey(name))
                reflectedOriginals.Add(name, current);

            if (!ReflectionUtil.SetStaticMember(typeof(QualitySettings), name, value))
                logger.LogDebug("Quality setting not writable: " + name);
        }

        private void ApplySkinWeights()
        {
            int requested = settings.MaxSkinWeights.Value;
            if (requested == 0)
            {
                RestoreQualityMember("skinWeights");
                return;
            }

            if (requested != 1 && requested != 2 && requested != 4)
                requested = 4;

            object current = ReflectionUtil.GetStaticMember(typeof(QualitySettings), "skinWeights");
            if (current == null)
                return;

            if (!reflectedOriginals.ContainsKey("skinWeights"))
                reflectedOriginals.Add("skinWeights", current);

            Type enumType = current.GetType();
            if (!enumType.IsEnum)
                return;

            ReflectionUtil.SetStaticMember(typeof(QualitySettings), "skinWeights", Enum.ToObject(enumType, requested));
        }

        private void RestoreQualityMember(string name)
        {
            object original;
            if (!reflectedOriginals.TryGetValue(name, out original))
                return;

            ReflectionUtil.SetStaticMember(typeof(QualitySettings), name, original);
            reflectedOriginals.Remove(name);
        }
    }
}
