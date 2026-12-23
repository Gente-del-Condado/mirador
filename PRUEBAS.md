# Pruebas de Mirador 1.7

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

La comprobación de Windows corresponde al ejecutable 1.6.1. La versión 1.7 queda pendiente de prueba en Windows nativo. OBS en Windows y el inicio de sesión OAuth de Twitch se probaron con respuestas simuladas. El juego local de prueba es una ventana independiente, sin bordes. Los resultados no garantizan la superposición en todos los juegos, compositores ni modos exclusivos.
