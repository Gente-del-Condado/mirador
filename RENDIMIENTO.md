# Investigar los tirones al jugar con Mirador

## Mirador 2.5

Consulta la [comparación de 2.4 y 2.5 con Luanti, OBS y chat animado](PRUEBAS.md). La referencia es la versión 2.4 publicada. Para comparar, empieza con Calidad original y repite el mismo recorrido tras calentar el juego. Mantén iguales el límite de FPS, la captura, la resolución y el contenido del chat. Alterna versiones y comprueba la fluidez de las animaciones junto a los tiempos de fotograma.

En Diagnóstico puedes tomar una muestra de tres segundos. En Linux se mide la interfaz por separado del servicio de red. La medición de OBS usa una petición de lectura. El modo Automático considera la carga del chat y no necesita leer datos del juego. Para reducir la frecuencia de dibujo de los emotes puedes elegir Competitivo o Ahorro en un perfil concreto.

## Histórico de la 2.3 y la 2.4

La versión publicada es 2.3. No se conoce todavía la causa en el equipo afectado. Antes de cambiar el motor de dibujo, averigua si el problema aparece al abrir Mirador, al recibir mensajes, al animar emotes, al cambiar de perfil o al activar OBS.

## Comparación en Windows 11 por RDP

Se comparó el ejecutable descargado de la publicación v2.3 con el prototipo local 2.3.1. El número local identifica el ensamblado de prueba. No se ha publicado una versión 2.3.1. Se verificaron los SHA-256 de los dos ejecutables, el GIF y el comprobador en la unidad de la VM. El [informe de Windows 11](Pruebas/Informe-Windows-CPU-VM.txt) incluye los datos originales.

| Medición | v2.3 publicada | Prototipo |
| --- | ---: | ---: |
| CPU en la primera pasada de unos 5 s con 30 GIF | 875 ms | 234,375 ms |
| CPU en la segunda pasada | 1000 ms | 109,375 ms |
| Media de CPU por pasada | 937,5 ms | 171,875 ms |
| Cambios de fotograma en un GIF, primera y segunda pasada | 83 y 85 | 92 y 95 |
| Mediana de tres ráfagas de 10 000 mensajes | 47 ms | 43 ms |
| Filas retenidas tras cada ráfaga | 100 | 100 |

La media del tiempo de CPU bajó un **81,7 %** con 30 GIF. La VM registró 0 ms medibles en tres segundos de reposo en ambas versiones. Las seis comparaciones entre el dibujo parcial y el completo del prototipo fueron idénticas. Ambas versiones pasaron la prueba de 50 cambios de ancho, la pausa al ocultar el chat y el cierre. Se verificó la liberación de los ciclos de GIF del prototipo al vaciar el chat.

El comprobador cargó primero v2.3 y después el prototipo en el mismo proceso. Cada pasada duró entre 5004 y 5013 ms. El calentamiento de la caché y el orden de las pruebas pueden influir. Solo se usó un GIF repetido, con diez filas y 30 instancias. La diferencia de 4 ms en la mediana de ráfagas es pequeña para tres muestras. El ensayo no mide los FPS del juego, la GPU ni una sesión de streaming. Para validar los tirones sigue el apartado de medición en el PC del jugador.

## Medición en Linux

Con 30 GIF y contorno, bajar la opción **Opacidad del chat** al 80 % desactiva la caché de dibujo por fila de 2.3. La opción de fondo negro es independiente. En Linux puede probarse la opacidad del chat al 100 % y ajustar el fondo por separado. La ruta de dibujo de Windows es diferente.

| Ajustes | 2.3 | Prototipo |
| --- | ---: | ---: |
| 100 %, contorno, sin GIF | 4,9 ms | 5,2 ms |
| 100 %, contorno, 30 GIF | 87,9 ms | 83,1 ms |
| 80 %, contorno, 30 GIF | 991,4 ms | 103,9 ms |
| 80 %, sin contorno, 30 GIF | 166,6 ms | 79,6 ms |
| 100 %, contorno, 30 GIF, repetición | 109,8 ms | 96,6 ms |

Cada cifra es el tiempo de CPU de la interfaz Python durante tres segundos. Una sola ejecución por configuración, Qt 6.12.1 sin pantalla, 630 × 550, diez mensajes, 30 copias independientes del mismo GIF. La reducción del 89,5 % corresponde al caso del 80 % con contorno. El servicio .NET, la GPU, OBS y el juego quedan fuera de esta medición. No extrapolar a los FPS del juego.

