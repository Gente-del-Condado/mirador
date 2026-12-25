"""Ejecutar con XDG_CONFIG_HOME temporal y PYTHONPATH apuntando a Linux."""
from PySide6.QtTest import QTest
import mirador as m

m.secret=lambda *args:False
app=m.app=m.QApplication([])
app.setQuitOnLastWindowClosed(False)
w=m.Mirador()
try:
    w.channel.setText("twitch")
    w.showchat.setChecked(True)
    w.seconds.setValue(1)
    assert w.apply()
    QTest.qWait(250)
    w.messages=[dict(t=m.time.monotonic(),nombre="Test",texto="fila",color="")]
    w.expire()
    w.chat.grab()
    doc=next(iter(w.chat.documents.values()))[1]
    w.chat.grab()
    assert next(iter(w.chat.documents.values()))[1] is doc
    w.fontpx.setValue(30)
    w.chat.grab()
    assert next(iter(w.chat.documents.values()))[1] is not doc
    QTest.qWait(1200)
    assert not w.messages and not w.timer.isActive()
    # Simula una ráfaga con líneas inválidas y una respuesta del canal anterior.
    class Entrada:
        def __init__(self):
            self.lines=[b"mal",b'{"op":"chat","ciclo":"0","accion":"mensaje"}']
            self.lines.extend(m.json.dumps(dict(op="chat",ciclo=str(w.cycle),accion="mensaje",
                id=str(i),nombre="Test",texto="fila",color="")).encode() for i in range(250))
        def canReadLine(self):return bool(self.lines)
        def readLine(self):return self.lines.pop(0)
    real=w.proc
    w.proc=Entrada()
    try:
        w.read()
        assert len(w.messages)==62
        QTest.qWait(150)
        assert not w.proc.lines and len(w.messages)==100
        assert w.messages[0]["id"]=="150" and w.messages[-1]["id"]=="249"
    finally:
        w.proc=real
    pid=w.proc.processId()
    assert pid
    w.proc.kill()
    QTest.qWait(450)
    assert w.retry.isActive() and w.number=="?" and w.mute is None
    w.history.clear()
    for _ in range(120):
        QTest.qWait(125)
        if w.history:break
    assert w.proc.processId() and w.proc.processId()!=pid and w.history
    assert w.active_settings[0]["canal"]=="twitch"
    print("OK composición, caducidad y recuperación del servicio con el canal activo")
finally:
    w.stop()
    w.tray.hide()
    QTest.qWait(1200)
    assert not w.retry.isActive() and not w.proc.processId()
