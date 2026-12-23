import QtQml
import org.kde.layershell 1.0 as LS

QtObject {
    function attach(window) {
        const surface = window.LS.Window
        surface.scope = "mirador"
        surface.layer = LS.Window.LayerOverlay
        surface.anchors = LS.Window.AnchorLeft | LS.Window.AnchorTop
        surface.exclusionZone = -1
        surface.keyboardInteractivity = LS.Window.KeyboardInteractivityNone
        surface.activateOnShow = false
        surface.screenConfiguration = LS.Window.ScreenFromQWindow
        return surface
    }
}
