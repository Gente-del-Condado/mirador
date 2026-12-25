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
