# Mirador

Superposición de Twitch y OBS para Windows 11 y Linux. El contador muestra espectadores simultáneos. El micrófono refleja el botón de silencio de una fuente de OBS. El chat público de Twitch funciona en una ventana independiente y admite emotes animados y estáticos.

## Empezar

En **Windows** cierra las versiones anteriores y abre `Mirador.exe`. En **Linux** descomprime el paquete y ejecuta `./Mirador`. En ambos sistemas escribe el canal y guarda. Abre los ajustes desde el icono violeta de la bandeja del sistema.

| Acción | Windows | Linux |
| --- | --- | --- |
| Editar el contador | Ctrl + Alt + F9 | Abre Mirador otra vez |
| Editar el chat | Ctrl + Alt + F10 | Pestaña Chat o `./Mirador --chat` |
| Mover una ventana | Arrastra la zona violeta | Arrastra la zona violeta |
| Ajustar la letra | Rueda del ratón | Rueda del ratón |
| Redimensionar el chat | Esquina inferior derecha | Esquina inferior derecha |
| Bloquear y dejar pasar los clics | Repite el atajo o guarda | Guardar y bloquear |

En Wayland puedes elegir el monitor del chat y del contador por separado. El micrófono acompaña al contador. Verde indica que la fuente está sin silenciar en OBS, rojo indica silencio y gris indica que falta información. El indicador no comprueba el interruptor físico del micrófono.

Junto al micrófono, REC en rojo indica grabación y LIVE en verde indica emisión desde OBS. Pueden encenderse a la vez. Gris indica inactividad y un signo de interrogación indica que falta información. PAUSA en amarillo indica una grabación pausada. Los puntos suspensivos en amarillo indican una transición o reconexión. LIVE refleja la salida de OBS y no confirma que Twitch esté recibiendo el vídeo.

En OBS activa el servidor WebSocket 5 y busca la fuente desde Mirador. La conexión es local y de solo lectura. Para evitar que los espectadores vean la superposición, captura el juego o la ventana y comprueba la previsualización. El modo exclusivo de algunos juegos puede ocultar ventanas externas.

Consulta [LEEME.txt](LEEME.txt) para conectar la API oficial de Twitch, configurar OBS y entender las fuentes de respaldo.

## Perfiles por juego

Elige **Perfiles** en el icono de la bandeja o usa el selector de Linux. Renombra el primer perfil, coloca las ventanas y guarda. Al seleccionar un perfil nuevo se copia el actual. Ajusta la copia para otro juego. Puedes conservar cinco distribuciones y Mirador abre la última que usaste.

Cada perfil incluye las posiciones, el color del contador, los tamaños de letra, la fuente de OBS, el intervalo de actualización y los ajustes del chat. El canal y las credenciales se comparten en el mismo equipo.

Con las ventanas bloqueadas, usa **Ctrl + Mayús + 1** hasta **Ctrl + Mayús + 5**. En KDE activa los atajos desde Diagnóstico con `dbus-python` instalado. En otros escritorios de Linux asigna tus combinaciones al comando `/ruta/a/Mirador --perfil 1` cambiando el número. En Windows, el menú indica si otro programa ocupa un atajo.

En Windows abre **Perfiles → Configurar atajos** desde la bandeja. En KDE abre **Diagnóstico → Configurar atajos** con los atajos globales activados. Pulsa en cada campo y teclea una combinación. Guarda los cinco juntos para poder intercambiarlos. Puedes quitar un atajo con Supr en Windows o con la X en KDE.

## Chat de Twitch

Mirador usa las posiciones que Twitch marca en cada mensaje para los emotes animados y estáticos. Si la descarga falla se conserva el texto. Las etiquetas doradas muestran los roles simultáneos, por ejemplo `[MOD] [SUB 12m]`. Las imágenes de las insignias sustituyen las etiquetas al cargarse y conservan la antigüedad de la suscripción. Mirador usa Helix con sesión y consulta el catálogo público de IVR si falta la sesión o falla Helix. Las imágenes se mantienen en una caché de 256 entradas. Los GIF se reproducen mientras están visibles y se detienen cuando salen del chat.

