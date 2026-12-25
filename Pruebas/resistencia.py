"""Ejecutar con XDG_CONFIG_HOME temporal. Recibe la ruta a un GIF animado."""
import gc,sys,time,os
from pathlib import Path
from PySide6.QtTest import QTest
import mirador as m

m.secret=lambda *args:False
app=m.app=m.QApplication([])
app.setQuitOnLastWindowClosed(False)
w=m.Mirador()
gif=Path(sys.argv[1]).read_bytes()
try:
    w.channel.setText("twitch")
    w.showchat.setChecked(True)
    w.seconds.setValue(0)
    w.widthchat.setValue(630);w.heightchat.setValue(550)
    assert w.apply()
    QTest.qWait(500)
    chat=w.generations["chat"]
    old=w.generations.copy()
    w.interval.setValue(17)
    assert w.apply() and w.generations["chat"]==chat and w.generations["obs"]==old["obs"]
    old=w.generations.copy()
    w.port.setValue(24598)
    assert w.apply() and w.generations["vista"]==old["vista"] and w.generations["obs"]!=old["obs"]
    pid=w.proc.processId()
    samples=[]
    for i in range(120):
        w.switch(1+(i+1)%5)
        assert w.slot==1+(i+1)%5 and w.generations["chat"]==chat and pid==w.proc.processId()
        for j in range(30):w.images[str(j)]=m.Icono(gif,w.chat)
        w.messages=[dict(t=time.monotonic(),nombre="Chat",color="",texto="GIF",id=str(j),
            partes=[dict(texto="GIF",id=str(3*j+k)) for k in range(3)]) for j in range(10)]
        w.chat.grab()
        assert len(w.chat.playing)==30,(i,w.chat.size(),len(w.chat.playing))
        QTest.qWait(500)
        if i%10==9:
            gc.collect()
            samples.append(int(Path("/proc/self/statm").read_text().split()[1])*os.sysconf("SC_PAGE_SIZE")//1024)
            print(i+1,samples[-1],"KiB",flush=True)
    assert max(samples[2:])-min(samples[2:])<16*1024
    w.channel.setText("miradortest")
    assert w.apply() and w.generations["chat"]!=chat and not w.images and not w.messages
    print("OK perfiles, sesiones independientes, renovación de GIF y cambio de canal")
finally:
    w.stop();w.tray.hide()
