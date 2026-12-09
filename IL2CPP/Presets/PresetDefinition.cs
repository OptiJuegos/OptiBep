using System;
using System.Text.Json.Serialization;

namespace OptiBep
{
    [Serializable]
    public sealed class PresetDefinition
    {
        public int schemaVersion = PresetManager.CurrentSchema;
        public string id = "custom";
        public string name = "Custom";
        public string description = string.Empty;
        public bool builtIn = false;
        public string createdUtc = string.Empty;
        public string modifiedUtc = string.Empty;
        public PresetValues values;

        [NonSerialized]
        [JsonIgnore]
        public string sourcePath;

        public PresetDefinition Copy()
        {
            PresetDefinition result = new PresetDefinition();
            result.schemaVersion = schemaVersion;
            result.id = id;
            result.name = name;
            result.description = description;
            result.builtIn = builtIn;
            result.createdUtc = createdUtc;
            result.modifiedUtc = modifiedUtc;
            result.values = values == null ? null : values.Copy();
            result.sourcePath = sourcePath;
            return result;
        }
    }
}
