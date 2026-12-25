// KWin 6. Solo se comunica la clase de la aplicación activa.
function changed(win) {
    if (!win || win.specialWindow && !win.desktopWindow) return;
    callDBus("es.mirador.Focus", "/Focus", "es.mirador.Focus", "activated", String(win.resourceClass));
}
workspace.windowActivated.connect(changed);
changed(workspace.activeWindow);
