from PySide6.QtTest import QTest
from PySide6.QtCore import QPoint,Qt,QPointF
from PySide6.QtGui import QWheelEvent
import mirador as m,sys
app=m.app=m.QApplication([])
app.setQuitOnLastWindowClosed(False)
w=m.Mirador()
try:
 w.channel.setText("twitch");w.showchat.setChecked(True);QTest.qWait(250)
 for widget,c in [(w.chat,w.fontpx),(w.counter,w.px)]:
  assert widget.isVisible() and widget.edit
  old=widget.pos()
  QTest.mousePress(widget,Qt.LeftButton,pos=QPoint(9,8))
  QTest.mouseMove(widget,QPoint(41,32));QTest.mouseRelease(widget,Qt.LeftButton,pos=QPoint(9,8));QTest.qWait(200)
  print("mover",old,widget.pos(),flush=True)
  assert widget.pos()!=old
  v=c.value()
  app.sendEvent(widget,QWheelEvent(QPointF(9,8),QPointF(widget.pos()),QPoint(0,0),QPoint(0,120),Qt.NoButton,Qt.NoModifier,Qt.ScrollUpdate,False))
  assert c.value()==v+1
 size=w.chat.size()
 p=QPoint(size.width()-5,size.height()-5)
 QTest.mousePress(w.chat,Qt.LeftButton,pos=p)
 QTest.mouseMove(w.chat,p-QPoint(40,20))
 QTest.mouseRelease(w.chat,Qt.LeftButton,pos=p-QPoint(40,20));QTest.qWait(200)
 print("resize",size,w.chat.size())
 assert w.chat.width()==size.width()-40 and w.chat.height()==size.height()-20
 assert not w.chat.grab().isNull()
 w.apply();QTest.qWait(250)
 for widget in (w.chat,w.counter):
  assert widget.windowFlags()&Qt.WindowTransparentForInput and widget.windowFlags()&Qt.WindowStaysOnTopHint
 assert w.cfg.value("ancho")==380 and w.cfg.value("letra")==22
 w.edit();w.messages=[dict(t=m.time.monotonic(),nombre="Mar",texto="hola",color="#44ff66")]
 w.apply();assert len(w.messages)==1
 print("OK")
finally:w.stop();w.tray.hide()
