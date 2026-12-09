param(
    [Parameter(Mandatory = $true)] [string] $GamePath
)

# Compatibility fix for BepInEx 6.0.0-be.788 on Unity Mono games whose
# shipped, stripped mscorlib omits System.Reflection.Module.GetPEKind.
# Only touches BepInEx.Preloader.Core.dll; preserves its full original copy.
$ErrorActionPreference = 'Stop'
$game = [IO.Path]::GetFullPath($GamePath)
$core = Join-Path $game 'BepInEx\core'
$dll = Join-Path $core 'BepInEx.Preloader.Core.dll'
$cecil = Join-Path $core 'Mono.Cecil.dll'
$mscorlib = Get-ChildItem -LiteralPath $game -Filter 'mscorlib.dll' -Recurse -File |
    Where-Object { $_.FullName -like '*_Data\Managed\mscorlib.dll' } |
    Select-Object -First 1 -ExpandProperty FullName
if (!(Test-Path -LiteralPath $dll -PathType Leaf) -or
    !(Test-Path -LiteralPath $cecil -PathType Leaf) -or !$mscorlib) {
    throw 'BepInEx preloader, Cecil, or game mscorlib was not found.'
}
$gameExe = Get-ChildItem -LiteralPath $game -Filter '*.exe' -File |
    Where-Object { $_.Name -notmatch 'UnityCrashHandler' } |
    Select-Object -First 1
if ($gameExe -and (Get-Process -Name $gameExe.BaseName -ErrorAction SilentlyContinue)) {
    throw 'Game is running. Close it before changing the preloader.'
}

Add-Type -Path $cecil
$assembly = $null
$runtime = $null
$temp = Join-Path $core ('BepInEx.Preloader.Core.' + [Guid]::NewGuid().ToString('N') + '.tmp')
try {
    $runtime = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($mscorlib)
    $module = $runtime.MainModule.Types |
        Where-Object { $_.FullName -eq 'System.Reflection.Module' } |
        Select-Object -First 1
    if (!$module) { throw 'Cannot verify System.Reflection.Module in game mscorlib.' }
    if (@($module.Methods | Where-Object { $_.Name -eq 'GetPEKind' }).Count -gt 0) {
        throw 'Game mscorlib already exports GetPEKind. This patch is not appropriate.'
    }
    $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($dll)
    $platform = $assembly.MainModule.Types |
        Where-Object { $_.FullName -eq 'BepInEx.Preloader.Core.PlatformUtils' } |
        Select-Object -First 1
    $method = $platform.Methods | Where-Object { $_.Name -eq 'SetPlatform' } |
        Select-Object -First 1
    if (!$method -or !$method.HasBody) { throw 'Unexpected BepInEx core version (SetPlatform unavailable).' }
    $instructions = $method.Body.Instructions
    $callIndices = @()
    for ($i = 0; $i -lt $instructions.Count; $i++) {
        $instruction = $instructions[$i]
        if ($instruction.OpCode.Name -eq 'callvirt' -and $instruction.Operand -and
            $instruction.Operand.ToString() -eq
            'System.Void System.Reflection.Module::GetPEKind(System.Reflection.PortableExecutableKinds&,System.Reflection.ImageFileMachine&)') {
            $callIndices += $i
        }
    }
    if ($callIndices.Count -ne 1) {
        throw ('Expected one GetPEKind call, found ' + $callIndices.Count +
            '. Not changing the preloader.')
    }
    $call = $callIndices[0]
    # This exact be.788 block checks only whether the managed PE header
    # belongs to ARM. On Windows x64 it can be safely bypassed. Detect the
    # neighboring IL explicitly to avoid rewriting an unknown version.
    $from = $call - 5
    $to = $call + 7
    if ($from -lt 0 -or $to -ge $instructions.Count -or
        $instructions[$from].OpCode.Name -ne 'ldtoken' -or
        $instructions[$from].Operand.ToString() -ne 'System.Object' -or
        $instructions[$to].OpCode.Name -ne 'stloc.0' -or
        $instructions[$to + 1].OpCode.Name -ne 'ldloc.0' -or
        $instructions[$to + 2].Operand.ToString() -ne
            'System.Void MonoMod.Utils.PlatformHelper::set_Current(MonoMod.Utils.Platform)') {
        throw 'BepInEx platform-check IL layout differs from the verified be.788 version.'
    }
    # Remove the entire PE-kind probe, including its ARM branch, leaving
    # the original platform flags to be passed to PlatformHelper.set_Current.
    for ($i = $from; $i -le $to; $i++) {
        $instructions[$i].OpCode = [Mono.Cecil.Cil.OpCodes]::Nop
        $instructions[$i].Operand = $null
    }
    $assembly.Write($temp)
}
finally {
    if ($assembly) { $assembly.Dispose() }
    if ($runtime) { $runtime.Dispose() }
}
if (!(Test-Path -LiteralPath $temp -PathType Leaf)) {
    throw 'Failed to generate a patched preloader; the original is unchanged.'
}
try {
    $check = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($temp)
    try {
        $type = $check.MainModule.Types |
            Where-Object { $_.FullName -eq 'BepInEx.Preloader.Core.PlatformUtils' } |
            Select-Object -First 1
        $method = $type.Methods | Where-Object { $_.Name -eq 'SetPlatform' } |
            Select-Object -First 1
        $references = @($method.Body.Instructions | Where-Object {
            $_.Operand -and $_.Operand.ToString().Contains('Module::GetPEKind')
        })
        if ($references.Count -gt 0) { throw 'GetPEKind still referenced in patched IL.' }
    }
    finally { $check.Dispose() }

    $backup = $dll + '.before-GetPEKind-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.bak'
    if (Test-Path -LiteralPath $backup) { throw 'Backup path collision.' }
    Copy-Item -LiteralPath $dll -Destination $backup -ErrorAction Stop
    try {
        Copy-Item -LiteralPath $temp -Destination $dll -Force -ErrorAction Stop
    }
    catch {
        Copy-Item -LiteralPath $backup -Destination $dll -Force
        throw
    }
    Write-Host '[OptiBep] BepInEx preloader GetPEKind compatibility patch applied.'
    Write-Host ('Original backup: ' + $backup)
    Write-Host ('Patched SHA256: ' + (Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash)
}
finally {
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Force }
}
