@echo off
setlocal
cd /d "%~dp0"
for %%F in (
  "Host\RenderEventBridge.cs"
  "Host\OptiGuiBehaviour.cs"
  "Core\OptiLog.cs"
  "Core\OptiSettings.cs"
  "Core\RuntimeState.cs"
  "Core\RuntimeCapabilities.cs"
  "Core\OptimizationManager.cs"
  "Input\MenuInputGuard.cs"
  "Input\RepoCursorAdapter.cs"
  "Optimizations\HardcoreOptimizer.cs"
  "Presets\PresetManager.cs"
  "UI\Pages\IMenuPage.cs"
  "UI\OptiTheme.cs"
  "UI\StartupToast.cs"
) do (
  if not exist "%%~F" (
    echo [OptiBep] Missing source file: %%~F
    echo [OptiBep] Source tree is incomplete. Use the 2.1.10 repair/full package.
    exit /b 10
  )
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0..\scripts\Build-Standalone.ps1" -Project "%~dp0OptiBep.Mono.csproj" -BepInExMajor 5
exit /b %errorlevel%
