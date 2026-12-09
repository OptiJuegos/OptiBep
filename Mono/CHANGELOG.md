## 2.1.10 - single IMGUI host + clickable R.E.P.O. cursor

- Fixed a real IMGUI architecture bug: OptiBep no longer drives the same window from both `BaseUnityPlugin.OnGUI` and the camera fallback while the normal BepInEx host is alive.
- The camera IMGUI host is now reserved strictly for the disabled-manager rescue path. This keeps Layout/Repaint/MouseDown/MouseUp in one Unity GUI container.
- Removed the per-frame `EventType` de-duplication mask. Unity can invoke `OnGUI` several times per frame, once per GUI event, so dropping repeated event types can break interaction.
- R.E.P.O. cursor handling now follows the working mod-menu pattern: one visible hardware cursor in `CursorLockMode.Confined`; OptiBep no longer holds `CursorManager.unlockTimer` open.
- R.E.P.O.'s native `InputManager.DisableMovement()` / `DisableAiming()` are preferred for gameplay capture.
- Only the child mesh of R.E.P.O.'s software `MenuCursor` is hidden; the cursor GameObject itself remains alive.
- Cursor state is also prepared immediately before IMGUI event processing.
- Legacy `Input.ResetInputAxes()` is applied after OptiBep processes pointer events over its window, matching the general strategy used by BepInEx ConfigurationManager.
- Added a one-shot `OptiBep IMGUI mouse event heartbeat OK.` diagnostic when a mouse-down actually reaches the F6 window.

## 2.1.9 - R.E.P.O. stable cursor lease + native input gate

- Fixes persistent cursor flicker in R.E.P.O. by keeping `CursorManager.unlockTimer` positive directly instead of letting the game relock the cursor every Update.
- Stops calling `CursorManager.Unlock()` from OptiBep; that method intentionally hides the OS cursor and was incompatible with the IMGUI overlay.
- Keeps a single stable OS cursor (`None` + visible) while OptiBep is open and suppresses the game's software `MenuCursor` before rendering.
- Uses R.E.P.O.'s own gameplay input gates while F6 is open: `PlayerController.InputDisableTimer` and `CameraAim.OverrideAimStop()`. Simulation/networking/audio remain live.
- Restores R.E.P.O.'s software cursor correctly when its own menu is open, otherwise restores the pre-OptiBep cursor state.

## 2.1.8 - Cooperative cursor lease / R.E.P.O. cursor integration

- Reworked Mono menu cursor ownership so OptiBep no longer writes `Cursor.lockState` and `Cursor.visible` unconditionally every Update.
- Cursor repair now happens only when the current state is incompatible with menu input, and the repair is deferred to `LateUpdate`.
- Added a short Escape handoff window so a game's own pause/menu transition can take cursor ownership without OptiBep immediately fighting it.
- Added a reflection-only R.E.P.O. cursor adapter. R.E.P.O. uses its own `CursorManager.Unlock(float)` + software `MenuCursor` while keeping the OS cursor hidden; OptiBep now uses that native path instead of forcing a second Windows cursor.
- Closing OptiBep while R.E.P.O.'s own menu is open no longer force-restores a locked cursor for one frame; control is relinquished back to the game naturally.
- Added a deduplicated runtime `LateUpdate` phase to the normal plugin host, compatibility hosts, and static render fallback.

## 2.1.6 - Unity 5.6 compile-baseline fix

- Fixed Mono build errors CS0117 for `Application.onBeforeRender`.
- OptiBep still compiles against `UnityEngine.Modules 5.6.0`; newer `Application.onBeforeRender` is now discovered and subscribed through reflection at runtime.
- `Camera.onPreCull` remains a direct fallback, so old Unity players that do not expose `Application.onBeforeRender` still have a render callback path.
- No IL2CPP runtime behavior changed in this update.

## 2.1.5 - Static render-event runtime rescue

- Replaced the early reflected PlayerLoop mutation with static Unity render callbacks for the Mono fallback path.
- `Application.onBeforeRender` and `Camera.onPreCull` continue firing independently of `BepInEx_Manager` being disabled.
- Added a one-shot static render heartbeat to prove that REPO has reached the fallback runtime path.
- The fallback lazily attaches the IMGUI host to an active camera so F6 remains usable without a persistent OptiBep root GameObject.
- Normal `BaseUnityPlugin.Update` remains enabled where supported; `OptiRuntime` de-duplicates work by rendered frame.
- The 2.1.4 PlayerLoop bridge source is retained for reference/compatibility but is no longer installed by `Plugin`.

## 2.1.4 - PlayerLoop runtime fallback

