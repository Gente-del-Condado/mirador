# Continuar Mirador en otro equipo

Responde y documenta en español. La persona que usa Mirador ha recibido un aviso de que el juego va lento. Se desconoce el juego, el sistema del afectado y su configuración. La prioridad es mejorar la fluidez sin perder funciones. Trabaja en local hasta que el usuario solicite expresamente publicar. El espejo de Forgejo replica las etiquetas en GitHub y una etiqueta de versión inicia una publicación automática.

## Trabajo local de la 2.5

Consulta primero la sección de 2.5 en `PRUEBAS.md`. Compara con `git diff v2.4` y revisa también los archivos nuevos con `git status --short`. La prueba `Pruebas/modos.py` cubre perfiles antiguos, animaciones compartidas y diagnóstico en Linux. Las notas siguientes describen el trabajo anterior.

## Punto de partida de la 2.3

- Empieza por `RENDIMIENTO.md`, `README.md`, `LEEME.txt` y la sección de 2.3 en `PRUEBAS.md`. Las secciones antiguas describen versiones anteriores.
- La referencia de rendimiento es `v2.3`, commit `45b8fc036af46232c1ee67c7d70d6147e4b74e92`. La rama de trabajo del ZIP es `main` e integra las optimizaciones de ambos sistemas. Compara con `git diff v2.3..main`. La rama `optimizacion-windows` conserva la prueba de Windows por separado. La rama `diagnostico-rendimiento` contiene la primera prueba de coste de dibujo en Linux y `experimento/opacidad-linux` conserva el prototipo original de Linux.
- El informe de la VM está en `Pruebas/Informe-Windows-CPU-VM.txt`. Para reproducir la comparación de Windows revisa `Pruebas/Windows/Medir.cs` y `RENDIMIENTO.md`. El número de ensamblado local 2.3.1 distingue el prototipo de la distribución 2.3 al cargar ambos en un único proceso. Usa el ZIP publicado de 2.3 como referencia, pues el ejecutable generado por GitHub difiere del compilado en local.
- El código está en la raíz de este repositorio. Usa las rutas relativas de este documento. El ZIP de traslado incluye el historial de main y sus etiquetas, sin las antiguas ramas de respaldo, credenciales ni configuración de remotos.
- Conserva las etiquetas históricas. Para una futura publicación, el origen es `ssh://forgejo@gentedelcondado.es:2233/wolfbelmi88/mirador.git` y el espejo es `https://github.com/Gente-del-Condado/mirador`. Comprueba el agente SSH con `ssh-add -l` antes de trabajar en remoto. Nunca incluyas una clave privada en el ZIP.

## Mapa del proyecto

| Área | Archivos |
| --- | --- |
| Ventanas y dibujo de Windows 11 | Mirador.cs, PanelChat.cs, Centro.cs, Perfiles.cs, Microfono.cs, Conexion.cs |
| Interfaz en Linux | Linux/mirador.py, Linux/estudio.py, Linux/perfiles.py, Linux/Layer.qml, Linux/focus.js |
| Servicio Linux y mensajes JSON por entrada y salida estándar | Linux/Servicio.cs, Linux/Servicio.csproj |
| Código compartido | Chat.cs, Emotes.cs, Proveedores.cs, Twitch.cs, Canal.cs, Sondeo.cs, Obs.cs, Servicios.cs |
| Preferencias y formato de perfiles | Linux/opciones.txt y Linux/perfil.txt, también integrados en Windows |
| Compilación y distribución | Compilar.cmd, ci/Windows.csproj, Linux/compilar.sh, empaquetar.sh, ci/build.py, ci/publish.py, .github/workflows/release.yml |

## Compilación local

En Windows 11 usa .NET Framework 4.8 y ejecuta `Compilar.cmd` desde la carpeta raíz. Para compilar con el SDK .NET 8 desde ambos sistemas usa `dotnet build ci/Windows.csproj -c Release -p:Version=2.3`. La salida es `ci/bin/Release/net48/Mirador.exe`. Comprueba los dos métodos al cambiar C# compartido. El compilador clásico de Windows admite menos sintaxis que el SDK.

En Linux instala Git, el SDK .NET 8, Python 3.11 o posterior y PySide6. Las pruebas de OBS usan websockets. Consulta README.md para los componentes opcionales de KDE. Si hay varios SDK, usa el que muestre 8.x en `dotnet --list-sdks`. Para compilar y arrancar en una sesión gráfica usa

```sh
sh Linux/compilar.sh
sh Linux/Mirador
```

Para las pruebas básicas de ambos sistemas usa `dotnet run --project Pruebas/Pruebas.csproj -c Release`. Para las de interfaz en Linux, desde Bash y con el servicio compilado, usa

```sh
(
  export PYTHONPATH="$PWD/Linux" QT_QPA_PLATFORM=offscreen
  export XDG_CACHE_HOME="$(mktemp -d)"
  for prueba in prueba2 gestos probar_perfiles estabilidad animacion
  do
    XDG_CONFIG_HOME="$(mktemp -d)" python3 "Pruebas/$prueba.py" || exit 1
  done
  python3 Pruebas/sesiones.py "$PWD/Linux"
)
```

Algunas pruebas requieren Internet. No guardes sesiones OAuth, contraseñas de OBS, mensajes reales ni claves en el proyecto. El archivo `ci/build.py` compila el índice de Git, por lo que un cambio sin añadir al índice queda fuera de los paquetes.

## Funciones que deben mantenerse

Conserva las ventanas independientes sobre el juego, el paso de clics al bloquear, el arrastre y cambio de tamaño, los cinco perfiles y atajos configurables y el cambio automático sin robar el foco. Verifica espectadores simultáneos en segundo plano, chat, moderación, insignias, GIF y emotes de Twitch, 7TV, BTTV y FFZ. Comprueba el micrófono, grabación, directo, escena, métricas y avisos en OBS, con reconexión. Mantén la compatibilidad de perfiles entre plataformas, la caché y las actualizaciones.

No des por disponible la VM de la máquina anterior. Indica qué pruebas has repetido, qué resultados son históricos y qué falta medir. Precisa si probaste un juego real, una ventana simulada o solo el dibujo de la interfaz.
