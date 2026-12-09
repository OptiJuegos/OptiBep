$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$missingTemplate = Join-Path $root 'Template-Intentionally-Missing'
$isolatedDist = Join-Path $root ('DistFallbackSmoke-' + [Guid]::NewGuid().ToString('N'))

if (Test-Path -LiteralPath $missingTemplate) {
    throw "Unexpected template test folder exists: $missingTemplate"
}
try {
    $builder = Join-Path $root 'scripts/Build-Variants.ps1'
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $builder -Runtime All -NoBuild -TemplateRoot $missingTemplate -DistributionRoot $isolatedDist
    if ($LASTEXITCODE -ne 0) { throw "Fallback packaging exited $LASTEXITCODE" }

    foreach ($item in @(
        @{ Path = 'MONO/32 Bits'; Dll = 'OptiBep.Mono.BepInEx6.dll' },
        @{ Path = 'MONO/64 Bits'; Dll = 'OptiBep.Mono.BepInEx6.dll' },
        @{ Path = 'IL2CPP/32 Bits'; Dll = 'OptiBep.IL2CPP.dll' },
        @{ Path = 'IL2CPP/64 Bits'; Dll = 'OptiBep.IL2CPP.dll' },
        @{ Path = 'BepInEx5/MONO/32 Bits'; Dll = 'OptiBep.dll' },
        @{ Path = 'BepInEx5/MONO/64 Bits'; Dll = 'OptiBep.dll' }
    )) {
        $dir = Join-Path $isolatedDist $item.Path
        $plugin = Join-Path $dir ('BepInEx/plugins/OptiBep/' + $item.Dll)
        if (!(Test-Path -LiteralPath $plugin -PathType Leaf)) {
            throw "Missing fallback package DLL: $plugin"
        }
        if (!(Test-Path -LiteralPath (Join-Path $dir 'README-INSTALL.txt') -PathType Leaf)) {
            throw "Missing plugin-only installation instructions in $dir"
        }
        if (Test-Path -LiteralPath (Join-Path $dir 'winhttp.dll')) {
            throw "Fallback wrongly packaged a full BepInEx loader in $dir"
        }
    }
    Write-Host 'PASS: All 6 variants packaged without V1.0 template or previous Dist.'
}
finally {
    $resolvedRoot = [System.IO.Path]::GetFullPath($root).TrimEnd('\') + '\'
    $resolvedTemp = [System.IO.Path]::GetFullPath($isolatedDist)
    if (!$resolvedTemp.StartsWith($resolvedRoot, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to clean up outside project: $resolvedTemp"
    }
    if (Test-Path -LiteralPath $resolvedTemp) {
        Remove-Item -LiteralPath $resolvedTemp -Recurse -Force
    }
}
