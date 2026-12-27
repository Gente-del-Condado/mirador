# Pruebas de Mirador 2.5

## Resultados con OBS grabando y el chat animado

| Sistema | Versión | FPS medianos | FPS del 1 % más lento | Tiempo de CPU del chat por pasada, mediana | Fotogramas omitidos al renderizar / saltados al codificar en OBS |
|---|---|---:|---:|---:|---:|
| Linux | 2.4 | 240,95 | 124,38 | 624,3 ms | 0 / 0 |
| Linux | 2.5 | 244,60 | 125,35 | 291,4 ms | 0 / 0 |
| Windows 11 VM | 2.4 | 7,85 | 4,42 | 679,7 ms | 1 / 0 |
| Windows 11 VM | 2.5 | 8,04 | 5,58 | 429,7 ms | 0 / 0 |

En Linux la variación de FPS fue del 1,52 % y el tiempo de CPU del chat bajó un 53,3 %. En Windows 11 VM la variación de FPS fue del 2,51 % y el tiempo de CPU del chat bajó un 36,8 %.

El ahorro de CPU es más claro que la diferencia en FPS. Los contadores son del proceso de la prueba de chat. El consumo total del equipo incluye el juego, la composición del escritorio y OBS. En Windows solo cinco intervalos por versión forman el 1 % más lento. La VM no representa una GPU física.

En una serie previa de Linux se obtuvieron 238,91 y 243,87 FPS con un ahorro de CPU del 54,0 %. Después se agrupó la actualización del contador de mensajes por lote y se repitió la serie completa de Linux para la tabla. El juego usó mensajes ya cargados en ambas series.

## Comparación 3D de 2.4 y 2.5

La referencia es la distribución v2.4 descargada de GitHub. Se usaron los binarios locales de 2.5 con el ajuste predeterminado Calidad original. El objetivo es aislar el cambio de versión con las mismas animaciones. Esta prueba no mide el coste frente a jugar sin Mirador.

En cada sistema se hizo una grabación continua en OBS Studio 33.0.3 a 960 × 600, 30 FPS, H.264 por x264. El cliente de Luanti 5.15.2 ejecutó Minetest Game con semilla fija 248826, cámara giratoria, terreno, sombras y vegetación en movimiento. Se usó una escena aislada en OBS. En Linux se capturó la ventana mediante FFmpeg y una entrada local en OBS, en Windows con captura de ventana. Linux usó la Radeon RX 550 bajo KWin y XWayland. La VM de Windows 11 por RDP tuvo cuatro CPU virtuales, 8 GiB y renderizado Mesa por software. Las dos pruebas se ejecutaron por separado.

Se alternaron cuatro pasadas por versión en cada sistema. A corresponde a 2.4 y B a 2.5. Windows siguió el orden ABBA BAAB y Linux BAAB ABBA. Cada pasada incluyó doce intervalos de al menos un segundo. El chat de 630 × 550 dibujó diez filas con tres copias por fila del mismo GIF de 7TV, registradas con 30 identificadores. Se probaron las clases de dibujo de cada distribución con datos locales. La comparación no incluye descargas de emotes, un chat público en vivo ni todos los paneles. El contenido repetido favorece la reutilización. Los mensajes de una emisión real pueden ser más variados.

El cliente de Luanti registró en microsegundos el tiempo entre actualizaciones. Para cada pasada se dividieron las actualizaciones entre el tiempo observado. La tabla principal muestra la mediana de las cuatro tasas. Para el 1 % bajo se agruparon los intervalos de una misma versión y sistema y se convirtió a FPS la duración media del 1 % más lento, redondeando el número de intervalos hacia arriba. La tasa mínima es la inversa del intervalo más largo. Estos valores corresponden al bucle del cliente, sin medir la latencia de pantalla. Los contadores de OBS proceden de las diferencias entre el inicio y final de cada ventana de medición.

La CPU del proceso de chat se contabilizó durante la actividad de cada superposición, incluida la estabilización alrededor de la muestra. Los intervalos no duran exactamente lo mismo. La VM tiene resolución de contadores de CPU limitada y muy pocos fotogramas en la cola del 1 %. Las diferencias pequeñas pueden deberse al orden, la carga o la variabilidad del recorrido. No permiten predecir una cifra para otro juego.

