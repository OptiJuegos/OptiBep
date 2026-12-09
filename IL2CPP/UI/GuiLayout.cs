using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace OptiBep
{
    internal static class GuiLayout
    {
        private static bool areaUnavailable;
        // Track manual GUI group origins independently of Unity's GUIClip.
        // Some games expose Event.mousePosition in screen coordinates even
        // while controls are drawn in a nested GUI.BeginGroup.
        private static readonly Stack<Vector2> clipOrigins = new Stack<Vector2>();
        private static readonly Stack<Rect> clipBounds = new Stack<Rect>();
        private static float clipX, clipY;
        public static bool UsesAreaFallback { get { return areaUnavailable; } }

        internal static Rect ToScreenRect(Rect rect)
        {
            return new Rect(rect.x + clipX, rect.y + clipY, rect.width, rect.height);
        }

        internal static bool MouseWithinClips(Vector2 point)
        {
            foreach (Rect rect in clipBounds)
            {
                if (point.x < rect.x || point.x >= rect.x + rect.width ||
                    point.y < rect.y || point.y >= rect.y + rect.height)
                    return false;
            }
            return true;
        }

        private static void PushClip(Rect rect)
        {
            clipBounds.Push(ToScreenRect(rect));
            clipOrigins.Push(new Vector2(clipX, clipY));
            clipX += rect.x;
            clipY += rect.y;
        }

        private static void PopClip()
        {
            clipBounds.Pop();
            Vector2 previous = clipOrigins.Pop();
            clipX = previous.x;
            clipY = previous.y;
        }

        // Reserve layout space directly: GUILayout.Space can be a throwing
        // unstripping stub even when the lower-level GetRect API is available.
        public static void VerticalSpace(float pixels)
        {
            if (CompatGUILayout.ManualMode) CompatGUILayout.Space(pixels, false);
            else GUILayoutUtility.GetRect(0f, pixels, GUIStyle.none);
        }

        public static void HorizontalSpace(float pixels)
        {
            if (CompatGUILayout.ManualMode) CompatGUILayout.Space(pixels, true);
            else GUILayoutUtility.GetRect(pixels, 0f, GUIStyle.none);
        }

        public static Scope Area(Rect rect, GUIStyle style)
        {
            if (!areaUnavailable && !CompatGUILayout.ManualMode)
            {
                try
                {
                    BeginNativeArea(rect, style);
                    return new Scope(Group.Area);
                }
                catch (MissingMethodException) { areaUnavailable = true; }
                catch (NotSupportedException) { areaUnavailable = true; }
            }

            // Some IL2CPP players expose BeginArea but its underlying
            // GUIContent overload is an unstripping failure stub. Preserve a
            // local clipped drawing origin and a balanced GUILayout group.
            if (style != null && !object.ReferenceEquals(style, GUIStyle.none))
                GUI.Box(rect, string.Empty, style);
            GUI.BeginGroup(rect);
            PushClip(rect);
            try
            {
                if (CompatGUILayout.ManualMode)
                {
                    CompatGUILayout.BeginArea(rect.width);
                    return new Scope(Group.ManualArea);
                }
                try { BeginFallbackVertical(); }
                catch (MissingMethodException)
                {
                    CompatGUILayout.Activate();
                    CompatGUILayout.BeginArea(rect.width);
                    return new Scope(Group.ManualArea);
                }
                catch (NotSupportedException)
                {
                    CompatGUILayout.Activate();
                    CompatGUILayout.BeginArea(rect.width);
                    return new Scope(Group.ManualArea);
                }
                return new Scope(Group.FallbackArea);
            }
            catch
            {
                try { GUI.EndGroup(); }
                finally { PopClip(); }
                throw;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void BeginNativeArea(Rect rect, GUIStyle style)
        {
            GUILayout.BeginArea(rect, style);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void BeginFallbackVertical()
        {
            GUILayout.BeginVertical(GUIStyle.none);
        }

        public static Scope Clip(Rect rect)
        {
            GUI.BeginGroup(rect);
            PushClip(rect);
            return new Scope(Group.Clip);
        }

        public static Scope Horizontal(params GUILayoutOption[] options)
        {
            if (CompatGUILayout.ManualMode)
            {
                CompatGUILayout.BeginHorizontal();
                return new Scope(Group.ManualHorizontal);
            }
            GUILayout.BeginHorizontal(options);
            return new Scope(Group.Horizontal);
        }

        public static Scope Vertical(params GUILayoutOption[] options)
        {
            if (CompatGUILayout.ManualMode)
            {
                CompatGUILayout.BeginVertical(GUIStyle.none);
                return new Scope(Group.ManualVertical);
            }
            GUILayout.BeginVertical(options);
            return new Scope(Group.Vertical);
        }

        public static Scope Vertical(GUIStyle style, params GUILayoutOption[] options)
        {
            if (CompatGUILayout.ManualMode)
            {
                CompatGUILayout.BeginVertical(style);
                return new Scope(Group.ManualVertical);
            }
            GUILayout.BeginVertical(style, options);
            return new Scope(Group.Vertical);
        }

        public static Scope ScrollView(ref Vector2 position, params GUILayoutOption[] options)
        {
            position = GUILayout.BeginScrollView(position, false, true, options);
            return new Scope(Group.Scroll);
        }

        internal enum Group { Area, FallbackArea, ManualArea, ManualHorizontal, ManualVertical, Horizontal, Vertical, Scroll, Clip }

        public struct Scope : IDisposable
        {
            private readonly Group group;
            internal Scope(Group group) { this.group = group; }

            public void Dispose()
            {
                switch (group)
                {
                    case Group.Area: GUILayout.EndArea(); break;
                    case Group.FallbackArea:
                        try { GUILayout.EndVertical(); }
                        finally
                        {
                            try { GUI.EndGroup(); }
                            finally { PopClip(); }
                        }
                        break;
                    case Group.ManualArea:
                        try { CompatGUILayout.EndArea(); }
                        finally
                        {
                            try { GUI.EndGroup(); }
                            finally { PopClip(); }
                        }
                        break;
                    case Group.ManualHorizontal: CompatGUILayout.EndHorizontal(); break;
                    case Group.ManualVertical: CompatGUILayout.EndVertical(); break;
                    case Group.Horizontal: GUILayout.EndHorizontal(); break;
                    case Group.Vertical: GUILayout.EndVertical(); break;
                    case Group.Scroll: GUILayout.EndScrollView(); break;
                    case Group.Clip:
                        try { GUI.EndGroup(); }
                        finally { PopClip(); }
                        break;
                }
            }
        }
    }
}
