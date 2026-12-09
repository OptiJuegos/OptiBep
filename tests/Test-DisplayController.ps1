param([ValidateSet('Mono', 'IL2CPP')] [string] $Backend = 'Mono')
$ErrorActionPreference = 'Stop'
$controller = "$PSScriptRoot/../$Backend/Core/DisplayController.cs"
if (!(Test-Path -LiteralPath $controller)) { throw 'Display controller is not implemented yet.' }
Add-Type -Path @($controller, "$PSScriptRoot/DisplayControllerTests.cs")
[OptiBep.Tests.DisplayControllerTests]::Run()