## Comprobaciones adicionales

- **Linux**. Se validaron el lanzador, movimiento, tamaño, perfiles, atajos y detección de ventanas con X11 y KDE Wayland. Se probaron la recuperación del servicio, los perfiles antiguos, los cinco modos, el diagnóstico, la caducidad y 120 cambios de perfil. Se comprobaron imágenes animadas de Twitch, 7TV, BTTV y FFZ y una imagen estática de control.
- **Carga de chat en Linux**. Con lotes de 10 000 mensajes, la mediana pasó de 134,51 a 127,35 ms. En otra prueba de cinco segundos, con GIF de contenido binario distinto para impedir la reutilización, la CPU de animación pasó de 159,12 a 139,67 ms.
- **Windows 11 por RDP**. Se validaron las ocho secciones, dos juegos de prueba, superposición con foco en el juego, cinco atajos personalizados, prioridad manual, caché sin red, moderación, caducidad y animación de Twitch. En la prueba independiente de dibujo se hicieron 50 cambios de ancho y seis comparaciones entre el repintado parcial y completo, sin diferencias de píxeles. La primera ejecución del control de interfaz carecía del GIF en su subcarpeta para repetir la medición de CPU. La prueba independiente y el ensayo 3D sí disponían del GIF.
- **Compatibilidad**. Se intercambiaron perfiles entre Linux y Windows. Se comprobó el contador con canales públicos mediante DecAPI en Linux y se simularon respuestas de Helix con variación de espectadores, cero y fin de directo. No se usó una cuenta personal de Twitch.
- **OBS real en ambos sistemas**. Se comprobó el silencio de una fuente de audio de prueba, grabación, pausa, reanudación, parada y emisión RTMP local simultánea con grabación. Se verificó la decodificación de los vídeos. No se probó un micrófono físico, una emisión pública ni un juego en pantalla completa exclusiva.

# Desarrollo posterior a v2.3

Consulta el [análisis de CPU en Windows y Linux](RENDIMIENTO.md) y el [registro de la VM de Windows 11](Pruebas/Informe-Windows-CPU-VM.txt). Las cifras de la sección siguiente comparan versiones anteriores.

# Pruebas de Mirador 2.3

## Comparación con la versión publicada 2.0

El chat de 630 × 550 mostraba diez filas con tres copias independientes del mismo GIF de 7TV por fila. Se comparó cada sistema consigo mismo. Los tiempos de CPU son milisegundos acumulados por el proceso durante cada prueba. Un núcleo ocupado al máximo durante cinco segundos acumularía 5000 ms. Estas medidas no predicen los FPS de un juego.

| Prueba | 2.0 | 2.3 |
| --- | ---: | ---: |
| Linux, CPU con 30 GIF durante 5 s | 1239,17 ms | 150,78 ms |
| Windows 11, CPU con 30 GIF durante unos 5 s | 1937,50 ms | 953,13 ms |
| Linux, CPU de 100 capturas de texto | 1203,97 ms | 39,70 ms |
| Linux, CPU de 100 capturas con 30 GIF | 1324,52 ms | 73,38 ms |
| Linux, CPU al leer 10 000 mensajes | 2136,73 ms | 133,79 ms |
| Windows 11, tiempo transcurrido al insertar 10 000 mensajes | 50 ms | 47 ms |
| Linux, memoria residente final de la interfaz | 90 972 KiB | 94 708 KiB |

En Linux se ejecutó Qt en modo offscreen en procesos separados. La CPU de la interfaz excluye el servicio .NET. Las capturas son medianas de cinco tandas. En Windows se cargaron los dos ejecutables en orden 2.0 y 2.3 dentro del mismo comprobador de .NET Framework en la VM por RDP. El calentamiento del proceso y la resolución del reloj influyen en las medidas cortas. Las ráfagas son medianas de tres tandas. En Linux se inyectaron líneas JSON y en Windows objetos ya construidos. Se conservaron las últimas 100 filas en ambos casos.

