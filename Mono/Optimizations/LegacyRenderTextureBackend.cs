using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Rendering;

namespace OptiBep
{
    /// <summary>
    /// Built-in render pipeline fallback for Unity versions/games that do not expose
    /// a usable renderScale API. Game cameras render into one smaller RenderTexture,
    /// then a tiny presenter camera blits it to the native backbuffer. Screen Space -
    /// Overlay UI is rendered by Unity after camera rendering and therefore stays native.
    /// </summary>
    internal sealed class LegacyRenderTextureBackend
    {
        internal const string TextureName = "OptiBep_InternalResolution_RT";
        private const string PresenterName = "OptiBep_InternalResolution_Overlay";
        private const int MaxManagedCameras = 4;

        private readonly ManualLogSource logger;
        private readonly List<CameraState> cameras = new List<CameraState>();

        private RenderTexture target;
        private GameObject presenterObject;
        private Camera presenterCamera;
        private CommandBuffer presenterCommands;
        private int outputWidth;
        private int outputHeight;
        private int internalWidth;
        private int internalHeight;
        private float currentScale;
        private float nextCameraRescan;

        public bool Active { get { return target != null && presenterCamera != null; } }
        public string Status { get; private set; }

        public LegacyRenderTextureBackend(ManualLogSource logger)
        {
            this.logger = logger;
            Status = "Legacy fallback not active";
        }

        public bool TryApply(float scale)
        {
            scale = Mathf.Clamp(scale, 0.25f, 1f);
            if (scale >= 0.999f)
            {
                Restore();
                Status = "Native / game default";
                return false;
            }

            int screenWidth = Screen.width;
            int screenHeight = Screen.height;
            if (screenWidth < 2 || screenHeight < 2)
            {
                Status = "Legacy fallback waiting for a valid backbuffer";
                return false;
            }

            int width = MakeEven(Mathf.Max(64, Mathf.RoundToInt(screenWidth * scale)));
            int height = MakeEven(Mathf.Max(64, Mathf.RoundToInt(screenHeight * scale)));

            // The Performance module is applied frequently. Avoid a global camera enumeration
            // every pass while the current ownership/layout is still valid.
            if (Active && width == internalWidth && height == internalHeight &&
                screenWidth == outputWidth && screenHeight == outputHeight &&
                Mathf.Abs(scale - currentScale) <= 0.001f &&
                Time.unscaledTime < nextCameraRescan && ValidateCurrentOwnership())
            {
                UpdatePresenterDepthFromStates();
                Status = BuildStatus(cameras.Count);
                return true;
            }

            List<Camera> candidates;
            string failure;
            if (!TryFindCameras(out candidates, out failure))
            {
                Restore();
                Status = failure;
                return false;
            }
            nextCameraRescan = Time.unscaledTime + 10f;

            if (CanReuse(candidates, width, height, screenWidth, screenHeight, scale))
            {
                UpdatePresenterDepth(candidates);
                Status = BuildStatus(candidates.Count);
                return true;
            }

            Restore();

            try
            {
                RenderTextureFormat format = ChooseFormat(candidates);
                target = new RenderTexture(width, height, 24, format);
                target.name = TextureName;
                target.hideFlags = HideFlags.HideAndDontSave;
                target.filterMode = FilterMode.Bilinear;
                target.wrapMode = TextureWrapMode.Clamp;
                target.Create();

                for (int i = 0; i < candidates.Count; i++)
                {
                    Camera camera = candidates[i];
                    cameras.Add(new CameraState(camera, camera.targetTexture));
                    camera.targetTexture = target;
                }

                presenterObject = new GameObject(PresenterName);
                presenterObject.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(presenterObject);

                presenterCamera = presenterObject.AddComponent<Camera>();
                presenterCamera.clearFlags = CameraClearFlags.Nothing;
                presenterCamera.cullingMask = 0;
                presenterCamera.rect = new Rect(0f, 0f, 1f, 1f);
                presenterCamera.allowHDR = false;
                presenterCamera.allowMSAA = false;
                presenterCamera.useOcclusionCulling = false;
                presenterCamera.enabled = true;
                UpdatePresenterDepth(candidates);

                presenterCommands = new CommandBuffer();
                presenterCommands.name = "OptiBep Legacy Internal Resolution Present";
                presenterCommands.Blit(target, new RenderTargetIdentifier(BuiltinRenderTextureType.CameraTarget));
                presenterCamera.AddCommandBuffer(CameraEvent.AfterEverything, presenterCommands);

                outputWidth = screenWidth;
                outputHeight = screenHeight;
                internalWidth = width;
                internalHeight = height;
                currentScale = scale;
                Status = BuildStatus(candidates.Count);
                return true;
            }
            catch (Exception ex)
            {
                logger.LogDebug("Legacy RenderTexture fallback failed: " + ex.Message);
                Restore();
                Status = "Legacy fallback failed: " + ex.GetType().Name;
                return false;
            }
        }

