using System;
using System.Runtime.CompilerServices;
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

        public bool UsesNativeBackgrounds { get; private set; }
        private static bool copyConstructorUnavailable;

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

            Window = CopySkinStyle(GUI.skin.box);
            SetBackground(Window.normal, windowTexture);
            GuiStyleSpacing.Set(Window.border, 11, 11, 11, 11);
            GuiStyleSpacing.Set(Window.padding, 12, 12, 12, 12);
            Sidebar = MakePanel(6);
            Content = MakePanel(8);

            Title = MakeLabel(ThemeColors.Text, 20, FontStyle.Bold, TextAnchor.MiddleLeft);
            Subtitle = MakeLabel(ThemeColors.Muted, 11, FontStyle.Normal, TextAnchor.MiddleLeft);
            SubtitleLeft = MakeLabel(ThemeColors.Muted, 12, FontStyle.Normal, TextAnchor.MiddleLeft);
            SubtitleLeft.wordWrap = true;
            Section = MakeLabel(ThemeColors.Highlight, 13, FontStyle.Bold, TextAnchor.MiddleLeft);
            GuiStyleSpacing.Set(Section.margin, 0, 0, 7, 5);

            Label = MakeLabel(ThemeColors.Text, 13, FontStyle.Normal, TextAnchor.MiddleLeft);
            Label.wordWrap = true;

            Button = MakeButton(buttonTexture);
            SetBackground(Button.hover, buttonHoverTexture);
            SetBackground(Button.active, buttonHoverTexture);

            ButtonOn = MakeButton(onTexture);
            SetBackground(ButtonOn.hover, buttonHoverTexture);
            ButtonOff = MakeButton(offTexture);
            SetBackground(ButtonOff.hover, buttonHoverTexture);
            DangerButton = MakeButton(dangerTexture);

            NavButton = MakeButton(navTexture);
            SetBackground(NavButton.hover, buttonHoverTexture);
            NavButton.fixedHeight = 28f;
            NavButton.fontSize = 12;
            GuiStyleSpacing.Set(NavButton.padding, 4, 4, 4, 4);
            NavButtonActive = MakeButton(navActiveTexture);
            NavButtonActive.fixedHeight = 28f;
            NavButtonActive.fontSize = 12;
            GuiStyleSpacing.Set(NavButtonActive.padding, 4, 4, 4, 4);

            TextField = MakeField(fieldTexture, false);
            TextArea = MakeField(fieldTexture, true);
            TextArea.fixedHeight = 58f;

            Slider = CopySkinStyle(GUI.skin.horizontalSlider);
            SetBackground(Slider.normal, sliderTexture);
            SetBackground(Slider.hover, sliderTexture);
            SetBackground(Slider.active, sliderTexture);
            SetBackground(Slider.focused, sliderTexture);
            // GUILayout reserves the track's height, not the thumb's height.
            // Reset inherited skin offsets so visuals and input stay aligned.
            GuiStyleSpacing.Set(Slider.border, 3, 3, 11, 11);
            Slider.fixedHeight = 22f;
            Slider.fixedWidth = 0f;
            GuiStyleSpacing.Set(Slider.padding, 0, 0, 2, 2);
            GuiStyleSpacing.Set(Slider.margin, 5, 5, 2, 2);

            SliderThumb = CopySkinStyle(GUI.skin.horizontalSliderThumb);
            SetBackground(SliderThumb.normal, sliderThumbTexture);
            SetBackground(SliderThumb.hover, sliderThumbTexture);
            SetBackground(SliderThumb.active, sliderThumbTexture);
            SetBackground(SliderThumb.focused, sliderThumbTexture);
            GuiStyleSpacing.Set(SliderThumb.border, 5, 5, 5, 5);
            GuiStyleSpacing.Set(SliderThumb.margin, 0, 0, 0, 0);
            SliderThumb.fixedWidth = 12f;
            SliderThumb.fixedHeight = 18f;

            if (UsesNativeBackgrounds)
            {
                SetTextColor(ButtonOn, ThemeColors.Highlight);
                SetTextColor(ButtonOff, new Color(1f, 0.55f, 0.55f, 1f));
                SetTextColor(DangerButton, new Color(1f, 0.55f, 0.55f, 1f));
                SetTextColor(NavButtonActive, ThemeColors.Highlight);
                NavButtonActive.fontStyle = FontStyle.Bold;
            }
        }

        public void DrawScreenDimmer()
        {
            Color old = GUI.color;
            try
            {
                GUI.color = ThemeColors.Dimmer;
                GuiDrawing.TryDrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), whiteTexture);
            }
            finally { GUI.color = old; }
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

        private GUIStyle MakeButton(Texture2D background)
        {
            GUIStyle style = CopySkinStyle(GUI.skin.button);
            SetBackground(style.normal, background);
            SetBackground(style.hover, background);
            SetBackground(style.active, background);
            SetBackground(style.focused, background);
            style.normal.textColor = Color.white;
            style.hover.textColor = Color.white;
            style.active.textColor = Color.white;
            style.focused.textColor = Color.white;
            style.fontSize = 13;
            style.alignment = TextAnchor.MiddleCenter;
            GuiStyleSpacing.Set(style.border, 5, 5, 5, 5);
            GuiStyleSpacing.Set(style.padding, 8, 8, 5, 5);
            GuiStyleSpacing.Set(style.margin, 2, 2, 2, 2);
            style.fixedHeight = 30f;
            return style;
        }

        private GUIStyle MakeField(Texture2D background, bool wordWrap)
        {
            GUIStyle style = CopySkinStyle(wordWrap ? GUI.skin.textArea : GUI.skin.textField);
            SetBackground(style.normal, background);
            SetBackground(style.hover, background);
            SetBackground(style.focused, background);
            SetBackground(style.active, background);
            style.normal.textColor = Color.white;
            style.hover.textColor = Color.white;
            style.focused.textColor = Color.white;
            style.active.textColor = Color.white;
            style.fontSize = 13;
            GuiStyleSpacing.Set(style.border, 6, 6, 6, 6);
            GuiStyleSpacing.Set(style.padding, 8, 8, 7, 7);
            GuiStyleSpacing.Set(style.margin, 2, 2, 3, 3);
            style.wordWrap = wordWrap;
            return style;
        }

        private GUIStyle MakePanel(int padding)
        {
            GUIStyle style = CopySkinStyle(GUI.skin.box);
            SetBackground(style.normal, panelTexture);
            GuiStyleSpacing.Set(style.border, 8, 8, 8, 8);
            GuiStyleSpacing.Set(style.padding, padding, padding, padding, padding);
            GuiStyleSpacing.Set(style.margin, 0, 0, 0, 0);
            return style;
        }

        private void SetBackground(GUIStyleState state, Texture2D background)
        {
            if (UsesNativeBackgrounds)
                return;

            try { ApplyBackground(state, background); }
            catch (NotSupportedException) { UsesNativeBackgrounds = true; }
            catch (MissingMethodException) { UsesNativeBackgrounds = true; }
        }

        private static GUIStyle CopySkinStyle(GUIStyle original)
        {
            if (!copyConstructorUnavailable)
            {
                try { return CopyStyle(original); }
                catch (MissingMethodException) { copyConstructorUnavailable = true; }
                catch (NotSupportedException) { copyConstructorUnavailable = true; }
            }
            // Keep the style private to avoid modifying the game's shared GUISkin.
            return new GUIStyle();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static GUIStyle CopyStyle(GUIStyle original)
        {
            return new GUIStyle(original);
        }

        // Keep the optional interop reference out of the caller's JIT body so
        // a missing setter can be caught as well as an unstripping failure.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ApplyBackground(GUIStyleState state, Texture2D background)
        {
            state.background = background;
        }

        private static void SetTextColor(GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            style.hover.textColor = color;
            style.active.textColor = color;
            style.focused.textColor = color;
        }

        private static Texture2D CreateTexture(Color color)
        {
            Texture2D texture;
            try { texture = CreateDefaultTexture(); }
            catch (MissingMethodException) { texture = CreateExplicitTexture(); }
            texture.SetPixel(0, 0, color);
            texture.Apply();
            texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }

        // Resolve each optional constructor in its own JIT body. A game that
        // supports the original overload never needs to resolve the fallback.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Texture2D CreateDefaultTexture()
        {
            return new Texture2D(1, 1);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Texture2D CreateExplicitTexture()
        {
            return new Texture2D(1, 1, TextureFormat.RGBA32, false);
        }

        private static void DestroyTexture(Texture2D texture)
        {
            if (texture != null)
                UnityEngine.Object.Destroy(texture);
        }
    }
}