La animación se midió una vez por versión en la comparación final. Qt notificó 2640 y 2730 cambios de fotograma entre las 30 copias. En Windows se observaron 65 y 85 cambios en una copia. En tres segundos de reposo se midieron 4,95 y 4,43 ms en Linux y 0 ms medibles en Windows. El intervalo es demasiado corto para estimar el ahorro en reposo. En Linux aumentó la memoria residente unos 3,6 MiB. El nuevo dibujo de texto produce pequeñas diferencias de suavizado, con una diferencia absoluta media de 0,38 sobre 255 por componente en las capturas comparadas.

## Cobertura

- Windows 11 comprobó el doble cierre, 50 redimensionamientos, ocho secciones de ajustes, importación y exportación, selección automática 2 → 4 → 2 y los cinco atajos personalizados con el minijuego en primer plano. Las dos ventanas conservaron TopMost. También se verificaron las insignias, los cuatro proveedores, la animación, el borrado, la lectura de diez imágenes sin HTTP, la pausa y la caducidad.
- Linux comprobó movimiento y tamaño en KDE Wayland virtual, perfiles, KGlobalAccel mediante D-Bus y detección de ventanas en KWin y XWayland. Se probó la importación del perfil exportado por la VM. En una prueba de algo más de un minuto se cambiaron 120 veces los perfiles y se renovaron 30 GIF cada vez. La memoria residente pasó de 88 220 KiB en el cambio 10 a 88 556 KiB en el 120. Queda por medir una sesión de varias horas.
- Se comprobó la recuperación tras detener el servicio, un mensaje real de Twitch en lectura pública, el contador sin sesión y las imágenes de las CDN. Se usaron respuestas simuladas de Helix y un servidor local compatible con OBS WebSocket para micrófono, grabación, emisión, escena, avisos y métricas. Se mantuvo una conexión OBS durante seis cambios de intervalo y se recuperó tras dos cortes. No se probó una emisión real ni un juego con pantalla completa exclusiva.

Los informes de la ejecución están en `Pruebas/Informe-2.3-Linux.txt` y `Pruebas/Informe-2.3-VM.txt`. El SHA-256 del ejecutable Windows probado es `7f39182d80074feaa9689cb9bc78ca1915b46f2752eae7208fa9266fcb88c5b5`.

## Repetir las mediciones

Usa un GIF animado local de 7TV. El de referencia fue SteerR, con SHA-256 `9aa780952a8bb0dded8ce5783334dd2b10d64d937d33bca7018bf3b5deebe8fb`. En Linux apunta PYTHONPATH a la carpeta Linux de cada distribución. Usa un directorio de resultados diferente por versión. Las dos últimas pruebas requieren 2.3.

```sh
export PYTHONPATH="$PWD/Linux" QT_QPA_PLATFORM=offscreen
export XDG_CONFIG_HOME="$(mktemp -d)" XDG_CACHE_HOME="$(mktemp -d)"
python3 Pruebas/rendimiento.py gif.dat resultados
python3 Pruebas/resistencia.py gif.dat
python3 Pruebas/sesiones.py "$PYTHONPATH"
```

Para repetir la parte de rendimiento en Windows, compila `dotnet build Pruebas/Windows/Medir.csproj -c Release`. Coloca Medir.exe, gif.dat y los ejecutables de distribución en una carpeta de prueba. Nombra Anterior.exe al de la versión 2.0 y Mirador.exe al de la 2.3. Ejecuta Medir.exe desde una consola. El comprobador independiente usa un registro temporal y omite la automatización del teclado.

# Pruebas de Mirador 2.0

## Windows 11 por RDP

En una segunda prueba se alternaron dos procesos con ventanas sin bordes maximizadas. Mirador activó los perfiles 2, 4 y 2, mantuvo el foco en el proceso esperado y ambas ventanas conservaron la propiedad TopMost. En cada caso se seleccionó después el perfil 3 por código y se mantuvo mientras seguía activa la misma aplicación. La prueba no inyectó pulsaciones.

