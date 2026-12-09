using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using MonoMod.RuntimeDetour;
using UnityEngine;

namespace OptiBep
{
    /// <summary>
    /// Generic Unity/Mono cleanup throttling aimed at games that explicitly force full GC
    /// or call Resources.UnloadUnusedAssets repeatedly during normal gameplay.
    /// </summary>
    public sealed class CpuStutterOptimizer
    {
        private const string HarmonyId = "net.optijuegos.optibep.cpu";

        private static CpuStutterOptimizer activeInstance;

        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;

        private Harmony harmony;
        private NativeDetour unloadDetour;
        private Func<AsyncOperation> originalUnloadUnusedAssets;
        private AsyncOperation currentUnload;

        private bool initialized;
        private bool gcHookInstalled;
        private bool unloadHookInstalled;
        private bool pendingGc;
        private int gcDueTick;
        private int lastUnloadTick;

        private int gcIntercepted;
        private int gcExecuted;
        private int gcSkippedForMemory;
        private int unloadExecuted;
        private int unloadThrottled;
        private string lastDecision = "idle";

        public string Status
        {
            get
            {
                SystemMemorySnapshot memory;
                string memoryText = SystemMemoryInfo.TryRead(out memory)
                    ? memory.LoadPercent + "% RAM, " + ToMb(memory.AvailablePhysicalBytes) + " MB free"
                    : "memory pressure unavailable";

                return "GC hook " + (gcHookInstalled ? "OK" : "OFF") +
                       " | unload hook " + (unloadHookInstalled ? "OK" : "OFF") +
                       " | " + memoryText +
                       " | GC delayed/run/skipped " + gcIntercepted + "/" + gcExecuted + "/" + gcSkippedForMemory +
                       " | unload run/throttled " + unloadExecuted + "/" + unloadThrottled +
                       " | " + lastDecision;
            }
        }

        public CpuStutterOptimizer(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
            this.logger = logger;
        }

        public void Initialize()
        {
            if (initialized)
                return;

            initialized = true;
            activeInstance = this;

            InstallGcHook();
            InstallUnloadHook();
        }

        public void Update()
        {
            if (!initialized || !pendingGc)
                return;

            if (!TickReached(Environment.TickCount, gcDueTick))
                return;

            pendingGc = false;

            if (!settings.Enabled.Value || !settings.ThrottleExplicitGC.Value)
            {
                RunDeferredGc();
                return;
            }

            if (HasMemoryHeadroom())
            {
                gcSkippedForMemory++;
                lastDecision = "dropped deferred GC: memory headroom";
                return;
            }

            RunDeferredGc();
        }

        public void Dispose()
        {
            pendingGc = false;
            activeInstance = null;

            try
            {
                if (unloadDetour != null)
                {
                    IDisposable disposable = unloadDetour as IDisposable;
                    if (disposable != null)
                        disposable.Dispose();
                    unloadDetour = null;
                }
            }
            catch (Exception ex)
            {
                logger.LogDebug("Could not dispose resource-unload detour: " + ex.Message);
            }

            try
            {
                if (harmony != null)
                    harmony.UnpatchSelf();
            }
            catch (Exception ex)
            {
                logger.LogDebug("Could not remove GC hook: " + ex.Message);
            }

            gcHookInstalled = false;
            unloadHookInstalled = false;
        }

        private void InstallGcHook()
        {
            try
            {
                MethodInfo target = typeof(GC).GetMethod("Collect", BindingFlags.Static | BindingFlags.Public, null, Type.EmptyTypes, null);
                MethodInfo prefix = typeof(CpuStutterOptimizer).GetMethod("GcCollectPrefix", BindingFlags.Static | BindingFlags.NonPublic);

                if (target == null || prefix == null)
                    return;

                harmony = new Harmony(HarmonyId);
                harmony.Patch(target, new HarmonyMethod(prefix));
                gcHookInstalled = true;
                logger.LogInfo("OptiBep CPU: explicit GC.Collect() throttling hook installed.");
            }
            catch (Exception ex)
            {
                logger.LogWarning("OptiBep CPU: could not install GC hook: " + ex.Message);
            }
        }

        private void InstallUnloadHook()
        {
            try
            {
                MethodInfo target = AccessTools.Method(typeof(Resources), "UnloadUnusedAssets");
                MethodInfo replacement = typeof(CpuStutterOptimizer).GetMethod(
                    "UnloadUnusedAssetsReplacement",
                    BindingFlags.Static | BindingFlags.NonPublic);

                if (target == null || replacement == null)
                    return;

                unloadDetour = new NativeDetour(target, replacement);
                unloadDetour.Apply();
                originalUnloadUnusedAssets = unloadDetour.GenerateTrampoline<Func<AsyncOperation>>();
                unloadHookInstalled = originalUnloadUnusedAssets != null;

                if (unloadHookInstalled)
                    logger.LogInfo("OptiBep CPU: Resources.UnloadUnusedAssets throttling hook installed.");
            }
            catch (Exception ex)
            {
                logger.LogWarning("OptiBep CPU: could not install resource-unload hook: " + ex.Message);
                unloadHookInstalled = false;
            }
        }

