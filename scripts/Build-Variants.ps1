param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('Mono','IL2CPP','All')]
    [string] $Runtime,
    [Parameter(Position = 0)] [string] $GameDir,
    [string] $InteropGameDir,
    [switch] $IncludePre1,
    [switch] $NoBuild,
    [string] $TemplateRoot,
    [string] $DistributionRoot
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = if ([string]::IsNullOrWhiteSpace($DistributionRoot)) {
    Join-Path $root 'Dist'
} else { [System.IO.Path]::GetFullPath($DistributionRoot) }
$templateRoot = if ([string]::IsNullOrWhiteSpace($TemplateRoot)) {
    Join-Path $root 'OptiBep V1.0 Unity'
} else { [System.IO.Path]::GetFullPath($TemplateRoot) }
$stage = Join-Path $dist ('.stage-' + [Guid]::NewGuid().ToString('N'))
$published = New-Object System.Collections.ArrayList

function Require-File([string] $path) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required file missing: $path" }
}

function Check-Template([string] $path, [bool] $il2cpp) {
    foreach ($file in @('winhttp.dll', 'doorstop_config.ini', 'BepInEx/core/BepInEx.Core.dll')) {
        Require-File (Join-Path $path $file)
    }
    if ($il2cpp) {
        Require-File (Join-Path $path 'BepInEx/core/BepInEx.Unity.IL2CPP.dll')
        if (!(Test-Path -LiteralPath (Join-Path $path 'dotnet') -PathType Container)) {
            throw "IL2CPP .NET runtime missing from $path"
        }
    }
    else {
        Require-File (Join-Path $path 'BepInEx/core/BepInEx.Unity.Mono.dll')
    }
}

function Find-PackageBase([string] $runtime, [string] $bits, [bool] $il2cpp) {
    $candidates = @(
        (Join-Path $templateRoot ($runtime + '/' + $bits)),
        (Join-Path $dist ($runtime + '/' + $bits))
    )
    foreach ($candidate in $candidates) {
        if (!(Test-Path -LiteralPath $candidate -PathType Container)) { continue }
        try {
            Check-Template $candidate $il2cpp
            return $candidate
        }
        catch {
            Write-Warning "[OptiBep] Skipping incomplete BepInEx base: $candidate"
        }
    }
    Write-Warning "[OptiBep] No BepInEx 6 runtime found for $runtime $bits. Building a plugin-only package."
    return $null
}

function Compile-Variant([string] $projectRelative, [string] $variant,
                         [string] $assembly, [string] $architecture,
                         [string[]] $properties, [bool] $mono) {
    $project = Join-Path $root $projectRelative
    $output = Join-Path (Split-Path -Parent $project) ("bin/variants/" + $variant)
    $dll = Join-Path $output $assembly
    if (!$NoBuild) {
        Write-Host "[OptiBep] Building $variant ..."
        $arguments = @('build', $project, '-c','Release', "-p:Platform=$architecture",
                        "-p:PlatformTarget=$architecture", '-o', $output) + $properties
        if ($mono) { $arguments += "-p:BaseIntermediateOutputPath=obj/variants/$variant/" }
        & $dotnet @arguments | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "Build failed: $variant (exit $LASTEXITCODE)" }
    }
    Require-File $dll
    return $dll
}

function Copy-Package([string] $sourceTemplate, [string] $destination,
                      [string] $compiledDll, [string] $fileName, [bool] $fullPackage) {
    New-Item -Path (Split-Path -Parent $destination) -ItemType Directory -Force | Out-Null
    if ($fullPackage) {
        Copy-Item -LiteralPath $sourceTemplate -Destination $destination -Recurse -Force
        $oldPlugin = Join-Path $destination 'BepInEx/plugins/OptiBep'
        if (Test-Path -LiteralPath $oldPlugin) {
            Get-ChildItem -LiteralPath $oldPlugin -Force | Remove-Item -Recurse -Force
        }
    }
    else { New-Item -Path $destination -ItemType Directory -Force | Out-Null }
    $folder = Join-Path $destination 'BepInEx/plugins/OptiBep'
    New-Item -Path $folder -ItemType Directory -Force | Out-Null
    $file = Join-Path $folder $fileName
    Copy-Item -LiteralPath $compiledDll -Destination $file -Force
    if ((Get-Item -LiteralPath $file).Length -lt 1024) { throw "DLL too small: $file" }
}