El comprobador abrió el ejecutable de distribución con un registro temporal. Recorrió las ocho secciones del panel, activó la disposición vertical, guardó, validó un JSON de Linux, exportó un perfil y pasó por los cinco perfiles. Los mensajes de prueba utilizaron imágenes reales de Twitch, 7TV, BTTV y FFZ. Se comprobó el GIF de Twitch, la insignia de suscripción del canal, el borrado, diez lecturas de disco con HTTP cerrado y una ráfaga de 180 mensajes. El resultado está en `Pruebas/Informe-2.0-VM.txt`.

## Linux

Con el paquete extraído se importó el JSON generado en Windows. Se probaron las ocho secciones, los límites del formato, la exclusión de secretos, la prioridad de los cambios manuales, los tamaños y el servicio tras un cierre forzado. En KWin 6 virtual una aplicación llamada fakegame activó el perfil 2 tanto en Wayland como en la prueba de X11 con XWayland y xprop. También se probaron arrastre, redimensionamiento y bloqueo. Las capturas de los cuatro GIF cambiaron y el control estático quedó fijo.

La prueba de OBS avanzado usa un servidor WebSocket local simulado con escena de programa, duración, tasa de salida, fotogramas omitidos y dos avisos. No se inició un directo. La prueba del actualizador simuló una versión local antigua y verificó los dos paquetes públicos de v1.10.1 sin ejecutarlos. La prueba de publicación simula ambos servidores.

## Repetición

Tras compilar el servicio de Linux, ejecuta desde la raíz con Python 3.11 o posterior, PySide6 y websockets instalados.

```sh
export XDG_CONFIG_HOME=$(mktemp -d) XDG_CACHE_HOME=$(mktemp -d)
export QT_QPA_PLATFORM=offscreen PYTHONPATH=$PWD/Linux
python3 Pruebas/prueba2.py
python3 Pruebas/obs_avanzado.py
dotnet run --project Pruebas/Pruebas.csproj -c Release
```

Las pruebas de esta versión no midieron FPS en juegos comerciales, no usaron OBS real y no comprobaron detección automática en Windows.

# Pruebas de Mirador 1.11

En la VM de Windows 11 por RDP se comparó el temporizador del chat vacío durante 2,5 segundos. La versión 1.10.1 registró 53 activaciones y la 1.11 registró 0. En la primera ejecución apareció la insignia genérica de suscriptor. Tras añadir reintentos, la segunda recibió los dos catálogos y mostró la insignia de 12 meses. Se probaron mensajes sintéticos con imágenes reales, moderación, animación, pausa, reanudación, una ráfaga de 180 mensajes y caducidad. Con el cliente HTTP de imágenes cerrado, las diez lecturas desde disco funcionaron. El informe está en `Pruebas/Informe-1.11-VM.txt`.

En Linux, con Qt en modo offscreen, se midió el tiempo de CPU de 100 capturas del chat de 630 × 550 con diez filas y Kappa. La mediana de cinco tandas pasó de 797,7 a 624,0 ms con la misma imagen final. Es una medición de redibujado, sin juego ni captura de OBS. Se comprobaron los GIF de Twitch, 7TV, BTTV y FFZ, los perfiles y el movimiento en KWin Wayland virtual, el reinicio del servicio y la integración con un simulador de OBS. Las pruebas de Twitch incluyen una conexión IRC pública de solo lectura y respuestas simuladas de Helix.

Para reproducir las pruebas de disco y red simulada ejecuta `dotnet run --project Pruebas/Pruebas.csproj -c Release`. Con el servicio compilado puedes probar el reinicio con `XDG_CONFIG_HOME=$(mktemp -d) XDG_CACHE_HOME=$(mktemp -d) QT_QPA_PLATFORM=offscreen PYTHONPATH=$PWD/Linux python3 Pruebas/estabilidad.py`.

# Pruebas de Mirador 1.10

## Indicadores de OBS

En Windows 11 por RDP, el comprobador cargó Mirador 1.10 en un registro temporal y leyó los estados del contador con OBS Studio 33.0.3 portátil. Se comprobó el silencio de una fuente de audio de prueba, la grabación, la pausa, la reanudación, la emisión simultánea, la emisión sin grabación, la parada y la pérdida de conexión. El receptor RTMP fue MediaMTX dentro de la VM. OBS envió 212 856 bytes y el archivo de grabación ocupó 9 309 bytes. No se emitió a Twitch. El informe está en `Pruebas/Informe-1.10-VM.txt`.

