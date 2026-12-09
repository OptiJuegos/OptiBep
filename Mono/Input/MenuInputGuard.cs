using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// Live menu capture. OptiBep never pauses Time.timeScale or AudioListener.
    /// The game keeps simulating/networking while F6 is open.
    ///
    /// Cursor handling is cooperative:
    /// - write the cursor only when it is actually incompatible with menu input;
    /// - repair at LateUpdate instead of fighting game Update every frame;
    /// - briefly hand control to the game around Escape transitions;
    /// - use a reflected R.E.P.O. cursor adapter when that game is detected.
    /// </summary>
    public sealed class MenuInputGuard
    {
        private sealed class PlayerInputCapture
        {
            public Behaviour Behaviour;
            public bool OriginalEnabled;
            public bool UsedDeactivateInput;
            public bool WasInputActive;
            public MethodInfo ActivateInput;
        }

        private const int EscapeVirtualKey = 0x1B;
        private const int EscapeHandoffFrames = 5;

        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;
        private readonly List<PlayerInputCapture> capturedInputs = new List<PlayerInputCapture>();
        private readonly RepoCursorAdapter repoCursor;

        private bool active;
        private bool inputBlockApplied;
        private CursorLockMode previousCursorLock;
        private bool previousCursorVisible;

        private bool genericCursorOwned;
        private bool cursorRepairPending;
        private CursorLockMode menuCursorLock;
        private bool menuCursorVisible;

        private int handoffUntilFrame = -1;
        private bool handoffObservedExternalChange;
        private CursorLockMode handoffStartLock;
        private bool handoffStartVisible;

        private bool previousNativeEscapeDown;
        private bool warnedUnityEscape;
        private bool warnedNativeEscape;

        public bool Active { get { return active; } }

        public MenuInputGuard(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
            this.logger = logger;
            repoCursor = new RepoCursorAdapter(logger);
        }

        public void Capture()
        {
            if (active)
                return;

            active = true;
            previousCursorLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            genericCursorOwned = false;
            cursorRepairPending = false;
            handoffUntilFrame = -1;
            handoffObservedExternalChange = false;

            // R.E.P.O. has a custom CursorManager/MenuCursor pair. Use the
            // reflected adapter so the game cannot relock the cursor every frame
            // while OptiBep needs stable IMGUI pointer coordinates.
            if (!repoCursor.TryActivate(settings.BlockGameInput.Value))
                AcquireGenericCursor();

            // R.E.P.O. has its own legacy/direct-input path. Its adapter uses
            // PlayerController/InputDisable + CameraAim instead of disabling
            // arbitrary components. Other games keep the generic PlayerInput path.
            if (!repoCursor.Active && settings.BlockGameInput.Value)
                CaptureGameplayPlayerInput();

            logger.LogInfo("OptiBep menu captured gameplay input without pausing simulation or audio.");
        }

        public void Release()
        {
            if (!active)
                return;

            RestoreInputComponents();

            if (repoCursor.Active)
            {
                // Hand cursor ownership back to R.E.P.O. using its current menu
                // state rather than blindly restoring a stale pre-menu snapshot.
                repoCursor.Release();
            }
            else if (genericCursorOwned)
            {
                // Only restore if OptiBep still owns the cursor. If the game
                // visibly took over during an ESC transition, leave its state alone.
                try
                {
                    Cursor.lockState = previousCursorLock;
                    Cursor.visible = previousCursorVisible;
                }
                catch (Exception ex)
                {
                    logger.LogDebug("Could not restore cursor state: " + ex.Message);
                }
            }

            active = false;
            genericCursorOwned = false;
            cursorRepairPending = false;
            handoffUntilFrame = -1;
            logger.LogInfo("OptiBep menu released gameplay input/cursor lease.");
        }

        public void ForceRelease()
        {
            if (active)
                Release();
        }

        public void Update()
        {
            if (!active)
                return;

            // R.E.P.O. needs its cursor lease and gameplay input gate kept
            // alive across frames. Do this in Update as well as LateUpdate so
            // the positive timers survive regardless of script execution order.
            if (repoCursor.Active)
            {
                repoCursor.Maintain(settings.BlockGameInput.Value);
                return;
            }

            // Allow this setting to be changed while the F6 menu is already open.
            if (settings.BlockGameInput.Value)
            {
                if (!inputBlockApplied)
                    CaptureGameplayPlayerInput();
            }
            else if (inputBlockApplied)
            {
                RestoreInputComponents();
            }

            if (PollEscapePressed())
                BeginEscapeHandoff();

            int frame = SafeFrameCount();
            bool handoffActive = frame <= handoffUntilFrame;

            CursorLockMode currentLock = Cursor.lockState;
            bool currentVisible = Cursor.visible;

            if (handoffActive)
            {
                if (currentLock != handoffStartLock || currentVisible != handoffStartVisible)
                    handoffObservedExternalChange = true;

                cursorRepairPending = false;
                return;
            }

            if (handoffUntilFrame >= 0)
            {
                // The transition window ended. If the game visibly changed to a
                // usable UI cursor, adopt it and stop considering the cursor ours.
                if (handoffObservedExternalChange && IsUiCompatible(currentLock, currentVisible))
                    genericCursorOwned = false;

                handoffUntilFrame = -1;
                handoffObservedExternalChange = false;
            }

            if (IsUiCompatible(currentLock, currentVisible))
            {
                // A different compatible state (e.g. Confined instead of None)
                // is valid. Do not normalize it back and forth.
                if (currentLock != menuCursorLock || currentVisible != menuCursorVisible)
                    genericCursorOwned = false;

                cursorRepairPending = false;
                return;
            }

            // Don't write here. Many games set cursor state in Update; repairing
            // once in LateUpdate avoids alternating values during the same phase.
            cursorRepairPending = true;
        }

        public void LateUpdate()
        {
            if (!active)
                return;

            if (repoCursor.Active)
            {
                repoCursor.Maintain(settings.BlockGameInput.Value);
                return;
            }

            int frame = SafeFrameCount();
            if (frame <= handoffUntilFrame)
                return;

            // Re-read here instead of trusting the Update snapshot. Some games
            // write Cursor state from their own LateUpdate. This method may run
            // again from the camera/pre-render rescue host, but it writes only
            // when the final state is actually incompatible.
            CursorLockMode currentLock = Cursor.lockState;
            bool currentVisible = Cursor.visible;

            if (IsUiCompatible(currentLock, currentVisible))
            {
                if (currentLock != menuCursorLock || currentVisible != menuCursorVisible)
                    genericCursorOwned = false;

                cursorRepairPending = false;
                return;
            }

            cursorRepairPending = false;
            AcquireGenericCursor();
        }

        public void PrepareForGUI()
        {
            if (!active)
                return;

            if (repoCursor.Active)
            {
                repoCursor.PrepareForGui();
                return;
            }

            // Match the behavior of mature BepInEx IMGUI tools: ensure the
            // hardware cursor is usable immediately before processing the GUI
            // event, not only from Update/LateUpdate.
            try
            {
                if (!IsUiCompatible(Cursor.lockState, Cursor.visible))
                    AcquireGenericCursor();
            }
            catch
            {
            }
        }

        public void AfterGUI(Rect interactiveRect)
        {
            if (!active || !settings.BlockGameInput.Value)
                return;

            Event current = Event.current;
            if (current == null)
                return;

            // Reset legacy axes only after IMGUI had a chance to consume its
            // mouse event. This is the same general pattern used by BepInEx's
            // ConfigurationManager and prevents gameplay look/buttons from
            // reacting to clicks intended for the overlay. New Input System
            // games still use their native adapter/input gates.
            if (interactiveRect.Contains(current.mousePosition))
            {
                try { Input.ResetInputAxes(); }
                catch { }
            }
        }

        private void AcquireGenericCursor()
        {
            try
            {
                // None is the most broadly supported interactive state and is
                // also what Unity's own IMGUI/configuration tools use.
                menuCursorLock = CursorLockMode.None;
                menuCursorVisible = true;

                Cursor.lockState = menuCursorLock;
                Cursor.visible = menuCursorVisible;
                genericCursorOwned = true;
            }
            catch (Exception ex)
            {
                genericCursorOwned = false;
                logger.LogDebug("Could not acquire generic cursor: " + ex.Message);
            }
        }

        private void BeginEscapeHandoff()
        {
            int frame = SafeFrameCount();
            handoffUntilFrame = frame + EscapeHandoffFrames;
            handoffStartLock = Cursor.lockState;
            handoffStartVisible = Cursor.visible;
            handoffObservedExternalChange = false;
            cursorRepairPending = false;
        }

        private static bool IsUiCompatible(CursorLockMode lockMode, bool visible)
        {
            return visible && lockMode != CursorLockMode.Locked;
        }

        private bool PollEscapePressed()
        {
            bool unityPressed = false;

            try
            {
                unityPressed = Input.GetKeyDown(KeyCode.Escape);
            }
            catch (Exception ex)
            {
                if (!warnedUnityEscape)
                {
                    warnedUnityEscape = true;
                    logger.LogDebug("Unity Escape polling unavailable; native fallback remains enabled. " + ex.Message);
                }
            }

            bool nativePressed = false;

            try
            {
                bool down = (GetAsyncKeyState(EscapeVirtualKey) & 0x8000) != 0;
                nativePressed = down && !previousNativeEscapeDown;
                previousNativeEscapeDown = down;
            }
            catch (Exception ex)
            {
                if (!warnedNativeEscape)
                {
                    warnedNativeEscape = true;
                    logger.LogDebug("Native Escape polling unavailable: " + ex.Message);
                }
            }

            return unityPressed || nativePressed;
        }

        private static int SafeFrameCount()
        {
            try { return Time.frameCount; }
            catch { return 0; }
        }

        private void CaptureGameplayPlayerInput()
        {
            if (inputBlockApplied)
                return;

            inputBlockApplied = true;
            capturedInputs.Clear();

            Behaviour[] behaviours;

            try
            {
                behaviours = UnityEngine.Object.FindObjectsOfType<Behaviour>();
            }
            catch (Exception ex)
            {
                logger.LogWarning("Could not enumerate input behaviours: " + ex.Message);
                return;
            }

            for (int i = 0; i < behaviours.Length; i++)
            {
                Behaviour behaviour = behaviours[i];
                if (behaviour == null)
                    continue;

                Type type;
                string fullName;

                try
                {
                    type = behaviour.GetType();
                    fullName = type.FullName;
                }
                catch
                {
                    continue;
                }

                // Do NOT disable EventSystem/InputSystemUIInputModule. The OptiBep
                // IMGUI needs normal pointer events while the menu is open.
                if (fullName != "UnityEngine.InputSystem.PlayerInput")
                    continue;

                PlayerInputCapture capture = new PlayerInputCapture();
                capture.Behaviour = behaviour;
                capture.OriginalEnabled = behaviour.enabled;
                capture.WasInputActive = true;

                try
                {
                    MethodInfo deactivate = type.GetMethod("DeactivateInput", Type.EmptyTypes);
                    MethodInfo activate = type.GetMethod("ActivateInput", Type.EmptyTypes);

                    if (deactivate != null && activate != null && behaviour.enabled)
                    {
                        PropertyInfo inputIsActive = type.GetProperty("inputIsActive", BindingFlags.Instance | BindingFlags.Public);
                        if (inputIsActive != null && inputIsActive.PropertyType == typeof(bool))
                        {
                            object value = inputIsActive.GetValue(behaviour, null);
                            if (value is bool)
                                capture.WasInputActive = (bool)value;
                        }

                        if (capture.WasInputActive)
                            deactivate.Invoke(behaviour, null);

                        capture.UsedDeactivateInput = true;
                        capture.ActivateInput = activate;
                        capturedInputs.Add(capture);
                        logger.LogDebug("Temporarily deactivated gameplay PlayerInput without disabling its component.");
                        continue;
                    }
                }
                catch (Exception ex)
                {
                    logger.LogDebug("PlayerInput.DeactivateInput failed; using component fallback: " + ex.Message);
                }

                if (!behaviour.enabled)
                    continue;

                try
                {
                    behaviour.enabled = false;
                    capture.UsedDeactivateInput = false;
                    capturedInputs.Add(capture);
                    logger.LogDebug("Temporarily disabled gameplay PlayerInput component (fallback).");
                }
                catch (Exception ex)
                {
                    logger.LogDebug("Could not block PlayerInput: " + ex.Message);
                }
            }
        }

        private void RestoreInputComponents()
        {
            for (int i = 0; i < capturedInputs.Count; i++)
            {
                PlayerInputCapture capture = capturedInputs[i];
                Behaviour behaviour = capture.Behaviour;

                if (behaviour == null)
                    continue;

                try
                {
                    if (capture.UsedDeactivateInput)
                    {
                        if (capture.OriginalEnabled && capture.WasInputActive && capture.ActivateInput != null)
                            capture.ActivateInput.Invoke(behaviour, null);
                    }
                    else
                    {
                        behaviour.enabled = capture.OriginalEnabled;
                    }
                }
                catch (Exception ex)
                {
                    logger.LogDebug("Could not restore gameplay input component: " + ex.Message);
                }
            }

            capturedInputs.Clear();
            inputBlockApplied = false;
        }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);
    }
}