- Added a reflected Unity PlayerLoop driver for games that disable BepInEx_Manager after plugin bootstrap.
- Added a camera-bound IMGUI host created lazily from the PlayerLoop, rather than during chainloader startup.
- Added PlayerLoop and plugin-disable diagnostics.
- `OptiBehaviour` no longer owns/disposes `OptiRuntime`.

## 2.1.3

- Fixed Mono source packaging: standalone repair bundle now contains the complete `Mono/` tree.
- Prevents CS0246 cascades caused by applying an incremental overlay to an incomplete source directory.
- No runtime optimization behavior changes from 2.1.1.

# 2.1.3

- Added a dedicated persistent `OptiBep_Runtime` MonoBehaviour on the Mono backend instead of depending on `Update`/`OnGUI` messages on the `BaseUnityPlugin` component itself.
- Added runtime heartbeat diagnostics so games like REPO can immediately confirm that Unity is actually driving OptiBep after chainloader startup.
- Hotkey detection now has three paths: BepInEx/Unity input, native Win32 polling, and an IMGUI `Event` fallback.
- Native hotkey polling now follows the configured main key for common keyboard keys instead of always hardcoding F6.
- Menu open/close is logged together with the hotkey backend that triggered it.
- Added duplicate-toggle protection when Unity and IMGUI detect the same key press in one frame.
- IL2CPP receives the same hotkey improvements; its existing injected runtime driver is unchanged.

# 2.1.0
- Added a legacy internal-resolution backend for old Built-in Render Pipeline games.
- When no SRP `renderScale` is available, OptiBep can render gameplay cameras into a smaller `RenderTexture` and present it back to the native-resolution backbuffer.
- Screen Space - Overlay UI stays at native resolution because the present pass runs at the end of camera rendering.
- Added automatic safety checks for split/partial viewports, existing game-owned `Camera.targetTexture`, excessive camera stacks and runtime target ownership changes.
- Added a `LegacyRenderTextureFallback` compatibility toggle, enabled by default.
- Render-scale status now reports the real backend and effective internal/output dimensions when the legacy path is active.
- Fixed `RenderScale = 1.0` so it restores the game/pipeline baseline instead of forcibly writing 1.0 over a non-default pipeline scale.
- Camera and IL2CPP spatial classification now recognize OptiBep-owned internal-resolution render textures as gameplay cameras.

# 2.0.4

- F6 is now a live menu: opening OptiBep never writes `Time.timeScale = 0` and never pauses `AudioListener`.
- Removed the legacy `PauseWhileMenuOpen` and `PauseAudioWhileMenuOpen` settings. Existing config keys are ignored.
- Mono now prefers `PlayerInput.DeactivateInput()` / `ActivateInput()` over disabling the whole `PlayerInput` component, with the old component toggle kept only as a fallback.
- This keeps simulation/network/audio running while gameplay input is muted, reducing the risk of multiplayer/session issues caused by locally freezing the game.
- EventSystem/UI input modules are still left untouched so OptiBep IMGUI continues receiving pointer input.
- IL2CPP also never pauses simulation/audio; generic gameplay-input suppression remains best effort on that backend.

# 2.0.3

- Removed the redundant `APPLY ALL NOW` button from the F6 menu.
- Removed the separate startup-preset feature and its PRESETS UI section.
- `default.json` now ships with the exact values of the built-in **Low End** quick preset.
- Added the same `Presets/default.json` to the IL2CPP source tree.
- Existing `settings.json` files with the old `startupPresetId` field remain harmless; that field is simply ignored.
- `AutoLoadDefaultPreset` remains the only automatic default-preset loading switch.

# 2.0.2

- Disabled BepInEx.Analyzers by default for Mono builds because upstream `AccessPublicizedMemberAnalyzer` can crash with AD0001 / `IndexOutOfRangeException`.
- Analyzer package is still available as an opt-in build check with `-p:EnableBepInExAnalyzers=true`.
- Pinned the optional analyzer to 1.0.8 instead of a floating `1.*`.
- No runtime optimization behavior changed.

# Changelog

## 2.0.1 - Docs audit / correctness fixes

- Fresh installs default to the built-in Low End startup preset without replacing an existing user choice.
- Camera property overrides now capture and restore state per feature instead of continuously writing a stale all-camera snapshot.
- `RenderSettings` fog/sky baselines are tracked per scene.
- Distance-culling renderer state is captured when OptiBep actually starts overriding it, preventing stale `Renderer.enabled` restoration.
- Lighting enabled/shadow state is now tracked per override, preventing unrelated light properties from being restored from stale discovery-time snapshots.
- Added positive type caching to reflection lookups.
- Added the Animator visibility-semantics warning to the World page.

