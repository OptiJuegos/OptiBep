param(
    [switch] $NoDownload
)

$ErrorActionPreference = 'Stop'
$sdkVersion = '10.0.300'
$platform = if ([Environment]::Is64BitOperatingSystem) { 'x64' } else { 'x86' }
$defaultCache = if ($env:LOCALAPPDATA) {
    Join-Path $env:LOCALAPPDATA 'OptiBep\sdk'
} else {
    Join-Path $env:USERPROFILE '.optibep\sdk'
}
$cacheRoot = if ($env:OPTIBEP_DOTNET_CACHE) {
    [IO.Path]::GetFullPath($env:OPTIBEP_DOTNET_CACHE)
} else { $defaultCache }
$cache = Join-Path $cacheRoot ($sdkVersion + '-' + $platform)

function Test-Sdk([string] $candidate) {
    if (!(Test-Path -LiteralPath $candidate -PathType Leaf)) { return $false }
    try {
        $list = @(& $candidate --list-sdks 2>$null)
        if ($LASTEXITCODE -ne 0 -or $list.Count -eq 0) { return $false }
        $version = @(& $candidate --version 2>$null)
        return ($LASTEXITCODE -eq 0 -and $version.Count -gt 0 -and
            $version[-1] -match '^\d+\.\d+\.\d+')
    } catch { return $false }
}

# The override is intentionally strict: fail instead of silently building with
# a different SDK from the one explicitly requested by the caller.
if ($env:OPTIBEP_DOTNET) {
    $candidate = $env:OPTIBEP_DOTNET.Trim('"')
    if (Test-Path -LiteralPath $candidate -PathType Container) {
        $candidate = Join-Path $candidate 'dotnet.exe'
    }
    if (!(Test-Sdk $candidate)) {
        throw "OPTIBEP_DOTNET does not point to a working .NET SDK: $candidate"
    }
    return [IO.Path]::GetFullPath($candidate)
}

$candidates = New-Object System.Collections.Generic.List[string]
$commands = @(Get-Command dotnet.exe -All -ErrorAction SilentlyContinue)
foreach ($command in $commands) {
    if ($command.Source) { $candidates.Add($command.Source) }
}
foreach ($dir in @($env:ProgramFiles, ${env:ProgramFiles(x86)}, $env:USERPROFILE)) {
    if (!$dir) { continue }
    $subdir = if ($dir -eq $env:USERPROFILE) { '.dotnet' } else { 'dotnet' }
    $candidates.Add((Join-Path (Join-Path $dir $subdir) 'dotnet.exe'))
}
$candidates.Add((Join-Path $cache 'dotnet.exe'))
$visited = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
foreach ($candidate in $candidates) {
    if (!$visited.Add($candidate)) { continue }
    if (Test-Sdk $candidate) { return [IO.Path]::GetFullPath($candidate) }
}

if ($NoDownload -or $env:OPTIBEP_DOTNET_OFFLINE -eq '1') {
    throw 'No functional .NET SDK detected. Install an SDK or allow the OptiBep portable SDK download.'
}

# A private, reusable SDK avoids admin privileges, PATH changes, and modifying
# broken or partial machine-wide .NET installations.
$uri = "https://dotnetcli.blob.core.windows.net/dotnet/Sdk/$sdkVersion/dotnet-sdk-$sdkVersion-win-$platform.zip"
New-Item -ItemType Directory -Path $cacheRoot -Force | Out-Null
$stage = Join-Path $cacheRoot ('sdk-staging-' + [Guid]::NewGuid().ToString('N'))
$download = Join-Path $stage 'sdk.zip'
$unpacked = Join-Path $stage 'unpacked'
New-Item -ItemType Directory -Path $stage -Force | Out-Null
try {
    [Net.ServicePointManager]::SecurityProtocol =
        [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    Write-Host "[OptiBep] No functional .NET SDK found. Downloading official portable SDK $sdkVersion ($platform, ~284 MB)..."
    Write-Host "[OptiBep] Cache: $cache"
    $client = New-Object System.Net.WebClient
    try { $client.DownloadFile($uri, $download) }
    finally { $client.Dispose() }
    if ((Get-Item -LiteralPath $download).Length -lt 100MB) {
        throw 'The downloaded SDK archive is unexpectedly small.'
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($download, $unpacked)
    $binary = Join-Path $unpacked 'dotnet.exe'
    if (!(Test-Sdk $binary)) { throw 'Downloaded SDK could not run after extraction.' }

    if (Test-Path -LiteralPath $cache) {
        # Only our dedicated versioned cache can be removed; never system SDKs.
        $cacheRootFull = [IO.Path]::GetFullPath($cacheRoot).TrimEnd('\') + '\'
        if (!([IO.Path]::GetFullPath($cache)).StartsWith($cacheRootFull,
            [StringComparison]::OrdinalIgnoreCase)) {
            throw 'Unsafe SDK cache path.'
        }
        if (Test-Sdk (Join-Path $cache 'dotnet.exe')) {
            return (Join-Path $cache 'dotnet.exe')
        }
        Remove-Item -LiteralPath $cache -Recurse -Force
    }
    Move-Item -LiteralPath $unpacked -Destination $cache
    $resolved = Join-Path $cache 'dotnet.exe'
    if (!(Test-Sdk $resolved)) { throw 'SDK cache verification failed.' }
    Write-Host '[OptiBep] Portable SDK ready; future builds will reuse it.'
    return $resolved
}
catch {
    throw "Unable to prepare the portable .NET SDK: $($_.Exception.Message)"
}
finally {
    if (Test-Path -LiteralPath $stage) {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}
