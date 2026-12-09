# OptiBep 2.1.10 - Mono backend

> This `Mono/` directory builds for BepInEx 5 or 6 on net35. The separate `../IL2CPP/` project targets BepInEx 6 IL2CPP.

Universal low-end optimization plugin for Unity Mono games using BepInEx 5 or 6.

Run `"build - mono.bat"` from the source root to compile all four Mono variants
(BepInEx 5/6, x64/x86) without a game path. Dependencies come from NuGet.
Copy the matching DLL from `Dist/` to the game's `BepInEx/plugins/` folder.
The shared project defaults to BepInEx 5; `-p:BepInExMajor=6` selects BepInEx 6.

## 2.1.10 cursor/runtime host

The normal `BaseUnityPlugin.Update`/`OnGUI` callbacks are retained, but Mono also subscribes to Unity static render events. This gives REPO and similar games a GameObject-independent runtime path even when `BepInEx_Manager` is disabled before the first Update. The static render bridge lazily places an IMGUI-only host on an active game camera and relocates it after camera/scene replacement.

Expected healthy log path:

```text
OptiBep static render-event rescue installed.
OptiBep static render-event heartbeat OK via Application.onBeforeRender.
OptiBep runtime initialization started.
OptiBep runtime initialization complete.
OptiBep IMGUI host attached to active camera: ...
```

## Mono architecture (from 1.9)

1.9 keeps the 1.8 UI, presets and optimization behavior, but moves lifetime and scheduling out of the old all-purpose coordinator.

```text
Plugin.cs
   │
   └─ OptiRuntime
       ├─ RuntimeCapabilities
       ├─ PresetManager
       ├─ Menu / Input
       └─ OptimizationManager
            ├─ OptimizationScheduler
            ├─ PerformanceOptimizer
            ├─ QualityOptimizer
            ├─ LightingOptimizer
            ├─ CameraOptimizer
            ├─ PipelineOptimizer
            ├─ EffectsOptimizer
            ├─ ParticleOptimizer
            ├─ WorldOptimizer
            ├─ SpatialOptimizationManager
            └─ CpuStutterOptimizer
```

`HardcoreOptimizer` remains only as a compatibility facade for the current UI. It no longer owns timers or module lifetime.

## Why this refactor

- `Plugin.cs` no longer knows every subsystem.
- Global and scene scan timers are centralized.
- Module construction/restore order lives in one place.
- Runtime capability detection happens once instead of being repeatedly rediscovered by future features.
- Repeated module failures are logged once rather than every scheduled pass.
- Future GC, light-distance and particle-distance optimizers can be added through the optimization manager without growing the BepInEx entry point.

## UI and presets

The F6 menu remains split into:

- Home
- Graphics
- World
- Effects
- CPU
- Advanced
- Presets

Built-in presets remain:

- Original
- High
- Balanced
- Low End
- Ultra Low End

Custom JSON presets continue to live at:

```text
BepInEx/config/OptiBep/
├─ default.json
└─ presets/
   ├─ my-laptop.json
   └─ potato.json
```

## Source organization

```text
Core/
├─ OptiRuntime.cs
├─ OptimizationManager.cs
├─ OptimizationScheduler.cs
├─ RuntimeCapabilities.cs
├─ RuntimeState.cs
├─ OptiLog.cs
├─ OptiSettings.cs
├─ ReflectionUtil.cs
├─ ReflectedStateStore.cs
└─ SystemMemoryInfo.cs

Optimizations/
├─ HardcoreOptimizer.cs   # compatibility facade
├─ PerformanceOptimizer.cs
├─ QualityOptimizer.cs
├─ LightingOptimizer.cs
├─ CameraOptimizer.cs
├─ PipelineOptimizer.cs
├─ EffectsOptimizer.cs
├─ ParticleOptimizer.cs
├─ WorldOptimizer.cs
├─ SpatialOptimizationManager.cs
└─ CpuStutterOptimizer.cs

Presets/
└─ ... JSON preset subsystem

UI/
└─ ... paged F6 interface
```

## Upgrade

Extract this archive directly over the existing OptiBep source folder and overwrite files.

Then rebuild:

```bat
dotnet clean
rmdir /s /q bin
rmdir /s /q obj
dotnet build -c Release
```

See `MIGRATION_1.9.md` for architecture notes.


## Default preset file

`BepInEx/config/OptiBep/default.json` is created from the built-in **Low End** quick preset when missing. OptiBep does not maintain a separate startup-preset selection. The existing `AutoLoadDefaultPreset` config option still controls whether `default.json` is loaded automatically.

## Live F6 menu

The top-right FPS counter stays visible with the menu closed and samples rendered frames over real time every half second. Toggle it in Home with `FPS counter` or set `Interface.ShowFpsCounter=false` in the BepInEx config.

Opening F6 never changes `Time.timeScale` or `AudioListener.pause`. The game, multiplayer session and audio continue running. On games using the Unity Input System, OptiBep prefers `PlayerInput.DeactivateInput()` while the menu is open and restores it with `ActivateInput()` when closing. EventSystem UI modules are not disabled.

## Internal resolution methods

Graphics provides a persistent selector: Automatic, URP/LWRP, HDRP, Built-in RT, and Dynamic resolution. Automatic uses the active SRP's settings or the Built-in RenderTexture backend; manual selections never fall back to another method. Internal resolution no longer uses game-specific types or fields.

URP/LWRP uses a writable `renderScale`. HDRP uses its public pipeline settings to configure forced software resolution and camera participation; unsupported/stripped versions report Unavailable. Changing the HDRP percentage can briefly rebuild the pipeline. Configured pipeline percentages do not prove the final GPU render dimensions.

Built-in RT rejects SRP, split/partial viewports, complex camera stacks, and game-owned targets. Automatic honors `LegacyRenderTextureFallback` in the config; explicitly selecting Built-in RT overrides that automatic preference. Custom-rendering games, including R.E.P.O., may remain unsupported.

Dynamic resolution is a manual experimental request labeled unverified. Automatic does not silently select it after a RenderTexture failure. Returning to 100%, disabling OptiBep, or changing methods restores captured settings and camera flags. The method is stored in the BepInEx config, separately from portable presets.

### Cooperative cursor lease

The F6 menu no longer assigns `Cursor.lockState` / `Cursor.visible` every Update. Generic repairs happen only when needed in LateUpdate. A reflection-only R.E.P.O. adapter uses the game's own `CursorManager.Unlock(float)` and software `MenuCursor`, so the game cursor and OptiBep do not alternate/flicker when Escape is used.