try {
    if (!$NoBuild) {
        $dotnet = & (Join-Path $PSScriptRoot 'Resolve-DotNet.ps1')
        if (!(Test-Path -LiteralPath $dotnet -PathType Leaf)) {
            throw 'Failed to resolve a working .NET SDK.'
        }
    }
    if ($IncludePre1 -or ![string]::IsNullOrWhiteSpace($GameDir)) {
        throw 'IL2CPP pre.1 project is unavailable; preserve it separately. Use the current BepInEx 6 builder.'
    }
    $buildMono = $Runtime -eq 'Mono' -or $Runtime -eq 'All'
    $buildIL2CPP = $Runtime -eq 'IL2CPP' -or $Runtime -eq 'All'
    $interopProperties = @()
    if ($buildIL2CPP -and ![string]::IsNullOrWhiteSpace($InteropGameDir)) {
        $InteropGameDir = (Resolve-Path -LiteralPath $InteropGameDir.Trim().Trim('"')).Path
        $interop = Join-Path $InteropGameDir 'BepInEx/interop'
        Require-File (Join-Path $interop 'UnityEngine.CoreModule.dll')
        $interopProperties = @("-p:InteropDir=$interop")
    }

    New-Item -Path $stage -ItemType Directory -Force | Out-Null
    foreach ($arch in @('x86','x64')) {
        $bits = if ($arch -eq 'x86') { '32 Bits' } else { '64 Bits' }
        if ($buildMono) {
            $monoTemplate = Find-PackageBase 'MONO' $bits $false
            $mono6 = Compile-Variant 'Mono/OptiBep.Mono.csproj' ("MonoBepInEx6-$arch") 'OptiBep.Mono.BepInEx6.dll' $arch @('-p:BepInExMajor=6') $true
            $mono5 = Compile-Variant 'Mono/OptiBep.Mono.csproj' ("MonoBepInEx5-$arch") 'OptiBep.dll' $arch @('-p:BepInExMajor=5') $true
            $monoPackage = Join-Path $stage ('MONO/' + $bits)
            Copy-Package $monoTemplate $monoPackage $mono6 'OptiBep.Mono.BepInEx6.dll' (![string]::IsNullOrWhiteSpace($monoTemplate))
            if ([string]::IsNullOrWhiteSpace($monoTemplate)) {
                @('Plugin-only package: OptiBep Mono for BepInEx 6.',
                  'The full loader template was unavailable at build time.',
                  'Install the matching Mono BepInEx 6 runtime separately, then copy',
                  'the BepInEx folder from this package into the game directory.') |
                    Set-Content -LiteralPath (Join-Path $monoPackage 'README-INSTALL.txt') -Encoding UTF8
            }
            $legacy = Join-Path $stage ('BepInEx5/MONO/' + $bits)
            Copy-Package '' $legacy $mono5 'OptiBep.dll' $false
            @('OptiBep for BepInEx 5 Mono.', 'This is a PLUGIN ONLY package, not a BepInEx 5 loader.',
              'Install BepInEx 5 (matching game architecture), then copy the BepInEx folder into the game root.',
              'BepInEx 5 is intentionally separate from the main BepInEx 6 packages.') |
                Set-Content -LiteralPath (Join-Path $legacy 'README-INSTALL.txt') -Encoding UTF8
        }
        if ($buildIL2CPP) {
            $ilTemplate = Find-PackageBase 'IL2CPP' $bits $true
            $ilDll = Compile-Variant 'IL2CPP/OptiBep.IL2CPP.csproj' ("IL2CPPBepInEx6-$arch") 'OptiBep.IL2CPP.dll' $arch $interopProperties $false
            $ilPackage = Join-Path $stage ('IL2CPP/' + $bits)
            Copy-Package $ilTemplate $ilPackage $ilDll 'OptiBep.IL2CPP.dll' (![string]::IsNullOrWhiteSpace($ilTemplate))
            if ([string]::IsNullOrWhiteSpace($ilTemplate)) {
                @('Plugin-only package: OptiBep IL2CPP for BepInEx 6.',
                  'The full loader template (including dotnet) was unavailable at build time.',
                  'Install the matching IL2CPP BepInEx 6 runtime separately, then copy',
                  'the BepInEx folder from this package into the game directory.') |
                    Set-Content -LiteralPath (Join-Path $ilPackage 'README-INSTALL.txt') -Encoding UTF8
            }
        }
    }

    foreach ($relative in @('MONO/32 Bits','MONO/64 Bits','IL2CPP/32 Bits','IL2CPP/64 Bits',
                             'BepInEx5/MONO/32 Bits','BepInEx5/MONO/64 Bits')) {
        $ready = Join-Path $stage $relative
        if (!(Test-Path -LiteralPath $ready -PathType Container)) { continue }
        $target = Join-Path $dist $relative
        New-Item -Path (Split-Path -Parent $target) -ItemType Directory -Force | Out-Null
        $backup = $target + '.backup-' + [Guid]::NewGuid().ToString('N')
        if (Test-Path -LiteralPath $target) { Move-Item -LiteralPath $target -Destination $backup }
        try {
            Move-Item -LiteralPath $ready -Destination $target
            [void]$published.Add(@{ Target = $target; Backup = $backup })
        }
        catch {
            if (Test-Path -LiteralPath $backup) { Move-Item -LiteralPath $backup -Destination $target }
            throw
        }
        Write-Host "[OptiBep] Ready: $target"
    }
    foreach ($item in $published) {
        if (Test-Path -LiteralPath $item.Backup) { Remove-Item -LiteralPath $item.Backup -Recurse -Force }
    }
    # Remove only the six known legacy one-DLL flat variant folders.
    foreach ($name in @('IL2CPPBepInEx6-x64','IL2CPPBepInEx6-x86',
                        'MonoBepInEx5-x64','MonoBepInEx5-x86',
                        'MonoBepInEx6-x64','MonoBepInEx6-x86')) {
        $flat = Join-Path $dist $name
        if (!(Test-Path -LiteralPath $flat -PathType Container)) { continue }
        $contents = @(Get-ChildItem -LiteralPath $flat -Force)
        if ($contents.Count -eq 1 -and !$contents[0].PSIsContainer -and $contents[0].Extension -eq '.dll') {
            Remove-Item -LiteralPath $flat -Recurse -Force
        }
    }
    Write-Host '[OptiBep] Distribution complete: BepInEx 6 packages and independent BepInEx 5 Mono plugin.'
    exit 0
}
catch {
    [Console]::Error.WriteLine('[OptiBep] ' + $_.Exception.Message)
    exit 1
}
finally {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
