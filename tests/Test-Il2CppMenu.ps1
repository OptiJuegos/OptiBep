param(
    [ValidateSet('Native', 'StrippedBegin', 'StrippedEnd', 'MissingBegin', 'StrippedMeasurement')] [string] $ScrollProfile = 'Native',
    [ValidateSet('Native', 'Stripped', 'Missing')] [string] $AreaProfile = 'Native'
)
$ErrorActionPreference = 'Stop'
$sources = @(
    "$PSScriptRoot/fixtures/ThemeUnity.cs",
    "$PSScriptRoot/fixtures/MenuEnvironment.cs",
    "$PSScriptRoot/Il2CppMenuTests.cs",
    "$PSScriptRoot/../IL2CPP/Core/DisplayController.cs",
    "$PSScriptRoot/../IL2CPP/UI/Controls/DisplayPanel.cs",
    "$PSScriptRoot/../IL2CPP/UI/OptiMenu.cs",
    "$PSScriptRoot/../IL2CPP/UI/OptiTheme.cs",
    "$PSScriptRoot/../IL2CPP/UI/ThemeTextures.cs",
    "$PSScriptRoot/../IL2CPP/UI/GuiStyleSpacing.cs",
    "$PSScriptRoot/../IL2CPP/UI/GuiLayout.cs",
    "$PSScriptRoot/../IL2CPP/Input/NativeMenuMouse.cs",
    "$PSScriptRoot/../IL2CPP/Input/NativeMenuKeyboard.cs",
    "$PSScriptRoot/../IL2CPP/UI/CompatGUILayout.cs",
    "$PSScriptRoot/../IL2CPP/UI/GuiScrollView.cs",
    "$PSScriptRoot/../IL2CPP/UI/GuiDrawing.cs"
)
$compiler = New-Object System.CodeDom.Compiler.CompilerParameters
[void] $compiler.ReferencedAssemblies.Add('System.dll')
switch ($ScrollProfile) {
    'StrippedBegin' { $compiler.CompilerOptions = '/define:STRIPPED_SCROLL' }
    'StrippedEnd' { $compiler.CompilerOptions = '/define:STRIPPED_SCROLL_END' }
    'MissingBegin' { $compiler.CompilerOptions = '/define:MISSING_SCROLL' }
    'StrippedMeasurement' { $compiler.CompilerOptions = '/define:STRIPPED_SCROLL,STRIPPED_LAST_RECT' }
}
Add-Type -Path $sources -CompilerParameters $compiler
[OptiBep.Tests.Il2CppMenuTests]::Run($ScrollProfile, $AreaProfile)
