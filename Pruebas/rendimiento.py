"""Comparación repetible en procesos separados. Recibe una ruta a un GIF y un directorio de resultados."""
import gc,hashlib,json,statistics,sys,time,resource
from pathlib import Path
from PySide6.QtTest import QTest
import mirador as m

m.secret=lambda *args:False
app=m.app=m.QApplication([])
app.setQuitOnLastWindowClosed(False)
out=Path(sys.argv[2])
out.mkdir(exist_ok=True,parents=True)
data=Path(sys.argv[1]).read_bytes()
w=m.Mirador()
def rss():
    return int(Path("/proc/self/statm").read_text().split()[1])*m.os.sysconf("SC_PAGE_SIZE")//1024
def measure(name,fn,n):
    fn()
    samples=[]
    for _ in range(5):
        start=time.process_time()
        for i in range(n):fn()
        samples.append(round((time.process_time()-start)*1000,2))
    print(name,statistics.median(samples),samples,flush=True)
def row(i,k):
    return dict(t=time.monotonic(),nombre="Chat"+str(i),color="#42eecc",id=str(i),texto="Hola mundo",roles="[MOD] ",
        partes=[dict(texto="Hola mundo ")]+[dict(texto="GIF",id=str(3*i+j)) for j in range(k)])
def snap(name):
    image=w.chat.grab().toImage()
    image.save(str(out/(name+".png")))
    print(name,hashlib.sha256(bytes(image.constBits())).hexdigest()[:16],flush=True)
try:
    w.showchat.setChecked(True);w.seconds.setValue(0);w.chat.mode(False);w.hide()
    w.chat.resize(630,550)
    QTest.qWait(250)
    start=time.process_time()
    QTest.qWait(3000)
    print("reposo_ms_3s",round(1000*(time.process_time()-start),2))
    w.messages=[row(i,0) for i in range(10)]
    snap("texto")
    measure("100 capturas texto",w.chat.grab,100)
    for i in range(30):w.images[str(i)]=m.Icono(data,w.chat)
    w.messages=[row(i,3) for i in range(10)]
    snap("animado")
    assert len(w.chat.playing)==30
    measure("100 capturas 30 GIF",w.chat.grab,100)
    frames=[0]
    for icon in w.images.values():icon.movie.frameChanged.connect(lambda _:frames.__setitem__(0,frames[0]+1))
    start=time.process_time()
    QTest.qWait(5000)
    print("animacion_ms_5s",round(1000*(time.process_time()-start),2),"frames",frames[0],flush=True)
    snap("siguiente")
    w.messages=[];w.chat.grab()
    assert not w.chat.playing
    class Pipe:
        def __init__(self):
            self.lines=[json.dumps(dict(row(i,0),op="chat",accion="mensaje")).encode() for i in range(10000)][::-1]
        def canReadLine(self):return bool(self.lines)
        def readLine(self):return self.lines.pop()
    real=w.proc
    try:
        for i in range(3):
            pipe=w.proc=Pipe()
            start=time.process_time()
            w.read()
            while pipe.lines:app.processEvents()
            QTest.qWait(150)
            assert len(w.messages)==100 and w.messages[0]["id"]=="9900" and w.messages[-1]["id"]=="9999"
            print("10000 mensajes",round(1000*(time.process_time()-start),2),"ms",rss(),"KiB",flush=True)
    finally:w.proc=real
    gc.collect()
    print("rss_kib",rss(),"peak_kib",resource.getrusage(resource.RUSAGE_SELF).ru_maxrss)
finally:w.stop();w.tray.hide()
