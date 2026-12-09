param([ValidateSet('Mono', 'IL2CPP')] [string] $Backend = 'Mono')
$ErrorActionPreference = 'Stop'
$sources = @(
    "$PSScriptRoot/fixtures/ThemeUnity.cs",
    "$PSScriptRoot/RenderScaleSelectorTests.cs",
    "$PSScriptRoot/../$Backend/Core/InternalResolutionMethod.cs",
    "$PSScriptRoot/../$Backend/UI/Controls/RenderScaleSelector.cs",
    "$PSScriptRoot/../$Backend/UI/OptiTheme.cs",
    "$PSScriptRoot/../$Backend/UI/ThemeTextures.cs"
)
if ($Backend -eq 'IL2CPP') {
    $sources += "$PSScriptRoot/../IL2CPP/UI/GuiStyleSpacing.cs"
    $sources += "$PSScriptRoot/../IL2CPP/UI/GuiDrawing.cs"
}
Add-Type -Path $sources
[OptiBep.Tests.RenderScaleSelectorTests]::Run()
