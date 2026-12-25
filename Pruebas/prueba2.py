"""Prueba las preferencias con XDG_CONFIG_HOME temporal y QT_QPA_PLATFORM=offscreen."""
import json,sys
import mirador as m
from PySide6.QtTest import QTest

m.secret=lambda *args:False
app=m.app=m.QApplication([])
app.setQuitOnLastWindowClosed(False)
w=m.Mirador()
try:
    assert w.navigation.count()==8
    for i in range(8):
        w.navigation.setCurrentRow(i)
        assert w.tabs.currentIndex()==i
    w.channel.setText("twitch")
    w.showchat.setChecked(True)
    w.client.setText("secreto-interno")
    w.password.setText("secreto-interno")
    w.style_controls["emote"].setValue(132)
    w.style_controls["usuario"].setText("test")
    w.style_controls["vertical"].setChecked(True)
    assert w.apply()
    profile=w.portable()
    assert "secreto-interno" not in json.dumps(profile)
    assert profile["emote"]=="132"
    w.validate_profile(profile)
    for k,v in [("modcolor","red"),("emote","9999"),("px","-2"),("formato","otro")]:
        try:w.validate_profile(dict(profile,**{k:v}))
        except ValueError:pass
        else:raise AssertionError(k)
    w.auto_game.setChecked(True)
    w.focus_timer.start(60000)
    w.rules[1].setText("prueba.exe, Minecraft")
    w.detect_game("PRUEBA")
    assert w.slot==2
    w.switch(3)
    w.detect_game("prueba.EXE")
    assert w.slot==3
    w.style_controls["vertical"].setChecked(False)
    w.apply()
    w.detect_game("Minecraft")
    assert w.slot==2 and w.style_values["vertical"]==1
    w.import_profile(dict(profile,margen="13"))
    assert w.style_values["margen"]==13
    w.source.addItem("Mic");w.source.setCurrentText("Mic")
    w.live="on";w.rec="paused";w.mute=True
    w.details="Juego   ·   LIVE 00:01:23"
    w.messages=[dict(t=m.time.monotonic(),nombre="Mar",roles="[MOD]",respuesta="Ana",texto="@test Hola",color="")]
    for vertical in [True,False]:
        for compact in [True,False]:
            w.style_controls["compacto"].setChecked(compact)
            w.style_controls["vertical"].setChecked(vertical)
            w.layout_windows()
            QTest.qWait(20)
            assert not w.counter.grab().isNull()
            assert not w.chat.grab().isNull()
            assert "Ana" in next(iter(w.chat.documents.values()))[1].toPlainText()
    if len(sys.argv)>1:
        with open(sys.argv[1]) as f:win=json.load(f)
        w.import_profile(win)
        assert w.style_values["vertical"]==1
        print("OK importar JSON generado en Windows")
    print("OK ocho secciones, perfiles, detección, estilos, exclusión de secretos y validación")
finally:w.stop()
