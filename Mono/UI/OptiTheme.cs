using UnityEngine;

namespace OptiBep
{
    public sealed class OptiTheme
    {
        public readonly GUIStyle Window;
        public readonly GUIStyle Title;
        public readonly GUIStyle Subtitle;
        public readonly GUIStyle SubtitleLeft;
        public readonly GUIStyle Section;
        public readonly GUIStyle Label;
        public readonly GUIStyle Button;
        public readonly GUIStyle ButtonOn;
        public readonly GUIStyle ButtonOff;
        public readonly GUIStyle DangerButton;
        public readonly GUIStyle NavButton;
        public readonly GUIStyle NavButtonActive;
        public readonly GUIStyle TextField;
        public readonly GUIStyle TextArea;
        public readonly GUIStyle Slider;
        public readonly GUIStyle SliderThumb;
        public readonly GUIStyle Sidebar;
        public readonly GUIStyle Content;

        private readonly Texture2D whiteTexture;
        private readonly Texture2D windowTexture;
        private readonly Texture2D buttonTexture;
        private readonly Texture2D buttonHoverTexture;
        private readonly Texture2D onTexture;
        private readonly Texture2D offTexture;
        private readonly Texture2D dangerTexture;
        private readonly Texture2D navTexture;
        private readonly Texture2D navActiveTexture;
        private readonly Texture2D fieldTexture;
        private readonly Texture2D sliderTexture;
        private readonly Texture2D sliderThumbTexture;
        private readonly Texture2D panelTexture;

        public OptiTheme()
        {
            whiteTexture = CreateTexture(new Color(1f, 1f, 1f, 1f));
            windowTexture = ThemeTextures.Create(ThemeColors.Window, 10, ThemeColors.Outline);
            panelTexture = ThemeTextures.Create(ThemeColors.Panel, 7, ThemeColors.Outline);
            buttonTexture = ThemeTextures.Create(ThemeColors.Button, 4, ThemeColors.Outline);
            buttonHoverTexture = ThemeTextures.Create(ThemeColors.Hover, 4, ThemeColors.Outline);
            onTexture = ThemeTextures.Create(ThemeColors.Accent, 4, ThemeColors.Outline);
            offTexture = ThemeTextures.Create(ThemeColors.Field, 4, ThemeColors.Outline);
            dangerTexture = ThemeTextures.Create(ThemeColors.Danger, 4, ThemeColors.Outline);
            navTexture = ThemeTextures.Create(ThemeColors.Panel, 4, ThemeColors.Outline);
            navActiveTexture = ThemeTextures.Create(ThemeColors.Accent, 4, ThemeColors.Outline);
            fieldTexture = ThemeTextures.Create(ThemeColors.Field, 5, ThemeColors.Outline);
            sliderTexture = ThemeTextures.CreateSliderTrack(ThemeColors.Field, ThemeColors.Outline);
            sliderThumbTexture = ThemeTextures.Create(ThemeColors.Accent, 5, ThemeColors.Outline);

            Window = new GUIStyle();
            Window.normal.background = windowTexture;
            Window.border = new RectOffset(11, 11, 11, 11);
            Window.padding = new RectOffset(12, 12, 12, 12);
            Sidebar = MakePanel(6);
            Content = MakePanel(8);

            Title = MakeLabel(ThemeColors.Text, 20, FontStyle.Bold, TextAnchor.MiddleLeft);
            Subtitle = MakeLabel(ThemeColors.Muted, 11, FontStyle.Normal, TextAnchor.MiddleLeft);
            SubtitleLeft = MakeLabel(ThemeColors.Muted, 12, FontStyle.Normal, TextAnchor.MiddleLeft);
            SubtitleLeft.wordWrap = true;
            Section = MakeLabel(ThemeColors.Highlight, 13, FontStyle.Bold, TextAnchor.MiddleLeft);
            Section.margin = new RectOffset(0, 0, 7, 5);

            Label = MakeLabel(ThemeColors.Text, 13, FontStyle.Normal, TextAnchor.MiddleLeft);
            Label.wordWrap = true;

            Button = MakeButton(buttonTexture);
            Button.hover.background = buttonHoverTexture;
            Button.active.background = buttonHoverTexture;

            ButtonOn = MakeButton(onTexture);
            ButtonOn.hover.background = buttonHoverTexture;
            ButtonOff = MakeButton(offTexture);
            ButtonOff.hover.background = buttonHoverTexture;
            DangerButton = MakeButton(dangerTexture);

            NavButton = MakeButton(navTexture);
            NavButton.hover.background = buttonHoverTexture;
            NavButton.fixedHeight = 28f;
            NavButton.fontSize = 12;
            NavButton.padding = new RectOffset(4, 4, 4, 4);
            NavButtonActive = MakeButton(navActiveTexture);
            NavButtonActive.fixedHeight = 28f;
            NavButtonActive.fontSize = 12;
            NavButtonActive.padding = new RectOffset(4, 4, 4, 4);

            TextField = MakeField(fieldTexture, false);
            TextArea = MakeField(fieldTexture, true);

            Slider = new GUIStyle();
            Slider.normal.background = sliderTexture;
            Slider.hover.background = sliderTexture;
            Slider.active.background = sliderTexture;
            Slider.focused.background = sliderTexture;
            // GUILayout reserves the track's height, not the thumb's height.
            // Keep the whole thumb inside that rectangle, centered on the rail.
            Slider.border = new RectOffset(3, 3, 11, 11);
            Slider.fixedHeight = 22f;
            Slider.padding = new RectOffset(0, 0, 2, 2);
            Slider.margin = new RectOffset(5, 5, 2, 2);

            SliderThumb = new GUIStyle();
            SliderThumb.normal.background = sliderThumbTexture;
            SliderThumb.hover.background = sliderThumbTexture;
            SliderThumb.active.background = sliderThumbTexture;
            SliderThumb.focused.background = sliderThumbTexture;
            SliderThumb.border = new RectOffset(5, 5, 5, 5);
            SliderThumb.fixedWidth = 12f;
            SliderThumb.fixedHeight = 18f;
        }

