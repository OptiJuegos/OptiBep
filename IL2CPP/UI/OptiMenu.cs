using BepInEx.Logging;
using UnityEngine;
using GUILayout = OptiBep.CompatGUILayout;

namespace OptiBep
{
    /// <summary>
    /// IL2CPP IMGUI menu. Uses BeginArea instead of GUI.Window so phase-1 does not depend on
    /// IL2CPP delegate conversion for GUI.WindowFunction. The panel stays centered.
    /// </summary>
    public sealed class OptiMenu
    {
        private readonly OptiSettings settings;
        private readonly HardcoreOptimizer optimizer;
        private readonly MenuInputGuard inputGuard;
        private readonly PresetManager presetManager;
        private readonly ManualLogSource logger;
        private readonly IMenuPage[] pages;
        private readonly Vector2[] pageScroll;
        private readonly GuiScrollView navigationFallback = new GuiScrollView();
        private readonly GuiScrollView[] pageFallback;
        private NativeMenuMouse nativeMouse;
        private NativeMenuKeyboard nativeKeyboard;

        private OptiTheme theme;
        private MenuContext context;
        private bool open;
        private bool awaitingLayout;
        private int activePageIndex;
        private Rect windowRect;
        private Vector2 navigationScroll;
        private bool scrollFallbackReported;
        private bool areaFallbackReported;
        private bool manualLayoutReported;
        private bool nativeMouseReported;

        public bool IsOpen { get { return open; } }

        public OptiMenu(OptiSettings settings, HardcoreOptimizer optimizer, MenuInputGuard inputGuard,
            PresetManager presetManager, ManualLogSource logger)
        {
            this.settings = settings;
            this.optimizer = optimizer;
            this.inputGuard = inputGuard;
            this.presetManager = presetManager;
            this.logger = logger;

            pages = new IMenuPage[]
            {
                new HomePage(), new GraphicsPage(), new WorldPage(), new EffectsPage(),
                new Effects2DPage(), new CpuPage(), new AdvancedPage(), new PresetsPage()
            };
            pageScroll = new Vector2[pages.Length];
            pageFallback = new GuiScrollView[pages.Length];
            for (int i = 0; i < pageFallback.Length; i++) pageFallback[i] = new GuiScrollView();
            nativeMouse = new NativeMenuMouse();
            nativeKeyboard = new NativeMenuKeyboard();
            windowRect = new Rect(0f, 0f, 800f, 720f);
        }

        internal void PollNativeMouse()
        {
            if (open)
            {
                nativeMouse.Poll();
                nativeKeyboard.Poll(CompatGUILayout.TextFocused);
            }
        }

        internal void SetNativeMouse(NativeMenuMouse mouse)
        {
            nativeMouse = mouse;
        }
        internal void SetNativeKeyboard(NativeMenuKeyboard keyboard)
        {
            nativeKeyboard = keyboard;
        }

        public void Toggle()
        {
            open = !open;
            if (open)
            {
                awaitingLayout = true;
                nativeMouse.Reset();
                nativeKeyboard.Reset();
                CompatGUILayout.ClearTextFocus();
                ResizeAndCenter();
                inputGuard.Capture();
                presetManager.ReloadCustomPresets();
            }
            else
            {
                nativeMouse.Reset();
                nativeKeyboard.Reset();
                CompatGUILayout.ClearTextFocus();
                inputGuard.Release();
                if (Plugin.Instance != null) Plugin.Instance.Config.Save();
            }
        }

