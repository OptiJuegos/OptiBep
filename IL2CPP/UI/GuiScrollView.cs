using System;
using System.Reflection;
using UnityEngine;

namespace OptiBep
{
    // Used only when the generated interop has missing/throwing scroll methods.
    // Separate GUILayout areas avoid partially opening a native scroll group.
    internal sealed class GuiScrollView
    {
        public static readonly bool NativeAvailable = CheckNativeSupport();
        private float offset;
        private float contentHeight;

        public void Draw(Rect viewport, GUIStyle buttonStyle, Action drawContents)
        {
            float maximum = Mathf.Max(0f, contentHeight - viewport.height);
            offset = Mathf.Clamp(offset, 0f, maximum);
            Event current = Event.current;
            if (current != null && current.type == EventType.ScrollWheel &&
                current.mousePosition.x >= viewport.x && current.mousePosition.x < viewport.x + viewport.width &&
                current.mousePosition.y >= viewport.y && current.mousePosition.y < viewport.y + viewport.height)
                offset = Mathf.Clamp(offset + current.delta.y * 24f, 0f, maximum);

            using (GuiLayout.Clip(viewport))
            {
                using (GuiLayout.Area(new Rect(0f, -offset, Mathf.Max(1f, viewport.width - 26f),
                    Mathf.Max(viewport.height, contentHeight)), GUIStyle.none))
                {
                    using (GuiLayout.Vertical())
                    {
                        drawContents();
                        // Reserve the marker on every event so layout and repaint
                        // consume the same entries. GetLastRect's internal GetLast
                        // can be stripped even when GetRect is available.
                        float bottomY = CompatGUILayout.ManualMode ? CompatGUILayout.ContentHeight :
                            GUILayoutUtility.GetRect(0f, 0f, GUIStyle.none).y;
                        if (current != null && current.type == EventType.Repaint)
                            contentHeight = Mathf.Max(0f, bottomY);
                    }
                }

                bool oldEnabled = GUI.enabled;
                try
                {
                    GUI.enabled = oldEnabled && offset > 0f;
                    if (CompatGUILayout.Button(new Rect(viewport.width - 24f, 0f, 24f, 24f), "^", buttonStyle))
                        offset = Mathf.Max(0f, offset - 96f);
                    GUI.enabled = oldEnabled && offset < maximum;
                    if (CompatGUILayout.Button(new Rect(viewport.width - 24f, viewport.height - 24f, 24f, 24f), "v", buttonStyle))
                        offset = Mathf.Min(maximum, offset + 96f);
                }
                finally { GUI.enabled = oldEnabled; }
            }
            // The menu consumes input after all areas have closed. Consuming a
            // wheel event here would change how later GUILayout groups unwind.
        }

        private static bool CheckNativeSupport()
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            return IsUsable(typeof(GUI).GetMethod("BeginScrollView", flags, null, new Type[] {
                typeof(Rect), typeof(Vector2), typeof(Rect), typeof(bool), typeof(bool),
                typeof(GUIStyle), typeof(GUIStyle), typeof(GUIStyle)
            }, null)) && IsUsable(typeof(GUI).GetMethod("EndScrollView", flags, null,
                new Type[] { typeof(bool) }, null));
        }

        private static bool IsUsable(MethodInfo method)
        {
            if (method == null) return false;
            try
            {
                MethodBody body = method.GetMethodBody();
                if (body == null) return true;
                byte[] code = body.GetILAsByteArray();
                int start = 0;
                while (start < code.Length && code[start] == 0) start++; // nop
                // Il2CppInterop's failure stub starts by loading this literal,
                // then immediately constructs and throws NotSupportedException.
                return !(start + 10 < code.Length && code[start] == 0x72 &&
                    code[start + 5] == 0x73 && code[start + 10] == 0x7a &&
                    method.Module.ResolveString(BitConverter.ToInt32(code, start + 1)) == "Method unstripping failed");
            }
            catch (NotSupportedException) { return true; }
            catch (InvalidOperationException) { return true; }
        }
    }
}
