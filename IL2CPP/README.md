# OptiBep 2.1.3 IL2CPP

First BepInEx 6 IL2CPP backend for OptiBep.

## Requirements

- .NET SDK capable of building `net6.0`
- the included `References/interop` folder for standalone compilation
- Unity IL2CPP game with BepInEx 6 IL2CPP installed when running the plugin

## Build

```bat
build.bat
```

No game path or prompt is needed. The DLL is generated at
`bin/Release/net6.0/OptiBep.IL2CPP.dll` using the local compile references. From the
source root, use `build.bat il2cpp`, select option 2, or run `build - il2cpp.bat`.

Manual build:

```bat
dotnet build OptiBep.IL2CPP.csproj -c Release
```

To compile against a particular game's generated interop and install the DLL,
passing the game path remains optional:

```bat
build.bat "D:\Games\YourUnityGame"
```

This mode requires the game to have run once with BepInEx so `BepInEx/interop`
exists. It installs only the plugin into `BepInEx/plugins/OptiBep/`. For a manual
build with custom references, pass `-p:InteropDir="D:/Games/YourUnityGame/BepInEx/interop"`.

The local references make compilation independent of a game folder; runtime API
compatibility still depends on the target game's generated interop. See
[`References/README.md`](References/README.md) for the baseline and override rules.

## Phase-1 support

Implemented: F6 UI, presets, quality/performance settings, camera far clip, lighting, terrain, particle/VFX best effort, effects best effort, SRP best effort, renderer distance culling and animation distance culling.

Staged: Mono-style forced-GC/resource-unload detours. The settings remain in preset JSON for cross-backend compatibility.

## RectOffset interop compatibility

Some games' generated interop does not expose `RectOffset(int, int, int, int)`.
The startup hint and menu now update the padding/margin objects owned by each
`GUIStyle` through their setters, avoiding a dependency on that constructor.
Rebuild using the affected game's `BepInEx/interop` directory and replace the
installed plugin DLL.

To check the compiled plugin's RectOffset API references without launching Unity,
run this from the source root in PowerShell (requires the restored Mono.Cecil NuGet package):

```powershell
./tests/Check-Il2CppRectOffsetApi.ps1 -InteropDir 'D:/Games/YourUnityGame/BepInEx/interop' -StrippedConstructors
```

`-StrippedConstructors` also checks compatibility when RectOffset constructors
are unavailable. Omit it to check against the target interop as generated.

## Missing short texture constructor

The menu first creates its white dimmer texture with `Texture2D(int, int)`.
If that call throws `MissingMethodException`, it retries with
`Texture2D(int, int, TextureFormat.RGBA32, false)`. Each constructor call is
isolated from inlining so a missing overload can be caught during JIT compilation.
Games that support the original constructor keep that path. Other errors
continue through the existing menu error handler; the retry only covers a
missing method in the short constructor call.

Run `./tests/Test-Il2CppTheme.ps1` to check both constructor paths, texture
cleanup, and propagation of unrelated errors. Verify F6 in the affected game
after rebuilding; the test uses Unity doubles rather than a running Unity player.

## Stripped GUI background setter

If `GUIStyleState.set_background` throws `NotSupportedException` (including
`Method unstripping failed`) or `MissingMethodException`, the theme keeps copies
of the current Unity skin's backgrounds. It skips subsequent background setter
calls and reports the fallback once when creating the menu. On/off controls
use different text colors in this mode. The game's shared skin is not modified,
and its textures are not destroyed when the menu is disposed.

Run `./tests/Test-Il2CppTheme.ps1` from the source root to exercise the production
theme against Unity doubles that reproduce both failures, plus the supported
custom-background path. This does not replace verification inside the target game.

## Stripped spacing and GUI clip balance

Megabonk's generated `GUILayout.Space(float)` is present but throws
`NotSupportedException: Method unstripping failed`. IL2CPP pages reserve vertical
and horizontal spacing through `GUILayoutUtility.GetRect` instead. Every layout
group is closed by a managed `using` scope, including when a page throws. An
unexpected draw failure closes the menu, releases cursor capture, restores GUI
state, and logs the failing page once. Opening via a hotkey waits for the next
Layout event before drawing the area.

