param([ValidateSet('Mono', 'IL2CPP')] [string] $Backend = 'Mono')
$ErrorActionPreference = 'Stop'
$sources = @(
    "$PSScriptRoot/fixtures/ThemeUnity.cs",
    "$PSScriptRoot/fixtures/MenuEnvironment.cs",
    "$PSScriptRoot/FpsOverlayTests.cs",
    "$PSScriptRoot/../$Backend/Core/DisplayController.cs",
    "$PSScriptRoot/../$Backend/Core/FrameRateSampler.cs",
    "$PSScriptRoot/../$Backend/UI/FpsOverlay.cs",
    "$PSScriptRoot/../$Backend/UI/OptiTheme.cs",
    "$PSScriptRoot/../$Backend/UI/ThemeTextures.cs"
)
if ($Backend -eq 'IL2CPP') {
    $sources += "$PSScriptRoot/../IL2CPP/UI/GuiStyleSpacing.cs"
    $sources += "$PSScriptRoot/../IL2CPP/UI/GuiDrawing.cs"
}
Add-Type -Path $sources
[OptiBep.Tests.FpsOverlayTests]::Run($Backend -eq 'IL2CPP')
