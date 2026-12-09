using System;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// Reflection-based Unity PlayerLoop driver used as a robust Mono fallback.
    /// It avoids depending on BaseUnityPlugin.Update when a game disables the
    /// BepInEx manager object during bootstrap. The bridge is only installed on
    /// Unity versions exposing UnityEngine.LowLevel.PlayerLoop (2018+).
    /// </summary>
    internal sealed class PlayerLoopBridge : IDisposable
    {
        private readonly OptiRuntime runtime;
        private readonly ManualLogSource logger;

        private Type playerLoopType;
        private Type playerLoopSystemType;
        private MethodInfo getCurrentPlayerLoop;
        private MethodInfo setPlayerLoop;
        private FieldInfo typeField;
        private FieldInfo subSystemListField;
        private FieldInfo updateDelegateField;

        private bool installed;
        private bool disposed;
        private bool heartbeatLogged;
        private int nextGuiHostCheckFrame;
        private OptiGuiBehaviour guiHost;

        public bool IsInstalled { get { return installed; } }

        public PlayerLoopBridge(OptiRuntime runtime, ManualLogSource logger)
        {
            this.runtime = runtime;
            this.logger = logger;
        }

        public bool TryInstall()
        {
            if (disposed || installed)
                return installed;

            try
            {
                if (!ResolveApi())
                {
                    logger.LogInfo("Unity PlayerLoop API is unavailable; using normal MonoBehaviour callbacks only.");
                    return false;
                }

                object loop = getCurrentPlayerLoop.Invoke(null, null);
                loop = RemoveBridgeRecursive(loop);

                object bridgeSystem = Activator.CreateInstance(playerLoopSystemType);
                typeField.SetValue(bridgeSystem, typeof(PlayerLoopBridge));

                MethodInfo tickMethod = typeof(PlayerLoopBridge).GetMethod(
                    "Tick",
                    BindingFlags.Instance | BindingFlags.NonPublic);

                Delegate updateDelegate = Delegate.CreateDelegate(
                    updateDelegateField.FieldType,
                    this,
                    tickMethod);
                updateDelegateField.SetValue(bridgeSystem, updateDelegate);

                bool inserted = false;
                loop = InsertIntoUpdateRecursive(loop, bridgeSystem, ref inserted);
                if (!inserted)
                    loop = AppendChild(loop, bridgeSystem);

                setPlayerLoop.Invoke(null, new object[] { loop });
                installed = true;
                logger.LogInfo("OptiBep PlayerLoop fallback installed.");
                return true;
            }
            catch (Exception ex)
            {
                installed = false;
                logger.LogWarning("OptiBep PlayerLoop fallback unavailable: " + Unwrap(ex).Message);
                return false;
            }
        }

        private bool ResolveApi()
        {
            playerLoopType = FindType("UnityEngine.LowLevel.PlayerLoop");
            playerLoopSystemType = FindType("UnityEngine.LowLevel.PlayerLoopSystem");

            // Early PlayerLoop releases used the Experimental.LowLevel namespace.
            if (playerLoopType == null)
                playerLoopType = FindType("UnityEngine.Experimental.LowLevel.PlayerLoop");
            if (playerLoopSystemType == null)
                playerLoopSystemType = FindType("UnityEngine.Experimental.LowLevel.PlayerLoopSystem");

            if (playerLoopType == null || playerLoopSystemType == null)
                return false;

            getCurrentPlayerLoop = playerLoopType.GetMethod(
                "GetCurrentPlayerLoop",
                BindingFlags.Public | BindingFlags.Static,
                null,
                Type.EmptyTypes,
                null);
            setPlayerLoop = playerLoopType.GetMethod(
                "SetPlayerLoop",
                BindingFlags.Public | BindingFlags.Static);

            typeField = playerLoopSystemType.GetField("type", BindingFlags.Public | BindingFlags.Instance);
            subSystemListField = playerLoopSystemType.GetField("subSystemList", BindingFlags.Public | BindingFlags.Instance);
            updateDelegateField = playerLoopSystemType.GetField("updateDelegate", BindingFlags.Public | BindingFlags.Instance);

            return getCurrentPlayerLoop != null &&
                   setPlayerLoop != null &&
                   typeField != null &&
                   subSystemListField != null &&
                   updateDelegateField != null;
        }

        private void Tick()
        {
            if (disposed)
                return;

            try
            {
                if (!heartbeatLogged)
                {
                    heartbeatLogged = true;
                    logger.LogInfo("OptiBep PlayerLoop heartbeat OK.");
                }

                runtime.Update();
                MaintainGuiHost();
            }
            catch (Exception ex)
            {
                logger.LogError("OptiBep PlayerLoop tick failed: " + ex);
            }
        }

        private void MaintainGuiHost()
        {
            int frame = Time.frameCount;

            if (guiHost != null && guiHost.enabled && guiHost.gameObject.activeInHierarchy)
                return;

            if (frame < nextGuiHostCheckFrame)
                return;

            nextGuiHostCheckFrame = frame + 30;

            if (guiHost != null)
            {
                try
                {
                    if (guiHost.gameObject.activeInHierarchy)
                    {
                        guiHost.enabled = true;
                        if (guiHost.enabled)
                        {
                            logger.LogInfo("OptiBep GUI host was re-enabled.");
                            return;
                        }
                    }
                }
                catch
                {
                    guiHost = null;
                }
            }

            Camera camera = FindActiveCamera();
            if (camera == null)
                return;

            try
            {
                OptiGuiBehaviour existing = camera.gameObject.GetComponent<OptiGuiBehaviour>();
                if (existing == null)
                    existing = camera.gameObject.AddComponent<OptiGuiBehaviour>();

                existing.Configure(runtime, logger);
                existing.enabled = true;
                guiHost = existing;
                logger.LogInfo("OptiBep IMGUI host attached to active camera: " + camera.gameObject.name + ".");
            }
            catch (Exception ex)
            {
                logger.LogDebug("OptiBep could not attach IMGUI host yet: " + ex.Message);
            }
        }

        private static Camera FindActiveCamera()
        {
            try
            {
                Camera main = Camera.main;
                if (main != null && main.enabled && main.gameObject.activeInHierarchy)
                    return main;
            }
            catch
            {
            }

            try
            {
                Camera[] cameras = Camera.allCameras;
                if (cameras != null)
                {
                    for (int i = 0; i < cameras.Length; i++)
                    {
                        Camera camera = cameras[i];
                        if (camera != null && camera.enabled && camera.gameObject.activeInHierarchy)
                            return camera;
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        private object InsertIntoUpdateRecursive(object system, object bridgeSystem, ref bool inserted)
        {
            if (system == null || inserted)
                return system;

            Type entryType = typeField.GetValue(system) as Type;
            if (entryType != null && entryType.FullName == "UnityEngine.PlayerLoop.Update")
            {
                inserted = true;
                return AppendChild(system, bridgeSystem);
            }

            Array children = subSystemListField.GetValue(system) as Array;
            if (children == null || children.Length == 0)
                return system;

            Array replacement = Array.CreateInstance(playerLoopSystemType, children.Length);
            for (int i = 0; i < children.Length; i++)
            {
                object child = children.GetValue(i);
                object updatedChild = InsertIntoUpdateRecursive(child, bridgeSystem, ref inserted);
                replacement.SetValue(updatedChild, i);
            }

            subSystemListField.SetValue(system, replacement);
            return system;
        }

        private object AppendChild(object system, object child)
        {
            Array current = subSystemListField.GetValue(system) as Array;
            int count = current != null ? current.Length : 0;
            Array replacement = Array.CreateInstance(playerLoopSystemType, count + 1);

            for (int i = 0; i < count; i++)
                replacement.SetValue(current.GetValue(i), i);

            replacement.SetValue(child, count);
            subSystemListField.SetValue(system, replacement);
            return system;
        }

        private object RemoveBridgeRecursive(object system)
        {
            if (system == null)
                return system;

            Array children = subSystemListField.GetValue(system) as Array;
            if (children == null || children.Length == 0)
                return system;

            int keepCount = 0;
            for (int i = 0; i < children.Length; i++)
            {
                object child = children.GetValue(i);
                Type childType = typeField.GetValue(child) as Type;
                if (childType != typeof(PlayerLoopBridge))
                    keepCount++;
            }

            Array replacement = Array.CreateInstance(playerLoopSystemType, keepCount);
            int dst = 0;
            for (int i = 0; i < children.Length; i++)
            {
                object child = children.GetValue(i);
                Type childType = typeField.GetValue(child) as Type;
                if (childType == typeof(PlayerLoopBridge))
                    continue;

                child = RemoveBridgeRecursive(child);
                replacement.SetValue(child, dst++);
            }

            subSystemListField.SetValue(system, replacement);
            return system;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            if (guiHost != null)
            {
                try { guiHost.Detach(runtime); }
                catch { }
                guiHost = null;
            }

            if (!installed)
                return;

            try
            {
                object loop = getCurrentPlayerLoop.Invoke(null, null);
                loop = RemoveBridgeRecursive(loop);
                setPlayerLoop.Invoke(null, new object[] { loop });
            }
            catch (Exception ex)
            {
                logger.LogDebug("OptiBep PlayerLoop cleanup skipped: " + Unwrap(ex).Message);
            }

            installed = false;
        }

        private static Type FindType(string fullName)
        {
            Type type = Type.GetType(fullName + ", UnityEngine.CoreModule", false);
            if (type != null)
                return type;

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                try
                {
                    type = assemblies[i].GetType(fullName, false);
                    if (type != null)
                        return type;
                }
                catch
                {
                }
            }

            return null;
        }

        private static Exception Unwrap(Exception ex)
        {
            TargetInvocationException tie = ex as TargetInvocationException;
            if (tie != null && tie.InnerException != null)
                return tie.InnerException;
            return ex;
        }
    }
}