        /// <summary>
        /// Lightweight ownership/resize check. No scene scan and no allocations in the normal path.
        /// A full rebuild is deferred to the normal periodic Performance.Apply pass.
        /// </summary>
        public void Update()
        {
            if (!Active)
                return;

            if (Screen.width != outputWidth || Screen.height != outputHeight)
            {
                Status = "Legacy fallback waiting to rebuild after resolution change";
                return;
            }

            for (int i = 0; i < cameras.Count; i++)
            {
                Camera camera = cameras[i].Camera;
                if (camera == null)
                    continue;

                if (camera.targetTexture != target)
                {
                    Status = "Game replaced Camera.targetTexture; legacy fallback released";
                    Restore();
                    return;
                }
            }
        }

        public void Restore()
        {
            for (int i = 0; i < cameras.Count; i++)
            {
                CameraState state = cameras[i];
                Camera camera = state.Camera;
                if (camera == null)
                    continue;

                // Do not overwrite a target that the game replaced while OptiBep was active.
                if (camera.targetTexture == target)
                    camera.targetTexture = state.OriginalTarget;
            }
            cameras.Clear();

            if (presenterCamera != null && presenterCommands != null)
            {
                try { presenterCamera.RemoveCommandBuffer(CameraEvent.AfterEverything, presenterCommands); }
                catch { }
            }

            if (presenterCommands != null)
            {
                try { presenterCommands.Clear(); }
                catch { }
                presenterCommands = null;
            }

            if (presenterObject != null)
            {
                try { UnityEngine.Object.Destroy(presenterObject); }
                catch { }
            }
            presenterObject = null;
            presenterCamera = null;

            if (target != null)
            {
                try { target.Release(); }
                catch { }
                try { UnityEngine.Object.Destroy(target); }
                catch { }
            }
            target = null;

            outputWidth = 0;
            outputHeight = 0;
            internalWidth = 0;
            internalHeight = 0;
            currentScale = 1f;
            nextCameraRescan = 0f;
        }

        public static bool IsOptiBepTarget(RenderTexture texture)
        {
            if (texture == null)
                return false;

            try { return texture.name == TextureName; }
            catch { return false; }
        }

        private bool ValidateCurrentOwnership()
        {
            if (!Active || cameras.Count == 0)
                return false;

            for (int i = 0; i < cameras.Count; i++)
            {
                Camera camera = cameras[i].Camera;
                if (camera == null || !camera.enabled || camera.gameObject == null || !camera.gameObject.activeInHierarchy)
                    return false;
                if (camera.targetTexture != target)
                    return false;
            }

            return true;
        }

        private bool CanReuse(List<Camera> candidates, int width, int height, int screenWidth, int screenHeight, float scale)
        {
            if (!Active || target == null || !target.IsCreated())
                return false;
            if (width != internalWidth || height != internalHeight || screenWidth != outputWidth || screenHeight != outputHeight)
                return false;
            if (Mathf.Abs(scale - currentScale) > 0.001f || candidates.Count != cameras.Count)
                return false;

            for (int i = 0; i < candidates.Count; i++)
            {
                if (cameras[i].Camera != candidates[i])
                    return false;
                if (candidates[i] == null || candidates[i].targetTexture != target)
                    return false;
            }

            return true;
        }

        private bool TryFindCameras(out List<Camera> result, out string failure)
        {
            result = new List<Camera>();
            failure = null;
            Camera[] all;

            try { all = UnityEngine.Object.FindObjectsOfType<Camera>(); }
            catch
            {
                failure = "Legacy fallback could not enumerate cameras";
                return false;
            }

            bool externalGameTarget = false;
            bool unsupportedViewport = false;

            for (int i = 0; i < all.Length; i++)
            {
                Camera camera = all[i];
                if (!LooksLikeScreenGameCamera(camera))
                    continue;

                RenderTexture currentTarget = null;
                try { currentTarget = camera.targetTexture; }
                catch { }

                if (currentTarget != null && currentTarget != target)
                {
                    externalGameTarget = true;
                    continue;
                }

                Rect rect;
                try { rect = camera.rect; }
                catch { rect = new Rect(0f, 0f, 1f, 1f); }

                if (!IsFullViewport(rect))
                {
                    unsupportedViewport = true;
                    continue;
                }

                result.Add(camera);
            }

            result.Sort(delegate(Camera a, Camera b)
            {
                float ad = a != null ? a.depth : 0f;
                float bd = b != null ? b.depth : 0f;
                return ad.CompareTo(bd);
            });

            if (result.Count == 0)
            {
                if (externalGameTarget)
                    failure = "Legacy fallback skipped: game already owns Camera.targetTexture";
                else if (unsupportedViewport)
                    failure = "Legacy fallback skipped: split/partial camera viewport detected";
                else
                    failure = "Legacy fallback waiting for a gameplay camera";
                return false;
            }

            if (result.Count > MaxManagedCameras)
            {
                failure = "Legacy fallback skipped: complex camera stack (" + result.Count + ")";
                result.Clear();
                return false;
            }

            // A partial-view gameplay camera means Camera.targetTexture would ignore its rect
            // and stretch it over the whole RT, so reject the stack instead of breaking split-screen.
            if (unsupportedViewport)
            {
                failure = "Legacy fallback skipped: split/partial camera viewport detected";
                result.Clear();
                return false;
            }

            return true;
        }

