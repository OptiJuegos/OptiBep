param([ValidateSet('Mono', 'IL2CPP')][string]$Backend = 'Mono')
$ErrorActionPreference = 'Stop'
# Geometry and generated pixels can be checked without a running Unity game.
$sources = @(
    "$PSScriptRoot/fixtures/ThemeUnity.cs",
    "$PSScriptRoot/SliderThemeTests.cs",
    "$PSScriptRoot/../$Backend/UI/OptiTheme.cs",
    "$PSScriptRoot/../$Backend/UI/ThemeTextures.cs"
)
if ($Backend -eq 'IL2CPP') {
    $sources += "$PSScriptRoot/../IL2CPP/UI/GuiStyleSpacing.cs"
    $sources += "$PSScriptRoot/../IL2CPP/UI/GuiDrawing.cs"
}
Add-Type -Path $sources
[OptiBep.Tests.SliderThemeTests]::Run()
