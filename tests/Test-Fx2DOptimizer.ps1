param([string]$Backend)
$ErrorActionPreference = 'Stop'
if (-not $Backend) {
    foreach ($name in 'Mono', 'IL2CPP') {
        & powershell -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Backend $name
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
    exit 0
}
$sources = @(
    "$PSScriptRoot/fixtures/Fx2DEnvironment.cs",
    "$PSScriptRoot/../$Backend/Optimizations/Fx2DPolicy.cs",
    "$PSScriptRoot/../$Backend/Optimizations/FutileSceneScanner.cs",
    "$PSScriptRoot/../$Backend/Optimizations/FutileRenderInventory.cs",
    "$PSScriptRoot/../$Backend/Optimizations/FutileAtlasOptimizer.cs",
    "$PSScriptRoot/../$Backend/Optimizations/Framework2DScanner.cs",
    "$PSScriptRoot/../$Backend/Optimizations/Fx2DOptimizer.cs",
    "$PSScriptRoot/Fx2DOptimizerTests.cs",
    "$PSScriptRoot/FutileAtlasOptimizerTests.cs"
)
Add-Type -Path $sources -ReferencedAssemblies @('System.dll')
Write-Host -NoNewline "[$Backend] "
[Fx2DOptimizerTests]::Run()
[FutileAtlasOptimizerTests]::Run()