La optimización integrada en main incluye la opacidad en la clave de la caché y la aplica al dibujar la parte fija. Compone los GIF por separado y mantiene la ruta anterior durante el desvanecimiento. Se comprobaron capturas a 10, 40, 80 y 100 % con una mención, sombra, contorno y GIF. Se observaron diferencias de rasterizado de hasta 33 niveles sobre 255 en componentes individuales. Revisar visualmente bordes, transparencias, superposición de emotes, escalado fraccionario, texto bidireccional y fundido antes de integrar. Pasaron las pruebas Linux de perfiles, gestos, preferencias, estabilidad y animaciones de los cuatro proveedores con Qt sin pantalla.

Para repetir la prueba usa Bash en Linux. El GIF de referencia se descarga en un directorio temporal y no se distribuye con el proyecto. El script también admite otro GIF animado local.

```sh
sh Linux/compilar.sh
muestra="$(mktemp -d)/SteerR.gif"
curl -fL https://cdn.7tv.app/emote/01FHPDFPMG000DWASEV07BSCYM/1x.gif -o "$muestra"
sha256sum "$muestra"
git switch diagnostico-rendimiento
python3 Pruebas/coste_chat.py "$muestra"
git switch experimento/opacidad-linux
python3 Pruebas/coste_chat.py "$muestra"
git switch diagnostico-rendimiento
```

La suma original es `9aa780952a8bb0dded8ce5783334dd2b10d64d937d33bca7018bf3b5deebe8fb`. El script informa también de la mediana del tiempo de CPU para 50 capturas en tres tandas.

## Prototipo de Windows

El nuevo código de `PanelChat.cs` guarda bajo demanda los fotogramas ya escalados de GIF visibles. Reserva espacio solo cuando cabe el ciclo entero, con un presupuesto de 8 MiB en píxeles y 1024 fotogramas por ventana. Las estructuras de GDI+ tienen un coste adicional. Si el ciclo no cabe, se usa el dibujo directo. Al salir del área visible, cambiar de tamaño o esconder el chat se liberan las imágenes que dejan de servir.

En una actualización de animación se calcula la zona común de los emotes que avanzaron. El programa restaura el fondo y vuelve a dibujar también los que se solapan con ella. Si ocupa al menos media ventana se recompone toda la imagen. Se conserva la cadencia de la 2.3. El paso final por UpdateLayeredWindow sigue presentando la ventana. No se modifican los intervalos de Twitch ni los eventos de OBS.

### Cómo repetir la comparación

Compila desde la raíz con el SDK .NET 8. Usa una carpeta de prueba independiente en Windows 11 y copia dentro los dos ejecutables generados y los archivos de referencia.

```sh
dotnet build ci/Windows.csproj -c Release -p:Version=2.3.1
dotnet build Pruebas/Windows/Medir.csproj -c Release
```

