using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    public sealed class JsonPresetStore
    {
        private readonly ManualLogSource logger;
        private readonly string presetsDirectory;

        public string PresetsDirectory { get { return presetsDirectory; } }

        public JsonPresetStore(string rootDirectory, ManualLogSource logger)
        {
            this.logger = logger;
            presetsDirectory = Path.Combine(rootDirectory, "presets");
        }

        public void EnsureDirectory()
        {
            if (!Directory.Exists(presetsDirectory))
                Directory.CreateDirectory(presetsDirectory);
        }

        public List<PresetDefinition> LoadAll()
        {
            List<PresetDefinition> result = new List<PresetDefinition>();
            try
            {
                EnsureDirectory();
                string[] files = Directory.GetFiles(presetsDirectory, "*.json");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < files.Length; i++)
                {
                    PresetDefinition preset = LoadFile(files[i]);
                    if (preset != null)
                        result.Add(preset);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning("Could not enumerate OptiBep custom presets: " + ex.Message);
            }
            return result;
        }

        public PresetDefinition LoadFile(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    return null;

                string json = File.ReadAllText(path);
                PresetDefinition wrapped = JsonUtility.FromJson<PresetDefinition>(json);
                if (wrapped != null && wrapped.values != null)
                {
                    wrapped.schemaVersion = PresetManager.CurrentSchema;
                    wrapped.builtIn = false;
                    wrapped.sourcePath = path;
                    if (string.IsNullOrEmpty(wrapped.id))
                        wrapped.id = MakeId(Path.GetFileNameWithoutExtension(path));
                    if (string.IsNullOrEmpty(wrapped.name))
                        wrapped.name = Path.GetFileNameWithoutExtension(path);
                    return wrapped;
                }

                LegacyPresetData legacy = JsonUtility.FromJson<LegacyPresetData>(json);
                if (legacy == null)
                    return null;

                PresetDefinition converted = legacy.ToDefinition(MakeId(Path.GetFileNameWithoutExtension(path)));
                converted.sourcePath = path;
                return converted;
            }
            catch (Exception ex)
            {
                logger.LogWarning("Could not load preset '" + path + "': " + ex.Message);
                return null;
            }
        }

        public bool Save(PresetDefinition preset, bool overwrite, out string savedPath)
        {
            savedPath = null;
            if (preset == null || preset.values == null)
                return false;

            try
            {
                EnsureDirectory();
                string id = MakeId(string.IsNullOrEmpty(preset.id) ? preset.name : preset.id);
                if (string.IsNullOrEmpty(id))
                    id = "preset";

                string path = Path.Combine(presetsDirectory, id + ".json");
                if (!overwrite)
                {
                    int suffix = 2;
                    while (File.Exists(path))
                    {
                        path = Path.Combine(presetsDirectory, id + "-" + suffix + ".json");
                        suffix++;
                    }
                    if (!string.Equals(Path.GetFileNameWithoutExtension(path), id, StringComparison.OrdinalIgnoreCase))
                        preset.id = Path.GetFileNameWithoutExtension(path);
                }

                preset.schemaVersion = PresetManager.CurrentSchema;
                preset.builtIn = false;
                preset.id = MakeId(preset.id);
                if (string.IsNullOrEmpty(preset.createdUtc))
                    preset.createdUtc = DateTime.UtcNow.ToString("o");
                preset.modifiedUtc = DateTime.UtcNow.ToString("o");

                File.WriteAllText(path, JsonUtility.ToJson(preset, true));
                preset.sourcePath = path;
                savedPath = path;
                return true;
            }
            catch (Exception ex)
            {
                logger.LogError("Could not save custom preset: " + ex);
                return false;
            }
        }

        public bool SaveToExactPath(PresetDefinition preset, string path)
        {
            try
            {
                if (preset == null || preset.values == null || string.IsNullOrEmpty(path))
                    return false;

                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                    Directory.CreateDirectory(directory);

                preset.schemaVersion = PresetManager.CurrentSchema;
                preset.builtIn = false;
                if (string.IsNullOrEmpty(preset.createdUtc))
                    preset.createdUtc = DateTime.UtcNow.ToString("o");
                preset.modifiedUtc = DateTime.UtcNow.ToString("o");
                File.WriteAllText(path, JsonUtility.ToJson(preset, true));
                preset.sourcePath = path;
                return true;
            }
            catch (Exception ex)
            {
                logger.LogError("Could not save preset '" + path + "': " + ex);
                return false;
            }
        }

        public bool Delete(PresetDefinition preset)
        {
            try
            {
                if (preset == null || preset.builtIn || string.IsNullOrEmpty(preset.sourcePath))
                    return false;
                if (File.Exists(preset.sourcePath))
                    File.Delete(preset.sourcePath);
                return true;
            }
            catch (Exception ex)
            {
                logger.LogError("Could not delete preset: " + ex);
                return false;
            }
        }

        public static string MakeId(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "preset";

            char[] invalid = Path.GetInvalidFileNameChars();
            System.Text.StringBuilder b = new System.Text.StringBuilder(text.Length);
            bool dash = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool isInvalid = Array.IndexOf(invalid, c) >= 0;
                bool accepted = !isInvalid && (char.IsLetterOrDigit(c) || c == '_' || c == '-');
                if (accepted)
                {
                    b.Append(char.ToLowerInvariant(c));
                    dash = false;
                }
                else if (!dash && b.Length > 0)
                {
                    b.Append('-');
                    dash = true;
                }
            }

            string id = b.ToString().Trim('-');
            return string.IsNullOrEmpty(id) ? "preset" : id;
        }
    }
}
