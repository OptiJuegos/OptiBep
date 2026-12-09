using UnityEngine;

namespace OptiBep
{
    internal static class GuiStyleSpacing
    {
        public static void Set(RectOffset offset, int left, int right, int top, int bottom)
        {
            // Use the offset owned by GUIStyle. Some games' generated interop
            // omits RectOffset constructors even though its setters are available.
            offset.left = left;
            offset.right = right;
            offset.top = top;
            offset.bottom = bottom;
        }
    }
}
