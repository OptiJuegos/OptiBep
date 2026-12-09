@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0" || exit /b 1

if /i "%~1"=="mono" goto :mono
if /i "%~1"=="mono6" goto :mono6
if /i "%~1"=="il2cpp" goto :il2cpp
if /i "%~1"=="il2cpppre1" goto :il2cpppre1
if /i "%~1"=="dist" goto :dist
if "%~1"=="" goto :menu
goto :usage

:menu
echo.
echo ========================================
echo             OptiBep Builder
echo ========================================
echo  1. Build Mono   (BepInEx 5)
echo  2. Build IL2CPP (BepInEx 6)
echo  3. Build Mono   (BepInEx 5/6, x64/x86)
echo  4. Build IL2CPP (BepInEx 6 pre.1 / Unhollower)
echo  5. Build Dist (MONO / IL2CPP - 32/64 bits)
echo  6. Salir
echo.
choice /c 123456 /n /m "Selecciona una opcion [1-6]: "
if errorlevel 6 exit /b 0
if errorlevel 5 goto :dist
if errorlevel 4 goto :il2cpppre1_prompt
if errorlevel 3 goto :mono6
if errorlevel 2 goto :il2cpp
if errorlevel 1 goto :mono
exit /b 2

:mono
echo [OptiBep] Compilando Mono...
call "%~dp0Mono\build.bat"
exit /b %errorlevel%

:il2cpp
echo [OptiBep] Compilando IL2CPP...
call "%~dp0IL2CPP\build.bat" "%~2"
exit /b %errorlevel%

:mono6
call "%~dp0build - mono.bat"
exit /b %errorlevel%

:dist
echo [OptiBep] Packaging BepInEx 6 x86/x64; preserving Mono BepInEx 5 separately...
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\Build-Variants.ps1" -Runtime All
exit /b %errorlevel%

:il2cpppre1
if "%~2"=="" goto :missing_game
echo [OptiBep] Compilando IL2CPP para BepInEx 6 pre.1...
call "%~dp0IL2CPPBepInEx6Pre1\build.bat" "%~2"
exit /b %errorlevel%

:il2cpppre1_prompt
set "GAME_PATH="
set /p "GAME_PATH=Ruta del juego IL2CPP con BepInEx 6 pre.1: "
if not defined GAME_PATH goto :missing_game
call "%~dp0IL2CPPBepInEx6Pre1\build.bat" "%GAME_PATH%"
exit /b %errorlevel%

:missing_game
echo [OptiBep] Falta la ruta del juego.
goto :usage

:usage
echo.
echo Uso:
echo   build.bat mono
echo   build.bat mono6  ^(BepInEx 5/6, x64/x86^)
echo   build.bat dist   ^(distribution with BepInEx 6, Mono BepInEx 5 separate^)
echo   build.bat il2cpp
echo   build.bat il2cpp "C:\Ruta\Al\Juego"  ^(compilar e instalar^)
echo   build.bat il2cpppre1 "C:\Ruta\Al\Juego"  ^(BepInEx 6 pre.1^)
exit /b 2