        public void DrawScreenDimmer()
        {
            Color old = GUI.color;
            GUI.color = ThemeColors.Dimmer;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), whiteTexture);
            GUI.color = old;
        }

        public void Dispose()
        {
            DestroyTexture(whiteTexture);
            DestroyTexture(windowTexture);
            DestroyTexture(buttonTexture);
            DestroyTexture(buttonHoverTexture);
            DestroyTexture(onTexture);
            DestroyTexture(offTexture);
            DestroyTexture(dangerTexture);
            DestroyTexture(navTexture);
            DestroyTexture(navActiveTexture);
            DestroyTexture(fieldTexture);
            DestroyTexture(sliderTexture);
            DestroyTexture(sliderThumbTexture);
            DestroyTexture(panelTexture);
        }

        private static GUIStyle MakeLabel(Color color, int size, FontStyle fontStyle, TextAnchor alignment)
        {
            GUIStyle style = new GUIStyle();
            style.normal.textColor = color;
            style.hover.textColor = color;
            style.active.textColor = color;
            style.focused.textColor = color;
            style.fontSize = size;
            style.fontStyle = fontStyle;
            style.alignment = alignment;
            return style;
        }

        private static GUIStyle MakeButton(Texture2D background)
        {
            GUIStyle style = new GUIStyle();
            style.normal.background = background;
            style.hover.background = background;
            style.active.background = background;
            style.focused.background = background;
            style.normal.textColor = Color.white;
            style.hover.textColor = Color.white;
            style.active.textColor = Color.white;
            style.focused.textColor = Color.white;
            style.fontSize = 13;
            style.alignment = TextAnchor.MiddleCenter;
            style.border = new RectOffset(5, 5, 5, 5);
            style.padding = new RectOffset(8, 8, 5, 5);
            style.margin = new RectOffset(2, 2, 2, 2);
            style.fixedHeight = 30f;
            return style;
        }

        private static GUIStyle MakeField(Texture2D background, bool wordWrap)
        {
            GUIStyle style = new GUIStyle();
            style.normal.background = background;
            style.hover.background = background;
            style.focused.background = background;
            style.active.background = background;
            style.normal.textColor = Color.white;
            style.hover.textColor = Color.white;
            style.focused.textColor = Color.white;
            style.active.textColor = Color.white;
            style.fontSize = 13;
            style.border = new RectOffset(6, 6, 6, 6);
            style.padding = new RectOffset(8, 8, 7, 7);
            style.margin = new RectOffset(2, 2, 3, 3);
            style.wordWrap = wordWrap;
            return style;
        }

        private GUIStyle MakePanel(int padding)
        {
            GUIStyle style = new GUIStyle();
            style.normal.background = panelTexture;
            style.border = new RectOffset(8, 8, 8, 8);
            style.padding = new RectOffset(padding, padding, padding, padding);
            style.margin = new RectOffset(0, 0, 0, 0);
            return style;
        }

        private static Texture2D CreateTexture(Color color)
        {
            Texture2D texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }

        private static void DestroyTexture(Texture2D texture)
        {
            if (texture != null)
                UnityEngine.Object.Destroy(texture);
        }
    }
}
