using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Logging;

namespace OptiBep
{
    public sealed class PresetManager
    {
        public const int CurrentSchema = 6;

        private readonly ManualLogSource logger;
        private readonly PresetMapper mapper;
        private readonly JsonPresetStore store;
        private readonly List<PresetDefinition> builtIns;
        private List<PresetDefinition> customPresets;
        private readonly string rootDirectory;
        private readonly string defaultPresetPath;
        private string activePresetName = "Custom / current";
        private string activePresetId = string.Empty;

        public string DefaultPresetPath { get { return defaultPresetPath; } }
        public string PresetsDirectory { get { return store.PresetsDirectory; } }
        public IList<PresetDefinition> BuiltIns { get { return builtIns.AsReadOnly(); } }
        public IList<PresetDefinition> CustomPresets { get { return customPresets.AsReadOnly(); } }
        public string ActivePresetName { get { return activePresetName; } }
        public string ActivePresetId { get { return activePresetId; } }

        public PresetManager(OptiSettings settings, ManualLogSource logger)
        {
            this.logger = logger;
            rootDirectory = Path.Combine(Paths.ConfigPath, "OptiBep");
            defaultPresetPath = Path.Combine(rootDirectory, "default.json");
            mapper = new PresetMapper(settings);
            store = new JsonPresetStore(rootDirectory, logger);
            builtIns = BuiltInPresets.CreateAll();
            customPresets = new List<PresetDefinition>();
        }

        public void EnsureStorage()
        {
            try
            {
                if (!Directory.Exists(rootDirectory))
                    Directory.CreateDirectory(rootDirectory);
                store.EnsureDirectory();
                EnsureDefaultPreset();
                ReloadCustomPresets();
            }
            catch (Exception ex)
            {
                logger.LogWarning("Could not initialize OptiBep preset storage: " + ex.Message);
            }
        }

        public void EnsureDefaultPreset()
        {
            try
            {
                if (!Directory.Exists(rootDirectory))
                    Directory.CreateDirectory(rootDirectory);

                if (!File.Exists(defaultPresetPath))
                {
                    PresetDefinition low = FindBuiltIn("low-end");
                    PresetDefinition d = low == null ? CaptureCurrent("Default Low-End", "Legacy default preset.") : low.Copy();
                    d.id = "default";
                    d.name = "Default Low End";
                    d.description = "Default OptiBep preset. Values match the built-in Low End quick preset.";
                    d.builtIn = false;
                    store.SaveToExactPath(d, defaultPresetPath);
                    logger.LogInfo("Created OptiBep default preset: " + defaultPresetPath);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning("Could not create default.json: " + ex.Message);
            }
        }

        public bool LoadDefault()
        {
            EnsureDefaultPreset();
            PresetDefinition d = store.LoadFile(defaultPresetPath);
            if (d == null || d.values == null)
                return false;

            mapper.Apply(d.values);
            activePresetId = "default";
            activePresetName = d.name;
            Plugin.Instance.Config.Save();
            logger.LogInfo("Loaded OptiBep preset: " + defaultPresetPath);
            return true;
        }

        public bool SaveCurrentAsDefault()
        {
            PresetDefinition d = CaptureCurrent("Default", "Compatibility default preset saved from the current OptiBep settings.");
            d.id = "default";
            bool ok = store.SaveToExactPath(d, defaultPresetPath);
            if (ok)
                logger.LogInfo("Saved current settings to: " + defaultPresetPath);
            return ok;
        }

        public void ReloadCustomPresets()
        {
            customPresets = store.LoadAll();
        }

        public PresetDefinition CaptureCurrent(string name, string description)
        {
            PresetDefinition d = new PresetDefinition();
            d.schemaVersion = CurrentSchema;
            d.id = JsonPresetStore.MakeId(name);
            d.name = string.IsNullOrEmpty(name) ? "Custom" : name.Trim();
            d.description = description == null ? string.Empty : description.Trim();
            d.builtIn = false;
            d.createdUtc = DateTime.UtcNow.ToString("o");
            d.modifiedUtc = d.createdUtc;
            d.values = mapper.Capture();
            return d;
        }

        public bool SaveCurrentAsCustom(string name, string description, out PresetDefinition saved)
        {
            saved = null;
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(name.Trim()))
                return false;

            PresetDefinition d = CaptureCurrent(name, description);
            if (FindBuiltIn(d.id) != null)
                d.id = d.id + "-custom";
            string path;
            if (!store.Save(d, false, out path))
                return false;

            ReloadCustomPresets();
            saved = FindCustom(d.id);
            if (saved == null)
            {
                for (int i = 0; i < customPresets.Count; i++)
                {
                    if (string.Equals(customPresets[i].sourcePath, path, StringComparison.OrdinalIgnoreCase))
                    {
                        saved = customPresets[i];
                        break;
                    }
                }
            }
            if (saved != null)
            {
                activePresetId = saved.id;
                activePresetName = saved.name;
            }
            logger.LogInfo("Saved custom OptiBep preset: " + path);
            return true;
        }

        public bool OverwriteCustom(PresetDefinition selected, string name, string description, out PresetDefinition saved)
        {
            saved = null;
            if (selected == null || selected.builtIn || string.IsNullOrEmpty(selected.sourcePath))
                return false;

            PresetDefinition d = CaptureCurrent(
                string.IsNullOrEmpty(name) ? selected.name : name,
                description == null ? selected.description : description);
            d.id = selected.id;
            d.createdUtc = selected.createdUtc;
            d.sourcePath = selected.sourcePath;

            if (!store.SaveToExactPath(d, selected.sourcePath))
                return false;

            ReloadCustomPresets();
            saved = FindCustom(selected.id);
            activePresetId = selected.id;
            activePresetName = saved == null ? d.name : saved.name;
            return true;
        }

        public bool DeleteCustom(PresetDefinition selected)
        {
            if (selected == null || selected.builtIn)
                return false;

            if (!store.Delete(selected))
                return false;

            ReloadCustomPresets();
            if (string.Equals(activePresetId, selected.id, StringComparison.OrdinalIgnoreCase))
                MarkModified();
            return true;
        }

        public bool ApplyPreset(PresetDefinition preset)
        {
            if (preset == null || preset.values == null)
                return false;

            mapper.Apply(preset.values);
            activePresetId = preset.id;
            activePresetName = preset.name;
            Plugin.Instance.Config.Save();
            return true;
        }

        public bool ApplyBuiltIn(string id)
        {
            return ApplyPreset(FindBuiltIn(id));
        }

        public PresetDefinition FindBuiltIn(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            for (int i = 0; i < builtIns.Count; i++)
            {
                if (string.Equals(builtIns[i].id, id, StringComparison.OrdinalIgnoreCase))
                    return builtIns[i];
            }
            return null;
        }

        public PresetDefinition FindCustom(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            for (int i = 0; i < customPresets.Count; i++)
            {
                if (string.Equals(customPresets[i].id, id, StringComparison.OrdinalIgnoreCase))
                    return customPresets[i];
            }
            return null;
        }

        public void MarkModified()
        {
            activePresetId = string.Empty;
            activePresetName = "Custom / modified";
        }
    }
}
