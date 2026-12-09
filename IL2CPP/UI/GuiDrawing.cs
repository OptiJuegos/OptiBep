using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace OptiBep
{
    internal static class GuiDrawing
    {
        public static bool TextureDrawingUnavailable { get; private set; }

        public static bool TryDrawTexture(Rect rect, Texture2D texture)
        {
            if (TextureDrawingUnavailable)
                return false;

            try
            {
                DrawTexture(rect, texture);
                return true;
            }
            catch (NotSupportedException) { TextureDrawingUnavailable = true; }
            catch (MissingMethodException) { TextureDrawingUnavailable = true; }
            return false;
        }

        // The short DrawTexture overload can call an unstripping failure stub
        // several overloads deeper. Isolate it so missing methods are catchable too.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void DrawTexture(Rect rect, Texture2D texture)
        {
            GUI.DrawTexture(rect, texture);
        }
    }
}
