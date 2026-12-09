using System;
using System.Reflection;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace OptiBep
{
    // Reflect only the newer mode API to retain the Unity 5.6 Mono baseline.
    internal sealed class UnityDisplayBackend : IDisplayBackend
    {
        private PropertyInfo modeProperty;
        private MethodInfo setModeResolution;
        private bool modeChecked;

        private void CheckModeApi()
        {
            if (modeChecked) return;
            modeChecked = true;
            try
            {
                modeProperty = typeof(Screen).GetProperty("fullScreenMode", BindingFlags.Public | BindingFlags.Static);
                if (modeProperty != null && modeProperty.CanRead && modeProperty.CanWrite && modeProperty.PropertyType.IsEnum)
                    setModeResolution = typeof(Screen).GetMethod("SetResolution", new[] { typeof(int), typeof(int), modeProperty.PropertyType, typeof(int) });
            }
            catch { modeProperty = null; setModeResolution = null; }
        }

        public bool SupportsBorderless { get { CheckModeApi(); return setModeResolution != null; } }

        public DisplaySelection Current
        {
            get
            {
                CheckModeApi();
                DisplayMode mode = Screen.fullScreen ? DisplayMode.Fullscreen : DisplayMode.Windowed;
                if (modeProperty != null)
                {
                    string native = modeProperty.GetValue(null, null).ToString();
                    if (native == "FullScreenWindow" || native == "MaximizedWindow") mode = DisplayMode.Borderless;
                    else if (native == "Windowed") mode = DisplayMode.Windowed;
                }
                return new DisplaySelection(Screen.width, Screen.height, mode);
            }
        }

        public DisplaySize[] SupportedSizes
        {
            get
            {
                var result = new List<DisplaySize>();
                var resolutions = Screen.resolutions;
                for (int i = 0; i < resolutions.Length; i++)
                    result.Add(new DisplaySize(resolutions[i].width, resolutions[i].height));
                return result.ToArray();
            }
        }

        public void Apply(DisplaySelection selection)
        {
            CheckModeApi();
            if (setModeResolution != null)
            {
                string name = selection.Mode == DisplayMode.Windowed ? "Windowed" :
                    selection.Mode == DisplayMode.Borderless ? "FullScreenWindow" : "ExclusiveFullScreen";
                object mode = Enum.Parse(modeProperty.PropertyType, name);
                setModeResolution.Invoke(null, new object[] { selection.Width, selection.Height, mode, 0 });
            }
            else
            {
                if (selection.Mode == DisplayMode.Borderless) throw new NotSupportedException("Borderless display mode is unavailable.");
                Screen.SetResolution(selection.Width, selection.Height, selection.Mode != DisplayMode.Windowed, 0);
            }
        }
    }

    internal sealed class ConfigDisplayPreferences : IDisplayPreferences
    {
        private readonly ConfigFile config;
        private readonly ConfigEntry<bool> enabled;
        private readonly ConfigEntry<int> width, height;
        private readonly ConfigEntry<DisplayMode> mode;

        public ConfigDisplayPreferences(ConfigFile config)
        {
            this.config = config;
            enabled = config.Bind("Display", "ApplyOnStartup", false, "Apply the confirmed display selection at startup with a 15-second confirmation. Independent of optimization presets.");
            width = config.Bind("Display", "Width", 1280, "Confirmed output/window width.");
            height = config.Bind("Display", "Height", 720, "Confirmed output/window height.");
            mode = config.Bind("Display", "Mode", DisplayMode.Windowed, "Windowed, Fullscreen or Borderless (when supported).");
        }

        public bool TryLoad(out DisplaySelection selection)
        {
            selection = new DisplaySelection(width.Value, height.Value, mode.Value);
            return enabled.Value;
        }

        public void Save(DisplaySelection selection)
        {
            bool oldEnabled = enabled.Value;
            int oldWidth = width.Value, oldHeight = height.Value;
            DisplayMode oldMode = mode.Value;
            bool autoSave = config.SaveOnConfigSet;
            try
            {
                config.SaveOnConfigSet = false;
                width.Value = selection.Width;
                height.Value = selection.Height;
                mode.Value = selection.Mode;
                enabled.Value = true;
                config.Save();
            }
            catch
            {
                width.Value = oldWidth; height.Value = oldHeight; mode.Value = oldMode; enabled.Value = oldEnabled;
                throw;
            }
            finally { config.SaveOnConfigSet = autoSave; }
        }

        public void Clear() { enabled.Value = false; config.Save(); }
    }
}