Run these checks from the source root:

```powershell
./tests/Test-Il2CppMenu.ps1
./tests/Check-Il2CppLayoutApi.ps1 -InteropDir 'E:/Juegos/Megabonk Opti/gamedata/BepInEx/interop'
```

The metadata check detects both missing layout APIs and methods containing an
unstripping failure stub; a successful compilation alone cannot detect the latter.

## Stripped native scroll views

Some interop assemblies contain `GUI.BeginScrollView` and `GUI.EndScrollView`
methods that only throw `NotSupportedException: Method unstripping failed`.
Changing the GUILayout overload does not bypass those methods. The menu checks
the generated methods for missing members or these direct failure stubs before
opening a scroll layout group, which could otherwise remain partially open.

Affected games use clipped panels with mouse-wheel scrolling and `^` / `v`
buttons. Navigation and each page keep separate positions. A zero-height layout
marker measures the bottom of the content through `GetRect`, avoiding
`GetLastRect` / `GUILayoutGroup.GetLast`, which can also be stripped. The marker
is reserved on every event and measured on repaint. Scrolling is clamped to its
bounds; closing the menu and confirming display
changes remain available. Games with usable native methods retain the original
GUILayout scroll views. This check covers missing methods and the generated
direct failure stubs, not every possible exception in a native implementation.

Run these profiles in separate PowerShell processes:

```powershell
./tests/Test-Il2CppMenu.ps1
./tests/Test-Il2CppMenu.ps1 -ScrollProfile StrippedBegin
./tests/Test-Il2CppMenu.ps1 -ScrollProfile StrippedEnd
./tests/Test-Il2CppMenu.ps1 -ScrollProfile MissingBegin
./tests/Test-Il2CppMenu.ps1 -ScrollProfile StrippedMeasurement
```

The fallback tests exercise clipping/layout balance on draw failures, wheel and
arrow input, content bounds, independent panel positions and the close button.
`StrippedMeasurement` also reproduces unavailable scroll and last-rectangle APIs
together, including the repaint that previously closed the menu.
They use Unity doubles; verify the resulting menu in the affected game too.

## Stripped texture drawing

Gang Beasts' short `GUI.DrawTexture` overloads eventually call a longer overload
that throws `Method unstripping failed`. The startup hint and screen dimmer share
a guarded texture drawing path. When unavailable, the hint uses `GUI.skin.box`
for its background, the menu skips the dimmer, and the runtime reports the
fallback once. The unavailable API is not retried each frame, and GUI colors are
restored even when drawing fails.

Run each profile in a fresh PowerShell process, since capability detection is
cached for the lifetime of the game:

```powershell
./tests/Test-Il2CppToast.ps1 -Failure NotSupported
./tests/Test-Il2CppToast.ps1 -Failure MissingMethod
./tests/Test-Il2CppToast.ps1 -Failure None
```


## Default preset file

`BepInEx/config/OptiBep/default.json` is created from the built-in **Low End** quick preset when missing. OptiBep does not maintain a separate startup-preset selection. The existing `AutoLoadDefaultPreset` config option still controls whether `default.json` is loaded automatically.

## Live F6 menu

Opening F6 never changes `Time.timeScale` or `AudioListener.pause`, so simulation/networking/audio keep running. Cursor capture is always applied. Generic gameplay `PlayerInput` suppression is still best-effort on IL2CPP and is intentionally not implemented with broad game-script disabling.

## Legacy internal resolution fallback

OptiBep 2.1 adds a Built-in Render Pipeline fallback for older Unity games where SRP `renderScale` / dynamic resolution is unavailable or ineffective. With `LegacyRenderTextureFallback=true`, eligible full-screen gameplay cameras render into a smaller `RenderTexture`, and OptiBep blits that image back to the native backbuffer.

The fallback refuses camera layouts that are unsafe to rewrite, including split/partial viewports and game-owned gameplay `Camera.targetTexture` chains. The Graphics page shows the selected backend and, for the legacy path, the effective internal and output resolution. Set the fallback toggle off if a particular game has a custom camera pipeline that does not tolerate target redirection.
