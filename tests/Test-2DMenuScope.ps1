$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
foreach ($backend in @('Mono', 'IL2CPP')) {
    $graphics = Get-Content -LiteralPath (Join-Path $root "$backend/UI/Pages/GraphicsPage.cs") -Raw
    $effects2D = Get-Content -LiteralPath (Join-Path $root "$backend/UI/Pages/Effects2DPage.cs") -Raw
    foreach ($globalControl in @('OptiControls.RenderScale', 'RenderScaleSelector.Draw',
                                 'OptiControls.TextureQuality', 'Settings.NoAntiAliasing')) {
        if (!$graphics.Contains($globalControl)) {
            throw "$backend GRAPHICS is missing global control $globalControl"
        }
        if ($effects2D.Contains($globalControl)) {
            throw "$backend 2D has duplicated global control $globalControl"
        }
    }
    foreach ($exclusive in @('FutileAtlasFiltering', 'ApplyFutileAtlasNow',
                             'FUTILE SPRITE APPEARANCE', 'Scan2DSceneNow',
                             'DrawFx2D(', 'DrawRender2D(')) {
        if (!$effects2D.Contains($exclusive)) {
            throw "$backend 2D lost specific control or diagnostic $exclusive"
        }
    }
    if ($graphics.Contains('FutileAtlasFiltering')) {
        throw "$backend GRAPHICS should not expose the Futile-only control"
    }
    Write-Host "PASS: $backend - global graphics controls only in GRAPHICS; Futile retained in 2D"
}