En Linux se comprobaron 14 estados con un simulador WebSocket, incluida la reconexión. Se revisó el contador de Qt con tamaños de 18, 36 y 96 píxeles.

# Pruebas de Mirador 1.9

## Windows 11 en VM por RDP

El comprobador cargó el ejecutable de distribución en un registro temporal. Se consultaron los catálogos y se mostraron cuatro GIF en el mismo mensaje de prueba. En 22 muestras de los fotogramas activos hubo 18 imágenes diferentes de Twitch, 18 de 7TV, 22 de BTTV y 16 de FFZ. El control estático de FFZ produjo una sola imagen. El minijuego sin bordes conservó el foco en diez cambios de perfil y las ventanas permanecieron encima en las 60 comprobaciones. Se verificaron los movimientos, el redimensionamiento y el micrófono con un simulador de OBS. El informe está en `Pruebas/Informe-1.9-VM.txt`. El SHA-256 de Mirador.exe es `f9db4883e40603d680f2e7c83b0a761cc3a90e15be1ad523a002db5e6aa3012d`.

## Emotes en Linux

La prueba visual compara 16 capturas de la ventana del chat para cada proveedor con imágenes descargadas de sus CDN. Los valores indican cuántas capturas distintas se observaron. No son fotogramas por segundo.

| Ejemplo | Wayland | X11 sobre XWayland |
| --- | ---: | ---: |
| Twitch · xqcSlam | 16 | 12 |
| 7TV · SteerR | 14 | 14 |
| BTTV · SourPls | 16 | 16 |
| FFZ · majSKATE | 16 | 16 |
| Control estático de FFZ | 1 | 1 |

Los GIF se pausaron al salir del chat. La prueba del motor descargó los catálogos públicos y resolvió emotes globales y de canal, incluyendo coincidencias de nombres. Las imágenes se probaron con mensajes de ejemplo. También se recibieron tres mensajes del chat público, sin publicar en Twitch.

Se repitieron las pruebas de movimiento, rueda, tamaño, perfiles y atajos de KDE, el simulador de OBS con reconexión, las respuestas simuladas de Twitch Helix, la cadencia y los eventos de moderación. El comprobador de Windows en Wine dibujó simultáneamente los cuatro emotes en movimiento.

# Pruebas de Mirador 1.8

En la VM de Windows 11 se guardaron Ctrl + Mayús + 6, 7, 8, 9 y 0 en un registro temporal. Se rechazaron tanto un atajo duplicado como uno ocupado. Las diez pulsaciones automatizadas cambiaron el perfil sin desactivar el juego de prueba sin bordes. Se comprobaron el orden de las ventanas y el destino del puntero en 60 de 60 muestras. En el chat se descargaron un emote y una insignia desde Twitch para un mensaje de prueba. El informe está en `Pruebas/Informe-1.8-VM.txt`. El SHA-256 de Mirador.exe es `440c30d843d84bfd262f2775eca10175dc000ff5303f2e815c4ee8042962eb01`.

En KDE aislado, el editor de atajos recibió cinco combinaciones nuevas, de Ctrl + Mayús + A a Ctrl + Mayús + E. Se comprobó el registro en KGlobalAccel, el intercambio de las cinco asignaciones, el rechazo de duplicados y la restauración de los valores iniciales. En Wine también se comprobó el cambio de teclas, los duplicados y la restauración.

El motor procesó mensajes de prueba con roles simultáneos, antigüedad, VIP, fundador y usuarios sin roles. Se comprobaron emotes repetidos, puntuación, un emoji antes del emote y una palabra idéntica sin marcar. Se simularon los catálogos de insignias de Helix y se descargaron imágenes reales de Kappa y de la insignia de moderación desde Twitch. Se revisó el dibujo del chat en Qt y Wine. Una prueba con 320 imágenes sintéticas verificó la renovación de las 256 entradas de la caché. Se recibieron tres mensajes del chat público.

# Pruebas de Mirador 1.7

## Windows 11 en VM por RDP, 1920 × 1080

