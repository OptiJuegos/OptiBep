# OptiBep

OptiBep es un plugin de BepInEx para ajustar el rendimiento y la calidad gráfica de juegos hechos con Unity. Con **F6** podés abrir el menú dentro del juego, cambiar opciones en tiempo real, ver los FPS y guardar tus propios perfiles.

## Elegí tu versión

Usá la variante que coincida con el **runtime de Unity**, la **versión de BepInEx** y la **arquitectura del juego** (32 o 64 bits).

| Runtime | BepInEx | Versión del plugin | Carpeta del paquete |
| --- | --- | --- | --- |
| Mono | 5 | 2.1.10 | `Dist/BepInEx5/MONO/` |
| Mono | 6 | 2.1.10 | `Dist/MONO/` |
| IL2CPP | 6 con Il2CppInterop | 2.1.3 | `Dist/IL2CPP/` |

Cada carpeta contiene variantes `32 Bits` (x86) y `64 Bits` (x64). Si encontrás `GameAssembly.dll` junto al ejecutable y `<Juego>_Data/il2cpp_data/`, el juego usa IL2CPP. En juegos Mono, normalmente vas a encontrar los ensamblados administrados en `<Juego>_Data/Managed/`.

## Instalación en Windows

1. Conseguí el paquete correspondiente o generalo con las instrucciones de [compilación](#compilación-en-windows).
2. Si el paquete contiene solo el plugin, instalá primero la versión de BepInEx que corresponda. Los paquetes de BepInEx 5 siempre requieren este paso. Los paquetes completos de BepInEx 6 ya incluyen el cargador.
3. Copiá el contenido de la carpeta `32 Bits` o `64 Bits` a la raíz del juego, donde está el ejecutable. La DLL de OptiBep debe quedar dentro de `BepInEx/plugins/OptiBep/`. Si actualizás una instalación, reemplazá la versión anterior del plugin.
4. Iniciá el juego y presioná **F6** para abrir el menú. En IL2CPP, el primer arranque puede demorar mientras BepInEx genera los ensamblados de interoperabilidad.

## Qué podés configurar

- **Rendimiento y calidad.** Límite de FPS, VSync, resolución interna, sombras, antialiasing, texturas y distancia de dibujado.
- **Mundo y efectos.** Distancias de renderizado y animación, terreno, vegetación, luces, partículas y posprocesado.
- **Escenas 2D.** Diagnóstico de la escena y controles para partículas, luces URP 2D y efectos de cámara cuando están disponibles. En juegos con Futile, también podés ajustar el filtrado de los atlas.
- **Perfiles.** Probá **High**, **Balanced**, **Low End** o **Ultra Low End**, o guardá tus propios ajustes en JSON.
- **Contador de FPS.** Activá o desactivá **FPS counter** desde **Home**. El contador puede seguir visible con el menú cerrado.

### Resolución interna y modo de pantalla

En **Graphics**, la escala de resolución interna ajusta el tamaño al que se renderiza la imagen. Podés dejar el método en **Automatic** o elegir **URP/LWRP**, **HDRP**, **Built-in RT** o **Dynamic resolution**. La disponibilidad depende del pipeline y de cómo el juego usa sus cámaras. **Dynamic resolution** es experimental.

La sección **Resolution / Display** controla el tamaño de salida y el modo de ventana. Elegí un modo disponible, pulsá **Apply** y confirmá con **Keep**. Si pasan 15 segundos sin confirmar, OptiBep restaura el modo anterior.

### Dónde se guardan los ajustes

Los perfiles personalizados se guardan en `BepInEx/config/OptiBep/presets/` y se pueden compartir entre Mono e IL2CPP. Si falta `BepInEx/config/OptiBep/default.json`, OptiBep lo crea a partir del perfil **Low End**. La opción `AutoLoadDefaultPreset` controla la carga automática de ese archivo al iniciar.

La resolución de salida y el modo de ventana se guardan en la sección `[Display]` de la configuración del plugin. Los perfiles de rendimiento se pueden cambiar sin perder esos ajustes.

## Compilación en Windows

Desde la raíz del repositorio, ejecutá lo siguiente en Símbolo del sistema para generar todos los paquetes:

```bat
build.bat dist
```

Para compilar un solo runtime, usá `"build - mono.bat"` o `"build - il2cpp.bat"`. Los scripts generan las variantes de distribución en `Dist/` y pueden compilar sin una instalación del juego. La primera compilación puede descargar el SDK de .NET y las dependencias de NuGet.

El empaquetador usa los archivos de un cargador BepInEx 6 local cuando están disponibles. En su ausencia, genera paquetes que contienen el plugin y un archivo `README-INSTALL.txt`.

- [Distribución y configuración del SDK](DISTRIBUTION.md)
- [Documentación de Mono](Mono/README.md)
- [Documentación de IL2CPP](IL2CPP/README.md)

## Compatibilidad y problemas de inicio

Los controles disponibles y el impacto en los FPS dependen del juego, la escena y el equipo. La limitación de las limpiezas forzadas de memoria y recursos está disponible en Mono. La distribución IL2CPP requiere Il2CppInterop.

Si el menú no aparece con **F6**, comprobá que BepInEx haya cargado el plugin en su registro de inicio y que la DLL coincida con el runtime, el cargador y la arquitectura del juego.

## Licencia

[MIT](LICENSE).
