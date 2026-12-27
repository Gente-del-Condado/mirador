import base64, hashlib, weakref
from PySide6.QtGui import QRegion
from PySide6.QtCore import QBuffer,QIODevice
from PySide6.QtGui import QMovie,QImage
import os, sys, json, time, html, re, subprocess, shutil
from pathlib import Path
from PySide6.QtCore import Qt, QTimer, QProcess, QSettings, QPoint, QMargins, QUrl, QLockFile, QStandardPaths
from PySide6.QtGui import QIcon, QPainter, QColor, QPen, QFont, QFontMetrics, QPainterPath, QTextDocument, QDesktopServices, QAction
from PySide6.QtWidgets import (QApplication,QWidget,QLabel,QLineEdit,QSpinBox,QPushButton,QFormLayout,QVBoxLayout,QHBoxLayout,QCheckBox,QComboBox,QSystemTrayIcon,QMenu,QMessageBox,QColorDialog)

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

class Animacion:
    """Una línea temporal por GIF y ventana, incluso con distintos IDs."""
    def __init__(self,data,chat):
        self.buffer=QBuffer()
        self.buffer.setData(data)
        self.buffer.open(QIODevice.ReadOnly)
        self.movie=QMovie(self.buffer,b"gif")
        self.movie.frameChanged.connect(chat.update_frame)


class Icono:
    def __init__(self, data, chat):
        self.movie=None
        if data.startswith(b"GIF"):
            key=hashlib.sha256(data).digest()
            animation=chat.animations.get(key)
            if animation is None:
                animation=Animacion(data,chat)
                chat.animations[key]=animation
            self.animation=animation
            self.movie=animation.movie
        else:
            self.image=QImage.fromData(data)

    def frame(self):
        if not self.movie:return self.image
        if self.movie.state()==QMovie.NotRunning:self.movie.start()
        elif self.movie.state()==QMovie.Paused:self.movie.setPaused(False)
        return self.movie.currentImage()

    def pause(self):
        if self.movie and self.movie.state()==QMovie.Running:self.movie.setPaused(True)


from PySide6.QtGui import QPyTextObject, QTextFormat
from PySide6.QtCore import QSizeF
from math import ceil

class ImagenesEnLinea(QPyTextObject):
    # Qt decide la posición exacta (incluido texto bidireccional y saltos).
    # Solo se extraen los GIF para componerlos sobre la capa estática.
    def __init__(self,doc,frames):
        super().__init__(doc)
        self.frames=frames
        self.sprites=[]

    def intrinsicSize(self,doc,pos,fmt):
        f=fmt.toImageFormat()
        return QSizeF(f.width(),f.height())

    def drawObject(self,painter,rect,doc,pos,fmt):
        icon=self.frames.get(QUrl(fmt.toImageFormat().name()))
        if not icon:return
        if icon.movie:self.sprites.append((painter.transform().mapRect(rect),icon))
        else:painter.drawImage(rect,icon.frame())


