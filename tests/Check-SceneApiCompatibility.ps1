param(
    [Parameter(Mandatory = $true)] [string] $UnityAssemblyPath,
    [Parameter(Mandatory = $true)] [string] $PluginPath
)
$ErrorActionPreference = 'Stop'
$cecilDll = Get-ChildItem (Join-Path $env:USERPROFILE '.nuget/packages/mono.cecil') -Directory |
    Sort-Object { [version] $_.Name } -Descending |
    ForEach-Object { Join-Path $_.FullName 'lib/net40/Mono.Cecil.dll' } |
    Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (!$cecilDll) { throw 'Restore an OptiBep project to obtain Mono.Cecil first.' }
Add-Type -Path $cecilDll
$unity = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path -LiteralPath $UnityAssemblyPath).Path)
$plugin = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path -LiteralPath $PluginPath).Path)
try {
    $references = @($plugin.MainModule.GetMemberReferences() | Where-Object {
        $_ -is [Mono.Cecil.MethodReference] -and $_.DeclaringType.Namespace -eq 'UnityEngine.SceneManagement'
    })
    if ($references.Count -eq 0) { throw 'No scene API references found; check PluginPath.' }
    foreach ($reference in $references) {
        $type = $unity.MainModule.Types | Where-Object FullName -eq $reference.DeclaringType.FullName
        $method = $type.Methods | Where-Object FullName -eq $reference.FullName
        if (!$method) { throw "Missing scene API: $($reference.FullName)" }
        if ($reference.Name -eq 'get_handle') {
            throw 'Direct Scene.handle calls are version-dependent; use the compatible scene reader.'
        }
    }
    Write-Output "PASS: $($references.Count) scene API references match the game's Unity assembly; no direct Scene.handle calls."
}
finally { $plugin.Dispose(); $unity.Dispose() }
