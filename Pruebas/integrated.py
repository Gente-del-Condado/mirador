import mirador as m,sys,os
from PySide6.QtTest import QTest
m.secret=lambda *args:False
app=m.app=m.QApplication([])
app.setQuitOnLastWindowClosed(False)
w=m.Mirador()
try:
 w.channel.setText("twitch")
 w.showchat.setChecked(True);w.password.setText("prueba");w.port.setValue(24455)
 w.find()
 QTest.qWait(1700)
 assert w.source.count()==2,w.obs.text()
 w.source.setCurrentIndex(1)
 w.interval.setValue(5);w.apply()
 QTest.qWait(1800)
 print(w.obs.text(),w.chatstate.text(),flush=True)
 assert w.rec==w.live=="unknown" and w.mute==None and "desconectado" in w.obs.text()
 QTest.qWait(14600)
 print(w.chatstate.text(),w.log.text(),w.obs.text(),flush=True)
 assert w.chatstate.text()=="Conectado" and w.mute==True and len(w.history)>=2
 assert (w.rec,w.live)==("paused","on")
 assert w.counter.windowFlags()&m.Qt.WindowTransparentForInput
 assert w.chat.windowFlags()&m.Qt.WindowTransparentForInput
 assert w.chat.isVisible()
 print("OK interfaz integrada",flush=True)
finally:w.stop();w.tray.hide()
