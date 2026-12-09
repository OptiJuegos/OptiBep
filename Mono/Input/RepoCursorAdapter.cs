using System;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// R.E.P.O.-specific cursor/input bridge discovered entirely by reflection.
    ///
    /// Important compatibility detail: R.E.P.O. normally uses a hidden hardware
    /// cursor plus its own MenuCursor object. OptiBep's IMGUI needs the real Unity
    /// pointer to remain interactive, so while F6 is open we use a normal visible
    /// hardware cursor in Confined mode and hide only R.E.P.O.'s software cursor
    /// mesh. We intentionally do NOT hold CursorManager.unlockTimer open: doing so
    /// makes OptiBep participate in R.E.P.O.'s native menu cursor state machine and
    /// can interfere with GUI mouse events.
    ///
    /// Gameplay input is suppressed through R.E.P.O.'s own public input gates when
    /// available (InputManager.DisableMovement / DisableAiming). These do not pause
    /// simulation, audio or networking.
    /// </summary>
    internal sealed class RepoCursorAdapter
    {
        private readonly ManualLogSource logger;

        private Type cursorManagerType;
        private Type menuCursorType;
        private Type playerControllerType;
        private Type inputManagerType;
        private Type cameraAimType;
        private Type menuManagerType;

        private FieldInfo currentMenuStateField;
        private FieldInfo playerInputDisableTimerField;
        private FieldInfo menuCursorMeshField;
        private MethodInfo disableMovementMethod;
        private MethodInfo disableAimingMethod;
        private MethodInfo playerInputDisableMethod;
        private MethodInfo overrideAimStopMethod;
        private MethodInfo overrideLookSpeedMethod;
        private MethodInfo menuCursorShowMethod;

        private bool detectionAttempted;
        private bool available;
        private bool active;
        private bool logged;
        private bool warnedInputGate;

        private CursorLockMode previousCursorLock;
        private bool previousCursorVisible;

        private GameObject softwareCursorMesh;
        private bool softwareCursorMeshStateCaptured;
        private bool softwareCursorMeshOriginalActive;

        public bool Active { get { return active; } }
        public string Name { get { return "R.E.P.O. confined hardware cursor"; } }

        public RepoCursorAdapter(ManualLogSource logger)
        {
            this.logger = logger;
        }

        public bool TryActivate(bool blockGameInput)
        {
            if (!Detect())
                return false;

            previousCursorLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            softwareCursorMesh = null;
            softwareCursorMeshStateCaptured = false;
            active = true;

            if (!logged)
            {
                logged = true;
                logger.LogInfo("OptiBep cursor: R.E.P.O. detected; using one confined hardware cursor and the game's input gates.");
            }

            Maintain(blockGameInput);
            return true;
        }

        public void Maintain(bool blockGameInput)
        {
            if (!active || !available)
                return;

            PrepareForGui();

            if (blockGameInput)
                MaintainGameplayInputGate();
        }

        /// <summary>
        /// Called from OnGUI as well as LateUpdate. This mirrors the pattern used
        /// by established Unity/BepInEx IMGUI tools: make the hardware cursor usable
        /// immediately before GUI event processing, without changing timeScale.
        /// </summary>
        public void PrepareForGui()
        {
            if (!active || !available)
                return;

            HideSoftwareCursorMesh();

            try
            {
                // R.E.P.O. runs on Windows; Confined keeps pointer coordinates
                // normal for IMGUI while preventing the cursor escaping the window.
                if (Cursor.lockState != CursorLockMode.Confined)
                    Cursor.lockState = CursorLockMode.Confined;
                if (!Cursor.visible)
                    Cursor.visible = true;
            }
            catch (Exception ex)
            {
                logger.LogDebug("OptiBep cursor: could not prepare R.E.P.O. hardware cursor: " + ex.Message);
            }
        }

        public void Release()
        {
            if (!active)
                return;

            bool gameMenuOpen = IsGameMenuOpen();

            try
            {
                RestoreSoftwareCursorMesh();

                if (gameMenuOpen)
                {
                    // Restore R.E.P.O.'s normal menu contract: unlocked hardware
                    // cursor hidden, software MenuCursor visible.
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = false;
                    ShowSoftwareCursor();
                }
                else
                {
                    Cursor.lockState = previousCursorLock;
                    Cursor.visible = previousCursorVisible;
                }
            }
            catch (Exception ex)
            {
                logger.LogDebug("OptiBep cursor: could not restore R.E.P.O. cursor state: " + ex.Message);
            }

            active = false;
            softwareCursorMesh = null;
            softwareCursorMeshStateCaptured = false;
        }

        private bool Detect()
        {
            if (detectionAttempted)
                return available;

            detectionAttempted = true;

            try
            {
                cursorManagerType = ReflectionUtil.FindType("CursorManager");
                menuCursorType = ReflectionUtil.FindType("MenuCursor");
                Type semiFuncType = ReflectionUtil.FindType("SemiFunc");

                // These three names together are specific enough for the adapter;
                // no compile-time game assembly reference is required.
                if (cursorManagerType == null || menuCursorType == null || semiFuncType == null)
                    return false;

                menuCursorMeshField = menuCursorType.GetField(
                    "mesh",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                menuCursorShowMethod = menuCursorType.GetMethod(
                    "Show",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    Type.EmptyTypes,
                    null);

                inputManagerType = ReflectionUtil.FindType("InputManager");
                if (inputManagerType != null)
                {
                    disableMovementMethod = inputManagerType.GetMethod(
                        "DisableMovement",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                        null,
                        Type.EmptyTypes,
                        null);

                    disableAimingMethod = inputManagerType.GetMethod(
                        "DisableAiming",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                        null,
                        Type.EmptyTypes,
                        null);
                }

                playerControllerType = ReflectionUtil.FindType("PlayerController");
                if (playerControllerType != null)
                {
                    playerInputDisableTimerField = playerControllerType.GetField(
                        "InputDisableTimer",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                    playerInputDisableMethod = playerControllerType.GetMethod(
                        "InputDisable",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                        null,
                        new Type[] { typeof(float) },
                        null);
                }

                cameraAimType = ReflectionUtil.FindType("CameraAim");
                if (cameraAimType != null)
                {
                    overrideAimStopMethod = cameraAimType.GetMethod(
                        "OverrideAimStop",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                        null,
                        Type.EmptyTypes,
                        null);

                    overrideLookSpeedMethod = cameraAimType.GetMethod(
                        "OverrideLookSpeed",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                        null,
                        new Type[] { typeof(float), typeof(float), typeof(float), typeof(float) },
                        null);
                }

                menuManagerType = ReflectionUtil.FindType("MenuManager");
                if (menuManagerType != null)
                {
                    currentMenuStateField = menuManagerType.GetField(
                        "currentMenuState",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                }

                available = true;
                return true;
            }
            catch
            {
                available = false;
                return false;
            }
        }

        private void MaintainGameplayInputGate()
        {
            bool gated = false;

            object inputManager = GetStaticInstance(inputManagerType, "instance");
            if (inputManager != null)
            {
                try
                {
                    if (disableMovementMethod != null)
                    {
                        disableMovementMethod.Invoke(inputManager, null);
                        gated = true;
                    }

                    if (disableAimingMethod != null)
                    {
                        disableAimingMethod.Invoke(inputManager, null);
                        gated = true;
                    }
                }
                catch
                {
                }
            }

            // Some R.E.P.O. versions route actions through PlayerController in
            // addition to InputManager. Keep this only as a fallback/extra gate;
            // it does not disable Unity's EventSystem or IMGUI mouse processing.
            object player = GetStaticInstance(playerControllerType, "instance");
            if (player != null)
            {
                try
                {
                    if (playerInputDisableMethod != null)
                    {
                        playerInputDisableMethod.Invoke(player, new object[] { 0.12f });
                        gated = true;
                    }
                    else if (playerInputDisableTimerField != null)
                    {
                        playerInputDisableTimerField.SetValue(player, 0.12f);
                        gated = true;
                    }
                }
                catch
                {
                }
            }

            // InputManager.DisableAiming is the preferred path. These camera
            // methods are fallback insurance for versions with different input code.
            object cameraAim = GetCameraAimInstance(player);
            if (cameraAim != null)
            {
                try
                {
                    if (overrideAimStopMethod != null)
                    {
                        overrideAimStopMethod.Invoke(cameraAim, null);
                        gated = true;
                    }
                    else if (overrideLookSpeedMethod != null)
                    {
                        overrideLookSpeedMethod.Invoke(cameraAim, new object[] { 0f, 0.01f, 0.05f, 0.12f });
                        gated = true;
                    }
                }
                catch
                {
                }
            }

            if (!gated && !warnedInputGate)
            {
                warnedInputGate = true;
                logger.LogDebug("OptiBep input: R.E.P.O. detected, but no native gameplay-input gate was found in this build.");
            }
        }

        private object GetCameraAimInstance(object player)
        {
            if (cameraAimType != null)
            {
                object instance = ReflectionUtil.GetStaticMember(cameraAimType, "Instance");
                if (instance != null)
                    return instance;
            }

            if (player != null && playerControllerType != null)
            {
                try
                {
                    FieldInfo field = playerControllerType.GetField(
                        "cameraAim",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (field != null)
                        return field.GetValue(player);
                }
                catch
                {
                }
            }

            return null;
        }

        private static object GetStaticInstance(Type type, string memberName)
        {
            if (type == null)
                return null;

            return ReflectionUtil.GetStaticMember(type, memberName);
        }

        private object GetMenuCursorInstance()
        {
            if (menuCursorType == null)
                return null;

            return ReflectionUtil.GetStaticMember(menuCursorType, "instance");
        }

        private bool IsGameMenuOpen()
        {
            if (menuManagerType == null || currentMenuStateField == null)
                return false;

            object menuManager = ReflectionUtil.GetStaticMember(menuManagerType, "instance");
            if (menuManager == null)
                return false;

            try
            {
                object value = currentMenuStateField.GetValue(menuManager);
                if (value == null)
                    return false;

                // MenuManager.MenuState.Open == 0 in R.E.P.O.
                return Convert.ToInt32(value) == 0;
            }
            catch
            {
                return false;
            }
        }

        private GameObject GetSoftwareCursorMesh()
        {
            if (softwareCursorMesh != null)
                return softwareCursorMesh;

            Component cursor = GetMenuCursorInstance() as Component;
            if (cursor == null)
                return null;

            try
            {
                if (menuCursorMeshField != null)
                    softwareCursorMesh = menuCursorMeshField.GetValue(cursor) as GameObject;

                if (softwareCursorMesh == null && cursor.transform != null && cursor.transform.childCount > 0)
                    softwareCursorMesh = cursor.transform.GetChild(0).gameObject;
            }
            catch
            {
                softwareCursorMesh = null;
            }

            return softwareCursorMesh;
        }

        private void HideSoftwareCursorMesh()
        {
            GameObject mesh = GetSoftwareCursorMesh();
            if (mesh == null)
                return;

            try
            {
                if (!softwareCursorMeshStateCaptured)
                {
                    softwareCursorMeshOriginalActive = mesh.activeSelf;
                    softwareCursorMeshStateCaptured = true;
                }

                if (mesh.activeSelf)
                    mesh.SetActive(false);
            }
            catch
            {
            }
        }

        private void RestoreSoftwareCursorMesh()
        {
            GameObject mesh = GetSoftwareCursorMesh();
            if (mesh == null || !softwareCursorMeshStateCaptured)
                return;

            try { mesh.SetActive(softwareCursorMeshOriginalActive); }
            catch { }
        }

        private void ShowSoftwareCursor()
        {
            object cursor = GetMenuCursorInstance();
            if (cursor == null || menuCursorShowMethod == null)
                return;

            try { menuCursorShowMethod.Invoke(cursor, null); }
            catch { }
        }
    }
}
