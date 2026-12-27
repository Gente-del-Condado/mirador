"""Prueba de los perfiles 2.5. Usar XDG_CONFIG_HOME temporal y un GIF local."""
import sys
from pathlib import Path
from PySide6.QtTest import QTest
import mirador as m

m.secret=lambda *args:False
app=m.app=m.QApplication([])
app.setQuitOnLastWindowClosed(False)
w=m.Mirador()
try:
    w.channel.setText("twitch")
    w.showchat.setChecked(True)
    w.seconds.setValue(0)
    w.style_controls["rendimiento"].setCurrentIndex(3)
    assert w.apply() and w.portable()["rendimiento"]=="3"
    w.switch(2)
    w.style_controls["rendimiento"].setCurrentIndex(4)
    assert w.apply()
    w.switch(1)
    assert w.chat.frame_interval()==50
    w.switch(2)
    assert w.chat.frame_interval()==100
    legacy=w.portable()
    del legacy["rendimiento"]
    w.import_profile(legacy)
    assert w.style_values["rendimiento"]==0
    try:w.validate_profile(dict(legacy,rendimiento="5"))
    except ValueError:pass
    else:raise AssertionError("El perfil aceptó un modo desconocido")
    data=Path(sys.argv[1]).read_bytes()
    w.images={k:m.Icono(data,w.chat) for k in ("a","b")}
    assert w.images["a"].movie is w.images["b"].movie
    def row(k):
        return dict(t=m.time.monotonic(),nombre="QA",texto=k,color="",partes=[dict(texto=k,id=k)])
    w.messages=[row("a"),row("b")]
    w.chat.update()
    QTest.qWait(240)
    assert len(w.chat.playing)==2 and not w.chat.motion.isEmpty()
    w.messages.pop()
    w.chat.update()
    QTest.qWait(120)
    assert w.images["a"].movie.state()==m.QMovie.Running
    for mode in range(5):
        w.style_controls["rendimiento"].setCurrentIndex(mode)
        w.chat.update()
        QTest.qWait(200)
        before=w.chat.paints
        QTest.qWait(1100)
        n=w.chat.paints-before
        print("Modo",mode,"repintados en 1,1 s",n)
        assert 0<n<=[50,36,35,24,13][mode]
    w.measure()
    QTest.qWait(3400)
    print(w.metrics.text(),w.disk_stats.text())
    assert "CPU" in w.metrics.text() and "Caché" in w.disk_stats.text()
    w.messages=[]
    w.chat.update()
    QTest.qWait(200)
    assert w.images["a"].movie.state()==m.QMovie.Paused
    assert not w.chat.rows and not w.chat.frame_timer.isActive()
    print("OK perfiles antiguos, cinco modos, GIF compartidos, diagnóstico y reposo")
finally:
    w.stop()
    w.tray.hide()