El comprobador cargó el Mirador.exe del paquete 1.7 con un registro temporal. El juego de prueba se ejecutó en otro proceso, sin bordes y con prioridad de ventana durante la prueba de atajos. Windows recibió pulsaciones automatizadas de Ctrl + Mayús y las teclas del 1 al 5. Se comprobaron los cinco atajos globales de Mirador.

- Los diez cambios de perfil restauraron las posiciones, dimensiones, color y tamaños de letra. El juego registró cero desactivaciones durante los cambios.
- En las 60 comprobaciones de orden y destino del puntero, ambas ventanas se mantuvieron encima y Windows identificó el juego bajo las dos capas.
- Se comprobó el arrastre independiente, el redimensionamiento del chat, la rueda y el guardado al bloquear.
- Se realizaron cinco consultas del contador y se conectó el chat público. El indicador cambió entre silenciado y activo con un simulador local de OBS. No se usaron credenciales personales ni se probó la pantalla completa exclusiva.

El informe completo está en `Pruebas/Informe-1.7-VM.txt` del repositorio. El SHA-256 de Mirador.exe es `4a68c01b0949ecd54bc849b0c1e1d9801cf7b5f640c3ad7f76cc828f1861eda0`.

## Linux y Wine

En Qt con Wayland y X11 se verificaron posiciones, color, tamaños de letra, opacidad y visibilidad del chat. Se activaron los cinco perfiles mediante el lanzador y se recuperó el último después del reinicio. En KWin aislado se invocó la acción de KGlobalAccel mediante D-Bus. Al pasar del perfil 1 al 2 y volver, el juego conservó el foco en pantalla completa y ambas ventanas cambiaron de posición en la capa 9, sobre el juego en la capa 5. Bajo Wine se probaron los perfiles de Windows con mensajes WM_HOTKEY simulados, además del guardado y cancelación de cambios del chat.

En Sway el juego recibió 60 de 60 clics. El contador, el micrófono y el chat se detectaron en las 60 capturas con datos de prueba. Se arrastraron las dos ventanas y se redimensionó el chat a 480 × 350 px. Se comprobó la actualización en segundo plano, la recepción de chat, el cambio de estado y la reconexión de OBS con un simulador local. Las respuestas de Twitch Helix se simularon con 12, 9 y 0 espectadores y fin de directo.

## Pruebas de referencia de 1.6.1

| Entorno | Comprobación | Resultado |
| --- | --- | --- |
| KDE Plasma y Wayland | Contador y chat en tres monitores, desplazamiento, cambio de tamaño, rueda y bloqueo | Correcto |
| KWin 6.8.4 aislado | Juego en pantalla completa con prioridad de ventana, salida y regreso a pantalla completa | El compositor colocó ambas ventanas en la capa 9 y el juego activo en la 5 |
| KWin con XWayland | Mismo juego y ventanas con Qt xcb | Ambas ventanas por encima del juego |
| Sway aislado, 1280 × 800 | Visibilidad del chat y el contador en capturas del juego de prueba | 60 de 60 |
| Sway aislado | Clics de un puntero virtual sobre las zonas de contador, micrófono y chat bloqueadas | El juego recibió los 60 clics |
| Sway aislado | Desplazar ambas ventanas 60 px en horizontal y 40 en vertical, ampliar el chat por la esquina | Posiciones verificadas y tamaño final de 480 × 350 px |
| OBS Studio 33.0.3 en Linux | Rechazo de contraseña errónea, filtrado de fuentes, silencio, reactivación y retirada | Correcto con una fuente temporal, sin emitir ni grabar |
| Twitch | Conexión al chat público, mensajes, emote nativo y contador de respaldo | Correcto con datos públicos |
| Windows 11 en VM, 1920 × 1080 | Movimiento, rueda, guardado, tamaño y prioridad sobre el juego de prueba | 60 de 60 comprobaciones de prioridad y destino del puntero |

La comprobación de Windows corresponde al ejecutable 1.6.1. OBS en Windows y el inicio de sesión OAuth de Twitch se probaron con respuestas simuladas. El juego local de prueba es una ventana independiente, sin bordes. Los resultados no garantizan la superposición en todos los juegos, compositores ni modos exclusivos.
