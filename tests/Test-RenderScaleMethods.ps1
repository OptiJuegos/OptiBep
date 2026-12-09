param([ValidateSet('Mono', 'IL2CPP')] [string] $Backend = 'Mono')
$ErrorActionPreference = 'Stop'
$sources = @(
    "$PSScriptRoot/fixtures/PerformanceEnvironment.cs",
    "$PSScriptRoot/RenderScaleMethodTests.cs",
    "$PSScriptRoot/../$Backend/Core/InternalResolutionMethod.cs",
    "$PSScriptRoot/../$Backend/Core/ReflectionUtil.cs",
    "$PSScriptRoot/../$Backend/Core/ReflectedStateStore.cs",
    "$PSScriptRoot/../$Backend/Optimizations/PerformanceOptimizer.cs"
)
$hdrpSource = "$PSScriptRoot/../$Backend/Optimizations/HdrpResolutionBackend.cs"
if (Test-Path -LiteralPath $hdrpSource) { $sources += $hdrpSource }
Add-Type -Path $sources
[OptiBep.Tests.RenderScaleMethodTests]::Run()
