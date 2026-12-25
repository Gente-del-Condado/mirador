import base64
from PySide6.QtCore import QBuffer,QIODevice
from PySide6.QtGui import QMovie,QImage
import os, sys, json, time, html, re, subprocess, shutil
from pathlib import Path
from PySide6.QtCore import Qt, QTimer, QProcess, QSettings, QPoint, QMargins, QUrl, QLockFile, QStandardPaths
from PySide6.QtGui import QIcon, QPainter, QColor, QPen, QFont, QFontMetrics, QPainterPath, QTextDocument, QDesktopServices, QAction
from PySide6.QtWidgets import (QApplication,QWidget,QLabel,QLineEdit,QSpinBox,QPushButton,QFormLayout,QVBoxLayout,QHBoxLayout,QTabWidget,QCheckBox,QComboBox,QSystemTrayIcon,QMenu,QMessageBox,QColorDialog)

def secret(k, value=None):
    if not shutil.which("secret-tool"): return ""
    args=["secret-tool"]+(["lookup"] if value is None else ["store","--label=Mirador "+k] if value else ["clear"])
    try:
        r=subprocess.run(args+["application","Mirador","tipo",k],input=value,capture_output=True,text=True,timeout=12)
        return r.stdout.rstrip("\n") if value is None else r.returncode==0
    except (OSError,subprocess.TimeoutExpired):return ""

def motor():
    # A user-local dotnet can be older than the distribution runtime.
    for path in dict.fromkeys([shutil.which("dotnet"),"/usr/bin/dotnet",str(Path.home()/".dotnet/dotnet")]):
        if not path or not os.access(path,os.X_OK):continue
        info=subprocess.run([path,"--list-runtimes"],capture_output=True,text=True)
        if any(int(v)>=8 for v in re.findall(r"Microsoft.NETCore.App (\d+)\.",info.stdout)):return path

def layer_factory():
    if app.platformName()!="wayland":return None
    from PySide6.QtQml import QQmlEngine,QQmlComponent
    app.layerEngine=QQmlEngine()
    component=QQmlComponent(app.layerEngine,QUrl.fromLocalFile(str(Path(__file__).with_name("Layer.qml").resolve())))
    if not component.isReady():
        print(component.errorString(),file=sys.stderr)
        return None
    app.layerComponent=component
    return component.create()

class Icono:
    def __init__(self, data, chat):
        self.movie=None
        if data.startswith(b"GIF"):
            self.buffer=QBuffer()
            self.buffer.setData(data)
            self.buffer.open(QIODevice.ReadOnly)
            self.movie=QMovie(self.buffer,b"gif")
            self.movie.frameChanged.connect(chat.update_frame)
        else:
            self.image=QImage.fromData(data)

    def frame(self):
        if not self.movie:return self.image
        if self.movie.state()==QMovie.NotRunning:self.movie.start()
        elif self.movie.state()==QMovie.Paused:self.movie.setPaused(False)
        return self.movie.currentImage()

    def pause(self):
        if self.movie and self.movie.state()==QMovie.Running:self.movie.setPaused(True)


