param([ValidateSet('Mono', 'IL2CPP')] [string] $Backend = 'Mono')
$ErrorActionPreference = 'Stop'
Add-Type -Path @(
    "$PSScriptRoot/../$Backend/Core/FrameRateSampler.cs",
    "$PSScriptRoot/FrameRateSamplerTests.cs"
)
[OptiBep.Tests.FrameRateSamplerTests]::Run()
