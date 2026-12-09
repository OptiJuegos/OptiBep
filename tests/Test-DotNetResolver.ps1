$ErrorActionPreference = 'Stop'
$script = Join-Path $PSScriptRoot '../scripts/Resolve-DotNet.ps1'
$previousSdk = $env:OPTIBEP_DOTNET
$previousOffline = $env:OPTIBEP_DOTNET_OFFLINE
try {
    Remove-Item Env:OPTIBEP_DOTNET -ErrorAction SilentlyContinue
    $env:OPTIBEP_DOTNET_OFFLINE = '1'
    $resolved = & $script -NoDownload
    if (!(Test-Path -LiteralPath $resolved -PathType Leaf)) {
        throw "Resolver returned an invalid path: $resolved"
    }
    $version = & $resolved --version
    if ($LASTEXITCODE -ne 0 -or !$version) {
        throw "Resolved SDK could not run: $resolved"
    }
    Write-Host "PASS: SDK discovery works without downloading ($version)."

    $env:OPTIBEP_DOTNET = $resolved
    if ((& $script -NoDownload) -ne $resolved) {
        throw 'Explicit SDK override did not resolve to the same SDK.'
    }
    Write-Host 'PASS: OPTIBEP_DOTNET override.'

    $env:OPTIBEP_DOTNET = 'Z:\OptiBep-Invalid-DotNet\dotnet.exe'
    $rejected = $false
    try { & $script -NoDownload | Out-Null }
    catch {
        if ($_.Exception.Message -match 'OPTIBEP_DOTNET') { $rejected = $true }
        else { throw }
    }
    if (!$rejected) { throw 'Broken explicit SDK override was incorrectly accepted.' }
    Write-Host 'PASS: broken override rejected without a download.'
}
finally {
    if ($null -eq $previousSdk) {
        Remove-Item Env:OPTIBEP_DOTNET -ErrorAction SilentlyContinue
    } else { $env:OPTIBEP_DOTNET = $previousSdk }
    if ($null -eq $previousOffline) {
        Remove-Item Env:OPTIBEP_DOTNET_OFFLINE -ErrorAction SilentlyContinue
    } else { $env:OPTIBEP_DOTNET_OFFLINE = $previousOffline }
}