class Overlay(QWidget):
    def __init__(self,parent,chat):
        super().__init__()
        self.main=parent
        self.playing=set()
        self.frame_timer=QTimer(self)
        self.frame_timer.setSingleShot(True)
        self.frame_timer.timeout.connect(self.update)
        self.layer=None
        self.anchor=app.primaryScreen().availableGeometry().topLeft()
        self.chat=chat
        self.setMouseTracking(True)
        self.drag=None
        self.edit=None
        self.setAttribute(Qt.WA_TranslucentBackground)
        self.setAttribute(Qt.WA_ShowWithoutActivating)
        self.setWindowTitle("Mirador · "+("Chat" if chat else "Contador"))
        self.mode(True)

    def pos(self):
        return QPoint(self.anchor) if self.layer else super().pos()

    def move(self,*coords):
        if not self.layer:return super().move(*coords)
        self.anchor=QPoint(*coords)
        screen=app.screenAt(self.anchor) or app.primaryScreen()
        handle=self.windowHandle()
        if handle.screen()!=screen:
            visible=self.isVisible()
            self.hide()
            handle.setScreen(screen)
            self.layer.setProperty("screen",screen)
            if visible:self.show()
        offset=self.anchor-screen.geometry().topLeft()
        self.layer.setProperty("margins",QMargins(offset.x(),offset.y(),0,0))
        self.update()

    def mode(self,editing):
        if self.edit!=editing:
            pos=self.pos()
            self.edit=editing
            flags=Qt.FramelessWindowHint|Qt.WindowStaysOnTopHint|Qt.Tool|Qt.WindowDoesNotAcceptFocus
            if not editing:
                flags|=Qt.WindowTransparentForInput
                if app.platformName()=="xcb":flags|=Qt.X11BypassWindowManagerHint
            self.drag=None
            self.setWindowFlags(flags)
            if self.main.layerFactory is not None:
                self.winId()
                self.layer=self.main.layerFactory.attach(self.windowHandle())
                self.move(self.anchor)
            else:
                self.move(pos)
            self.setCursor(Qt.SizeAllCursor if editing else Qt.ArrowCursor)
        self.setVisible(not self.chat or self.main.showchat.isChecked())
        self.update()

    def corner(self,pos):
        return self.chat and pos.x()>=self.width()-26 and pos.y()>=self.height()-26
    def mousePressEvent(self,e):
        if self.edit and e.button()==Qt.LeftButton:
            start=e.position() if self.layer else e.globalPosition()
            self.drag=(self.corner(e.position()),start.toPoint(),self.pos(),self.size())
    def mouseReleaseEvent(self,e):
        self.drag=None
        self.constrain()
    def mouseMoveEvent(self,e):
        if not self.edit:return
        if not self.drag or not e.buttons()&Qt.LeftButton:
            self.setCursor(Qt.SizeFDiagCursor if self.corner(e.position()) else Qt.SizeAllCursor)
            return
        sizing,start,pos,size=self.drag
        delta=(e.position() if self.layer else e.globalPosition()).toPoint()-start
        if sizing:
            self.main.widthchat.setValue(size.width()+delta.x())
            self.main.heightchat.setValue(size.height()+delta.y())
        else:self.move(pos+delta)
    def wheelEvent(self,e):
        if self.edit and e.angleDelta().y():
            c=self.main.fontpx if self.chat else self.main.px
            c.setValue(c.value()+(1 if e.angleDelta().y()>0 else -1))
            e.accept()
    def constrain(self):
        pos=self.pos()
        screen=app.screenAt(pos) or app.screenAt(pos+self.rect().center()) or app.primaryScreen()
        rect=screen.availableGeometry()
        self.move(max(rect.left(),min(pos.x(),rect.right()+1-self.width())),
                  max(rect.top(),min(pos.y(),rect.bottom()+1-self.height())))

    def update_frame(self, number):
        if not self.frame_timer.isActive():self.frame_timer.start(24)

    def hideEvent(self,event):
        for icon in self.playing:icon.pause()
        self.playing.clear()
        super().hideEvent(event)

    def paintEvent(self,event):
        m=self.main
        p=QPainter(self)
        p.setRenderHint(QPainter.Antialiasing)
        if self.edit:p.fillRect(self.rect(),QColor(70,40,130,165))
        if self.chat:
            if not self.edit and m.messages:p.fillRect(self.rect(),QColor(0,0,0,int(m.bg.value()*2.55)))
            entries=m.messages
            if self.edit and not entries:entries=[dict(nombre="Mirador",roles="[MOD] [SUB] ",texto="Arrastra el chat a tu posición",color="#64efcd")]
            if self.edit:
                p.setPen(QPen(QColor("#ebdfff"),2))
                p.drawRect(1,1,self.width()-2,self.height()-2)
                for d in (7,13,19):p.drawLine(self.width()-d-3,self.height()-5,self.width()-5,self.height()-d-3)
            y=self.height()-(25 if self.edit else 6)
            visible=set()
            for item in reversed(entries):
                c=QColor(item["color"] or "#64efcd")
                if not c.isValid() or c.lightness()<82:c=QColor("#64efcd")
                doc=QTextDocument()
                doc.setDocumentMargin(2)
                doc.setTextWidth(self.width()-14)
                def inline(key,fallback=""):
                    icon=m.images.get(key)
                    if not icon:return html.escape(fallback)
                    frame=icon.frame()
                    if frame.isNull():return html.escape(fallback)
                    visible.add(icon)
                    url=QUrl("emote:/"+key)
                    doc.addResource(QTextDocument.ImageResource,url,frame)
                    scale=min(m.fontpx.value()/frame.height(),3*m.fontpx.value()/frame.width())
                    return '<img src="%s" width="%d" height="%d">'%(url.toString(),max(1,round(frame.width()*scale)),max(1,round(frame.height()*scale)))
                parts=[inline(part.get("id"),part["texto"]) for part in item.get("partes") or [{"texto":item["texto"]}]]
                badges=""
                roles=item.get("roles") or ""
                labels=item.get("rolesIconos") or []
                for i,key in enumerate((item.get("insignias") or [])[:8]):
                    icon=inline(key)
                    if icon and i<len(labels) and labels[i]:
                        roles=roles.replace("["+labels[i]+"] ","")
                        if labels[i]=="SUB":roles=roles.replace("[SUB ","[")
                    badges+=icon
                roles=badges+html.escape(roles)
                doc.setHtml('<div style="font-size:%dpx;font-weight:600;color:white;white-space:pre-wrap"><span style="color:#ffda50">%s</span><span style="color:%s">%s:</span> %s</div>'%(m.fontpx.value(),roles,c.name(),html.escape(item["nombre"]),"".join(parts)))
                y-=doc.size().height()
                p.save();p.translate(7,y)
                if m.bg.value()<55:
                    from PySide6.QtGui import QAbstractTextDocumentLayout,QPalette,QTextCursor,QTextCharFormat
                    ctx=QAbstractTextDocumentLayout.PaintContext()
                    layer=QAbstractTextDocumentLayout.Selection()
                    cur=QTextCursor(doc);cur.select(QTextCursor.Document);layer.cursor=cur
                    fmt=QTextCharFormat();fmt.setTextOutline(QPen(QColor(0,0,0,205),2.6))
                    layer.format=fmt;ctx.selections=[layer]
                    doc.documentLayout().draw(p,ctx)
                doc.drawContents(p)
                p.restore()
                if y<=0:break
            for icon in self.playing-visible:icon.pause()
            self.playing=visible
        else:
            px=m.px.value()
            font=QFont("Sans Serif");font.setBold(True);font.setPixelSize(px)
            path=QPainterPath();path.addText(0,0,font,m.number)
            box=path.boundingRect()
            path.translate(8-box.left(),self.height()/2-box.center().y())
            p.setPen(QPen(QColor("black") if m.color.lightness()>80 else QColor("white"),max(3,px/9),Qt.SolidLine,Qt.RoundCap,Qt.RoundJoin))
            p.drawPath(path);p.fillPath(path,m.color)
            if m.source.currentText():
                p.translate(16+box.width(),9);p.scale(px/32,px/32)
                col=QColor("#aeb6c4" if m.mute is None else "#ff3c4a" if m.mute else "#2bee80")
                for color,width in [(QColor("black"),5.8),(col,2.7)]:
                    p.setPen(QPen(color,width,Qt.SolidLine,Qt.RoundCap))
                    p.drawArc(4,5,18,18,180*16,180*16)
                    p.drawLine(13,23,13,28);p.drawLine(8,28,18,28)
                    p.setBrush(color);p.drawRoundedRect(9,3,8,15,4,4)
                if m.mute:
                    for color,width in [(QColor("black"),6),(col,3)]:
                        p.setPen(QPen(color,width,Qt.SolidLine,Qt.RoundCap));p.drawLine(2,4,24,26)
                font.setPixelSize(18)
                for x,label,state,active in [(32,"REC",m.rec,"#ff3c4a"),(96,"LIVE",m.live,"#2bee80")]:
                    if state=="paused":label="PAUSA"
                    if state=="unknown":label+="?"
                    if state in ("reconnecting","changing"):label+="…"
                    color=active if state=="on" else "#aeb6c4" if state in ("off","unknown") else "#ffbe2d"
                    path=QPainterPath();path.addText(0,0,font,label)
                    box=path.boundingRect();scale=min(1.,58/box.width())
                    p.save();p.translate(x+30,16);p.scale(scale,scale)
                    path.translate(-box.center())
                    p.setBrush(Qt.NoBrush);p.setPen(QPen(QColor("black"),3,Qt.SolidLine,Qt.RoundCap,Qt.RoundJoin))
                    p.drawPath(path);p.fillPath(path,QColor(color));p.restore()
        p.end()

