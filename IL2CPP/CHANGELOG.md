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
- Camera overrides now use per-feature live baselines and avoid a temporary list allocation in the per-frame camera enforcement path.
- Fog/sky `RenderSettings` baselines are tracked per scene.
- Renderer distance-culling state is captured only when OptiBep begins overriding it.
- Lighting enabled/shadow state is now tracked per override instead of one stale discovery-time snapshot.
- Spatial rescans now honor their configured cadence, skip unused feature scans and update aggregate statistics on a slower cadence.
- A failed IL2CPP spatial rescan is scheduled before enumeration, preventing an exception from causing another expensive scan attempt every frame.
- Added positive type caching to reflection lookups.
- Added the Animator visibility-semantics warning to the World page.

## 2.0.0

- First OptiBep BepInEx 6 / Unity IL2CPP backend.
- Ported the initial graphics, camera, lighting, effects, terrain, particle, spatial and preset systems.
- Kept GC/resource-unload detours staged until an IL2CPP-specific implementation is validated.
