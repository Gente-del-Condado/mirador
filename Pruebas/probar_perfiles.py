import os
import mirador as m
from PySide6.QtCore import QPoint
from PySide6.QtTest import QTest

app=m.app=m.QApplication([])
app.setQuitOnLastWindowClosed(False)
w=m.Mirador()
try:
    w.channel.setText("twitch")
    w.showchat.setChecked(True)
    w.counter.move(QPoint(61,74))
    w.chat.move(QPoint(84,150))
    w.color=m.QColor("#12de34")
    assert w.apply()
    w.switch(2)
    assert w.chat.pos()==QPoint(84,150)
    w.edit()
    w.px.setValue(52)
    w.fontpx.setValue(31)
    w.bg.setValue(82)
    w.widthchat.setValue(480)
    w.counter.move(QPoint(270,170))
    w.chat.move(QPoint(110,220))
    w.color=m.QColor("#654321")
    w.cfg.setValue("perfiles/2/nombre","Juego 2")
    assert w.apply()
    for i in range(5):
        w.switch(1)
        assert w.chat.pos()==QPoint(84,150) and w.counter.pos()==QPoint(61,74)
        assert w.color.name()=="#12de34" and w.chat.width()==420
        w.switch(2)
        assert w.chat.pos()==QPoint(110,220) and w.counter.pos()==QPoint(270,170)
        assert (w.fontpx.value(),w.px.value(),w.bg.value(),w.chat.width())==(31,52,82,480)
        assert not w.isVisible() and not w.chat.edit and w.color.name()=="#654321"
    w.switch(3)
    w.showchat.setChecked(False)
    w.apply()
    assert not w.chat.isVisible()
    w.switch(2)
    assert w.chat.isVisible()
    assert "Juego 2" in w.tray.toolTip()
    assert not any(k.endswith(("/clave","/sesion")) for k in w.cfg.allKeys())
    print("OK perfiles",w.surface_info,flush=True)
    if os.getenv("MIRADOR_TEST_KDE")=="1":
        import dbus
        w.shortcuts.setChecked(True)
        print(w.info.text(),flush=True)
        assert w.shortcuts.isChecked()
        defaults=[0x06000031+i for i in range(5)]
        custom=[0x06000041+i for i in range(5)]
        w.assign_keys(custom)
        w.assign_keys(custom[::-1])
        try:
            w.assign_keys([custom[0]]*5)
            raise AssertionError("duplicados")
        except ValueError:pass
        assert [int(w.key_api.shortcut(a)[0]) for a in w.actions]==custom[::-1]
        w.assign_keys(defaults)
        obj=dbus.SessionBus().get_object("org.kde.kglobalaccel","/component/mirador")
        obj.invokeShortcut("perfil1",dbus_interface="org.kde.kglobalaccel.Component")
        QTest.qWait(350)
        assert w.slot==1,w.slot
        print("OK KGlobalAccel")
        w.shortcuts.setChecked(False)
finally:
    w.stop()