        public void OnGUI()
        {
            if (!open) return;

            // A hotkey can open the menu during KeyDown. Build its layout before
            // processing events that expect the area's layout groups to exist.
            if (awaitingLayout)
            {
                if (Event.current == null || Event.current.type != EventType.Layout)
                    return;
                awaitingLayout = false;
            }

            if (theme == null)
            {
                try
                {
                    theme = new OptiTheme();
                    context = new MenuContext(settings, optimizer, presetManager, theme, logger);
                    if (theme.UsesNativeBackgrounds)
                        logger.LogWarning("OptiBep: custom GUI backgrounds are unavailable in this game's interop; using Unity skin backgrounds.");
                    logger.LogDebug("OptiBep IL2CPP GUI theme created lazily.");
                }
                catch (System.Exception ex)
                {
                    logger.LogError("Could not create OptiBep IL2CPP GUI theme: " + ex);
                    Toggle();
                    return;
                }
            }

            bool oldEnabled = GUI.enabled;
            Color oldColor = GUI.color;
            Color oldBackgroundColor = GUI.backgroundColor;
            Color oldContentColor = GUI.contentColor;
            Matrix4x4 oldMatrix = GUI.matrix;
            int oldDepth = GUI.depth;
            bool repaintEvent = Event.current != null && Event.current.type == EventType.Repaint;

            try
            {
                GUI.enabled = true;
                GUI.color = Color.white;
                GUI.backgroundColor = Color.white;
                GUI.contentColor = Color.white;
                GUI.matrix = Matrix4x4.identity;
                GUI.depth = -10000;

                CompatGUILayout.CaptureFrameMouse(Event.current, nativeMouse);
                CompatGUILayout.CaptureKeyboard(nativeKeyboard);
                ResizeAndCenter();
                theme.DrawScreenDimmer();
                bool compatible = !GuiScrollView.NativeAvailable || GuiLayout.UsesAreaFallback || CompatGUILayout.ManualMode;
                if (!compatible)
                {
                    using (GuiLayout.Area(windowRect, theme.Window))
                    {
                        if (!GuiLayout.UsesAreaFallback && !CompatGUILayout.ManualMode)
                            DrawContents();
                    }
                    compatible = GuiLayout.UsesAreaFallback || CompatGUILayout.ManualMode;
                }
                if (compatible)
                {
                    if (!GuiScrollView.NativeAvailable && !scrollFallbackReported)
                    {
                        logger.LogWarning("OptiBep: native scroll views are unavailable in this game's interop; using clipped panels with mouse-wheel and arrow scrolling.");
                        scrollFallbackReported = true;
                    }
                    DrawCompatibleContents();
                }

                if (GuiLayout.UsesAreaFallback && !areaFallbackReported)
                {
                    areaFallbackReported = true;
                    logger.LogWarning("OptiBep: GUILayout.BeginArea is unavailable; using compatible clipped panels.");
                }
                if (CompatGUILayout.ManualMode && !manualLayoutReported)
                {
                    manualLayoutReported = true;
                    logger.LogWarning("OptiBep: GUILayoutUtility layout groups are unavailable in this IL2CPP game; using rect-based IMGUI controls.");
                }
                if (nativeMouse.UsedNativeInput && !nativeMouseReported)
                {
                    nativeMouseReported = true;
                    logger.LogInfo("OptiBep: Windows mouse fallback received a click; IMGUI mouse events are not required.");
                }

                Event current = Event.current;
                if (current != null && current.type != EventType.Layout && current.type != EventType.Repaint && current.type != EventType.Used)
                    current.Use();
            }
            catch (System.Exception ex)
            {
                logger.LogError("OptiBep menu drawing failed on page " + pages[activePageIndex].Label +
                    "; closing the menu: " + ex);
                open = false;
                inputGuard.Release();
            }
            finally
            {
                if (repaintEvent)
                {
                    nativeMouse.FinishRepaint();
                    nativeKeyboard.FinishRepaint();
                }
                GUI.enabled = oldEnabled;
                GUI.color = oldColor;
                GUI.backgroundColor = oldBackgroundColor;
                GUI.contentColor = oldContentColor;
                GUI.matrix = oldMatrix;
                GUI.depth = oldDepth;
            }
        }