- `Mirador.exe` se genera en `ci/bin/Release/net48`.
- `Medir.exe` se genera en `Pruebas/Windows/bin/Release/net48`.
- `Anterior.exe` es el ejecutable extraído del [ZIP oficial de v2.3](https://github.com/Gente-del-Condado/mirador/releases/download/v2.3/Mirador-2.3-Windows.zip) y renombrado. Su SHA-256 es `b971d9f7e202d95e87fea077fdc4c54b92089514a306cbf3bbe8382a25f00870`.
- `gif.dat` es el mismo GIF de 7TV que se indica en el apartado de Linux.

Ejecuta `Medir.exe --informe` desde la carpeta de prueba con permiso de escritura. Usa un registro temporal y escribe RESULT.TXT. Para repetir, cambia de nombre el informe anterior. Sin el argumento, muestra los datos solo por consola. Los 30 GIF se reproducen en diez filas en una ventana de 630 × 550. El contador de cambios de fotograma corresponde a un GIF. La CPU corresponde al proceso del comprobador. Las ráfagas inyectan mensajes ya construidos y miden la inserción y un dibujo final. No incluyen tráfico de red.

### Comparación adicional con Wine en Linux

El comprobador de .NET Framework detectó que Wine podía unificar dos ensamblados de igual nombre. Se descartó la primera ejecución duplicada. Para probar en procesos independientes se usó `Medir.exe --individual --informe` en dos carpetas, cada una con su propio Mirador.exe y el mismo gif.dat. Comprobar siempre que el informe muestra 2.3.0.0 para el original y 2.3.1.0 para el prototipo.

| Medición en Wine | v2.3 publicada | Prototipo |
| --- | ---: | ---: |
| CPU con 30 GIF, primera pasada de 5 s | 1080 ms | 560 ms |
| CPU con 30 GIF, segunda pasada de 5 s | 1110 ms | 400 ms |
| Cambios observados en un GIF | 76 y 84 | 93 y 95 |
| Mediana de inserción de 10 000 mensajes | 128 ms | 131 ms |

La media de CPU en animación pasó de 1095 a 480 ms, un 56,2 % menos en este ensayo. En ráfagas la diferencia fue de 3 ms en sentido desfavorable. Pasaron 50 cambios de ancho, limpieza y pausa al ocultar, seis comparaciones entre la imagen parcial y la completa del prototipo y el cierre. El archivo `Pruebas/Informe-Windows-Wine.txt` conserva los datos. No se pueden inferir de aquí los tiempos de Windows 11 ni el rendimiento de un juego.

## Medir en el PC del jugador

1. Anotar sistema, GPU, juego, resolución, modo de pantalla, frecuencia de cada monitor, límite de FPS, escala de pantalla, escena de OBS, tamaño del chat, contorno, opacidad y cantidad aproximada de GIF.
2. Elegir una repetición o un recorrido fijo. Calentar el juego. Mantener el mismo límite de FPS y la misma escena de OBS. Alternar el orden de las pruebas, con tres pasadas de 60 segundos por caso.
3. Probar Mirador cerrado desde la bandeja, solo indicadores con el chat desactivado, chat estático y chat con emotes animados. Comparar después chat pequeño y grande. En Linux comparar 100 % y 80 % de opacidad. Si es posible, repetir con la superposición en otro monitor.
4. Registrar el tiempo entre fotogramas del juego, la mediana y los percentiles 95 y 99 en milisegundos. Un percentil 99 más alto indica peores pausas. Registrar también CPU del proceso de Mirador y del servicio, uso de GPU, memoria y fotogramas perdidos en OBS. Usar la herramienta de medición habitual del juego o del equipo.
5. Si el problema aparece incluso con el chat apagado, aislar primero el contador y la composición de ventanas. Si aparece solo con chat animado, priorizar el dibujo. Si coincide con cambios de escena, comparar métricas opcionales de OBS activadas y desactivadas. Guardar los resultados sin secretos ni mensajes del chat.

| Caso | FPS medios | P95 ms | P99 ms | CPU Mirador | GPU | OBS | Observaciones |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Cerrado | | | | | | | |
| Indicadores | | | | | | | |
| Texto fijo | | | | | | | |
| GIF | | | | | | | |

## Comprobaciones pendientes

- **Windows con GIF.** En la 2.3 original, Fotograma copiaba todo el fondo y dibujaba todos los sprites al cambiar uno. La prueba histórica de 2.3 en RDP consumió 953 ms de CPU en unos 5 s con 30 GIF. Instrumentar por separado Avanzar, Dibujar, Fotograma y UpdateLayeredWindow. Medir si agrupar áreas alejadas por fila aporta una mejora sobre el rectángulo común del prototipo. Forzar repintado completo en cambios de tamaño, texto, estilo, DPI, moderación y fundido. Comparar capturas para detectar estelas. Medir aparte el coste de presentar la ventana completa.
- **Ráfagas de mensajes.** En Windows medir cuántas veces se rehace el diseño del texto y se ejecuta MeasureCharacterRanges. Reutilizar la composición de las filas que no han cambiado si el perfilador lo justifica. Mantener el orden, la caducidad y las actualizaciones tardías de insignias.
- **Chat estático o vacío.** Medir la composición del escritorio y las comprobaciones periódicas de posición. Mirador.cs revisa las capas cada 250 ms y comparte esa revisión con la detección de juego. Linux/mirador.py intenta elevar las ventanas cada 350 ms sin LayerShell. Probar eventos con una comprobación de respaldo. Verificar foco y posición sobre juegos sin bordes.
- **Validación.** Mantener la velocidad de los GIF, los atajos y el sondeo en segundo plano. Comparar medianas entre pasadas y revisar los peores fotogramas. Repetir una sesión larga con cambios de perfil, reconexión de OBS y moderación. No hay medición actual de una partida real ni validación de pantalla completa exclusiva.
