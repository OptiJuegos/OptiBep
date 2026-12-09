param(
    [Parameter(Mandatory = $true)] [string] $GameDir,
    [Parameter(Mandatory = $true)] [string] $PluginPath
)
$ErrorActionPreference = 'Stop'
$cecilDll = Get-ChildItem (Join-Path $env:USERPROFILE '.nuget/packages/mono.cecil') -Directory |
    Sort-Object { [version] $_.Name } -Descending |
    ForEach-Object { Join-Path $_.FullName 'lib/net40/Mono.Cecil.dll' } |
    Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (!$cecilDll) { throw 'Restore an OptiBep project to obtain Mono.Cecil first.' }
Add-Type -Path $cecilDll
$coreDir = Join-Path $GameDir 'BepInEx/core'
$loader = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $coreDir 'BepInEx.Unity.Mono.dll'))
$plugin = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path -LiteralPath $PluginPath).Path)
try {
    $baseType = $loader.MainModule.Types | Where-Object FullName -eq 'BepInEx.Unity.Mono.BaseUnityPlugin'
    if (!$baseType) { throw 'The game does not have the expected BepInEx 6 Mono loader.' }
    $entry = $plugin.MainModule.Types | Where-Object FullName -eq 'OptiBep.Plugin'
    if (!$entry -or !$entry.IsPublic -or $entry.IsAbstract -or
        $entry.BaseType.FullName -ne $baseType.FullName -or
        $entry.BaseType.Scope.Name -ne $loader.Name.Name) {
        throw 'OptiBep entry point is not a discoverable BepInEx 6 Mono plugin.'
    }
    $attribute = $entry.CustomAttributes | Where-Object {
        $_.AttributeType.FullName -eq 'BepInEx.BepInPlugin' -and
        $_.AttributeType.Scope.Name -eq 'BepInEx.Core'
    }
    if (!$attribute) { throw 'The entry point lacks BepInEx 6 plugin metadata.' }
    foreach ($reference in $plugin.MainModule.AssemblyReferences | Where-Object {
        $_.Name -match '^(BepInEx|MonoMod\.|0Harmony$|Mono\.Cecil$)'
    }) {
        $path = Join-Path $coreDir ($reference.Name + '.dll')
        if (!(Test-Path -LiteralPath $path)) { throw "Missing loader dependency: $($reference.FullName)" }
        $dependency = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($path)
        try {
            if ($dependency.Name.FullName -ne $reference.FullName) {
                throw "Loader dependency mismatch: $($reference.FullName) versus $($dependency.Name.FullName)"
            }
        }
        finally { $dependency.Dispose() }
    }
    Write-Output "PASS: plugin metadata, Mono entry point, and loader dependencies match the game's BepInEx 6."
}
finally { $plugin.Dispose(); $loader.Dispose() }
