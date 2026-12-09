# IL2CPP compile references

`interop/` holds a local baseline of generated Unity and IL2CPP framework proxy
assemblies. The baseline was copied from the installed Gang Beasts interop
(Unity 2021.3.33f1). It contains no game assemblies such as `Assembly-CSharp.dll`.

These files allow the source bundle to compile without an installed game or an
absolute game path. Keep this directory when copying the project to another
location. BepInEx and Il2CppInterop build dependencies still restore through NuGet.
The BepInEx package version is fixed to `6.0.0-be.788`, the version already used
by the project, so fresh restores do not need to discover a floating version.

These proxies are compile-time references (`Private=false`). Do not copy them
into another game's `interop` directory; at runtime the plugin uses that game's
own generated assemblies. A local baseline is not a guarantee that every API
exists or works in every game.

To compile against a specific game's proxy set, use `-p:InteropDir="X:/Game/BepInEx/interop"`
or set `BEPINEX_INTEROP`. An explicit `InteropDir` takes priority over the environment
variable, which takes priority over this local baseline.