class Overlay(QWidget):
    def __init__(self,parent,chat):
        super().__init__()
        self.main=parent
        self.playing=set()
        self.animations=weakref.WeakValueDictionary()
        self.rows=[]
        self.motion=QRegion()
        self.partial=False
        self.paints=0
        self.last_frame=0
        self.cost_ms=0
        self.documents={}
        self.layers={}
        self.frame_timer=QTimer(self)
        self.frame_timer.setSingleShot(True)
        self.frame_timer.timeout.connect(self.refresh_animation)
        self.frame_timer.setTimerType(Qt.PreciseTimer)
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
        if self.main.style_values["iman"]:
            pos=self.pos()
            rect=(app.screenAt(pos) or app.primaryScreen()).availableGeometry()
            for x in (rect.left(),rect.right()+1-self.width()):
                if abs(x-pos.x())<=14:pos.setX(x)
            for y in (rect.top(),rect.bottom()+1-self.height()):
                if abs(y-pos.y())<=14:pos.setY(y)
            self.move(pos)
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

    def frame_interval(self):
        mode=self.main.style_values["rendimiento"]
        if mode==1:
            return 50 if self.cost_ms>=3 or len(self.playing)>=24 else 34 if len(self.playing)>=10 else 24
        return (24,24,34,50,100)[mode]

    def update_frame(self, number):
        if self.isVisible() and not self.frame_timer.isActive():
            delay=self.frame_interval()
            # Agrupar señales cercanas sin retrasar los GIF lentos.
            self.frame_timer.start(max(3,ceil(delay-1000*(time.monotonic()-self.last_frame))))

    def refresh_animation(self):
        if not self.isVisible():return
        if not self.rows or self.motion.isEmpty():
            self.update()
            return
        # Solo utilizar el plano anterior para el repintado síncrono del reloj.
        # Una actualización de mensajes, estilo, DPI o geometría siempre lo reconstruye.
        self.partial=True
        try:self.repaint(self.motion)
        finally:self.partial=False

    def hideEvent(self,event):
        for icon in self.playing:icon.pause()
        self.playing.clear()
        self.documents.clear()
        self.layers.clear()
        self.rows.clear()
        self.motion=QRegion()
        self.frame_timer.stop()
        super().hideEvent(event)

    def highlighted(self,item,st):
        m=self.main
        return st["menciones"] and any(name and re.search(r"(?<!\w)@?"+re.escape(name)+r"(?!\w)",item["texto"],re.I) for name in (m.channel.text(),st["usuario"]))

    def draw_row(self,p,doc,item,st):
        if self.highlighted(item,st):
            p.fillRect(0,0,int(doc.size().width()),int(doc.size().height()),QColor(115,79,180,145))
        if st["contorno"] or st["sombra"]:
            from PySide6.QtGui import QAbstractTextDocumentLayout,QPalette,QTextCursor,QTextCharFormat
            ctx=QAbstractTextDocumentLayout.PaintContext()
            layer=QAbstractTextDocumentLayout.Selection()
            cur=QTextCursor(doc);cur.select(QTextCursor.Document);layer.cursor=cur
            fmt=QTextCharFormat();fmt.setTextOutline(QPen(QColor(0,0,0,205),2.6))
            layer.format=fmt;ctx.selections=[layer]
            if st["sombra"]:
                p.save();p.translate(2,2);doc.documentLayout().draw(p,ctx);p.restore()
            if st["contorno"]:doc.documentLayout().draw(p,ctx)
        doc.drawContents(p)

    def paintEvent(self,event):
        m=self.main
        st=m.style_values
        p=QPainter(self)
        p.setOpacity(st["opacidad" if self.chat else "contador"]/100)
        p.setRenderHint(QPainter.Antialiasing)
        if self.edit:p.fillRect(self.rect(),QColor(70,40,130,165))
        if self.chat:
            self.paints+=1
            self.last_frame=time.monotonic()
            if not self.edit and m.messages:p.fillRect(self.rect(),QColor(0,0,0,int(m.bg.value()*2.55)))
            if self.partial and self.rows:
                # Qt recorta el pintado a los rectángulos animados. Restaurar el
                # fondo de cada fila antes de dibujar el nuevo fotograma con alfa.
                current={}
                for y,image,sprites in self.rows:
                    p.save()
                    p.translate(7,y)
                    p.setOpacity(1)
                    p.drawImage(0,0,image)
                    p.setOpacity(st["opacidad"]/100)
                    for rect,movie in sprites:
                        if movie not in current:current[movie]=movie.currentImage()
                        p.drawImage(rect,current[movie])
                    p.restore()
                self.cost_ms=.85*self.cost_ms+150*(time.monotonic()-self.last_frame)
                return
            rows=[]
            motion=QRegion()
            reusable=not self.edit
            entries=m.messages
            if self.edit and not entries:entries=[dict(nombre="Mirador",roles="[MOD] [SUB] ",texto="Arrastra el chat a tu posición",color="#64efcd",respuesta="Invitado")]
            if self.edit:
                p.setPen(QPen(QColor("#ebdfff"),2))
                p.drawRect(1,1,self.width()-2,self.height()-2)
                for d in (7,13,19):p.drawLine(self.width()-d-3,self.height()-5,self.width()-5,self.height()-d-3)
            y=self.height()-(25 if self.edit else 6)
            visible=set()
            documents={}
            layers={}
            budget=16*1024*1024
            ratio=self.devicePixelRatioF()
            now=time.monotonic()
            fade=min(st["fundido"],m.seconds.value())
            for item in reversed(entries):
                # Solo se conserva la composición de las filas visibles.
                left=item["t"]+m.seconds.value()-now if fade and not self.edit and "t" in item else float("inf")
                fading=left<=fade
                row_key=(id(item),self.width(),m.fontpx.value(),fading)
                cached=self.documents.get(row_key)
                if cached and all(m.images.get(k) is icon for k,icon in cached[2].items()):
                    _,doc,resources,frames=cached

                else:
                    resources,frames={},{}
                    c=QColor(item["color"] or "#64efcd")
                    if not c.isValid() or c.lightness()<82:c=QColor("#64efcd")
                    doc=QTextDocument()
                    if st["roles"]:
                        for role,col in (("[MOD","modcolor"),("[VIP","vipcolor"),("[SUB","subcolor")):
                            if role in (item.get("roles") or ""):
                                c=QColor(st[col])
                                break
                    doc.setDefaultFont(QFont(st["familia"]))
                    doc.setDocumentMargin(2)
                    doc.setTextWidth(self.width()-14)
                    def inline(key,fallback="",size="emote"):
                        icon=m.images.get(key)
                        if key:resources[key]=icon
                        if not icon:return html.escape(fallback)
                        frame=icon.frame()
                        if frame.isNull():return html.escape(fallback)
                        url=QUrl("emote:/"+key)
                        frames[url]=icon
                        doc.addResource(QTextDocument.ImageResource,url,frame)
                        scale=st[size]/100*min(m.fontpx.value()/frame.height(),3*m.fontpx.value()/frame.width())
                        return '<img src="%s" width="%d" height="%d">'%(url.toString(),max(1,round(frame.width()*scale)),max(1,round(frame.height()*scale)))
                    parts=[inline(part.get("id"),part["texto"]) for part in item.get("partes") or [{"texto":item["texto"]}]]
                    badges=""
                    roles=item.get("roles") or ""
                    labels=item.get("rolesIconos") or []
                    for i,key in enumerate((item.get("insignias") or [])[:8]):
                        icon=inline(key,size="insignia")
                        if icon and i<len(labels) and labels[i]:
                            roles=roles.replace("["+labels[i]+"] ","")
                            if labels[i]=="SUB":roles=roles.replace("[SUB ","[")
                        badges+=icon
                    roles=badges+html.escape(roles)
                    nick=item["nombre"]
                    if st["respuestas"] and item.get("respuesta"):nick+=" → @"+item["respuesta"]
                    doc.setHtml('<div style="font-size:%dpx;font-weight:600;color:white;white-space:pre-wrap"><span style="color:#ffda50">%s</span><span style="color:%s">%s:</span> %s</div>'%(m.fontpx.value(),roles,c.name(),html.escape(nick),"".join(parts)))
                documents[row_key]=(item,doc,resources,frames)
                visible.update(frames.values())
                y-=doc.size().height()
                p.save();p.translate(7,y)
                if fading:
                    p.setOpacity(st["opacidad"]/100*max(0,left/fade))
                    if not self.frame_timer.isActive():self.frame_timer.start(50)
                height=ceil(doc.size().height())+4
                width=self.width()-10
                cost=ceil(width*ratio)*ceil(height*ratio)*4
                key=(doc,ratio,self.edit,m.channel.text(),p.opacity())
                cached_layer=self.layers.get(key)
                if cost<=budget and not fading:
                    budget-=cost
                    if cached_layer is None:
                        if doc.blockCount()==1 and doc.begin().text().replace("\ufffc","").isascii() and not self.highlighted(item,st):
                            width=min(width,ceil(doc.idealWidth())+10)
                        image=QImage(ceil(width*ratio),ceil(height*ratio),QImage.Format_ARGB32_Premultiplied)
                        image.setDevicePixelRatio(ratio)
                        image.fill(Qt.transparent)
                        handler=ImagenesEnLinea(doc,frames) if frames else None
                        layout=doc.documentLayout()
                        if frames:layout.registerHandler(QTextFormat.ImageObject,handler)
                        with QPainter(image) as brush:
                            brush.setRenderHint(QPainter.Antialiasing)
                            brush.setOpacity(p.opacity())
                            self.draw_row(brush,doc,item,st)
                        if frames:layout.unregisterHandler(QTextFormat.ImageObject,handler)
                        sprites=[(rect,icon.movie) for rect,icon in handler.sprites] if handler else []
                        region=QRegion()
                        for rect,_ in sprites:region|=rect.toAlignedRect().adjusted(-1,-1,1,1)
                        cached_layer=image,sprites,region
                        if handler:handler.deleteLater()
                    layers[key]=cached_layer
                    image,sprites,region=cached_layer
                    # El texto y el fondo de mención ya llevan el alfa del perfil.
                    # Los GIF todavía se componen con la opacidad original.
                    alpha=p.opacity()
                    p.setOpacity(1.0)
                    p.drawImage(0,0,image)
                    p.setOpacity(alpha)
                    rows.append((y,image,sprites))
                    if sprites:motion|=region.translated(7,round(y))
                    for rect,movie in sprites:p.drawImage(rect,movie.currentImage())
                else:
                    reusable=False
                    for url,icon in frames.items():
                        if icon.movie:doc.addResource(QTextDocument.ImageResource,url,icon.frame())
                    self.draw_row(p,doc,item,st)
                p.restore()
                y-=st["margen"]
                if y<=0:break
            self.rows=rows if reusable else []
            self.motion=motion
            active={icon.movie for icon in visible if icon.movie}
            for icon in self.playing-visible:
                if icon.movie not in active:icon.pause()
            for movie in active:
                if movie.state()==QMovie.Paused:movie.setPaused(False)
            self.playing=visible
            self.documents=documents
            self.layers=layers
        else:
            px=m.px.value()
            font=QFont("Sans Serif");font.setBold(True);font.setPixelSize(px)
            path=QPainterPath();path.addText(0,0,font,m.number)
            box=path.boundingRect()
            path.translate(8-box.left(),px/2+9-box.center().y())
            p.setPen(QPen(QColor("black") if m.color.lightness()>80 else QColor("white"),max(3,px/9),Qt.SolidLine,Qt.RoundCap,Qt.RoundJoin))
            p.drawPath(path);p.fillPath(path,m.color)
            if m.details:
                small=QFont(font);small.setPixelSize(max(12,px//2))
                p.save();p.setFont(small);p.setOpacity(1)
                p.fillRect(0,self.height()-2*small.pixelSize(),self.width(),2*small.pixelSize(),QColor("black"))
                p.setPen(QColor("#ffdd66"))
                p.drawText(5,self.height()-small.pixelSize()//2,m.details)
                p.restore()
            if m.source.currentText():
                vertical=st["vertical"]
                p.translate(7 if vertical else 16+box.width(),px+9 if vertical else 9)
                p.scale(px/32,px/32)
                p.setOpacity(st["micro"]/100)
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
                if st["micro"]:p.translate(0 if vertical else 32,32 if vertical else 0)
                for key,label,state,active in m.outputs():
                    p.setOpacity(st[key]/100)
                    rec=label=="REC"
                    if state=="paused":label="PAUSA"
                    if state=="unknown":label+="?"
                    if state in ("reconnecting","changing"):label+="…"
                    color=active if state=="on" else "#aeb6c4" if state in ("off","unknown") else "#ffbe2d"
                    if st["compacto"] and state in ("on","off"):
                        p.setPen(QPen(QColor("black"),2))
                        p.setBrush(QColor(color))
                        if rec:p.drawEllipse(6,6,20,20)
                        else:
                            p.drawEllipse(12,12,8,8)
                            for ink,width in (("black",5),(color,2.7)):
                                p.setPen(QPen(QColor(ink),width))
                                for r in (8,13):
                                    for angle in (-45,135):p.drawArc(16-r,16-r,2*r,2*r,angle*16,90*16)
                        p.translate(0 if vertical else 32,32 if vertical else 0)
                        continue
                    if st["compacto"]:label="Ⅱ" if state=="paused" else "?" if state=="unknown" else "…"
                    path=QPainterPath();path.addText(0,0,font,label)
                    box=path.boundingRect();scale=min(1.,58/box.width())
                    p.save();p.translate(16 if st["compacto"] else 30,16);p.scale(scale,scale)
                    path.translate(-box.center())
                    p.setBrush(Qt.NoBrush);p.setPen(QPen(QColor("black"),3,Qt.SolidLine,Qt.RoundCap,Qt.RoundJoin))
                    p.drawPath(path);p.fillPath(path,QColor(color));p.restore()
                    p.translate(0 if vertical else (32 if st["compacto"] else 64),32 if vertical else 0)
        p.end()

from perfiles import Perfiles
from estudio import Estudio

class Mirador(QWidget, Perfiles, Estudio):
    def __init__(self):
        super().__init__()
        self.cfg=QSettings("Mirador","Mirador")
        self.setWindowTitle("Mirador 2.5")
        self.layerFactory=layer_factory()
        self.setMinimumWidth(435)
        self.setWindowIcon(QIcon(str(Path(__file__).with_name("Mirador.ico"))))
        self.details=""
        self.images={};self.number="…";self.mute=None;self.rec=self.live="unknown";self.messages=[];self.history=[]
        self.color=QColor(self.cfg.value("color","#ffffff"))
        self.proc=QProcess(self)
        self.proc.readyReadStandardOutput.connect(self.read)
        self.proc.errorOccurred.connect(self.process_error)
        self.cycle=0;self.generations={}
        self.stopping=False
        self.retry=QTimer(self)
        self.retry.setSingleShot(True)
        self.retry.timeout.connect(self.start_service)
        self.delay=1
        self.runtime=motor() or "dotnet"
        self.proc.finished.connect(self.offline)
        from PySide6.QtWidgets import QListWidget,QStackedWidget,QScrollArea
        from PySide6.QtGui import QPalette
        palette=self.palette()
        for role,ink in ((QPalette.Button,"#292c40"),(QPalette.ButtonText,"#f0efff"),
                         (QPalette.Text,"#f0efff"),(QPalette.Base,"#292c40"),(QPalette.Highlight,"#694ed3")):
            palette.setColor(role,QColor(ink))
        self.setPalette(palette)
        self.setStyleSheet("""
            QWidget { background:#181a28;color:#eef0fb;font-size:14px; }
            QWidget#sidebar,QListWidget {background:#10121d;border:0;}
            QListWidget::item {padding:12px;border-radius:6px;margin:2px;}
            QListWidget::item:selected,QPushButton#primary {background:#694ed3;color:white;}
            QLabel#brand {background:transparent;font-size:24px;font-weight:700;padding:16px;}
            QLabel#heading {font-size:23px;font-weight:bold;padding-bottom:14px;}
            QLabel#tip {color:#b4bdd7;padding:8px;}
            QPushButton,QLineEdit,QComboBox,QSpinBox {background:#292c40;border:1px solid #3c4259;border-radius:5px;padding:7px;min-height:18px;}
            QPushButton:hover,QPushButton#primary:hover {background:#544590;}
            QLineEdit:focus,QComboBox:focus,QSpinBox:focus {border:1px solid #a48aff;}
            QScrollArea {border:none;}
            QCheckBox {padding:5px 0;}
            QCheckBox::indicator {width:17px;height:17px;border:1px solid #878ca6;border-radius:4px;background:#222638;}
            QCheckBox::indicator:checked {background:#977aff;border:3px solid #4e398c;width:13px;height:13px;}
            QScrollBar:vertical {width:10px;}
        """)
        root=QHBoxLayout(self);root.setContentsMargins(0,0,0,0)
        sidebar=QWidget();sidebar.setObjectName("sidebar");sidebar.setFixedWidth(183)
        nav=QVBoxLayout(sidebar)
        brand=QLabel("Mirador");brand.setObjectName("brand");nav.addWidget(brand)
        self.navigation=QListWidget()
        nav.addWidget(self.navigation)
        root.addWidget(sidebar)
        v=QVBoxLayout();v.setContentsMargins(16,16,20,16);root.addLayout(v,1)
        tabs=QStackedWidget();v.addWidget(tabs,1);self.tabs=tabs
        self.navigation.currentRowChanged.connect(tabs.setCurrentIndex)
        tabs.currentChanged.connect(self.navigation.setCurrentRow)
        def tab(title):
            w=QWidget();scroll=QScrollArea();scroll.setWidgetResizable(True)
            scroll.setWidget(w);tabs.addWidget(scroll);self.navigation.addItem(title)
            layout=QFormLayout(w);layout.setSpacing(9)
            layout.setRowWrapPolicy(QFormLayout.WrapLongRows)
            layout.setFieldGrowthPolicy(QFormLayout.AllNonFixedFieldsGrow)
            title_label=QLabel(title);title_label.setObjectName("heading")
            layout.addRow(title_label)
            return layout
        f,overlay_form,c,twitch_form,o,profiles,keys,d=[tab(title) for title in
            ("General","Superposición","Chat","Twitch","OBS","Perfiles","Atajos","Diagnóstico")]
        self.navigation.setCurrentRow(0)
        self.resize(790,min(700,app.primaryScreen().availableGeometry().height()-45))
        def spin(key,default,lo,hi):
            s=QSpinBox();s.setRange(lo,hi);s.setValue(int(self.cfg.value(key,default)));return s
        def button(text,action):
            b=QPushButton(text);b.clicked.connect(action);return b
        self.channel=QLineEdit(self.cfg.value("canal",""));f.addRow("Canal",self.channel)
        self.interval=spin("intervalo",30,5,3600);f.addRow("Actualizar cada (s)",self.interval)
        self.px=spin("px",36,18,96);overlay_form.addRow("Tamaño del número",self.px)
        overlay_form.addRow(button("Color del contador",self.choose))
        self.client=QLineEdit(self.cfg.value("cliente",""));self.client.setPlaceholderText("Client ID público")
        twitch_form.addRow("Twitch Helix",self.client)
        twitch_form.addRow(button("Conectar Twitch",self.login),button("Olvidar sesión",lambda:self.send(op="olvidar")))
        self.auth=QLabel();self.auth.setWordWrap(True);twitch_form.addRow(self.auth)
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
        self.showchat=QCheckBox("Mostrar chat de Twitch");self.showchat.setChecked(self.cfg.value("chat","0")=="1");c.addRow(self.showchat)
        self.widthchat=spin("ancho",420,180,1920);self.heightchat=spin("alto",310,90,1440)
        self.fontpx=spin("letra",21,12,48);self.bg=spin("fondo",35,0,100);self.seconds=spin("tiempo",60,0,3600)
        for label,s in [("Ancho",self.widthchat),("Alto",self.heightchat),("Letra",self.fontpx),("Fondo negro (%)",self.bg),("Ocultar tras (s) · 0 conserva",self.seconds)]:c.addRow(label,s)
        self.chatstate=QLabel();c.addRow(self.chatstate)
        self.log=QLabel();self.log.setTextFormat(Qt.PlainText);self.log.setWordWrap(True);d.addRow(self.log)
        d.addRow(button("Copiar diagnóstico",lambda:app.clipboard().setText(self.log.text()+"\n"+self.event_log.text())))
        self.status=QLabel("Arrastra para mover. Usa la rueda para la letra y la esquina inferior derecha para ajustar el chat.");self.status.setWordWrap(True);self.status.setObjectName("tip");v.addWidget(self.status)
        actions=QHBoxLayout()
        actions.addWidget(button("Salir",app.quit))
        save=button("Guardar y bloquear",self.apply);save.setObjectName("primary");actions.addWidget(save,1)
        v.addLayout(actions)
        self.games(profiles)
        profiles.addRow(button("Exportar perfil guardado",lambda:self.profile_file(False)),button("Importar JSON",lambda:self.profile_file(True)))
        self.startup_box=QCheckBox("Iniciar con el escritorio")
        self.startup_box.setChecked(self.startup(None))
        self.startup_box.toggled.connect(self.startup)
        f.addRow(self.startup_box)
        self.updates=QCheckBox("Consultar GitHub al iniciar")
        self.downloads=QCheckBox("Descargar el paquete y verificar SHA-256")
        for w,k in [(self.updates,"buscarVersion"),(self.downloads,"bajarVersion")]:
            w.setChecked(self.cfg.value(k,"0")=="1")
            w.toggled.connect(lambda value,key=k:self.cfg.setValue(key,str(int(value))))
            f.addRow(w)
        self.service_status=QLabel()
        self.service_status.setWordWrap(True)
        self.service_status.setTextFormat(Qt.PlainText)
        d.addRow(self.service_status)
        self.received=0
        self.metrics=QLabel()
        self.metrics.setWordWrap(True)
        self.disk_stats=QLabel()
        self.disk_stats.setWordWrap(True)
        self.measure_button=button("Medir rendimiento durante 3 s",self.measure)
        d.addRow(self.measure_button)
        d.addRow(self.metrics)
        d.addRow(self.disk_stats)
        self.events=[]
        self.event_log=QLabel()
        self.event_log.setTextFormat(Qt.PlainText)
        self.event_log.setWordWrap(True)
        d.addRow(self.event_log)
        self.result=QLabel()
        self.result.setWordWrap(True)
        self.result.setTextInteractionFlags(Qt.TextSelectableByMouse)
        f.addRow(button("Buscar actualización",self.check_update))
        f.addRow(self.result)
        d.addRow(button("Vaciar caché en disco",lambda:self.send(op="limpiar")))
        d.addRow(button("Olvidar contraseña de OBS",self.forget_obs))
        self.init_style({"OBS":o,"Chat":c,"Superposición":overlay_form})
        self.counter=Overlay(self,False);self.chat=Overlay(self,True)
        top=app.primaryScreen().availableGeometry().topLeft()
        for w,k,y in [(self.counter,"pos",70),(self.chat,"poschat",160)]:
            pos=self.cfg.value(k,top+QPoint(32,y))
            w.move(pos if app.screenAt(pos) else top+QPoint(32,y))
        for s in (self.px,self.widthchat,self.heightchat,self.fontpx,self.bg):s.valueChanged.connect(self.layout_windows)
        if self.layerFactory:
            for form,overlay in ((overlay_form,self.counter),(c,self.chat)):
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
        self.init_profiles(v,menu,keys)
        for spinbox in self.findChildren(QSpinBox):spinbox.setButtonSymbols(QSpinBox.PlusMinus)
        menu.addAction("Salir",app.quit)
        self.tray.setContextMenu(menu);self.tray.setToolTip("Mirador")
        self.tray.activated.connect(lambda reason:self.edit() if reason==QSystemTrayIcon.Trigger else None);self.tray.show()
        self.active_settings=None
        self.surface_info="Wayland · capa superior" if self.layerFactory else app.platformName()+" · siempre encima"
        if self.layerFactory:
            self.counter.windowHandle().screenChanged.connect(lambda *_:self.counter.update())
        def watch(screen):
            screen.availableGeometryChanged.connect(lambda *_:QTimer.singleShot(100,self.restore_visible))
        for screen in app.screens():watch(screen)
        app.screenAdded.connect(watch)
        app.screenAdded.connect(lambda *_:QTimer.singleShot(100,self.restore_visible))
        app.screenRemoved.connect(lambda *_:QTimer.singleShot(100,self.restore_visible))
        self.layers=QTimer(self);self.layers.setInterval(350)
        self.layers.timeout.connect(self.raise_layers)
        if not self.layerFactory:self.layers.start()
        self.batch=QTimer(self);self.batch.setSingleShot(True);self.batch.timeout.connect(self.flush_chat)
        self.timer=QTimer(self);self.timer.timeout.connect(self.expire);self.timer.setSingleShot(True)
        self.seconds.valueChanged.connect(self.expire)
        self.session=secret("twitch") if self.cfg.value("sesion")=="1" else ""
        if self.cfg.value("clave")=="1":self.password.setText(secret("obs"))
        self.saved_pwd=self.password.text()
        self.start_service()
        if self.updates.isChecked():self.check_update()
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
        for overlay in (self.chat,self.counter):
            overlay.constrain()
            if hasattr(overlay,"monitors"):
                from PySide6.QtCore import QSignalBlocker
                with QSignalBlocker(overlay.monitors):
                    overlay.monitors.clear()
                    for screen in app.screens():overlay.monitors.addItem(screen.name(),screen.name())
                    overlay.monitors.setCurrentText(overlay.screen().name())
    def raise_layers(self):
        if self.layerFactory:return
        if self.counter.edit or app.activePopupWidget() or app.activeModalWidget():return
        for overlay in (self.chat,self.counter):
            if overlay.isVisible():overlay.raise_()
    def forget_obs(self):
        self.password.clear()
        if secret("obs","") or self.cfg.value("clave")!="1":
            self.cfg.setValue("clave","0")
            self.saved_pwd=""
            self.status.setText("Contraseña eliminada. Guarda para volver a conectar.")
        else:self.status.setText("No se pudo borrar la contraseña del llavero.")
    def check_update(self):
        self.result.setText("Consultando GitHub…")
        self.send(op="version",descargar=str(int(self.downloads.isChecked())))
    def start_service(self):
        if self.stopping:return
        self.started=time.monotonic()
        self.proc.start(self.runtime,[str(Path(__file__).with_name("Servicio.dll"))])
        self.send(op="inicio",sesion=self.session)
        if self.active_settings:
            self.images.clear()
            self.chat.update()
            params,pwd=self.active_settings
            self.activate_service(params,pwd)
        if self.delay>1:self.status.setText("Reconectando el servicio…")
    def activate_service(self,params,pwd,previous=None):
        self.cycle+=1
        old=previous[0] if previous else {}
        for op,keys in (("chat",("canal","chat")),("vista",("canal","intervalo")),("obs",("fuente","puerto","extras"))):
            if all(old.get(k)==params[k] for k in keys) and (op!="obs" or previous[1]==pwd):continue
            self.generations[op]=str(self.cycle)
            if op=="chat":
                if previous:self.messages.clear()
                self.images.clear();self.batch.stop()
                self.chatstate.setText("Conectando…" if params["chat"]=="1" else "Desactivado")
            elif op=="vista":
                if old.get("canal")!=params["canal"]:self.number="…";self.history.clear()
            else:
                self.details="";self.mute=None;self.rec=self.live="unknown"
                self.obs.setText("Conectando…" if params["fuente"] else "Desactivado")
        self.send(op="activar",ciclo=str(self.cycle),clave=pwd,**params,
                  **{"ciclo"+k.title():v for k,v in self.generations.items()})
    def flush_chat(self):
        self.expire()
        self.chat.update()
    def process_error(self,error):
        if error==QProcess.FailedToStart:self.offline()
    def offline(self):
        if self.stopping or self.retry.isActive():return
        if time.monotonic()-self.started>60:self.delay=1
        self.cycle+=1
        self.incident("Interrupción del servicio local")
        self.retry.start(self.delay*1000)
        self.status.setText(f"Servicio detenido. Reintento en {self.delay} s.")
        self.delay=min(60,2*self.delay)
        self.search.setEnabled(True)
        self.details="";self.mute=None;self.rec=self.live="unknown";self.number="?"
        self.obs.setText("Sin conexión");self.chatstate.setText("Sin conexión")
        self.counter.update()
    def choose(self):
        c=QColorDialog.getColor(self.color,self)
        if c.isValid():self.color=c;self.counter.update()
    def source_change(self):
        self.layout_windows()
    def outputs(self):
        st=self.style_values
        return [row for row in (("grabacion","REC",self.rec,"#ff3c4a"),("directo","LIVE",self.live,"#2bee80"))
                if st[row[0]] and not (st["activos"] and row[2]=="off")]
    def layout_windows(self):
        f=QFont("Sans Serif");f.setBold(True);f.setPixelSize(self.px.value())
        width=QFontMetrics(f).horizontalAdvance(self.number)+20
        st=self.style_values
        px=self.px.value()
        height=px+18
        if self.source.currentText():
            n=len(self.outputs())
            if st["vertical"]:
                width=max(width,2*px+12)
                height+=px*(bool(st["micro"])+n)
            else:width+=px*(bool(st["micro"])+n*(1 if st["compacto"] else 2))
        if self.details:
            f.setPixelSize(max(12,px//2))
            width=max(width,QFontMetrics(f).horizontalAdvance(self.details)+14)
            width=min(width,self.counter.screen().availableGeometry().width())
            height+=2*f.pixelSize()
        self.counter.resize(width,height)
        self.chat.resize(self.widthchat.value(),self.heightchat.value())
        self.chat.setVisible(self.showchat.isChecked())
        if not self.counter.edit:self.counter.constrain()
        self.counter.update()
        if self.chat.edit:self.chat.update()
    def edit(self):
        self.showNormal();self.raise_();self.activateWindow()
        self.update_status()
        self.layout_windows()
        self.counter.mode(True);self.chat.mode(True)
    def closeEvent(self,event):
        if self.cfg.value("canal","") and QSystemTrayIcon.isSystemTrayAvailable():
            event.ignore();self.apply()
        else:app.quit()
    def stop(self):
        self.stopping=True
        self.stop_games()
        self.retry.stop()
        self.proc.closeWriteChannel()
        if not self.proc.waitForFinished(700):self.proc.kill();self.proc.waitForFinished(500)
    def send(self,**kw):
        if self.proc.state()==QProcess.NotRunning:
            self.status.setText("Servicio desconectado. Esperando el reintento.")
            return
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
        from estudio import SCHEMA
        params["extras"]=",".join(a[1] for a in SCHEMA if a[0]=="OBS" and self.style_values[a[1]])
        self.counter.constrain();self.chat.constrain()
        settings=dict(params,px=self.px.value(),color=self.color.name(),cliente=self.client.text(),pos=self.counter.pos(),
            poschat=self.chat.pos(),ancho=self.chat.width(),alto=self.chat.height(),letra=self.fontpx.value(),tiempo=self.seconds.value(),fondo=self.bg.value())
        settings.update(self.style_values)
        for k,v in settings.items():self.cfg.setValue(k,v)
        self.save_profile(settings)
        self.save_games()
        pwd=self.password.text()
        if self.active_settings!=(params,pwd):
            previous=self.active_settings
            self.active_settings=(params,pwd)
            if pwd!=getattr(self,"saved_pwd",""):
                self.saved_pwd=pwd
                saved=secret("obs",pwd)
                self.cfg.setValue("clave","1" if saved and pwd else "0")
                if pwd and not saved:self.tray.showMessage("Mirador","Contraseña de OBS solo en memoria.")
            self.activate_service(params,pwd,previous)
        self.expire()
        self.layout_windows()
        self.counter.mode(False);self.chat.mode(False);self.raise_layers()
        self.status.setText("Arrastra para mover. Usa la rueda para la letra y la esquina inferior derecha para ajustar el chat.")
        self.hide()
        return True
    def expire(self):
        self.timer.stop()
        n=self.seconds.value()
        if not n or not self.messages:return
        now=time.monotonic()
        if now-self.messages[0]["t"]>=n:
            self.messages=[m for m in self.messages if now-m["t"]<n]
            self.chat.update()
        if self.messages:
            left=self.messages[0]["t"]+n-now
            fade=min(n,self.style_values["fundido"])
            if left>fade:left-=fade
            else:self.chat.update()
            self.timer.start(max(1,int(left*1000)+1))
    def measure(self):
        self.measure_button.setEnabled(False)
        self.metrics.setText("Midiendo la interfaz…")
        self.disk_stats.setText("")
        port=self.port.value() if self.source.currentText() else 0
        self.send(op="medir",puerto=str(port),clave=self.password.text() if port else "")
        start=time.monotonic()
        cpu=time.process_time()
        count=self.received
        paints=self.chat.paints
        def finish():
            elapsed=time.monotonic()-start
            usage=100*(time.process_time()-cpu)/elapsed
            rss=int(Path("/proc/self/statm").read_text().split()[1])*os.sysconf("SC_PAGE_SIZE")/1048576
            gifs=[i.movie for i in self.chat.playing if i.movie]
            self.metrics.setText(
                f"Interfaz · CPU {usage:.1f} % de un núcleo · RAM {rss:.1f} MiB\n"
                f"GIF visibles · {len(gifs)} identificadores · {len(set(gifs))} animaciones\n"
                f"{(self.chat.paints-paints)/elapsed:.1f} repintados/s · {(self.received-count)/elapsed:.1f} mensajes/s")
            self.measure_button.setEnabled(True)
        QTimer.singleShot(3000,self,finish)

    def incident(self,message):
        # Solo frases fijas. El historial de sesión no incluye datos del chat ni claves.
        self.events=([time.strftime("%H:%M:%S")+"   "+message]+self.events)[:8]
        self.event_log.setText("Incidencias recientes\n"+"\n".join(self.events))
    def update_status(self):
        self.service_status.setText("Twitch · "+self.auth.text()+"\nChat · "+(self.chatstate.text() or "Desactivado")+"\nOBS · "+self.obs.text())
    def read(self,draining=False):
        # Una notificación a Qt por lote. Mantener el orden de las acciones
        # de moderación y el límite de historial aun en ráfagas largas.
        proc=self.proc
        received=0
        changed=False
        deadline=time.monotonic()+.005
        for index_read in range(1024 if draining else 64):
            if index_read and not index_read%64 and time.monotonic()>=deadline:break
            if not proc.canReadLine():break
            try:
                r=json.loads(bytes(proc.readLine()))
                op=r["op"]
            except (ValueError,KeyError,TypeError):
                continue
            if "ciclo" in r:
                group="chat" if op=="imagen" else "obs" if op=="datos" else op
                if self.retry.isActive() or r["ciclo"]!=self.generations.get(group,str(self.cycle)):continue
            if op=="vista":
                if self.number!=r["valor"]:
                    self.number=r["valor"];self.layout_windows()
                if self.delay>1:self.status.setText("Servicio conectado.")
                self.history=([time.strftime("%H:%M:%S")+"    "+self.number]+self.history)[:8]
                self.log.setText(self.surface_info+"\n"+self.channel.text()+"\n"+r["detalle"]+"\n"+"\n".join(self.history))
            elif op=="medicion":self.disk_stats.setText(r["texto"])
            elif op=="resultado":
                self.result.setText(r["texto"])
                self.status.setText(r["texto"])
                if not self.isVisible() and r["texto"].startswith(("Disponible","Descarga")):
                    self.tray.showMessage("Mirador",r["texto"])
            elif op=="datos":
                if self.details!=r["texto"]:
                    self.details=r["texto"]
                    self.layout_windows()
            elif op=="obs":
                if r.get("live")=="unknown" and r.get("rec")=="unknown":self.details=""
                state=(r["mute"],r.get("rec","unknown"),r.get("live","unknown"))
                if state!=(self.mute,self.rec,self.live):
                    self.mute,self.rec,self.live=state
                    self.layout_windows()
                if r["estado"]!=self.obs.text() and r["mute"] is None:self.incident("OBS sin datos de audio")
                self.obs.setText(r["estado"])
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
            elif op=="error":
                self.incident("Error del servicio")
                self.auth.setText(r["s"])
            elif op=="imagen":
                if r["bytes"]:self.images[r["id"]]=Icono(base64.b64decode(r["bytes"]),self.chat)
                else:self.images.pop(r["id"],None)
                changed=True
            elif op=="chat":
                a=r["accion"]
                if a=="mensaje":
                    received+=1
                    messages=self.messages
                    r["t"]=time.monotonic()
                    messages.append(r)
                    if len(messages)>100:del messages[:-100]
                elif a=="actualizar":
                    for index,item in enumerate(self.messages):
                        if item["id"]==r["id"]:
                            self.messages[index]=dict(item,**r)
                            break
                elif a=="quitar":self.messages=[m for m in self.messages if m["id"]!=r["id"]]
                elif a=="borrar":self.messages=[m for m in self.messages if r["usuario"] and m["usuario"]!=r["usuario"]]
                else:
                    if a.startswith("Desconectado"):self.incident("Se perdió la conexión del chat")
                    self.chatstate.setText(a)
                changed=True
        if received:self.received+=received
        if changed and not self.batch.isActive():self.batch.start(16)
        if proc.canReadLine():QTimer.singleShot(0,lambda:self.read(True))
        elif self.isVisible():self.update_status()

if __name__=="__main__":
    app=QApplication(sys.argv);app.setDesktopFileName("mirador");app.setApplicationName("mirador");app.setQuitOnLastWindowClosed(False)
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
