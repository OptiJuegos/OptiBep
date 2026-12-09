param(
    [Parameter(Mandatory = $true)] [string] $Project,
    [ValidateSet(5, 6)] [int] $BepInExMajor = 5,
    [string] $InteropDir
)

$ErrorActionPreference = 'Stop'
try {
    $projectPath = [IO.Path]::GetFullPath($Project)
    if (!(Test-Path -LiteralPath $projectPath -PathType Leaf)) {
        throw "Project not found: $projectPath"
    }
    $dotnet = & (Join-Path $PSScriptRoot 'Resolve-DotNet.ps1')
    $arguments = @('build', $projectPath, '-c', 'Release')
    if ($projectPath -match 'OptiBep\.Mono\.csproj$') {
        $arguments += "-p:BepInExMajor=$BepInExMajor"
    }
    if ($InteropDir) {
        $arguments += "-p:InteropDir=$InteropDir"
    }
    & $dotnet @arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed with exit code $LASTEXITCODE"
    }
    exit 0
}
catch {
    [Console]::Error.WriteLine('[OptiBep] ' + $_.Exception.Message)
    exit 1
}
