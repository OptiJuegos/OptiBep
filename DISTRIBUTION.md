# OptiBep distribution

Run **build.bat dist**, or invoke:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Build-Variants.ps1 -Runtime All
```

The builder now checks for a **working .NET SDK** rather than only checking
whether `dotnet.exe` is on PATH. If none exists, the first build downloads the
official Microsoft .NET SDK 10.0.300 (portable, approximately 284 MB) into
`%LOCALAPPDATA%\OptiBep\sdk\10.0.300-x64` on 64-bit Windows. It is reused
by subsequent builds, without requiring administrator access or changing the
machine's SDK installation. The first run needs an internet connection.
To select a different installed SDK, set `OPTIBEP_DOTNET` to the full
`dotnet.exe` path (or its directory); `OPTIBEP_DOTNET_OFFLINE=1` disables
the automatic download and reports a missing SDK instead.

The builder compiles architecture-specific plugins, then tries the **OptiBep V1.0 Unity**
BepInEx 6 runtime template for each matching architecture. If that directory
is missing, it can reuse an existing complete package in `Dist`, removing
the obsolete plugin in the staged copy and inserting the newly built DLL.
**The template is optional and must never block compilation.**

If both the V1.0 template and an existing full package are missing, the
builder publishes **plugin-only packages** (with a `README-INSTALL.txt`)
under exactly the same MONO/IL2CPP/32 Bits/64 Bits paths. Install BepInEx 6
separately before using one of those packages. The builder does not manufacture
or mislabel missing BepInEx loader files.

```text
Dist/
  MONO/
    32 Bits/
      winhttp.dll
      doorstop_config.ini
      BepInEx/
        core/...
        plugins/OptiBep/OptiBep.Mono.BepInEx6.dll
    64 Bits/                   (same structure, x64 files)
  IL2CPP/
    32 Bits/
      winhttp.dll
      doorstop_config.ini
      dotnet/...
      BepInEx/
        core/...
        plugins/OptiBep/OptiBep.IL2CPP.dll
    64 Bits/                   (same structure, x64 files)
  BepInEx5/
    MONO/
      32 Bits/
        README-INSTALL.txt
        BepInEx/plugins/OptiBep/OptiBep.dll
      64 Bits/                 (same structure, x64 plugin)
```

**Important:** BepInEx 5 stays separate and remains compiled for x86 and
x64 Mono. The BepInEx 5 folders are intentionally **plugin-only**: install
the official BepInEx 5 loader that matches the game first. Do not mix
BepInEx 5 and 6 files in one game installation.

For BepInEx 6, copy the contents of the relevant `32 Bits` or `64 Bits`
folder into the Unity game's root folder. Start the game once to create
BepInEx configuration and, on IL2CPP, interop files.

Commands `build - mono.bat` and `build - il2cpp.bat` rebuild only their
respective packages, preserving the others. The last known six flat
`Dist/*BepInEx*-x86/x64` directories are retired only if they contain
exactly one generated DLL, so unrelated files are not deleted.

Distribution artifacts in `Dist/` are ignored by Git. The V1.0 templates
are optional local input files; a clean checkout without them can still
compile and publish plugin-only variants. Optional legacy IL2CPP pre.1 support requires
its separate source project and is not silently substituted with modern
BepInEx 6.
