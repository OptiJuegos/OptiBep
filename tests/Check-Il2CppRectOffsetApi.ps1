param(
    [Parameter(Mandatory = $true)]
    [string] $InteropDir,
    [string] $PluginPath = "$PSScriptRoot/../IL2CPP/bin/Release/net6.0/OptiBep.IL2CPP.dll",
    [switch] $StrippedConstructors
)

# Inspect metadata without loading Unity or starting the game. With
# -StrippedConstructors, model games whose interop omits RectOffset constructors.
$ErrorActionPreference = 'Stop'
$cecilPackage = Join-Path $env:USERPROFILE '.nuget/packages/mono.cecil'
$cecilDll = Get-ChildItem -LiteralPath $cecilPackage -Directory |
    Sort-Object { [version] $_.Name } -Descending |
    ForEach-Object { Join-Path $_.FullName 'lib/net40/Mono.Cecil.dll' } |
    Where-Object { Test-Path -LiteralPath $_ } |
    Select-Object -First 1
if (!$cecilDll) {
    throw 'Mono.Cecil is missing from the NuGet cache. Restore the IL2CPP project first.'
}
Add-Type -Path $cecilDll

$unity = [Mono.Cecil.AssemblyDefinition]::ReadAssembly(
    (Join-Path $InteropDir 'UnityEngine.CoreModule.dll'))
$plugin = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path -LiteralPath $PluginPath).Path)
try {
    $rectOffset = $unity.MainModule.Types |
        Where-Object FullName -eq 'UnityEngine.RectOffset'
    if (!$rectOffset) { throw 'UnityEngine.RectOffset was not found in the target interop.' }

    $available = @($rectOffset.Methods |
        Where-Object { !$StrippedConstructors -or !$_.IsConstructor } |
        ForEach-Object { $_.FullName })
    $references = @($plugin.MainModule.GetMemberReferences() |
        Where-Object { $_.DeclaringType.FullName -eq 'UnityEngine.RectOffset' })
    if ($references.Count -eq 0) { throw 'No RectOffset API references found; check PluginPath.' }

    $missing = @($references |
        Where-Object { $_.FullName -notin $available } |
        ForEach-Object { $_.FullName })
    if ($missing.Count -gt 0) {
        throw ("Plugin requires unavailable RectOffset APIs:`n" + ($missing -join "`n"))
    }
    Write-Output "PASS: all $($references.Count) RectOffset API references are compatible."
}
finally {
    $plugin.Dispose()
    $unity.Dispose()
}
