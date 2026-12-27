# Mirador

Si vas a continuar el desarrollo en otro equipo, empieza por [AGENTS.md](AGENTS.md) y [RENDIMIENTO.md](RENDIMIENTO.md).

Superposición de Twitch y OBS para Windows 11 y Linux. El contador muestra espectadores simultáneos. El micrófono refleja el botón de silencio de una fuente de OBS. El chat público de Twitch funciona en una ventana independiente y admite emotes animados y estáticos.

## Mirador 2.5

En **Chat → Rendimiento del chat**, elige una política para cada perfil. Los perfiles de la 2.4 mantienen la calidad original al abrirlos o importarlos. Los límites son de refresco de animaciones. El juego, las consultas de espectadores y los avisos de OBS siguen su propia cadencia.

| Modo | Cuándo usarlo |
|---|---|
| Calidad original | Predeterminado. Conserva la reproducción normal de la plataforma. |
| Automático | Adapta el refresco a la cantidad de animaciones visibles y al coste de dibujarlas. |
| Equilibrado | Limita los repintados de animación a unos 30 por segundo. |
| Competitivo | Limita los repintados de animación a unos 20 por segundo. |
| Ahorro | Limita los repintados de animación a unos 10 por segundo. |

Con **Diagnóstico → Medir rendimiento durante 3 s** puedes ver el tiempo de CPU expresado como porcentaje de un núcleo, memoria residente, actividad del chat, espacio de la caché en disco y tiempo de respuesta de OBS. La medición abarca el proceso de la interfaz con los ajustes abiertos. La consulta opcional a OBS mide una petición de lectura después de autenticar. Consulta los [resultados y el método de prueba](RENDIMIENTO.md).

Se reutilizan los fotogramas escalados de GIF idénticos en Windows y se comparte su decodificación en Linux. Ambos clientes limitan el redibujado a las zonas animadas cuando el contenido está estable. Windows recibe eventos al cambiar de ventana y mantiene una comprobación periódica de respaldo.

## Configuración

El panel oscuro reúne General, Superposición, Chat, Twitch, OBS, Perfiles, Atajos y Diagnóstico. Los cambios visuales se previsualizan en el escritorio. Guarda y bloquea para dejar pasar los clics al juego.

- **Superposición.** Elige orientación, ajuste a los bordes, iconos o texto, opacidad de cada indicador y si deben ocultarse las salidas inactivas.
- **Chat.** Ajusta fuente, sombra, contorno, separación, opacidad y desvanecimiento. Los tamaños de emotes e insignias son independientes. Puedes resaltar menciones, mostrar a quién responde cada mensaje y cambiar los colores de moderadores, VIP y suscriptores.
- **Perfiles.** Asigna nombres de aplicación a los cinco perfiles. La detección es opcional. Funciona con el proceso en Windows, la clase de ventana mediante `xprop` en X11 y un script de KWin 6 en KDE Wayland. Otros escritorios Wayland pueden requerir el cambio manual. Exporta el perfil guardado a JSON para importarlo en otro equipo. El archivo incluye la fuente de audio y los ajustes visuales. Excluye credenciales, reglas locales, canal y combinaciones de teclas.
- **OBS.** Tras seleccionar una fuente puedes habilitar escena, duración de grabación y emisión, bitrate, fotogramas omitidos y avisos. Estos datos se consultan cada dos segundos. El aviso de interrupción se basa en los eventos de OBS y puede no distinguir una parada manual si falta el evento de transición.
- **General.** El inicio con el sistema y las consultas de actualizaciones en GitHub son opcionales. Puedes descargar el paquete estable y verificar su SHA-256 sin ejecutarlo. La instalación es manual.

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

Con los iconos compactos desactivados, REC en rojo indica grabación y LIVE en verde indica emisión desde OBS. Pueden encenderse a la vez. Gris indica inactividad y un signo de interrogación indica que falta información. PAUSA en amarillo indica una grabación pausada. Los puntos suspensivos en amarillo indican una transición o reconexión. LIVE refleja la salida de OBS y no confirma que Twitch esté recibiendo el vídeo.

En OBS activa el servidor WebSocket 5 y busca la fuente desde Mirador. La conexión es local y de solo lectura. Para evitar que los espectadores vean la superposición, captura el juego o la ventana y comprueba la previsualización. El modo exclusivo de algunos juegos puede ocultar ventanas externas.

Consulta [LEEME.txt](LEEME.txt) para conectar la API oficial de Twitch, configurar OBS y entender las fuentes de respaldo.

## Perfiles por juego

