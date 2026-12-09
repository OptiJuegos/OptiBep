using System;
using System.Globalization;
using UnityEngine;

namespace OptiBep
{
    public sealed class FpsOverlay
    {
        private readonly OptiSettings settings;
        private readonly FrameRateSampler sampler = new FrameRateSampler();
        private GUIStyle style;
        private int displayedFps = -1;
        private string text = "-- FPS";
        private bool drawingUnavailable;

        public FpsOverlay(OptiSettings settings) { this.settings = settings; }

        public void Update(int frame, double realtime)
        {
            sampler.Update(frame, realtime);
            int fps = sampler.HasSample ? (int)Math.Round(sampler.FramesPerSecond) : -1;
            if (fps == displayedFps) return;
            displayedFps = fps;
            text = fps < 0 ? "-- FPS" : fps.ToString(CultureInfo.InvariantCulture) + " FPS";
        }

        public void OnGUI()
        {
            if (!settings.ShowFpsCounter.Value || drawingUnavailable || Event.current == null || Event.current.type != EventType.Repaint)
                return;
            Color oldColor = GUI.color;
            Color oldContent = GUI.contentColor;
            Matrix4x4 oldMatrix = GUI.matrix;
            bool oldEnabled = GUI.enabled;
            int oldDepth = GUI.depth;
            try
            {
                if (style == null)
                {
                    // Some IL2CPP interop assemblies omit the copy constructor.
                    style = new GUIStyle();
                    style.fontSize = 16;
                    style.fontStyle = FontStyle.Bold;
                    style.normal.textColor = Color.white;
                }
                GUI.matrix = Matrix4x4.identity;
                GUI.depth = -10001;
                GUI.enabled = true;
                GUI.contentColor = Color.white;
                float x = Math.Max(4f, Screen.width - 112f);
                GUI.color = new Color(0f, 0f, 0f, 0.9f);
                GUI.Label(new Rect(x + 1f, 9f, 108f, 26f), text, style);
                GUI.color = Color.white;
                GUI.Label(new Rect(x, 8f, 108f, 26f), text, style);
            }
            catch (MissingMethodException) { drawingUnavailable = true; }
            catch (NotSupportedException) { drawingUnavailable = true; }
            finally
            {
                GUI.color = oldColor;
                GUI.contentColor = oldContent;
                GUI.matrix = oldMatrix;
                GUI.enabled = oldEnabled;
                GUI.depth = oldDepth;
            }
        }
    }
}
