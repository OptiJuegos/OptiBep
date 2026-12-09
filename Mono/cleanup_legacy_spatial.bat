@echo off
setlocal
cd /d "%~dp0"
if exist "Optimizations\AnimationOptimizer.cs" del /q "Optimizations\AnimationOptimizer.cs"
if exist "Optimizations\DistanceCullingOptimizer.cs" del /q "Optimizations\DistanceCullingOptimizer.cs"
echo Legacy 1.6 spatial source files removed.
pause
