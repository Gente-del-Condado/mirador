"""Prueba visual con imágenes reales. Usar XDG_CONFIG_HOME temporal."""
from PySide6.QtTest import QTest
import mirador as m
import urllib.request

app=m.app=m.QApplication([])
app.setQuitOnLastWindowClosed(False)
w=m.Mirador()
try:
    w.showchat.setChecked(True)
    w.chat.mode(False)
    w.hide()
    for name,url,animated in [
        ("Twitch","https://static-cdn.jtvnw.net/emoticons/v2/emotesv2_3a5b59f49ec2433bb76a0071ec4997bb/default/dark/1.0",True),
        ("7TV","https://cdn.7tv.app/emote/01FHPDFPMG000DWASEV07BSCYM/1x.gif",True),
        ("BTTV","https://cdn.betterttv.net/emote/566ca38765dbbdab32ec0560/1x",True),
        ("FFZ","https://cdn.frankerfacez.com/emote/781798/animated/1.gif",True),
        ("Estático","https://cdn.frankerfacez.com/emote/9/1",False)]:
        with urllib.request.urlopen(url,timeout=12) as response:
            data=response.read()
        icon=m.Icono(data,w.chat)
        w.images[name]=icon
        w.messages=[dict(t=m.time.monotonic(),nombre="Test",color="#44ffaa",texto=name,partes=[dict(texto=name,id=name)])]
        w.chat.update()
        QTest.qWait(120)
        samples=set()
        for i in range(16):
            QTest.qWait(75)
            image=w.chat.grab().toImage()
            samples.add(hash(bytes(image.constBits())))
        print(name,len(samples),"capturas diferentes",flush=True)
        assert icon in w.chat.playing
        assert (len(samples)>1)==animated
        w.messages.clear()
        w.chat.update()
        QTest.qWait(100)
        assert not w.chat.playing
        if animated:assert icon.movie.state()==m.QMovie.Paused
finally:
    w.stop()
