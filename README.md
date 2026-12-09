# OptiBep 2.1.10 - cooperative cursor/input update + IL2CPP 2.1.3

OptiBep has two Unity backends in one source bundle. This release changes the Mono runtime host; the IL2CPP backend remains at 2.1.3.

```text
OptiBep
├─ Mono/                 2.1.10, BepInEx 5 or 6, net35
├─ IL2CPP/               2.1.3, BepInEx 6 IL2CPP (Il2CppInterop), net6.0
└─ IL2CPPBepInEx6Pre1/   shares IL2CPP/, BepInEx 6.0.0-pre.1 IL2CPP (Unhollower), netstandard2.1
```

The backends are intentionally separate projects. Do not copy the `IL2CPP/` source folder inside the old Mono project: SDK-style C# projects compile `**/*.cs` recursively and the two plugin entry points would conflict.

## Build Windows variants

To build all four installable BepInEx 6 packages and preserve Mono
BepInEx 5 plugins in their own folder, run from the source root:

```bat
build.bat dist
```

This generates `Dist/MONO/32 Bits`, `Dist/MONO/64 Bits`,
`Dist/IL2CPP/32 Bits`, `Dist/IL2CPP/64 Bits` (each including
`BepInEx/plugins/OptiBep`), and `Dist/BepInEx5/MONO` separately.
For complete BepInEx 6 packages the builder prefers the local
`OptiBep V1.0 Unity` template, then an existing complete package in `Dist`.
Neither is required to compile: when both are unavailable, it generates
plugin-only packages with installation instructions instead of failing.
See [DISTRIBUTION.md](DISTRIBUTION.md) for details.

To rebuild only one backend's distribution, run:

```bat
"build - mono.bat"
"build - il2cpp.bat"
```

The Mono script builds `MonoBepInEx6-x64`, `MonoBepInEx5-x64`,
`MonoBepInEx6-x86` and `MonoBepInEx5-x86` without asking for a game path.
Both loader variants use NuGet references and the shared `Mono/` project.
The first build downloads missing dependencies. Each variant has its own
intermediate and output directories to keep loader versions separate.

The IL2CPP script builds `IL2CPPBepInEx6-x64` and `IL2CPPBepInEx6-x86`
without asking for a game path. Copy the contents of the matching
`Dist/IL2CPP/<32 Bits or 64 Bits>/` folder into the game's root.

The older IL2CPP BepInEx 6 pre.1/Unhollower project is not currently included
in this source tree, so the distribution script explicitly rejects
`-IncludePre1` rather than silently shipping an incompatible loader.

The current BepInEx 6 variants use the bundled interop references. Optionally
add `-InteropGameDir "X:\ModernGame"` to use another game's `BepInEx/interop`.
Official BepInEx 5 does not support IL2CPP; pre.1 is also BepInEx 6 and is named
accordingly. The individual build/install commands in `build.bat` remain available.

Each variant uses an explicit x64/x86 platform target and installs the
compiled plugin inside `BepInEx/plugins/OptiBep/` in its package. The scripts
assemble staged packages before publishing and do not install into a game.
Install only the variant matching the game's runtime, loader and architecture.

## Shared features

Both menus use an OptiProjects-inspired theme: dark green rounded panels,
the site's `#3B7572` teal accent, compact navigation, and matching startup hints.
Small generated textures are created once when the menu opens. IL2CPP retains
the Unity skin fallback for games with stripped custom-background APIs.

The Graphics page now includes a Resolution / Display section in both backends.
Choose from 46 common sizes (including 512x384, 640x480, 800x600, 960x540,
1024x768, 1152x648, 1280x720, 1280x960, 1600x900 and 1920x1080) plus detected
monitor modes, with aspect-ratio filters. Select Windowed, Fullscreen or
Borderless where supported, then Apply and Keep. Unsupported fullscreen sizes
may be replaced by Unity's closest supported mode; the current result is shown.