from perfiles import Perfiles

class Mirador(QWidget, Perfiles):
    def __init__(self):
        super().__init__()
        self.cfg=QSettings("Mirador","Mirador")
        self.setWindowTitle("Mirador 1.9")
        self.layerFactory=layer_factory()
        self.setMinimumWidth(435)
        self.setWindowIcon(QIcon(str(Path(__file__).with_name("Mirador.ico"))))
        self.images={};self.number="…";self.mute=None;self.rec=self.live="unknown";self.messages=[];self.history=[]
        self.color=QColor(self.cfg.value("color","#ffffff"))
        self.proc=QProcess(self)
        self.proc.readyReadStandardOutput.connect(self.read)
        self.proc.errorOccurred.connect(lambda *_:self.status.setText("Error al iniciar el servicio. Revisa dotnet."))
        self.proc.finished.connect(self.offline)
        v=QVBoxLayout(self);tabs=QTabWidget();v.addWidget(tabs);self.tabs=tabs
        def tab(title):
            w=QWidget();tabs.addTab(w,title);layout=QFormLayout(w);layout.setSpacing(12);return layout
        def spin(key,default,lo,hi):
            s=QSpinBox();s.setRange(lo,hi);s.setValue(int(self.cfg.value(key,default)));return s
        def button(text,action):
            b=QPushButton(text);b.clicked.connect(action);return b
        f=tab("Twitch")
        self.channel=QLineEdit(self.cfg.value("canal",""));f.addRow("Canal",self.channel)
        self.interval=spin("intervalo",30,5,3600);f.addRow("Actualizar cada (s)",self.interval)
        self.px=spin("px",36,18,96);f.addRow("Tamaño del número",self.px)
        f.addRow(button("Color del contador",self.choose))
        self.client=QLineEdit(self.cfg.value("cliente",""));self.client.setPlaceholderText("Client ID público")
        f.addRow("Twitch Helix",self.client)
        f.addRow(button("Conectar Twitch",self.login),button("Olvidar sesión",lambda:self.send(op="olvidar")))
        self.auth=QLabel();self.auth.setWordWrap(True);f.addRow(self.auth)
        o=tab("Micrófono")
        o.addRow(QLabel("OBS WebSocket 5 · Solo lectura en este PC"))
        self.port=spin("puerto",4455,1,65535);o.addRow("Puerto",self.port)
        self.password=QLineEdit();self.password.setEchoMode(QLineEdit.Password);o.addRow("Contraseña",self.password)
        self.search=button("Buscar fuentes de audio",self.find);o.addRow(self.search)
        self.source=QComboBox();self.source.addItem("")
        if self.cfg.value("fuente",""):
            self.source.addItem(self.cfg.value("fuente"));self.source.setCurrentIndex(1)
        o.addRow("Fuente",self.source)
        o.addRow(QLabel("Vacía para ocultar el indicador.\nVerde · Sin silenciar    Rojo · Silenciado\nREC · Grabación    LIVE · Directo    ? · Sin datos"))
        self.obs=QLabel("Sin conectar");o.addRow(self.obs)
        c=tab("Chat")
        self.showchat=QCheckBox("Mostrar chat de Twitch");self.showchat.setChecked(self.cfg.value("chat","0")=="1");c.addRow(self.showchat)
        self.widthchat=spin("ancho",420,180,1920);self.heightchat=spin("alto",310,90,1440)
        self.fontpx=spin("letra",21,12,48);self.bg=spin("fondo",35,0,100);self.seconds=spin("tiempo",60,0,3600)
        for label,s in [("Ancho",self.widthchat),("Alto",self.heightchat),("Letra",self.fontpx),("Fondo negro (%)",self.bg),("Ocultar tras (s) · 0 conserva",self.seconds)]:c.addRow(label,s)
        self.chatstate=QLabel();c.addRow(self.chatstate)
        d=tab("Diagnóstico");self.log=QLabel();self.log.setTextFormat(Qt.PlainText);self.log.setWordWrap(True);d.addRow(self.log)
        d.addRow(button("Copiar diagnóstico",lambda:app.clipboard().setText(self.log.text())))
        self.status=QLabel("Arrastra para mover. Usa la rueda para la letra y la esquina inferior derecha para ajustar el chat.");self.status.setWordWrap(True);v.addWidget(self.status)
        actions=QHBoxLayout()
        actions.addWidget(button("Salir",app.quit))
        actions.addWidget(button("Guardar y bloquear",self.apply),1)
        v.addLayout(actions)
        self.counter=Overlay(self,False);self.chat=Overlay(self,True)
        top=app.primaryScreen().availableGeometry().topLeft()
        for w,k,y in [(self.counter,"pos",70),(self.chat,"poschat",160)]:
            pos=self.cfg.value(k,top+QPoint(32,y))
            w.move(pos if app.screenAt(pos) else top+QPoint(32,y))
        for s in (self.px,self.widthchat,self.heightchat,self.fontpx,self.bg):s.valueChanged.connect(self.layout_windows)
        if self.layerFactory and len(app.screens())>1:
            for form,overlay in ((f,self.counter),(c,self.chat)):
                monitors=overlay.monitors=QComboBox()
                for screen in app.screens():monitors.addItem(screen.name(),screen.name())
                monitors.setCurrentText(overlay.windowHandle().screen().name())
                monitors.currentTextChanged.connect(lambda name,w=overlay:self.monitor(w,name))
                form.addRow("Pantalla",monitors)
        self.showchat.toggled.connect(self.layout_windows)
        self.source.currentTextChanged.connect(self.source_change)
        self.tray=QSystemTrayIcon(self.windowIcon(),self)
        menu=QMenu(self)
        menu.addAction("Configurar y mover",self.edit)
        self.init_profiles(v,menu,d)
        menu.addAction("Salir",app.quit)
        self.tray.setContextMenu(menu);self.tray.setToolTip("Mirador")
        self.tray.activated.connect(lambda reason:self.edit() if reason==QSystemTrayIcon.Trigger else None);self.tray.show()
        self.active_settings=None
        self.surface_info="Wayland · capa superior" if self.layerFactory else app.platformName()+" · siempre encima"
        if self.layerFactory:
            self.counter.windowHandle().screenChanged.connect(lambda *_:self.counter.update())
        app.screenRemoved.connect(lambda *_:QTimer.singleShot(100,self.restore_visible))
        self.layers=QTimer(self);self.layers.setInterval(350)
        self.layers.timeout.connect(self.raise_layers);self.layers.start()
        self.timer=QTimer(self);self.timer.timeout.connect(self.expire);self.timer.start(500)
        self.proc.start(motor() or "dotnet",[str(Path(__file__).with_name("Servicio.dll"))])
        self.session=secret("twitch") if self.cfg.value("sesion")=="1" else ""
        if self.cfg.value("clave")=="1":self.password.setText(secret("obs"))
        self.saved_pwd=self.password.text()
        self.send(op="inicio",sesion=self.session)
        self.auth.setText("Sesión guardada" if self.session else "Sin sesión · respaldo DecAPI / IVR")
        self.layout_windows()
        if self.channel.text():self.apply()
        else:self.edit()
        app.aboutToQuit.connect(self.stop)

    def monitor(self,overlay,name):
        screen=next((s for s in app.screens() if s.name()==name),None)
        if screen:
            overlay.move(screen.availableGeometry().topLeft()+QPoint(32,160 if overlay.chat else 70))
            overlay.constrain()
    def restore_visible(self):
        for overlay in (self.chat,self.counter):overlay.constrain()
    def raise_layers(self):
        if self.layerFactory:return
        if self.counter.edit or app.activePopupWidget() or app.activeModalWidget():return
        for overlay in (self.chat,self.counter):
            if overlay.isVisible():overlay.raise_()
    def offline(self):
        self.mute=None;self.rec=self.live="unknown";self.number="?"
        self.status.setText("Servicio detenido. Reinicia Mirador.")
        self.obs.setText("Sin conexión");self.chatstate.setText("Sin conexión")
        self.counter.update()
    def choose(self):
        c=QColorDialog.getColor(self.color,self)
        if c.isValid():self.color=c;self.counter.update()
    def source_change(self):
        self.mute=None;self.rec=self.live="unknown";self.layout_windows()
    def layout_windows(self):
        f=QFont("Sans Serif");f.setBold(True);f.setPixelSize(self.px.value())
        width=QFontMetrics(f).horizontalAdvance(self.number)+20
        if self.source.currentText():width+=5*self.px.value()
        self.counter.resize(width,self.px.value()+18)
        self.chat.resize(self.widthchat.value(),self.heightchat.value())
        self.chat.setVisible(self.showchat.isChecked())
        if not self.counter.edit:self.counter.constrain()
        self.counter.update();self.chat.update()
    def edit(self):
        self.showNormal();self.raise_();self.activateWindow()
        self.layout_windows()
        self.counter.mode(True);self.chat.mode(True)
    def closeEvent(self,event):
        if self.cfg.value("canal","") and QSystemTrayIcon.isSystemTrayAvailable():
            event.ignore();self.apply()
        else:app.quit()
    def stop(self):
        self.proc.closeWriteChannel()
        if not self.proc.waitForFinished(700):self.proc.kill();self.proc.waitForFinished(500)
    def send(self,**kw):
        self.proc.write((json.dumps(kw)+"\n").encode())
    def find(self):
        self.search.setEnabled(False);self.obs.setText("Buscando…")
        self.send(op="listar",puerto=str(self.port.value()),clave=self.password.text())
    def login(self):
        self.auth.setText("Conectando…");self.send(op="login",id=self.client.text().strip())
    def apply(self):
        name=re.sub(r"^(?:https?://)?(?:www\.)?twitch\.tv/|^@","",self.channel.text().lower().strip()).strip("/")
        if not re.fullmatch("[a-z0-9_]{1,25}",name):
            self.status.setText("Introduce el nombre del canal de Twitch.");self.show();return
        self.channel.setText(name)
        params=dict(canal=name,intervalo=str(self.interval.value()),chat="1" if self.showchat.isChecked() else "0",
                    fuente=self.source.currentText(),puerto=str(self.port.value()))
        self.counter.constrain();self.chat.constrain()
        settings=dict(params,px=self.px.value(),color=self.color.name(),cliente=self.client.text(),pos=self.counter.pos(),
            poschat=self.chat.pos(),ancho=self.chat.width(),alto=self.chat.height(),letra=self.fontpx.value(),tiempo=self.seconds.value(),fondo=self.bg.value())
        for k,v in settings.items():self.cfg.setValue(k,v)
        self.save_profile(settings)
        pwd=self.password.text()
        if self.active_settings!=(params,pwd):
            self.active_settings=(params,pwd)
            if pwd!=getattr(self,"saved_pwd",""):
                self.saved_pwd=pwd
                saved=secret("obs",pwd)
                self.cfg.setValue("clave","1" if saved and pwd else "0")
                if pwd and not saved:self.tray.showMessage("Mirador","Contraseña de OBS solo en memoria.")
            self.number="…";self.mute=None;self.rec=self.live="unknown";self.messages.clear();self.history.clear();self.images.clear()
            self.chatstate.setText("Conectando…" if params["chat"]=="1" else "Desactivado")
            self.obs.setText("Conectando…" if params["fuente"] else "Desactivado")
            self.send(op="activar",clave=pwd,**params)
        self.layout_windows()
        self.counter.mode(False);self.chat.mode(False);self.raise_layers()
        self.status.setText("Arrastra para mover. Usa la rueda para la letra y la esquina inferior derecha para ajustar el chat.")
        self.hide()
        return True
    def expire(self):
        n=self.seconds.value()
        if n and self.messages and time.monotonic()-self.messages[0]["t"]>n:
            self.messages=[m for m in self.messages if time.monotonic()-m["t"]<=n];self.chat.update()
    def read(self):
        while self.proc.canReadLine():
            r=json.loads(bytes(self.proc.readLine()));op=r["op"]
            if op=="vista":
                self.number=r["valor"];self.layout_windows()
                self.history=([time.strftime("%H:%M:%S")+"    "+self.number]+self.history)[:8]
                self.log.setText(self.surface_info+"\n"+self.channel.text()+"\n"+r["detalle"]+"\n"+"\n".join(self.history))
            elif op=="obs":
                self.mute=r["mute"];self.rec=r.get("rec","unknown");self.live=r.get("live","unknown");self.obs.setText(r["estado"]);self.counter.update()
            elif op=="fuentes":
                self.search.setEnabled(True);current=self.source.currentText()
                self.source.clear();self.source.addItems([""]+r["lista"])
                if current in r["lista"]:self.source.setCurrentText(current)
                self.obs.setText("Selecciona la fuente" if r["lista"] else "Sin fuentes. Comprueba OBS, puerto y contraseña.")
            elif op=="sesion":
                self.session=r["s"];saved=secret("twitch",self.session)
                self.cfg.setValue("sesion","1" if saved and self.session else "0")
                self.auth.setText(("Sesión guardada" if saved else "Sesión solo en memoria") if self.session else "Sesión eliminada")
            elif op=="url":
                self.auth.setText("Autoriza en twitch.tv/activate · "+r["c"]);QDesktopServices.openUrl(QUrl(r["url"]))
            elif op=="error":self.auth.setText(r["s"])
            elif op=="imagen":
                if r["bytes"]:self.images[r["id"]]=Icono(base64.b64decode(r["bytes"]),self.chat)
                else:self.images.pop(r["id"],None)
                self.chat.update()
            elif op=="chat":
                a=r["accion"]
                if a=="mensaje":
                    r["t"]=time.monotonic();self.messages=(self.messages+[r])[-100:]
                elif a=="actualizar":
                    for item in self.messages:
                        if item["id"]==r["id"]:
                            item.update(r)
                            break
                elif a=="quitar":self.messages=[m for m in self.messages if m["id"]!=r["id"]]
                elif a=="borrar":self.messages=[m for m in self.messages if r["usuario"] and m["usuario"]!=r["usuario"]]
                else:self.chatstate.setText(a)
                self.chat.update()

