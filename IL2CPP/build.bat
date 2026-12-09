@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "GAME=%~1"

set "MISSING=0"
for %%F in (
  "Host\OptiBehaviour.cs"
  "Core\OptiLog.cs"
  "Core\OptiSettings.cs"
  "Core\RuntimeState.cs"
  "Core\RuntimeCapabilities.cs"
  "Core\OptimizationManager.cs"
  "Input\MenuInputGuard.cs"
  "Optimizations\HardcoreOptimizer.cs"
  "Optimizations\PerformanceOptimizer.cs"
  "Presets\PresetManager.cs"
  "UI\Pages\IMenuPage.cs"
  "UI\OptiTheme.cs"
  "UI\StartupToast.cs"
  "UI\GuiStyleSpacing.cs"
  "UI\GuiLayout.cs"
  "UI\GuiScrollView.cs"
  "UI\GuiDrawing.cs"
) do (
  if not exist "%~dp0%%~F" (
    echo [OptiBep] Missing IL2CPP source file: %%~F
    set "MISSING=1"
  )
)
if "%MISSING%"=="1" (
  echo.
  echo [OptiBep] IL2CPP source tree is incomplete.
  echo [OptiBep] Re-extract the full source package and retry.
  exit /b 11
)
if not defined GAME goto :build
set "INTEROP=%GAME%\BepInEx\interop"
if not exist "%INTEROP%\UnityEngine.CoreModule.dll" (
  echo [OptiBep] BepInEx\interop not found or incomplete under:
  echo   %GAME%
  echo [OptiBep] Run the game once with BepInEx 6 IL2CPP installed, then retry.
  exit /b 3
)

:build
pushd "%~dp0" || exit /b 1
if defined GAME (
  powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0..\scripts\Build-Standalone.ps1" -Project "%~dp0OptiBep.IL2CPP.csproj" -InteropDir "%INTEROP%"
) else (
  powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0..\scripts\Build-Standalone.ps1" -Project "%~dp0OptiBep.IL2CPP.csproj"
)
set ERR=%ERRORLEVEL%
popd
if not "%ERR%"=="0" exit /b %ERR%
if not defined GAME goto :built

if not exist "%GAME%\BepInEx\plugins\OptiBep" mkdir "%GAME%\BepInEx\plugins\OptiBep"
copy /y "%~dp0bin\Release\net6.0\OptiBep.IL2CPP.dll" "%GAME%\BepInEx\plugins\OptiBep\OptiBep.IL2CPP.dll" >nul
if errorlevel 1 (
  echo [OptiBep] Build succeeded, but copying OptiBep.IL2CPP.dll failed.
  exit /b 4
)
echo [OptiBep] Installed IL2CPP DLL to:
echo   %GAME%\BepInEx\plugins\OptiBep\OptiBep.IL2CPP.dll
exit /b 0

:built
echo [OptiBep] IL2CPP build ready:
echo   %~dp0bin\Release\net6.0\OptiBep.IL2CPP.dll
exit /b 0