An unconfirmed change reverts after 15 real seconds, even if the menu is closed.
Only confirmed settings are saved to the plugin config's `[Display]` section;
optimization presets do not change these preferences. A saved selection is
previewed again at startup and opens the confirmation menu. If it is not
confirmed, subsequent launches use the game's display settings. The menu fits
smaller output sizes, including 512x384.

Both backends keep the same OptiBep concepts and schema-6 JSON preset fields:

- High / Balanced / Low End / Ultra Low End presets
- custom JSON Save / Load / Overwrite / Delete
- VSync / FPS / internal render scale
- LOD / texture / anisotropic / skin-weight limits
- shadows / AA / HDR / dynamic light policy
- camera far-clip cap
- object distance culling
- animation distance culling / optional hard freeze
- terrain / vegetation controls
- particle budget / raycast budget / VFX best effort
- fog / sky / bloom / clouds / post-processing best effort
- URP depth / opaque texture best effort

Presets are stored under:

```text
BepInEx/config/OptiBep/
├─ default.json
└─ presets/*.json
```

The preset JSON schema is intentionally compatible between the two backends.

## Hotkey/runtime compatibility

Mono 2.1.6 uses Unity static render callbacks as its independent fallback runtime driver. `Application.onBeforeRender` is bound by reflection so the net35 build can keep the Unity 5.6 API baseline while using the event on newer players. This does not depend on `BepInEx_Manager` staying active, so games such as REPO can still tick OptiBep after disabling the BepInEx GameObject. `BaseUnityPlugin.Update` remains available on normal games and the runtime de-duplicates calls per frame.

IMGUI is hosted lazily on an active game camera after the static render bridge begins receiving callbacks. If that camera is replaced during a scene change, OptiBep attaches the GUI host to the next active camera. The menu key still has Unity/BepInEx, Win32 and IMGUI event paths.


## Mono backend

`Mono/` is the continuation of OptiBep 1.9 and uses BepInEx 5 / `BaseUnityPlugin`.

Build:

```bat
cd Mono
dotnet build OptiBep.Mono.csproj -c Release
```

The Mono backend includes the existing smart `GC.Collect()` / `Resources.UnloadUnusedAssets()` throttling module.

For **BepInEx 6 Mono**, run `"build - mono.bat"` from the source root.
Copy the DLL from `Dist/MonoBepInEx6-x64/` or `Dist/MonoBepInEx6-x86/`
to the matching game's `BepInEx/plugins/` folder. A Mono game using BepInEx 6
requires a Mono plugin; use the matching runtime, loader version and architecture.

## IL2CPP backend - first release

`IL2CPP/` uses BepInEx 6 IL2CPP / `BasePlugin` and an injected `OptiBehaviour` for `Update()` + `OnGUI()`.

The IL2CPP project includes local compile references, so `build.bat il2cpp` from
the source root builds without a game path. The DLL is written to
`IL2CPP/bin/Release/net6.0/OptiBep.IL2CPP.dll`. The menu's option 2 and
`build - il2cpp.bat` also compile without prompting for a path.

To run the plugin, the target game must have BepInEx 6 IL2CPP installed. The
optional build-and-install mode below uses that game's own proxy assemblies and
requires it to have been launched once so `BepInEx/interop` exists.

Expected target-game layout:

```text
Game/
├─ GameAssembly.dll
├─ BepInEx/
│  ├─ core/
│  ├─ interop/
│  │  └─ UnityEngine.CoreModule.dll
│  └─ plugins/
└─ <Game>_Data/
   └─ il2cpp_data/
```

Build and install in one command:

```bat
cd IL2CPP
build.bat "D:\Games\SomeUnityGame"
```

Or build manually:

```bat
dotnet build OptiBep.IL2CPP.csproj -c Release -p:InteropDir="D:\Games\SomeUnityGame\BepInEx\interop"
```

The output is `OptiBep.IL2CPP.dll`.

### IL2CPP phase-1 differences

For compatibility, the IL2CPP backend is deliberately conservative:

