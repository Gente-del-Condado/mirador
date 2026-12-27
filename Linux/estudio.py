from pathlib import Path
from PySide6.QtWidgets import QComboBox,QCheckBox,QSpinBox,QLineEdit,QColorDialog,QPushButton
from PySide6.QtGui import QColor
from PySide6.QtCore import QSignalBlocker

SCHEMA=[line.split("|") for line in Path(__file__).with_name("opciones.txt").read_text().splitlines()]

BASE=[line.split("|") for line in Path(__file__).with_name("perfil.txt").read_text().splitlines()]

class Estudio:
    def portable(self):
        data={"formato":"mirador-2","nombre":self.cfg.value(f"perfiles/{self.slot}/nombre",f"Perfil {self.slot}")}
        for _,k,default,*bounds in BASE:
            data[k]=str(self.cfg.value(k,default))
        for _,k,_,default,*bounds in SCHEMA:
            data[k]=str(self.cfg.value(k,default))
        for key,x,y in [("pos","x","y"),("poschat","cx","cy")]:
            point=self.cfg.value(key)
            if point:
                data[x]=str(point.x())
                data[y]=str(point.y())
        return data

    @staticmethod
    def validate_profile(data):
        import re
        if data["formato"]!="mirador-2" or not isinstance(data["nombre"],str) or len(data["nombre"])>32:raise ValueError()
        data.setdefault("rendimiento","0")  # Perfiles anteriores a 2.5
        for _,key,default,*bounds in BASE+[a[:2]+a[3:] for a in SCHEMA]:
            v=data[key]
            if not isinstance(v,str) or len(v)>200 or not v.isprintable() and v:raise ValueError()
            if bounds and (not re.fullmatch(r"-?[0-9]+",v) or not int(bounds[0])<=int(v)<=int(bounds[1])):raise ValueError()
            if default.startswith("#") and not re.fullmatch("#[0-9A-Fa-f]{6}",v):raise ValueError()

    def import_profile(self,data):
        from PySide6.QtCore import QPoint
        self.validate_profile(data)
        for k,w in self.controls.items():w.setValue(int(data[k]))
        self.color=QColor(data["color"])
        self.showchat.setChecked(data["chat"]=="1")
        if self.source.findText(data["fuente"])<0:self.source.addItem(data["fuente"])
        self.source.setCurrentText(data["fuente"])
        for _,k,*_ in SCHEMA:self.cfg.setValue(k,data[k])
        self.load_style("")
        self.counter.move(QPoint(int(data["x"]),int(data["y"])))
        self.chat.move(QPoint(int(data["cx"]),int(data["cy"])))
        self.cfg.setValue(f"perfiles/{self.slot}/nombre",data["nombre"])
        self.refresh_profiles()
        self.layout_windows()
        self.apply()
        self.edit()

    def profile_file(self,reading):
        from PySide6.QtWidgets import QFileDialog,QMessageBox
        import json
        if reading and not self.cfg.value("canal",""):
            self.status.setText("Guarda el canal antes de importar.")
            return
        dialog=QFileDialog.getOpenFileName if reading else QFileDialog.getSaveFileName
        name=dialog(self,"Perfil de Mirador","" if reading else f"Mirador-{self.slot}.json","JSON (*.json)")[0]
        if not name:return
        try:
            if reading:
                with open(name,"rb") as f:raw=f.read(65537)
                if len(raw)>65536:raise ValueError()
                data=json.loads(raw)
                self.validate_profile(data)
                if QMessageBox.question(self,"Mirador",f"¿Reemplazar el perfil {self.slot} y guardar los ajustes actuales?")==QMessageBox.Yes:
                    self.import_profile(data)
            else:Path(name).write_text(json.dumps(self.portable(),ensure_ascii=False,indent=2),encoding="utf-8")
        except (ValueError,OSError,KeyError,TypeError):
            self.status.setText("Revisa el formato y los permisos del archivo.")

    def startup(self,enabled):
        from PySide6.QtCore import QStandardPaths
        target=Path(QStandardPaths.writableLocation(QStandardPaths.ConfigLocation))/"autostart"/"mirador.desktop"
        if enabled is None:return target.is_file()
        try:
            if enabled:
                path=str(Path(__file__).with_name("Mirador").resolve())
                if any(c in path for c in '\n\r'):raise ValueError()
                for ch in ('\\','"','`','$'):path=path.replace(ch,'\\'+ch)
                target.parent.mkdir(parents=True,exist_ok=True)
                target.write_text('[Desktop Entry]\nType=Application\nName=Mirador\nExec="'+path.replace("%","%%")+'"\n')
            else:target.unlink(missing_ok=True)
        except (ValueError,OSError):self.status.setText("No se pudo modificar el inicio automático.")

    def init_style(self,sections):
        self.style_values={}
        self.style_controls={}
        for section,key,title,default,*bounds in SCHEMA:
            form=sections[section]
            if key=="rendimiento":
                control=QComboBox()
                control.addItems(["Calidad original","Automático","Equilibrado · 30 FPS","Competitivo · 20 FPS","Ahorro · 10 FPS"])
                control.currentIndexChanged.connect(lambda v:self.style_changed("rendimiento",v))
                form.addRow(title,control)
            elif bounds==["0","1"]:
                control=QCheckBox(title)
                control.toggled.connect(lambda v,k=key:self.style_changed(k,int(v)))
                form.addRow(control)
            elif bounds:
                control=QSpinBox()
                control.setRange(*map(int,bounds))
                control.valueChanged.connect(lambda v,k=key:self.style_changed(k,v))
                form.addRow(title,control)
            elif default.startswith("#"):
                control=QPushButton()
                control.clicked.connect(lambda _,k=key:self.select_color(k))
                form.addRow(title,control)
            else:
                control=QLineEdit()
                control.setMaxLength(64)
                control.textChanged.connect(lambda v,k=key:self.style_changed(k,v))
                form.addRow(title,control)
            self.style_controls[key]=control
        self.load_style("")

    def select_color(self,key):
        color=QColorDialog.getColor(QColor(self.style_values[key]),self)
        if color.isValid():
            self.style_changed(key,color.name())
            self.paint_color(key)

    def paint_color(self,key):
        c=self.style_values[key]
        button=self.style_controls[key]
        button.setText(c)
        button.setStyleSheet(f"border-left:18px solid {c};")

    def style_changed(self,key,value):
        self.style_values[key]=value
        if hasattr(self,"chat"):
            self.chat.documents.clear()
            self.layout_windows()

    def load_style(self,prefix):
        for _,k,_,default,*bounds in SCHEMA:
            value=str(self.cfg.value(prefix+k,default))
            if bounds:
                value=max(int(bounds[0]),min(int(bounds[1]),int(value) if value.isdigit() else int(default)))
            w=self.style_controls[k]
            self.style_values[k]=value
            with QSignalBlocker(w):
                if isinstance(w,QCheckBox):w.setChecked(bool(value))
                elif isinstance(w,QComboBox):w.setCurrentIndex(value)
                elif isinstance(w,QSpinBox):w.setValue(value)
                elif isinstance(w,QLineEdit):w.setText(value)
                else:self.paint_color(k)
        if hasattr(self,"chat"):self.chat.documents.clear()

    def games(self,form):
        from PySide6.QtWidgets import QLabel
        from PySide6.QtCore import QTimer
        self.rules=[]
        for i in range(1,6):
            w=QLineEdit(self.cfg.value(f"juego{i}",""))
            w.setPlaceholderText("cs2.exe, Minecraft")
            w.setMaxLength(200)
            form.addRow(f"Perfil {i} · aplicaciones",w)
            self.rules.append(w)
        self.default_game=QSpinBox()
        self.default_game.setRange(0,5)
        self.default_game.setValue(int(self.cfg.value("escritorio",0)))
        self.default_game.setSpecialValueText("Conservar")
        form.addRow("Otras aplicaciones",self.default_game)
        self.auto_game=QCheckBox("Detectar el juego en primer plano")
        self.auto_game.setChecked(self.cfg.value("automatico","0")=="1")
        form.addRow(self.auto_game)
        self.game_status=QLabel()
        self.game_status.setWordWrap(True)
        form.addRow(self.game_status)
        self.focus_timer=QTimer(self)
        self.focus_timer.setSingleShot(True)
        self.focus_timer.setInterval(50)
        self.watcher=None
        self.focus_timer.timeout.connect(self.poll_focus)
        self.focus=None
        self.last_game=None
        self.current_game=""

    def save_games(self):
        for i,w in enumerate(self.rules,1):self.cfg.setValue(f"juego{i}",w.text())
        self.cfg.setValue("escritorio",self.default_game.value())
        self.cfg.setValue("automatico",str(int(self.auto_game.isChecked())))
        if not self.auto_game.isChecked():
            self.stop_games()
            return
        if not self.focus and not self.watcher and not self.focus_timer.isActive():
            if self.layerFactory or __import__("os").getenv("WAYLAND_DISPLAY"):
                try:self.focus=KWinFocus(self)
                except RuntimeError:
                    self.game_status.setText("Detección no disponible en este escritorio. Usa los atajos.")
                    return
            else:
                from PySide6.QtCore import QProcess
                self.watcher=QProcess(self)
                self.watcher.readyReadStandardOutput.connect(self.focus_changed)
                self.watcher.finished.connect(self.focus_failed)
                self.watcher.errorOccurred.connect(self.focus_failed)
                self.watcher.start("xprop",["-root","-spy","_NET_ACTIVE_WINDOW"])
            self.game_status.setText("Detección activa")
        if self.focus or self.watcher:self.focus_timer.start(50)

    def focus_changed(self):
        if not self.watcher:return
        self.watcher.readAllStandardOutput()
        self.focus_timer.start(50)

    def focus_failed(self,*args):
        if self.watcher and self.watcher is self.sender():
            self.watcher.deleteLater()
            self.watcher=None
            self.game_status.setText("X11 requiere xprop para leer la aplicación activa.")
            self.focus_timer.start(1100)

    def stop_games(self):
        self.focus_timer.stop()
        if self.watcher:
            watcher,self.watcher=self.watcher,None
            watcher.kill();watcher.waitForFinished(250);watcher.deleteLater()
        if self.focus:self.focus.close()
        self.focus=None
        self.last_game=None
        self.game_status.clear()

    def poll_focus(self):
        if not self.auto_game.isChecked():return
        if not self.watcher and not self.focus:self.focus_timer.start(1100)
        if self.counter.edit:return
        if self.focus:self.detect_game(self.current_game)
        else:
            import subprocess,re
            try:
                def prop(*args):
                    return subprocess.check_output(["xprop",*args],stderr=subprocess.DEVNULL,timeout=.25,text=True)
                window=re.search(r"0x[0-9a-fA-F]+",prop("-root","_NET_ACTIVE_WINDOW"))
                if window:
                    names=re.findall(r'"([^"]+)"',prop("-id",window[0],"WM_CLASS"))
                    if names:self.detect_game(names[-1])
            except (OSError,subprocess.SubprocessError,UnicodeError):
                self.game_status.setText("X11 requiere xprop para leer la aplicación activa.")

    def detect_game(self,value):
        def clean(v):return v.strip().lower().removesuffix(".exe")
        app=clean(value)
        if not app or app==self.last_game or app in ("mirador","mirador.py"):return
        self.last_game=app
        self.game_status.setText("Aplicación activa · "+app[:80])
        target=next((i for i,w in enumerate(self.rules,1)
                     if app in map(clean,w.text().split(","))),self.default_game.value())
        if target:self.switch(target)