if __name__=="__main__":
    app=QApplication(sys.argv);app.setQuitOnLastWindowClosed(False)
    from PySide6.QtNetwork import QLocalServer,QLocalSocket
    command=b"chat" if "--chat" in sys.argv else b"editar"
    if "--perfil" in sys.argv:
        arg=sys.argv[sys.argv.index("--perfil")+1:][:1]
        if not arg or arg[0] not in ("1","2","3","4","5"):sys.exit("Usa --perfil 1 a 5")
        command=arg[0].encode()
    path=QStandardPaths.writableLocation(QStandardPaths.RuntimeLocation)+"/mirador"
    lock=QLockFile(path+".lock")
    if not lock.tryLock(0):
        client=QLocalSocket()
        client.connectToServer(path)
        if not client.waitForConnected(1500):sys.exit("Mirador ya está abierto.")
        client.write(command)
        client.waitForBytesWritten(1000)
        client.disconnectFromServer()
        sys.exit(0)
    if not motor():QMessageBox.warning(None,"Mirador","Falta el runtime de .NET 8 o posterior.");sys.exit(1)
    if not Path(__file__).with_name("Servicio.dll").is_file():sys.exit("Compila el motor de Linux antes de abrir Mirador.")
    w=Mirador()
    if len(command)==1:w.switch(int(command))
    elif "--chat" in sys.argv:w.tabs.setCurrentIndex(2);w.edit()
    server=QLocalServer()
    server.setSocketOptions(QLocalServer.UserAccessOption)
    QLocalServer.removeServer(path)
    def recibir():
        c=server.nextPendingConnection()
        def comando():
            cmd=bytes(c.readAll())
            if len(cmd)==1 and cmd in b"12345":w.switch(int(cmd))
            elif cmd in (b"chat",b"editar"):
                w.tabs.setCurrentIndex(2 if cmd==b"chat" else 0)
                w.edit()
            c.disconnectFromServer()
        c.readyRead.connect(comando)
        c.disconnected.connect(c.deleteLater)
        if c.bytesAvailable():comando()
    server.newConnection.connect(recibir)
    server.listen(path)
    sys.exit(app.exec())