        private static bool GcCollectPrefix()
        {
            CpuStutterOptimizer instance = activeInstance;
            if (instance == null || !instance.initialized)
                return true;

            if (!instance.settings.Enabled.Value || !instance.settings.ThrottleExplicitGC.Value)
                return true;

            instance.ScheduleGc();
            return false;
        }

        private void ScheduleGc()
        {
            float quiet = Math.Max(0.25f, Math.Min(15f, settings.GCQuietSeconds.Value));
            int delayMs = (int)Math.Round(quiet * 1000f);
            gcDueTick = unchecked(Environment.TickCount + delayMs);
            pendingGc = true;
            gcIntercepted++;
            lastDecision = "deferred explicit GC";
        }

        private void RunDeferredGc()
        {
            try
            {
                GC.Collect(GC.MaxGeneration);
                gcExecuted++;
                lastDecision = "ran deferred full GC";
            }
            catch (Exception ex)
            {
                logger.LogWarning("OptiBep CPU: deferred GC failed: " + ex.Message);
            }
        }

        private static AsyncOperation UnloadUnusedAssetsReplacement()
        {
            CpuStutterOptimizer instance = activeInstance;
            if (instance == null || instance.originalUnloadUnusedAssets == null)
                return null;

            return instance.HandleUnloadRequest();
        }

        private AsyncOperation HandleUnloadRequest()
        {
            if (!settings.Enabled.Value)
                return RunOriginalUnload("passthrough");

            if (settings.DisableResourceUnload.Value)
            {
                // Keep one real operation around so callers that inspect isDone do not receive null.
                if (currentUnload == null)
                    return RunOriginalUnload("initial safety pass before unload blocking");

                unloadThrottled++;
                lastDecision = "blocked resource unload (experimental)";
                return currentUnload;
            }

            if (!settings.SmartResourceCleanup.Value)
                return RunOriginalUnload("passthrough");

            if (currentUnload != null && !currentUnload.isDone)
            {
                unloadThrottled++;
                lastDecision = "coalesced duplicate unload";
                return currentUnload;
            }

            int now = Environment.TickCount;
            int minimumIntervalMs = Mathf.RoundToInt(Mathf.Clamp(settings.ResourceUnloadMinIntervalSeconds.Value, 0f, 120f) * 1000f);
            bool firstRun = currentUnload == null;
            bool intervalElapsed = firstRun || TickReached(now, unchecked(lastUnloadTick + minimumIntervalMs));
            bool memoryPressure = IsMemoryPressure();

            if (firstRun || memoryPressure || intervalElapsed)
                return RunOriginalUnload(memoryPressure ? "memory pressure" : "interval elapsed");

            unloadThrottled++;
            lastDecision = "skipped redundant unload: memory headroom";
            return currentUnload;
        }

        private AsyncOperation RunOriginalUnload(string reason)
        {
            try
            {
                lastUnloadTick = Environment.TickCount;
                currentUnload = originalUnloadUnusedAssets();
                unloadExecuted++;
                lastDecision = "resource unload: " + reason;
                return currentUnload;
            }
            catch (Exception ex)
            {
                logger.LogWarning("OptiBep CPU: original resource unload failed: " + ex.Message);
                return currentUnload;
            }
        }

        private bool HasMemoryHeadroom()
        {
            if (!settings.MemoryAwareCleanup.Value)
                return false;

            SystemMemorySnapshot memory;
            if (!SystemMemoryInfo.TryRead(out memory) || memory == null)
                return false;

            return !IsMemoryPressure(memory);
        }

        private bool IsMemoryPressure()
        {
            if (!settings.MemoryAwareCleanup.Value)
                return false;

            SystemMemorySnapshot memory;
            if (!SystemMemoryInfo.TryRead(out memory) || memory == null)
                return true;

            return IsMemoryPressure(memory);
        }

        private bool IsMemoryPressure(SystemMemorySnapshot memory)
        {
            int loadLimit = Math.Max(50, Math.Min(98, settings.MemoryLoadThreshold.Value));
            ulong minimumFree = (ulong)Math.Max(128, settings.MinimumAvailableMemoryMB.Value) * 1024ul * 1024ul;

            if (memory.LoadPercent >= loadLimit)
                return true;
            if (memory.AvailablePhysicalBytes < minimumFree)
                return true;
            if (memory.TotalCommitBytes > 0 && memory.AvailableCommitBytes < minimumFree / 2ul)
                return true;

            return false;
        }

        private static bool TickReached(int now, int target)
        {
            return unchecked(now - target) >= 0;
        }

        private static ulong ToMb(ulong bytes)
        {
            return bytes / 1024ul / 1024ul;
        }
    }
}
