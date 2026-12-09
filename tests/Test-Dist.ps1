param([string] $Root = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
$dist = Join-Path $Root 'Dist'
$cases = @(
    @{ Name = 'MONO/32 Bits'; Variant = 'Mono/bin/variants/MonoBepInEx6-x86/OptiBep.Mono.BepInEx6.dll'; Dll = 'OptiBep.Mono.BepInEx6.dll'; Loader = $true; IL2CPP = $false },
    @{ Name = 'MONO/64 Bits'; Variant = 'Mono/bin/variants/MonoBepInEx6-x64/OptiBep.Mono.BepInEx6.dll'; Dll = 'OptiBep.Mono.BepInEx6.dll'; Loader = $true; IL2CPP = $false },
    @{ Name = 'IL2CPP/32 Bits'; Variant = 'IL2CPP/bin/variants/IL2CPPBepInEx6-x86/OptiBep.IL2CPP.dll'; Dll = 'OptiBep.IL2CPP.dll'; Loader = $true; IL2CPP = $true },
    @{ Name = 'IL2CPP/64 Bits'; Variant = 'IL2CPP/bin/variants/IL2CPPBepInEx6-x64/OptiBep.IL2CPP.dll'; Dll = 'OptiBep.IL2CPP.dll'; Loader = $true; IL2CPP = $true },
    @{ Name = 'BepInEx5/MONO/32 Bits'; Variant = 'Mono/bin/variants/MonoBepInEx5-x86/OptiBep.dll'; Dll = 'OptiBep.dll'; Loader = $false; IL2CPP = $false },
    @{ Name = 'BepInEx5/MONO/64 Bits'; Variant = 'Mono/bin/variants/MonoBepInEx5-x64/OptiBep.dll'; Dll = 'OptiBep.dll'; Loader = $false; IL2CPP = $false }
)
$count = 0
foreach ($item in $cases) {
    $package = Join-Path $dist $item.Name
    $pluginDir = Join-Path $package 'BepInEx/plugins/OptiBep'
    $plugin = Join-Path $pluginDir $item.Dll
    $build = Join-Path $Root $item.Variant
    if (!(Test-Path -LiteralPath $plugin -PathType Leaf)) { throw "Missing package plugin: $plugin" }
    if (!(Test-Path -LiteralPath $build -PathType Leaf)) { throw "Missing variant build: $build" }
    $actual = (Get-FileHash -LiteralPath $plugin -Algorithm SHA256).Hash
    $expected = (Get-FileHash -LiteralPath $build -Algorithm SHA256).Hash
    if ($actual -ne $expected) { throw "Outdated DLL: $plugin" }
    $plugins = @(Get-ChildItem -LiteralPath $pluginDir -File)
    if ($plugins.Count -ne 1 -or $plugins[0].Name -ne $item.Dll) {
        throw "Unexpected or stale plugin in $pluginDir"
    }
    $doorstop = Join-Path $package 'winhttp.dll'
    $core = Join-Path $package 'BepInEx/core/BepInEx.Core.dll'
    if ($item.Loader) {
        $hasLoader = (Test-Path -LiteralPath $doorstop) -and (Test-Path -LiteralPath $core)
        if ($hasLoader) {
            if ($item.IL2CPP -and !(Test-Path -LiteralPath (Join-Path $package 'dotnet') -PathType Container)) {
                throw "IL2CPP dotnet runtime missing: $package"
            }
        }
        elseif (!(Test-Path -LiteralPath (Join-Path $package 'README-INSTALL.txt') -PathType Leaf)) {
            throw "Missing loader and no plugin-only installation instructions: $package"
        }
    }
    else {
        if ((Test-Path -LiteralPath $doorstop) -or (Test-Path -LiteralPath $core)) {
            throw "BepInEx 5 must remain a plugin-only package: $package"
        }
        if (!(Test-Path -LiteralPath (Join-Path $package 'README-INSTALL.txt'))) {
            throw "BepInEx 5 install instructions missing: $package"
        }
    }
    $count++
    Write-Host ("PASS: " + $item.Name + " / " + $item.Dll)
}
foreach ($old in @('IL2CPPBepInEx6-x64','IL2CPPBepInEx6-x86',
                   'MonoBepInEx5-x64','MonoBepInEx5-x86',
                   'MonoBepInEx6-x64','MonoBepInEx6-x86')) {
    if (Test-Path -LiteralPath (Join-Path $dist $old)) {
        throw "Old flat distribution still exists: $old"
    }
}
Write-Host "PASS: $count architecture-specific distributions verified, hashes match builds."
