"""Juego local sin bordes para verificar el plano de las ventanas y los clics."""
import sys
from PySide6.QtWidgets import QApplication,QWidget
from PySide6.QtCore import Qt,QTimer
from PySide6.QtGui import QPainter,QColor

class Juego(QWidget):
    def __init__(self):
        super().__init__()
        self.setWindowTitle("JuegoMirador")
        self.setWindowFlags(Qt.FramelessWindowHint|Qt.WindowStaysOnTopHint)
        self.xb,self.yb,self.dx,self.dy,self.pad=340,250,6,5,320
        self.setMouseTracking(True)
        self.timer=QTimer(self)
        self.timer.timeout.connect(self.tick)
        self.timer.start(24)
        self.showFullScreen()
        QTimer.singleShot(5000,self.showNormal)
        QTimer.singleShot(5100,self.showFullScreen)
        QTimer.singleShot(30000,self.close)
    def tick(self):
        self.xb+=self.dx
        self.yb+=self.dy
        if self.xb<18 or self.xb>self.width()-18:self.dx*=-1
        if self.yb<22:self.dy=abs(self.dy)
        if self.yb>=self.height()-52 and abs(self.xb-self.pad)<115:self.dy=-abs(self.dy)
        if self.yb>self.height():self.yb=100
        self.update()
    def mousePressEvent(self,e):print("clic",e.position().toPoint(),flush=True)
    def mouseMoveEvent(self,e):self.pad=e.position().x()
    def paintEvent(self,e):
        p=QPainter(self)
        p.fillRect(self.rect(),QColor("#12213a"))
        p.setPen(Qt.white)
        p.drawText(540,45,"MIRADOR  /  PRUEBA DE JUEGO")
        p.setBrush(QColor("gold"))
        p.drawEllipse(self.xb-13,self.yb-13,26,26)
        p.fillRect(int(self.pad)-110,self.height()-40,220,10,QColor("aquamarine"))
        p.end()
if __name__=="__main__":
    app=QApplication(sys.argv)
    juego=Juego()
    sys.exit(app.exec())
