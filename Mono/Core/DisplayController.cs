using System;
using System.Collections.Generic;

namespace OptiBep
{
    public enum DisplayMode { Windowed, Fullscreen, Borderless }

    public struct DisplaySize
    {
        public readonly int Width, Height;
        public DisplaySize(int width, int height) { Width = width; Height = height; }
        public bool IsValid { get { return Width >= 320 && Height >= 200 && Width <= 16384 && Height <= 16384; } }
        public override string ToString() { return Width + " x " + Height; }
    }

    public struct DisplaySelection
    {
        public readonly int Width, Height;
        public readonly DisplayMode Mode;
        public DisplaySelection(int width, int height, DisplayMode mode) { Width = width; Height = height; Mode = mode; }
        public bool IsValid { get { return new DisplaySize(Width, Height).IsValid && Mode >= DisplayMode.Windowed && Mode <= DisplayMode.Borderless; } }
    }

    public interface IDisplayBackend
    {
        DisplaySelection Current { get; }
        bool SupportsBorderless { get; }
        DisplaySize[] SupportedSizes { get; }
        void Apply(DisplaySelection selection);
    }

    public interface IDisplayPreferences
    {
        bool TryLoad(out DisplaySelection selection);
        void Save(DisplaySelection selection);
        void Clear();
    }

    // The deadline is driven by runtime Update, independently of menu visibility,
    // Unity timeScale and the optimization master switch.
    public sealed class DisplayController
    {
        private readonly IDisplayBackend backend;
        private readonly IDisplayPreferences preferences;
        private DisplaySelection original;
        private double startedAt;
        private double lastNow, restoreRequestedAt;
        private bool restoring;
        public bool Initialized { get; private set; }
        public bool AwaitingConfirmation { get; private set; }
        public string Status { get; private set; }
        public IDisplayBackend Backend { get { return backend; } }

        public DisplayController(IDisplayBackend backend, IDisplayPreferences preferences)
        {
            this.backend = backend;
            this.preferences = preferences;
            Status = string.Empty;
        }

        public void Initialize(double now)
        {
            if (Initialized) return;
            Initialized = true;
            try
            {
                DisplaySelection saved;
                if (preferences.TryLoad(out saved))
                {
                    // A crash or unsupported mode at startup must not trap later launches.
                    preferences.Clear();
                    Preview(saved, now);
                }
            }
            catch (Exception ex) { Status = "Could not load display settings: " + ex.Message; }
        }

        public bool Preview(DisplaySelection selection, double now)
        {
            Tick(now);
            if (AwaitingConfirmation) return false;
            if (restoring) { Status = "Waiting for the previous display to finish restoring."; return false; }
            if (!selection.IsValid) { Status = "Invalid resolution or display mode."; return false; }
            try
            {
                if (selection.Mode == DisplayMode.Borderless && !backend.SupportsBorderless)
                { Status = "Borderless is unavailable in this Unity version."; return false; }
                original = backend.Current;
                if (!original.IsValid) { Status = "Could not capture the current display."; return false; }
                startedAt = now;
                AwaitingConfirmation = true;
                backend.Apply(selection);
                Status = "Confirm the display change within 15 seconds.";
                return true;
            }
            catch (Exception ex)
            {
                Cancel();
                Status = "Could not apply display settings: " + ex.Message;
                return false;
            }
        }

        public int SecondsRemaining(double now)
        { return AwaitingConfirmation ? Math.Max(0, (int)Math.Ceiling(15 - (now - startedAt))) : 0; }

        public void Tick(double now)
        {
            lastNow = now;
            if (AwaitingConfirmation && now - startedAt >= 15) Cancel();
            if (restoring && now > restoreRequestedAt)
            {
                try
                {
                    DisplaySelection current = backend.Current;
                    if (current.Width == original.Width && current.Height == original.Height && current.Mode == original.Mode)
                        restoring = false;
                }
                catch { /* Preserve the safe snapshot while Unity finishes restoring. */ }
            }
        }

        public bool Confirm(double now)
        {
            Tick(now);
            if (!AwaitingConfirmation || now - startedAt < 0.5) return false;
            try
            {
                DisplaySelection actual = backend.Current;
                if (!actual.IsValid) return false;
                preferences.Save(actual);
                AwaitingConfirmation = false;
                Status = "Display settings saved.";
                return true;
            }
            catch (Exception ex)
            {
                Status = "Could not save display settings: " + ex.Message;
                return false;
            }
        }

        public void Cancel()
        {
            if (!AwaitingConfirmation) return;
            AwaitingConfirmation = false;
            restoring = true;
            restoreRequestedAt = lastNow;
            try
            {
                backend.Apply(original);
                Status = "Previous display restored.";
            }
            catch (Exception ex) { restoring = false; Status = "Could not restore the previous display: " + ex.Message; }
        }
    }

    public static class DisplayCatalog
    {
        public static DisplaySize[] GetSizes(IDisplayBackend backend)
        {
            int[,] common = {
                {320,240}, {426,240}, {480,270}, {512,288}, {512,384},
                {640,360}, {640,400}, {640,480}, {720,480}, {720,576},
                {800,450}, {800,500}, {800,600}, {854,480}, {960,540}, {960,600},
                {1024,576}, {1024,640}, {1024,768}, {1152,648}, {1152,720}, {1152,864},
                {1280,720}, {1280,768}, {1280,800}, {1280,960}, {1280,1024},
                {1360,768}, {1366,768}, {1400,1050}, {1440,810}, {1440,900},
                {1600,900}, {1600,1000}, {1600,1200}, {1680,1050},
                {1920,1080}, {1920,1200}, {1920,1440}, {2048,1152}, {2048,1536},
                {2560,1080}, {2560,1440}, {2560,1600}, {3440,1440}, {3840,2160}
            };
            var sizes = new List<DisplaySize>();
            for (int i = 0; i < common.GetLength(0); i++) Add(sizes, new DisplaySize(common[i, 0], common[i, 1]));
            try
            {
                DisplaySelection current = backend.Current;
                Add(sizes, new DisplaySize(current.Width, current.Height));
                foreach (DisplaySize size in backend.SupportedSizes) Add(sizes, size);
            }
            catch { /* Keep the common modes if the game has a stripped enumeration API. */ }
            sizes.Sort(delegate(DisplaySize a, DisplaySize b) {
                int area = (a.Width * a.Height).CompareTo(b.Width * b.Height);
                return area != 0 ? area : a.Width.CompareTo(b.Width);
            });
            return sizes.ToArray();
        }

        private static void Add(List<DisplaySize> sizes, DisplaySize size)
        {
            if (!size.IsValid) return;
            foreach (DisplaySize existing in sizes)
                if (existing.Width == size.Width && existing.Height == size.Height) return;
            sizes.Add(size);
        }
    }
}
