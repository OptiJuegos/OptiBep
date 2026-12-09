using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    public sealed class OptiMenu
    {
        private readonly OptiSettings settings;
        private readonly HardcoreOptimizer optimizer;
        private readonly MenuInputGuard inputGuard;
        private readonly PresetManager presetManager;
        private readonly ManualLogSource logger;
        private readonly IMenuPage[] pages;
        private readonly Vector2[] pageScroll;

        private OptiTheme theme;
        private MenuContext context;
        private bool open;
        private int activePageIndex;
        private Rect windowRect;
        private bool mouseInputHeartbeatLogged;
        private int lastScreenWidth, lastScreenHeight;
        private Vector2 navigationScroll;

        public bool IsOpen { get { return open; } }

        public OptiMenu(
            OptiSettings settings,
            HardcoreOptimizer optimizer,
            MenuInputGuard inputGuard,
            PresetManager presetManager,
            ManualLogSource logger)
        {
            this.settings = settings;
            this.optimizer = optimizer;
            this.inputGuard = inputGuard;
            this.presetManager = presetManager;
            this.logger = logger;

            pages = new IMenuPage[]
            {
                new HomePage(),
                new GraphicsPage(),
                new WorldPage(),
                new EffectsPage(),
                new Effects2DPage(),
                new CpuPage(),
                new AdvancedPage(),
                new PresetsPage()
            };
            pageScroll = new Vector2[pages.Length];
            windowRect = new Rect(0f, 0f, 800f, 720f);
        }

        public void Toggle()
        {
            open = !open;
            if (open)
            {
                ResizeAndCenter();
                inputGuard.Capture();
                presetManager.ReloadCustomPresets();
            }
            else
            {
                inputGuard.Release();
                Plugin.Instance.Config.Save();
            }
        }

        public void OnGUI()
        {
            if (!open)
                return;

            inputGuard.PrepareForGUI();

            if (theme == null)
            {
                try
                {
                    theme = new OptiTheme();
                    context = new MenuContext(settings, optimizer, presetManager, theme, logger);
                    logger.LogDebug("OptiBep GUI theme created lazily.");
                }
                catch (System.Exception ex)
                {
                    logger.LogError("Could not create OptiBep GUI theme: " + ex);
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

            try
            {
                GUI.enabled = true;
                GUI.color = Color.white;
                GUI.backgroundColor = Color.white;
                GUI.contentColor = Color.white;
                GUI.matrix = Matrix4x4.identity;
                GUI.depth = -10000;

                theme.DrawScreenDimmer();
                GUI.color = Color.white;
                GUI.backgroundColor = Color.white;
                GUI.contentColor = Color.white;

                if (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight)
                    ResizeAndCenter();
                windowRect = GUI.Window(0x0B371B, windowRect, DrawWindow, string.Empty, theme.Window);
                ClampWindow();

                Event current = Event.current;
                if (!mouseInputHeartbeatLogged && current != null &&
                    current.type == EventType.MouseDown &&
                    windowRect.Contains(current.mousePosition))
                {
                    mouseInputHeartbeatLogged = true;
                    logger.LogInfo("OptiBep IMGUI mouse event heartbeat OK.");
                }

                // Do not blanket-use every IMGUI event here. GUI controls consume
                // the events they own themselves; forcing Event.Use after Window
                // can interfere with host/game combinations that dispatch OnGUI
                // through more than one GUI container.
                inputGuard.AfterGUI(windowRect);
            }
            finally
            {
                GUI.enabled = oldEnabled;
                GUI.color = oldColor;
                GUI.backgroundColor = oldBackgroundColor;
                GUI.contentColor = oldContentColor;
                GUI.matrix = oldMatrix;
                GUI.depth = oldDepth;
            }
        }

        private void DrawWindow(int id)
        {
            GUI.enabled = true;
            GUI.color = Color.white;
            GUI.backgroundColor = Color.white;
            GUI.contentColor = Color.white;

            GUILayout.Label("OptiBep", theme.Title);
            GUILayout.Label("2.1.10  |  Unity " + Application.unityVersion + "  |  " + presetManager.ActivePresetName, theme.Subtitle);
            if (DisplayPanel.DrawConfirmation(settings, theme)) return;
            GUILayout.Space(7f);

            context.BeginFrame();
            bool closeRequested = false;

            GUILayout.BeginHorizontal();

            GUILayout.BeginVertical(theme.Sidebar, GUILayout.Width(Screen.width < 640 ? 110f : 150f));
            navigationScroll = GUILayout.BeginScrollView(navigationScroll, false, true,
                GUILayout.Height(Mathf.Max(64f, windowRect.height - 150f)));
            for (int i = 0; i < pages.Length; i++)
            {
                GUIStyle style = i == activePageIndex ? theme.NavButtonActive : theme.NavButton;
                if (GUILayout.Button(pages[i].Label, style))
                    activePageIndex = i;
            }
            GUILayout.EndScrollView();

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("CLOSE (F6)", theme.Button))
                closeRequested = true;
            GUILayout.EndVertical();

            GUILayout.Space(12f);

            GUILayout.BeginVertical(theme.Content);
            pageScroll[activePageIndex] = GUILayout.BeginScrollView(pageScroll[activePageIndex], false, true);
            pages[activePageIndex].Draw(context);
            GUILayout.Space(14f);
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();

            context.Commit();

            if (closeRequested)
                Toggle();

            GUI.DragWindow(new Rect(0f, 0f, windowRect.width, 52f));
        }

        private void ResizeAndCenter()
        {
            lastScreenWidth = Screen.width;
            lastScreenHeight = Screen.height;
            float width = Mathf.Min(820f, Mathf.Max(240f, Screen.width - 16f));
            float height = Mathf.Min(760f, Mathf.Max(200f, Screen.height - 16f));
            windowRect.width = width;
            windowRect.height = height;
            windowRect.x = (Screen.width - width) * 0.5f;
            windowRect.y = (Screen.height - height) * 0.5f;
        }

        private void ClampWindow()
        {
            windowRect.x = Mathf.Clamp(windowRect.x, 0f, Mathf.Max(0f, Screen.width - windowRect.width));
            windowRect.y = Mathf.Clamp(windowRect.y, 0f, Mathf.Max(0f, Screen.height - windowRect.height));
        }

        public void Dispose()
        {
            if (theme != null)
            {
                theme.Dispose();
                theme = null;
                context = null;
            }
        }
    }
}