        private static bool LooksLikeScreenGameCamera(Camera camera)
        {
            if (camera == null || !camera.enabled || camera.gameObject == null || !camera.gameObject.activeInHierarchy)
                return false;

            string name = null;
            try { name = camera.name; }
            catch { }

            if (!string.IsNullOrEmpty(name))
            {
                string lower = name.ToLowerInvariant();
                if (lower.IndexOf("optibep_") >= 0 ||
                    lower.IndexOf("ui") >= 0 ||
                    lower.IndexOf("hud") >= 0 ||
                    lower.IndexOf("overlay") >= 0 ||
                    lower.IndexOf("minimap") >= 0 ||
                    lower.IndexOf("mirror") >= 0 ||
                    lower.IndexOf("reflection") >= 0 ||
                    lower.IndexOf("preview") >= 0)
                    return false;
            }

            try
            {
                if (camera.cameraType != CameraType.Game)
                    return false;
            }
            catch
            {
            }

            return true;
        }

        private static bool IsFullViewport(Rect rect)
        {
            const float epsilon = 0.001f;
            return Mathf.Abs(rect.x) <= epsilon &&
                   Mathf.Abs(rect.y) <= epsilon &&
                   Mathf.Abs(rect.width - 1f) <= epsilon &&
                   Mathf.Abs(rect.height - 1f) <= epsilon;
        }

        private static int MakeEven(int value)
        {
            if ((value & 1) != 0)
                value--;
            return Mathf.Max(2, value);
        }

        private static RenderTextureFormat ChooseFormat(List<Camera> candidates)
        {
            bool wantsHdr = false;
            for (int i = 0; i < candidates.Count; i++)
            {
                try
                {
                    if (candidates[i] != null && candidates[i].allowHDR)
                    {
                        wantsHdr = true;
                        break;
                    }
                }
                catch { }
            }

            if (wantsHdr)
            {
                try
                {
                    if (SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR))
                        return RenderTextureFormat.DefaultHDR;
                }
                catch { }
            }

            return RenderTextureFormat.Default;
        }

        private void UpdatePresenterDepthFromStates()
        {
            if (presenterCamera == null || cameras.Count == 0)
                return;

            float maxDepth = float.MinValue;
            for (int i = 0; i < cameras.Count; i++)
            {
                Camera camera = cameras[i].Camera;
                if (camera != null && camera.depth > maxDepth)
                    maxDepth = camera.depth;
            }

            if (maxDepth > float.MinValue)
                presenterCamera.depth = maxDepth + 0.01f;
        }

        private void UpdatePresenterDepth(List<Camera> candidates)
        {
            if (presenterCamera == null || candidates == null || candidates.Count == 0)
                return;

            float maxDepth = candidates[0] != null ? candidates[0].depth : 0f;
            for (int i = 1; i < candidates.Count; i++)
            {
                if (candidates[i] != null && candidates[i].depth > maxDepth)
                    maxDepth = candidates[i].depth;
            }

            presenterCamera.depth = maxDepth + 0.01f;
        }

        private string BuildStatus(int cameraCount)
        {
            return "Legacy RenderTexture " + Mathf.RoundToInt(currentScale * 100f) + "% (" +
                   internalWidth + "x" + internalHeight + " -> " + outputWidth + "x" + outputHeight +
                   ", " + cameraCount + " camera" + (cameraCount == 1 ? "" : "s") + ")";
        }

        private sealed class CameraState
        {
            public readonly Camera Camera;
            public readonly RenderTexture OriginalTarget;

            public CameraState(Camera camera, RenderTexture originalTarget)
            {
                Camera = camera;
                OriginalTarget = originalTarget;
            }
        }
    }
}
