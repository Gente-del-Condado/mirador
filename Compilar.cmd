@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /resource:Linux\perfil.txt,perfil.txt /resource:Linux\opciones.txt,opciones.txt /codepage:65001 /optimize+ /win32icon:Mirador.ico /out:Mirador.exe /reference:System.Xml.Linq.dll /reference:System.Security.dll /reference:System.Runtime.Serialization.dll /reference:System.Net.Http.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll Servicios.cs Centro.cs Perfiles.cs Proveedores.cs Emotes.cs Chat.cs PanelChat.cs Obs.cs Microfono.cs Twitch.cs Conexion.cs Canal.cs Sondeo.cs Mirador.cs
if errorlevel 1 pause
