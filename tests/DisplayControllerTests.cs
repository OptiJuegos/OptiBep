using System;
using OptiBep;

namespace OptiBep.Tests
{
    public static class DisplayControllerTests
    {
        private sealed class Backend : IDisplayBackend
        {
            public DisplaySelection Value = new DisplaySelection(1920, 1080, DisplayMode.Windowed);
            public bool FailNext;
            public DisplaySelection Current { get { return Value; } }
            public bool SupportsBorderless { get { return true; } }
            public DisplaySize[] SupportedSizes { get { return new[] { new DisplaySize(1536, 864), new DisplaySize(1920, 1080) }; } }
            public void Apply(DisplaySelection value)
            {
                Value = value;
                if (FailNext) { FailNext = false; throw new Exception("Display driver rejected change"); }
            }
        }

        private sealed class Preferences : IDisplayPreferences
        {
            public bool HasValue;
            public bool FailSave;
            public DisplaySelection Value;
            public bool TryLoad(out DisplaySelection value) { value = Value; return HasValue; }
            public void Save(DisplaySelection value)
            {
                if (FailSave) throw new Exception("Config write failed");
                Value = value; HasValue = true;
            }
            public void Clear() { HasValue = false; }
        }

        // Unity applies Screen.SetResolution at the end of the frame.
        private sealed class DeferredBackend : IDisplayBackend
        {
            public DisplaySelection Value = new DisplaySelection(1920, 1080, DisplayMode.Windowed);
            private DisplaySelection queued;
            public DisplaySelection Current { get { return Value; } }
            public bool SupportsBorderless { get { return true; } }
            public DisplaySize[] SupportedSizes { get { return new DisplaySize[0]; } }
            public void Apply(DisplaySelection selection) { queued = selection; }
            public void EndFrame() { Value = queued; }
        }

        private static void Check(bool condition, string message)
        { if (!condition) throw new Exception(message); }

        public static void Run()
        {
            var backend = new Backend();
            var preferences = new Preferences();
            var controller = new DisplayController(backend, preferences);
            controller.Initialize(0);
            Check(!controller.AwaitingConfirmation && !preferences.HasValue, "Fresh install must preserve the game's display");
            Check(controller.Preview(new DisplaySelection(512, 384, DisplayMode.Windowed), 1), "Low resolution must be selectable");
            Check(backend.Current.Width == 512 && !preferences.HasValue, "Preview must apply without persisting");
            Check(!controller.Confirm(1.1), "Do not save before Unity finishes its frame");
            controller.Tick(16);
            Check(!controller.AwaitingConfirmation && backend.Current.Width == 1920, "Timeout must restore the previous resolution independently of the menu");
            Check(!controller.Confirm(17) && !preferences.HasValue, "Expired previews cannot be saved");

            controller.Preview(new DisplaySelection(1152, 648, DisplayMode.Fullscreen), 20);
            // Unity may choose the nearest supported size. Save what was actually applied.
            backend.Value = new DisplaySelection(1280, 720, DisplayMode.Fullscreen);
            Check(controller.Confirm(21), "A settled preview should confirm");
            Check(preferences.Value.Width == 1280 && preferences.Value.Mode == DisplayMode.Fullscreen, "Persist the actual display, including mode");
            controller.Tick(100);
            Check(backend.Current.Width == 1280, "Confirmed settings must not time out");

            controller.Preview(new DisplaySelection(800, 600, DisplayMode.Borderless), 110);
            Check(!controller.Preview(new DisplaySelection(640, 480, DisplayMode.Windowed), 111), "Do not replace the rollback snapshot during a pending preview");
            controller.Cancel();
            Check(backend.Current.Width == 1280 && backend.Current.Mode == DisplayMode.Fullscreen, "Cancel/unload must restore resolution and mode");
            Check(preferences.Value.Width == 1280, "Rejected changes must preserve the last saved selection");

            backend.FailNext = true;
            Check(!controller.Preview(new DisplaySelection(1024, 768, DisplayMode.Fullscreen), 120), "Report failed display changes");
            Check(backend.Current.Width == 1280 && !controller.AwaitingConfirmation, "Restore even when a failing driver already changed the display");
            Check(!controller.Preview(new DisplaySelection(-1, 0, DisplayMode.Windowed), 125), "Reject malformed sizes");

            controller.Preview(new DisplaySelection(960, 540, DisplayMode.Windowed), 130);
            preferences.FailSave = true;
            Check(!controller.Confirm(131) && controller.AwaitingConfirmation, "Config failure must retain the rollback deadline");
            controller.Tick(145);
            Check(backend.Current.Width == 1280, "Config failure must still revert on timeout");
            preferences.FailSave = false;

            var startup = new DisplayController(backend, preferences);
            startup.Initialize(200);
            Check(startup.AwaitingConfirmation && !preferences.HasValue, "Saved startup selection needs confirmation before enabling future auto-apply");
            startup.Tick(215);
            Check(!startup.AwaitingConfirmation && !preferences.HasValue, "Failed startup selection must not trap subsequent launches");

            DisplaySize[] sizes = DisplayCatalog.GetSizes(backend);
            bool has512 = false, has648 = false, hasMonitor = false, has1280x960 = false;
            for (int i = 0; i < sizes.Length; i++)
            {
                has512 |= sizes[i].Width == 512 && sizes[i].Height == 384;
                has648 |= sizes[i].Width == 1152 && sizes[i].Height == 648;
                hasMonitor |= sizes[i].Width == 1536 && sizes[i].Height == 864;
                has1280x960 |= sizes[i].Width == 1280 && sizes[i].Height == 960;
                for (int j = 0; j < i; j++)
                    Check(sizes[j].Width != sizes[i].Width || sizes[j].Height != sizes[i].Height, "Deduplicate monitor and preset resolutions");
            }
            Check(has512 && has648 && hasMonitor && has1280x960, "Catalog must combine low presets, requested aspect ratios and monitor modes");
            var deferred = new DeferredBackend();
            var delayedController = new DisplayController(deferred, new Preferences());
            delayedController.Initialize(0);
            delayedController.Preview(new DisplaySelection(512, 384, DisplayMode.Windowed), 1);
            deferred.EndFrame();
            delayedController.Tick(16);
            Check(!delayedController.Preview(new DisplaySelection(1152, 648, DisplayMode.Windowed), 16),
                "A queued rollback must settle before capturing another preview's baseline");
            deferred.EndFrame();
            Check(delayedController.Preview(new DisplaySelection(1152, 648, DisplayMode.Windowed), 17), "A new preview is allowed after rollback settles");
            deferred.EndFrame();
            delayedController.Cancel();
            deferred.EndFrame();
            Check(deferred.Current.Width == 1920, "A second rollback must restore the original safe display");
            Console.WriteLine("PASS: display preview, timeout, persistence, failure recovery, startup and resolution catalog.");
        }
    }
}
