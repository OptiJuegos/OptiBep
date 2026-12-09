param(
    [Parameter(Mandatory = $true)] [string] $InteropDir,
    [string] $PluginPath = "$PSScriptRoot/../IL2CPP/bin/Release/net6.0/OptiBep.IL2CPP.dll"
)
$ErrorActionPreference = 'Stop'
$cecilDll = Get-ChildItem (Join-Path $env:USERPROFILE '.nuget/packages/mono.cecil') -Directory |
    Sort-Object { [version] $_.Name } -Descending |
    ForEach-Object { Join-Path $_.FullName 'lib/net40/Mono.Cecil.dll' } |
    Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (!$cecilDll) { throw 'Restore the IL2CPP project to obtain Mono.Cecil first.' }
Add-Type -Path $cecilDll
$unity = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $InteropDir 'UnityEngine.IMGUIModule.dll'))
$plugin = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path -LiteralPath $PluginPath).Path)
try {
    $references = @($plugin.MainModule.GetMemberReferences() | Where-Object {
        $_.DeclaringType.FullName -in 'UnityEngine.GUILayout', 'UnityEngine.GUILayoutUtility'
    })
    if ($references.Count -eq 0) { throw 'No layout references found; check PluginPath.' }
    $failures = @(
        foreach ($reference in $references) {
            $type = $unity.MainModule.Types | Where-Object FullName -eq $reference.DeclaringType.FullName
            $method = $type.Methods | Where-Object FullName -eq $reference.FullName
            if (!$method) { "Missing layout API: $($reference.FullName)"; continue }
            # Unstripping can leave a method present but implemented as a throw.
            if ($method.HasBody -and ($method.Body.Instructions | Where-Object {
                $_.OpCode.Name -eq 'ldstr' -and $_.Operand -eq 'Method unstripping failed'
            })) { "Unusable layout API: $($reference.FullName)" }
        }
    )
    if ($failures.Count -gt 0) { throw ($failures -join "`n") }
    Write-Output "PASS: all $($references.Count) layout API references exist without unstripping failure stubs."
}
finally { $plugin.Dispose(); $unity.Dispose() }
