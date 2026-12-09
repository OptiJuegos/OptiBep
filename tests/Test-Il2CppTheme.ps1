$ErrorActionPreference = 'Stop'
# Unity needs a running game. These doubles model its style ownership and the
# reported stripped setter; the code under test is the actual IL2CPP theme.
Add-Type -Path @(
    "$PSScriptRoot/fixtures/ThemeUnity.cs",
    "$PSScriptRoot/Il2CppThemeTests.cs",
    "$PSScriptRoot/../IL2CPP/UI/OptiTheme.cs",
    "$PSScriptRoot/../IL2CPP/UI/ThemeTextures.cs",
    "$PSScriptRoot/../IL2CPP/UI/GuiStyleSpacing.cs",
    "$PSScriptRoot/../IL2CPP/UI/GuiDrawing.cs"
)
[OptiBep.Tests.Il2CppThemeTests]::Run()
