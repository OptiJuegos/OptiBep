using System;
using UnityEngine;

namespace OptiBep.Tests
{
    public static class Il2CppThemeTests
    {
        public static void Run()
        {
            CheckTextureConstructorFallback();
            CheckStrippedBackground(new NotSupportedException("Method unstripping failed"));
            CheckStrippedBackground(new MissingMethodException("set_background"));
            GUIStyleState.BackgroundFailure = null;
            GUI.skin = new GUISkin();
            OptiTheme custom = new OptiTheme();
            Require(custom.Button.normal.background != GUI.skin.button.normal.background,
                "Supported games should retain the custom button background.");
            Require(custom.ButtonOn.normal.background != custom.ButtonOff.normal.background,
                "Supported games should retain distinct on/off backgrounds.");
            Require(custom.TextArea.fixedHeight == 58f,
                "Preset descriptions must size their text area without GUILayoutOption creation.");
            Texture2D ownedTexture = custom.Button.normal.background;
            foreach (Texture2D texture in new[] {
                ownedTexture, custom.ButtonOn.normal.background, custom.ButtonOff.normal.background,
                custom.Window.normal.background, custom.Sidebar.normal.background, custom.Content.normal.background,
                custom.TextField.normal.background, custom.Slider.normal.background, custom.SliderThumb.normal.background
            })
            {
                Require(texture.mipmapCount == 1 && !texture.UpdateMipmapsOnApply,
                    "UI textures must retain full resolution when global texture quality is reduced to Eighth.");
                Require(texture.wrapMode == TextureWrapMode.Clamp && texture.filterMode == FilterMode.Bilinear,
                    "UI edges must clamp without wrapping while retaining smooth corner sampling.");
            }
            Require(ownedTexture.GetPixel(0, 0).a < 0.05f &&
                ownedTexture.GetPixel(ownedTexture.width / 2, ownedTexture.height / 2).a > ownedTexture.GetPixel(0, 0).a,
                "Rounded controls must have transparent corners and a filled center, including translucent palettes.");
            Require(custom.Button.border.left > 0 && custom.Window.border.left > custom.Button.border.left,
                "Nine-slice borders must preserve the larger panel corners when resized.");
            custom.Dispose();
            Require(ownedTexture.Destroyed, "Dispose must release custom textures.");
            Require(!GUI.skin.button.normal.background.Destroyed, "Dispose must preserve skin textures.");
            CheckMissingCopyConstructor();
            Console.WriteLine("PASS: texture constructor fallback, custom theme and both stripped-background fallback cases.");
        }

        private static void CheckMissingCopyConstructor()
        {
            GUI.skin = new GUISkin();
            GUIStyle.CopyConstructorAttempts = 0;
            GUIStyle.CopyConstructorFailure = new MissingMethodException("GUIStyle(GUIStyle)");
            try
            {
                OptiTheme theme = new OptiTheme();
                Require(GUIStyle.CopyConstructorAttempts == 1,
                    "A stripped copy constructor should be tried only once.");
                Require(!theme.UsesNativeBackgrounds &&
                    theme.Window.normal.background != GUI.skin.box.normal.background &&
                    theme.Button.normal.background != GUI.skin.button.normal.background &&
                    theme.Slider.normal.background != GUI.skin.horizontalSlider.normal.background,
                    "Without the copy constructor, the custom theme must remain usable.");
                Require(GUI.skin.button.fontSize == 0 && GUI.skin.box.padding.left == 0,
                    "Fallback must not modify the game's shared skin.");
                theme.Dispose();
                Require(!GUI.skin.button.normal.background.Destroyed,
                    "Fallback must preserve the skin textures.");
            }
            finally { GUIStyle.CopyConstructorFailure = null; }
        }

