@echo off
setlocal EnableExtensions DisableDelayedExpansion
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\Build-Variants.ps1" -Runtime IL2CPP %*
exit /b %errorlevel%