from PySide6.QtCore import QObject,Slot,ClassInfo

@ClassInfo(**{"D-Bus Interface":"es.mirador.Focus"})
class KWinFocus(QObject):
    def __init__(self,parent):
        super().__init__(parent)
        from PySide6.QtDBus import QDBusConnection,QDBusInterface,QDBusMessage
        self.owner=parent
        self.bus=QDBusConnection.sessionBus()
        self.service="es.mirador.Focus"
        self.api=QDBusInterface("org.kde.KWin","/Scripting","org.kde.kwin.Scripting",self.bus)
        if not self.api.isValid():raise RuntimeError()
        if not self.bus.registerService(self.service):raise RuntimeError()
        if not self.bus.registerObject("/Focus",self,QDBusConnection.ExportAllSlots):
            self.bus.unregisterService(self.service)
            raise RuntimeError()
        path=str(Path(__file__).with_name("focus.js"))
        reply=self.api.call("loadScript",path,self.service)
        if reply.type()==QDBusMessage.ErrorMessage or not reply.arguments() or reply.arguments()[0]<0:
            self.close()
            raise RuntimeError()
        script=QDBusInterface("org.kde.KWin","/Scripting/Script"+str(reply.arguments()[0]),"org.kde.kwin.Script",self.bus)
        if script.call("run").type()==QDBusMessage.ErrorMessage:
            self.close()
            raise RuntimeError()

    @Slot(str)
    def activated(self,name):
        self.owner.current_game=name[:200]
        self.owner.focus_timer.start(50)

    def close(self):
        self.api.call("unloadScript",self.service)
        self.bus.unregisterObject("/Focus")
        self.bus.unregisterService(self.service)
        self.deleteLater()
