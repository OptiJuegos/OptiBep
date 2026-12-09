param([ValidateSet('NotSupported', 'MissingMethod', 'None')] [string] $Failure = 'NotSupported')
$ErrorActionPreference = 'Stop'
$sources = @(
    "$PSScriptRoot/fixtures/ThemeUnity.cs",
    "$PSScriptRoot/fixtures/MenuEnvironment.cs",
    "$PSScriptRoot/Il2CppToastTests.cs",
    "$PSScriptRoot/../IL2CPP/Core/DisplayController.cs",
    "$PSScriptRoot/../IL2CPP/UI/StartupToast.cs",
    "$PSScriptRoot/../IL2CPP/UI/OptiTheme.cs",
    "$PSScriptRoot/../IL2CPP/UI/ThemeTextures.cs",
    "$PSScriptRoot/../IL2CPP/UI/GuiStyleSpacing.cs",
    "$PSScriptRoot/../IL2CPP/UI/GuiDrawing.cs"
)
Add-Type -Path $sources
[OptiBep.Tests.Il2CppToastTests]::Run($Failure)
