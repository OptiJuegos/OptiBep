using System;
using UnityEngine;
using GUILayout = OptiBep.CompatGUILayout;

namespace OptiBep
{
    public sealed class PresetsPage : IMenuPage
    {
        private string selectedId = string.Empty;
        private bool selectedIsCustom;
        private string presetName = "My Preset";
        private string presetDescription = string.Empty;
        private string status = "Select a preset or save the current settings.";
        private bool deleteArmed;

        public string Id { get { return "presets"; } }
        public string Label { get { return "PRESETS"; } }

        public void Draw(MenuContext c)
        {
            PresetDefinition selected;
            GUILayout.Label("BUILT-IN", c.Theme.Section);
            GUILayout.Label("Built-in presets are read-only. Apply one, tweak it, then save it as your own JSON preset.", c.Theme.SubtitleLeft);
            DrawBuiltIns(c);

            GuiLayout.VerticalSpace(10f);
            GUILayout.Label("CUSTOM JSON PRESETS", c.Theme.Section);
            DrawCustoms(c);

            GuiLayout.VerticalSpace(10f);
            GUILayout.Label("PRESET EDITOR", c.Theme.Section);
            GUILayout.Label("Name", c.Theme.Label);
            presetName = GUILayout.TextField("preset-name", presetName ?? string.Empty, c.Theme.TextField);
            if (presetName != null && presetName.Length > 64) presetName = presetName.Substring(0, 64);
            GUILayout.Label("Description", c.Theme.Label);
            presetDescription = GUILayout.TextArea("preset-description", presetDescription ?? string.Empty, c.Theme.TextArea);
            if (presetDescription != null && presetDescription.Length > 200) presetDescription = presetDescription.Substring(0, 200);

            using (GuiLayout.Horizontal())
            {
                if (GUILayout.Button("SAVE CURRENT AS NEW", c.Theme.Button))
                {
                    PresetDefinition saved;
                    if (c.Presets.SaveCurrentAsCustom(presetName, presetDescription, out saved))
                    {
                        if (saved != null)
                            Select(saved);
                        status = "Saved JSON preset in BepInEx/config/OptiBep/presets/.";
                        deleteArmed = false;
                    }
                    else
                    {
                        status = "Could not save preset. Enter a valid name and check the BepInEx log.";
                    }
                }

                selected = GetSelected(c);
                GUI.enabled = selected != null;
                if (GUILayout.Button("LOAD SELECTED", c.Theme.Button))
                {
                    if (c.Presets.ApplyPreset(selected))
                    {
                        c.MarkPresetApplied();
                        status = "Loaded preset: " + selected.name;
                    }
                }
                GUI.enabled = true;
            }

            using (GuiLayout.Horizontal())
            {
                selected = GetSelected(c);
                bool canOverwrite = selected != null && !selected.builtIn && selectedIsCustom;
                GUI.enabled = canOverwrite;
                if (GUILayout.Button("OVERWRITE SELECTED", c.Theme.Button))
                {
                    PresetDefinition saved;
                    if (c.Presets.OverwriteCustom(selected, presetName, presetDescription, out saved))
                    {
                        if (saved != null)
                            Select(saved);
                        status = "Preset overwritten.";
                        deleteArmed = false;
                    }
                }

                if (GUILayout.Button(deleteArmed ? "CONFIRM DELETE" : "DELETE SELECTED", deleteArmed ? c.Theme.DangerButton : c.Theme.Button))
                {
                    if (!deleteArmed)
                    {
                        deleteArmed = true;
                        status = "Press CONFIRM DELETE to remove the selected JSON preset.";
                    }
                    else if (c.Presets.DeleteCustom(selected))
                    {
                        selectedId = string.Empty;
                        selectedIsCustom = false;
                        deleteArmed = false;
                        status = "Custom preset deleted.";
                    }
                }
                GUI.enabled = true;
            }

            GuiLayout.VerticalSpace(8f);
            GUILayout.Label("DEFAULT.JSON", c.Theme.Section);
            using (GuiLayout.Horizontal())
            {
                if (GUILayout.Button("LOAD DEFAULT.JSON", c.Theme.Button))
                {
                    if (c.Presets.LoadDefault())
                    {
                        c.MarkPresetApplied();
                        status = "Loaded default.json.";
                    }
                }
                if (GUILayout.Button("SAVE CURRENT -> DEFAULT.JSON", c.Theme.Button))
                {
                    status = c.Presets.SaveCurrentAsDefault()
                        ? "Saved default.json."
                        : "Could not save default.json.";
                }
            }

            if (GUILayout.Button("RELOAD CUSTOM PRESETS", c.Theme.Button))
            {
                c.Presets.ReloadCustomPresets();
                status = "Custom preset list reloaded.";
            }

            GuiLayout.VerticalSpace(8f);
            GUILayout.Label(status, c.Theme.SubtitleLeft);
            GUILayout.Label("Folder: " + c.Presets.PresetsDirectory, c.Theme.SubtitleLeft);
        }

        private void DrawBuiltIns(MenuContext c)
        {
            for (int i = 0; i < c.Presets.BuiltIns.Count; i++)
            {
                PresetDefinition p = c.Presets.BuiltIns[i];
                string label = p.name;
                GUIStyle style = !selectedIsCustom && string.Equals(selectedId, p.id, StringComparison.OrdinalIgnoreCase)
                    ? c.Theme.NavButtonActive
                    : c.Theme.Button;
                if (GUILayout.Button(label, style))
                {
                    Select(p);
                    deleteArmed = false;
                }
                if (!string.IsNullOrEmpty(p.description))
                    GUILayout.Label(p.description, c.Theme.SubtitleLeft);
            }
        }

        private void DrawCustoms(MenuContext c)
        {
            if (c.Presets.CustomPresets.Count == 0)
            {
                GUILayout.Label("No custom presets yet.", c.Theme.SubtitleLeft);
                return;
            }

            for (int i = 0; i < c.Presets.CustomPresets.Count; i++)
            {
                PresetDefinition p = c.Presets.CustomPresets[i];
                string label = p.name;
                GUIStyle style = selectedIsCustom && string.Equals(selectedId, p.id, StringComparison.OrdinalIgnoreCase)
                    ? c.Theme.NavButtonActive
                    : c.Theme.Button;
                if (GUILayout.Button(label, style))
                {
                    Select(p);
                    deleteArmed = false;
                }
            }
        }

        private void Select(PresetDefinition p)
        {
            if (p == null)
                return;
            selectedId = p.id;
            selectedIsCustom = !p.builtIn;
            presetName = p.name;
            presetDescription = p.description;
            status = "Selected: " + p.name;
        }

        private PresetDefinition GetSelected(MenuContext c)
        {
            if (string.IsNullOrEmpty(selectedId))
                return null;
            return selectedIsCustom ? c.Presets.FindCustom(selectedId) : c.Presets.FindBuiltIn(selectedId);
        }
    }
}