- distance culling uses amortized per-frame batches instead of `CullingGroup` callbacks;
- camera overrides are reapplied from the runtime tick instead of `Camera.onPreCull`;
- menu rendering uses a centered IMGUI area instead of `GUI.Window` delegate callbacks;
- gameplay `PlayerInput` components are not disabled while the F6 menu is open;
- GC/resource cleanup hooks are **not enabled yet** on IL2CPP. Their settings remain in presets so JSON files stay portable between Mono and IL2CPP.

## BepInEx 6.0.0-pre.1 IL2CPP

Older IL2CPP setups use BepInEx 6.0.0-pre.1, which loads plugins on Mono and
generates Unhollower proxies in `BepInEx/unhollowed`. The `IL2CPP/` DLL does not
load there. Build the pre.1 variant from the same source with
`build.bat il2cpppre1 "X:\Game"` or option 4 in the builder. See
[`IL2CPPBepInEx6Pre1/README.md`](IL2CPPBepInEx6Pre1/README.md).

## Which build should I use?

Use `Mono/` when the game contains the usual managed Unity assemblies and runs on Mono. Use `IL2CPP/` when the game has `GameAssembly.dll` plus `<Game>_Data/il2cpp_data/Metadata/global-metadata.dat` and is set up with BepInEx 6 IL2CPP.

See `MIGRATION_2.0.md` for upgrading from the 1.x single-backend source tree.


## 2.0.2 build note

Mono Release builds keep the legacy BepInEx analyzer opt-in because its AccessPublicizedMemberAnalyzer has a known upstream AD0001 crash. See `BUILD_AUDIT_2.0.2.md`.

## Default preset file

`BepInEx/config/OptiBep/default.json` is created from the built-in **Low End** quick preset when missing. OptiBep does not maintain a separate startup-preset selection. The existing `AutoLoadDefaultPreset` config option still controls whether `default.json` is loaded automatically.

## Live F6 menu

The top-right FPS counter stays visible with the menu closed and samples rendered frames over real time every half second. Toggle it in Home with `FPS counter` or set `Interface.ShowFpsCounter=false` in the BepInEx config.

F6 no longer pauses Unity time or audio. The game continues running while the menu is open. Mono uses best-effort `PlayerInput` capture (preferring `DeactivateInput()` over disabling the component); IL2CPP keeps the same live behavior but generic gameplay-input suppression remains conservative.

## Internal resolution methods

Graphics provides a persistent selector: Automatic, URP/LWRP, HDRP, Built-in RT, and Dynamic resolution. Automatic uses the active SRP's settings or the Built-in RenderTexture backend; manual selections never fall back to another method. Internal resolution no longer uses game-specific types or fields.

URP/LWRP uses a writable `renderScale`. HDRP uses its public pipeline settings to configure forced software resolution and camera participation; unsupported/stripped versions report Unavailable. Changing the HDRP percentage can briefly rebuild the pipeline. Configured pipeline percentages do not prove the final GPU render dimensions.

Built-in RT renders eligible full-screen gameplay cameras into a smaller texture and presents it at the output resolution. It rejects SRP, split/partial viewports, complex camera stacks, and game-owned targets. Automatic honors the existing `LegacyRenderTextureFallback` config flag; explicitly selecting Built-in RT overrides that automatic preference. Games with custom render textures, including R.E.P.O., may remain unsupported.

Dynamic resolution is a manual experimental request through `ScalableBufferManager`, labeled unverified because game/platform support is required. Automatic does not silently substitute this request for a failed RenderTexture method. Returning to 100%, disabling OptiBep, or changing methods restores the previous method's captured settings and camera flags. The method is stored in the BepInEx config, separately from portable presets.

## 2.1.10 cursor ownership

Mono now uses a cooperative cursor lease instead of forcing cursor visibility/lock state every Update. R.E.P.O. is detected through reflection and uses its own software MenuCursor path, preventing the OS cursor from flickering against the game cursor when Escape opens the native menu.