        private static void CheckTextureConstructorFallback()
        {
            // A supported game must keep its original constructor path.
            GUI.skin = new GUISkin();
            Texture2D.ShortConstructorAttempts = Texture2D.ExplicitConstructorAttempts = 0;
            OptiTheme original = new OptiTheme();
            int normalExplicitAttempts = Texture2D.ExplicitConstructorAttempts;
            Require(Texture2D.ShortConstructorAttempts == 1,
                "The original texture constructor must remain the first choice.");
            original.Dispose();

            Texture2D.ShortConstructorAttempts = Texture2D.ExplicitConstructorAttempts = 0;
            Texture2D.ShortConstructorFailure = new MissingMethodException("Texture2D(int, int)");
            OptiTheme fallback = null;
            try
            {
                try { fallback = new OptiTheme(); }
                catch (Exception ex)
                { throw new Exception("FAIL: a missing short texture constructor must not prevent theme creation.", ex); }
                Require(Texture2D.ShortConstructorAttempts == 1 &&
                    Texture2D.ExplicitConstructorAttempts == normalExplicitAttempts + 1,
                    "Only the missing short constructor should be retried with an explicit format.");
                Require(!fallback.UsesNativeBackgrounds &&
                    fallback.Button.normal.background != GUI.skin.button.normal.background,
                    "The constructor fallback must preserve the custom theme.");
                fallback.DrawScreenDimmer();
                Texture2D dimmer = GUI.LastDrawnTexture;
                Require(dimmer != null && dimmer.width == 1 && dimmer.height == 1 &&
                    dimmer.GetPixel(0, 0).Equals(Color.white),
                    "The fallback texture must still provide a white pixel for the screen dimmer.");
                fallback.Dispose();
                fallback = null;
                Require(dimmer.Destroyed, "Dispose must release the fallback texture.");
            }
            finally
            {
                Texture2D.ShortConstructorFailure = null;
                if (fallback != null) fallback.Dispose();
            }

            Exception unexpected = new InvalidOperationException("unrelated texture failure");
            Texture2D.ShortConstructorFailure = unexpected;
            Texture2D.ExplicitConstructorAttempts = 0;
            try
            {
                Exception actual = null;
                try { new OptiTheme(); }
                catch (Exception ex) { actual = ex; }
                Require(object.ReferenceEquals(actual, unexpected) && Texture2D.ExplicitConstructorAttempts == 0,
                    "Unrelated constructor errors must propagate without activating the fallback.");
            }
            finally { Texture2D.ShortConstructorFailure = null; }
        }

        private static void CheckStrippedBackground(Exception failure)
        {
            GUI.skin = new GUISkin();
            GUIStyleState.BackgroundFailure = failure;
            GUIStyleState.BackgroundAttempts = 0;
            OptiTheme theme;
            try { theme = new OptiTheme(); }
            catch (Exception ex)
            { throw new Exception("FAIL: a stripped background setter must not prevent theme creation.", ex); }

            CheckBackground(theme.Window, GUI.skin.box);
            CheckBackground(theme.Button, GUI.skin.button);
            CheckBackground(theme.ButtonOn, GUI.skin.button);
            CheckBackground(theme.ButtonOff, GUI.skin.button);
            CheckBackground(theme.DangerButton, GUI.skin.button);
            CheckBackground(theme.NavButton, GUI.skin.button);
            CheckBackground(theme.NavButtonActive, GUI.skin.button);
            CheckBackground(theme.TextField, GUI.skin.textField);
            CheckBackground(theme.TextArea, GUI.skin.textArea);
            CheckBackground(theme.Slider, GUI.skin.horizontalSlider);
            CheckBackground(theme.SliderThumb, GUI.skin.horizontalSliderThumb);
            Require(!theme.ButtonOn.normal.textColor.Equals(theme.ButtonOff.normal.textColor),
                "On/off controls must remain visually distinct without custom backgrounds.");
            Require(GUIStyleState.BackgroundAttempts == 1,
                "The unavailable background API should only be attempted once per theme.");
            Require(GUI.skin.button.fontSize == 0 && GUI.skin.box.padding.left == 0,
                "Creating the theme must not mutate the game's shared skin.");
            theme.Dispose();
            Require(!GUI.skin.button.normal.background.Destroyed, "Fallback skin textures must survive disposal.");
        }

        private static void CheckBackground(GUIStyle actual, GUIStyle original)
        {
            Require(actual != original, "Theme styles must be private copies of the skin styles.");
            Require(actual.normal.background == original.normal.background &&
                actual.hover.background == original.hover.background &&
                actual.active.background == original.active.background &&
                actual.focused.background == original.focused.background,
                "Fallback controls must preserve the skin's backgrounds in every interaction state.");
        }

        private static void Require(bool value, string message)
        { if (!value) throw new Exception("FAIL: " + message); }
    }
}
