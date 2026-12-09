param([string]$Backend)
$ErrorActionPreference = 'Stop'

# Mono and IL2CPP share Render2DPolicy/Render2DOptimizer; each copy compiles in its own process.
if (-not $Backend) {
    foreach ($name in 'Mono', 'IL2CPP') {
        & powershell -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Backend $name
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
    exit 0
}

$sources = @(
    "$PSScriptRoot/fixtures/Render2DEnvironment.cs",
    "$PSScriptRoot/../$Backend/Optimizations/Render2DPolicy.cs",
    "$PSScriptRoot/../$Backend/Optimizations/Render2DOptimizer.cs",
    "$PSScriptRoot/Render2DOptimizerTests.cs"
)
Add-Type -Path $sources -ReferencedAssemblies @('System.dll', 'System.Core.dll')
Write-Host -NoNewline "[$Backend] "
[Render2DOptimizerTests]::Run()