        private void DrawContents()
        {
            GUILayout.Label("OptiBep", theme.Title);
            GUILayout.Label("2.1.3 IL2CPP  |  Unity " + Application.unityVersion + "  |  " + presetManager.ActivePresetName, theme.Subtitle);
            if (DisplayPanel.DrawConfirmation(settings, theme)) return;
            GuiLayout.VerticalSpace(7f);

            context.BeginFrame();
            bool closeRequested = false;
            using (GuiLayout.Horizontal())
            {
                using (GuiLayout.Vertical(theme.Sidebar, UnityEngine.GUILayout.Width(Screen.width < 640 ? 110f : 150f)))
                {
                    using (GuiLayout.ScrollView(ref navigationScroll, UnityEngine.GUILayout.Height(Mathf.Max(64f, windowRect.height - 150f))))
                    {
                        for (int i = 0; i < pages.Length; i++)
                        {
                            GUIStyle style = i == activePageIndex ? theme.NavButtonActive : theme.NavButton;
                            if (GUILayout.Button(pages[i].Label, style)) activePageIndex = i;
                        }
                    }
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("CLOSE (F6)", theme.Button)) closeRequested = true;
                }

                GuiLayout.HorizontalSpace(12f);
                using (GuiLayout.Vertical(theme.Content))
                {
                    using (GuiLayout.ScrollView(ref pageScroll[activePageIndex]))
                    {
                        pages[activePageIndex].Draw(context);
                        GuiLayout.VerticalSpace(14f);
                    }
                }
            }

            context.Commit();
            if (closeRequested) Toggle();
        }

        private void DrawCompatibleContents()
        {
            // These areas are sequential, never nested: BeginArea is not a
            // replacement for a scroll group inside an existing GUILayout area.
            using (GuiLayout.Clip(windowRect))
            {
                GUI.Box(new Rect(0f, 0f, windowRect.width, windowRect.height), string.Empty, theme.Window);
                using (GuiLayout.Area(new Rect(12f, 10f, windowRect.width - 24f, 54f), GUIStyle.none))
                {
                    GUILayout.Label("OptiBep", theme.Title);
                    GUILayout.Label("2.1.3 IL2CPP  |  Unity " + Application.unityVersion + "  |  " +
                        presetManager.ActivePresetName, theme.Subtitle);
                }

                if (settings.Display != null && settings.Display.AwaitingConfirmation)
                {
                    using (GuiLayout.Area(new Rect(12f, 70f, windowRect.width - 24f, windowRect.height - 82f), GUIStyle.none))
                        DisplayPanel.DrawConfirmation(settings, theme);
                    return;
                }

                float sidebarWidth = Screen.width < 640 ? 110f : 150f;
                float height = Mathf.Max(64f, windowRect.height - 86f);
                GUI.Box(new Rect(10f, 72f, sidebarWidth, height), string.Empty, theme.Sidebar);
                float contentX = sidebarWidth + 22f;
                GUI.Box(new Rect(contentX, 72f, windowRect.width - contentX - 10f, height), string.Empty, theme.Content);

                context.BeginFrame();
                navigationFallback.Draw(new Rect(14f, 78f, sidebarWidth - 8f, height - 48f), theme.Button, delegate
                {
                    for (int i = 0; i < pages.Length; i++)
                    {
                        GUIStyle style = i == activePageIndex ? theme.NavButtonActive : theme.NavButton;
                        if (GUILayout.Button(pages[i].Label, style)) activePageIndex = i;
                    }
                });
                bool closeRequested = CompatGUILayout.Button(new Rect(14f, 72f + height - 36f, sidebarWidth - 8f, 30f),
                    "CLOSE (F6)", theme.Button);
                pageFallback[activePageIndex].Draw(new Rect(contentX + 8f, 80f,
                    windowRect.width - contentX - 26f, height - 16f), theme.Button, delegate
                {
                    pages[activePageIndex].Draw(context);
                    GuiLayout.VerticalSpace(14f);
                });
                context.Commit();
                if (closeRequested) Toggle();
            }
        }

        private void ResizeAndCenter()
        {
            float width = Mathf.Min(820f, Mathf.Max(240f, Screen.width - 16f));
            float height = Mathf.Min(760f, Mathf.Max(200f, Screen.height - 16f));
            windowRect.width = width;
            windowRect.height = height;
            windowRect.x = (Screen.width - width) * 0.5f;
            windowRect.y = (Screen.height - height) * 0.5f;
        }

        public void Dispose()
        {
            CompatGUILayout.ClearTextFocus();
            if (theme != null)
            {
                theme.Dispose();
                theme = null;
                context = null;
            }
        }
    }
}
