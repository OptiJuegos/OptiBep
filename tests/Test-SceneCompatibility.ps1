param([ValidateSet('Mono', 'IL2CPP')] [string] $Backend = 'Mono')
$ErrorActionPreference = 'Stop'
$sources = @(
    "$PSScriptRoot/fixtures/SceneEnvironment.cs",
    "$PSScriptRoot/SceneCompatibilityTests.cs",
    "$PSScriptRoot/../$Backend/Core/OptiLog.cs",
    "$PSScriptRoot/../$Backend/Core/OptimizationScheduler.cs",
    "$PSScriptRoot/../$Backend/Core/OptimizationManager.cs"
)
$sceneAccess = "$PSScriptRoot/../$Backend/Core/SceneAccess.cs"
if (Test-Path -LiteralPath $sceneAccess) { $sources += $sceneAccess }
Add-Type -Path $sources
[OptiBep.Tests.SceneCompatibilityTests]::Run()