Elige **Perfiles** en el icono de la bandeja o usa el selector de Linux. Renombra el primer perfil, coloca las ventanas y guarda. Al seleccionar un perfil nuevo se copia el actual. Ajusta la copia para otro juego. Puedes conservar cinco distribuciones y Mirador abre la última que usaste.

Cada perfil incluye las posiciones, el color del contador, los tamaños de letra, la fuente de OBS, el intervalo de actualización y los ajustes del chat. El canal y las credenciales se comparten en el mismo equipo.

Con las ventanas bloqueadas, usa **Ctrl + Mayús + 1** hasta **Ctrl + Mayús + 5**. En KDE activa los atajos desde Atajos con `dbus-python` instalado. En otros escritorios de Linux asigna tus combinaciones al comando `/ruta/a/Mirador --perfil 1` cambiando el número. En Windows, el menú indica si otro programa ocupa un atajo.

En Windows abre **Perfiles → Configurar atajos** desde la bandeja. En KDE abre **Atajos → Configurar atajos** con los atajos globales activados. Pulsa en cada campo y teclea una combinación. Guarda los cinco juntos para poder intercambiarlos. Puedes quitar un atajo con Supr en Windows o con la X en KDE.

## Chat de Twitch

Mirador usa las posiciones que Twitch marca en cada mensaje para los emotes animados y estáticos. Si la descarga falla se conserva el texto. Las etiquetas doradas muestran los roles simultáneos, por ejemplo `[MOD] [SUB 12m]`. Las imágenes de las insignias sustituyen las etiquetas al cargarse y conservan la antigüedad de la suscripción. Mirador usa Helix con sesión y consulta el catálogo público de IVR si falta la sesión o falla Helix. La caché mantiene hasta 256 imágenes con un presupuesto estimado de 32 MiB en memoria. En disco conserva hasta 1024 archivos o 64 MiB durante 30 días. Comprueba su integridad al leerlos y descarta las entradas dañadas. Los catálogos de nombres e identificadores ocupan hasta 16 MiB adicionales en disco. Se reutilizan durante diez minutos y pueden servir de respaldo durante siete días ante errores de red. La caché no guarda conversaciones. Puedes vaciarla con Mirador cerrado siguiendo [LEEME.txt](LEEME.txt). Los GIF se reproducen mientras están visibles y se detienen cuando salen del chat.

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

Sube primero el código a `main` en Forgejo. Crea una etiqueta nueva en ese commit y envíala de una en una. Por ejemplo, para la versión 2.3 ejecuta

```sh
git tag -a v2.3 -m "Mirador 2.3"
git push forgejo refs/tags/v2.3
```

El espejo de Forgejo envía la etiqueta a GitHub. [GitHub Actions](https://github.com/Gente-del-Condado/mirador/actions/workflows/release.yml) usa ese commit para compilar ambos paquetes y ejecutar las pruebas. Acepta versiones como `v1.10`, `2.0.1` y `v2.0.1-rc.1`. Las versiones con sufijo se marcan como preliminares. La versión de la interfaz y de los paquetes se toma de la etiqueta.

El flujo comprueba que la etiqueta apunta al mismo commit en ambos servidores. Prepara dos borradores con el ZIP de Windows, el TAR.GZ de Linux y `SHA256SUMS`. Comprueba los adjuntos antes de publicar en [Forgejo](https://gentedelcondado.es/forgejo/wolfbelmi88/mirador/releases) y [GitHub](https://github.com/Gente-del-Condado/mirador/releases). Si se interrumpe una subida, reintenta el trabajo fallido en Actions para conservar los mismos paquetes. Se respetan las releases manuales y se detiene la publicación si cambian las sumas o faltan archivos en una versión ya publicada.

Las ejecuciones en `main` generan paquetes de prueba y consultan los permisos sin publicar. Para probar también la subida, selecciona `main` en **Run workflow**. Esta prueba manual sube los tres archivos a un borrador temporal en cada servidor, verifica los adjuntos y retira los borradores sin publicar ni crear etiquetas. Si seleccionas una etiqueta se intentará publicar esa versión.

El espejo debe incluir las etiquetas. GitHub Actions utiliza su token temporal y el secreto de repositorio `FORGEJO_TOKEN` con lectura y escritura de repositorio solo en `wolfbelmi88/mirador`. Limita el acceso de escritura y la creación de etiquetas a personas de confianza. Para probar la compilación local con Git, Python 3.10+, SDK .NET 8, zip y las herramientas GNU de Linux, ejecuta `python3 ci/build.py v2.5 dist/prueba` desde la raíz. La compilación usa los archivos del índice de Git.