Además de Twitch, se consultan los catálogos globales y del canal de **7TV, BetterTTV y FrankerFaceZ**. Escribe el nombre exacto de cada emote, separado por espacios. Twitch tiene prioridad sobre los demás. Cuando hay coincidencias entre terceros, primero se buscan los del canal y luego los globales. Dentro de cada grupo el orden es 7TV, BTTV y FFZ.

Al conectarse al chat, Mirador consulta los servicios externos con el identificador público del canal. No les envía el texto de los mensajes ni la sesión de Twitch. Los emotes se descargan cuando aparecen. Los catálogos se cargan al entrar al chat. Al terminar la carga se actualizan los mensajes visibles. Los emotes globales de Twitch también se reconocen por nombre con el catálogo de IVR. No se incluyen las imágenes de los proveedores en los paquetes.

## Compilar

### Windows

Ejecuta `Compilar.cmd` en Windows 11 x64 con .NET Framework 4.8. Se genera `Mirador.exe`. El binario no está firmado.

### Linux

Usa el SDK .NET 8, Python 3 y PySide6. Para la capa nativa de Wayland necesitas un compositor compatible con `zwlr_layer_shell_v1` y el módulo QML `org.kde.layershell` de LayerShellQt. Es preferible usar PySide6 y Qt de la misma distribución. Se puede seleccionar X11 o XWayland mediante `QT_QPA_PLATFORM=xcb` si hay un servidor X disponible. La prioridad sobre juegos depende del compositor.

```sh
./Linux/compilar.sh
./Linux/Mirador
```

Para ejecutar el paquete ya compilado basta con el runtime .NET 8 o posterior y las dependencias gráficas. `secret-tool` es opcional para el almacenamiento de credenciales. Para crear los dos paquetes desde Linux, compila el ejecutable de Windows y usa `./empaquetar.sh /ruta/a/Mirador.exe`.

## Pruebas

[Pruebas de integración y controles](Pruebas/LEEME.txt) · [Resultados de las pruebas](PRUEBAS.md)

Los binarios se generan en `dist/` y quedan fuera del historial de Git. No subas tus credenciales, tu configuración personal ni los códigos de autorización de Twitch.

## Publicar una versión

Sube primero el código a `main` en Forgejo. Crea una etiqueta nueva en ese commit y envíala de una en una. Por ejemplo, para la versión 1.11 ejecuta

```sh
git tag -a v1.11 -m "Mirador 1.11"
git push forgejo refs/tags/v1.11
```

El espejo de Forgejo envía la etiqueta a GitHub. [GitHub Actions](https://github.com/Gente-del-Condado/mirador/actions/workflows/release.yml) usa ese commit para compilar ambos paquetes y ejecutar las pruebas. Acepta versiones como `v1.10`, `2.0.1` y `v2.0.1-rc.1`. Las versiones con sufijo se marcan como preliminares. La versión de la interfaz y de los paquetes se toma de la etiqueta.

El flujo comprueba que la etiqueta apunta al mismo commit en ambos servidores. Prepara dos borradores con el ZIP de Windows, el TAR.GZ de Linux y `SHA256SUMS`. Comprueba los adjuntos antes de publicar en [Forgejo](https://gentedelcondado.es/forgejo/wolfbelmi88/mirador/releases) y [GitHub](https://github.com/Gente-del-Condado/mirador/releases). Si se interrumpe una subida, reintenta el trabajo fallido en Actions para conservar los mismos paquetes. Se respetan las releases manuales y se detiene la publicación si cambian las sumas o faltan archivos en una versión ya publicada.

Las ejecuciones en `main` generan paquetes de prueba y consultan los permisos sin publicar. Para probar también la subida, selecciona `main` en **Run workflow**. Esta prueba manual sube los tres archivos a un borrador temporal en cada servidor, verifica los adjuntos y retira los borradores sin publicar ni crear etiquetas. Si seleccionas una etiqueta se intentará publicar esa versión.

El espejo debe incluir las etiquetas. GitHub Actions utiliza su token temporal y el secreto de repositorio `FORGEJO_TOKEN` con lectura y escritura de repositorio solo en `wolfbelmi88/mirador`. Limita el acceso de escritura y la creación de etiquetas a personas de confianza. Para probar la compilación local con Git, Python 3.10+, SDK .NET 8, zip y las herramientas GNU de Linux, ejecuta `python3 ci/build.py v1.10 dist/prueba` desde la raíz. La compilación usa los archivos del índice de Git.