## 2.0.0 - Mono backend

- Versioned the existing BepInEx 5 / net35 architecture as the Mono half of the OptiBep 2.0 dual-backend bundle.
- Preset schema remains 6 and is compatible with the IL2CPP backend.
- Runtime capability status now explicitly identifies Mono / BepInEx 5.
- Existing Mono GC/resource cleanup hooks remain active.

## 2.0.0 - Runtime / Optimization Architecture Refactor

- Reduced `Plugin.cs` to a small BepInEx/Unity bootstrap.
- Added `Core/OptiRuntime.cs` for delayed startup, menu/input lifetime, preset startup loading and scene-scan activation.
- Added `Core/OptimizationManager.cs` as the single owner of optimization modules.
- Added `Core/OptimizationScheduler.cs`; global and staggered scene cadence no longer live in `HardcoreOptimizer`.
- Changed `HardcoreOptimizer` into a compatibility facade for the current UI API.
- Added one-time `RuntimeCapabilities` detection for render pipeline, renderer force-off, Animator state preservation and modern Unity GC APIs.
- Added `OptiLog.WarningOnce` so a periodically incompatible module does not spam the BepInEx log every second.
- Added `RuntimeState` to keep startup/scanning lifecycle state out of the BepInEx plugin entry point.
- Added runtime capability summary to the Home page.
- Kept presets and optimization behavior compatible with 1.8.1; this release is intentionally architecture-focused.

## 1.8.1 - HarmonyX compile fix

- Fixed `CS0619` with current HarmonyX/BepInEx 5 by switching the explicit `GC.Collect()` hook from the obsolete five-argument `Harmony.Patch(...)` overload to the current optional-argument overload.
- No optimization behavior or preset values changed from 1.8.0.

## 1.8.0 - Paged UI + JSON Preset Library

- Replaced the single giant F6 scroll panel with Home, Graphics, World, Effects, CPU, Advanced and Presets pages.
- Added built-in Original, High, Balanced, Low End and Ultra Low End presets.
- Moved built-in preset values out of `OptiSettings` into `Presets/BuiltInPresets.cs`.
- Added `PresetValues`, `PresetDefinition`, `PresetMapper`, `JsonPresetStore`, and a dedicated preset coordinator.
- Added custom JSON preset save/load/overwrite/delete.
- Added startup preset support through `BepInEx/config/OptiBep/settings.json`.
- Added automatic loading of legacy flat schema 1-5 preset JSON.
- Kept `default.json` load/save compatibility.
- Added reusable UI controls and per-page classes so `OptiMenu` is mostly navigation/layout.
- Presets store the full optimization configuration, including CPU cleanup, spatial culling and animation distance settings.
- No new optimization algorithm is introduced in this release; the goal is organization and safer future expansion.

## 1.7.0 - Spatial Manager + Animation Distance CPU

### Spatial refactor

- Added `SpatialOptimizationManager`.
- Renderer distance culling and Animator distance management now live under one coordinator.
- Uses separate Unity `CullingGroup` instances under one shared manager, so distance classification remains native-side while lifecycle/camera/rescan logic is shared.
- Renderer and Animator moving bounds are refreshed in configurable small batches.
- Disabling one spatial feature restores only that feature instead of tearing down the other.

### Animation distance optimization

- Added near, far and very-far animation distance bands.
- Near Animators keep their normal enabled state.
- Far Animators use stronger Animator culling and skinned meshes stop updating while offscreen.
- Optional very-far hard-freeze disables safe visual Animators and re-enables them when they return to range.
- Hard-freeze protection skips likely player, first-person, weapon, hands, UI, HUD, camera and cursor animators.
- Root-motion Animators are protected by default through `applyRootMotion` and best-effort `hasRootMotion` detection.
- Only Animators with `SkinnedMeshRenderer` children are tracked, reducing the chance of touching non-visual gameplay state machines.
- Added live UI status for tracked/far/frozen/protected Animator counts.

### Presets / config

- JSON schema bumped to version 5.
- Added animation distance, freeze distance, hard-freeze, root-motion protection, update batch and max tracked Animator fields.
- Default Low-End enables distance animation optimization but leaves hard-freeze disabled.
- Hardcore / Potato enables hard-freeze at 120 m with full animation inside 50 m.

### Compatibility

- The old `AnimationOptimizer` and `DistanceCullingOptimizer` classes are no longer referenced by `HardcoreOptimizer`.
- Existing overlay installs may leave those source files in the project; they are harmless and can be deleted after testing 1.7.
