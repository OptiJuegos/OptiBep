using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// Small startup hint rendered without allocating custom textures.
    /// It intentionally uses Texture2D.whiteTexture so startup remains safe
    /// on Unity versions where creating textures during BepInEx Awake can crash.
    /// </summary>
    public sealed class StartupToast
    {
        private readonly OptiSettings settings;
        private bool active;
        private float hideAt;
        private GUIStyle textStyle;

        public StartupToast(OptiSettings settings)
        {
            this.settings = settings;
        }

        public void Begin()
        {
            if (!settings.ShowStartupHint.Value)
                return;

            float seconds = Mathf.Clamp(settings.StartupHintSeconds.Value, 1f, 60f);
            hideAt = Time.realtimeSinceStartup + seconds;
            active = true;
        }

        public void Dismiss()
        {
            active = false;
        }

        public void OnGUI()
        {
            if (!active)
                return;

            if (Time.realtimeSinceStartup >= hideAt)
            {
                active = false;
                return;
            }

            bool oldEnabled = GUI.enabled;
            Color oldColor = GUI.color;
            Color oldBackground = GUI.backgroundColor;
            Color oldContent = GUI.contentColor;
            Matrix4x4 oldMatrix = GUI.matrix;
            int oldDepth = GUI.depth;

            try
            {
                GUI.enabled = true;
                GUI.color = Color.white;
                GUI.backgroundColor = Color.white;
                GUI.contentColor = Color.white;
                GUI.matrix = Matrix4x4.identity;
                GUI.depth = -20000;

                if (textStyle == null)
                {
                    textStyle = new GUIStyle();
                    textStyle.normal.textColor = Color.white;
                    textStyle.hover.textColor = Color.white;
                    textStyle.active.textColor = Color.white;
                    textStyle.focused.textColor = Color.white;
                    textStyle.fontSize = 16;
                    textStyle.fontStyle = FontStyle.Bold;
                    textStyle.alignment = TextAnchor.MiddleLeft;
                    GuiStyleSpacing.Set(textStyle.padding, 14, 14, 8, 8);
                }

                const float width = 300f;
                const float height = 48f;
                const float margin = 18f;
                const float border = 2f;

                Rect outer = new Rect(
                    margin,
                    Screen.height - height - margin,
                    width,
                    height);

                Rect inner = new Rect(
                    outer.x + border,
                    outer.y + border,
                    outer.width - border * 2f,
                    outer.height - border * 2f);

                // Bright outline + nearly opaque background for readability over any scene.
                if (!DrawRect(outer, ThemeColors.Accent) ||
                    !DrawRect(inner, ThemeColors.HintBackground))
                {
                    // Keep the hint readable when GUI.DrawTexture is stripped.
                    GUI.Box(outer, string.Empty, GUI.skin.box);
                }

                GUI.Label(inner, "Press F6 to open Opti Menu!", textStyle);
            }
            finally
            {
                GUI.enabled = oldEnabled;
                GUI.color = oldColor;
                GUI.backgroundColor = oldBackground;
                GUI.contentColor = oldContent;
                GUI.matrix = oldMatrix;
                GUI.depth = oldDepth;
            }
        }

        private static bool DrawRect(Rect rect, Color color)
        {
            Color old = GUI.color;
            try
            {
                GUI.color = color;
                return GuiDrawing.TryDrawTexture(rect, Texture2D.whiteTexture);
            }
            finally { GUI.color = old; }
        }
    }
}
