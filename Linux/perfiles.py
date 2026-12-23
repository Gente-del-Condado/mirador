from PySide6.QtCore import QSignalBlocker, QTimer
from PySide6.QtGui import QColor
from PySide6.QtWidgets import QComboBox, QHBoxLayout, QInputDialog, QPushButton, QCheckBox, QLabel


class Perfiles:
    def init_profiles(self, layout, menu, diagnostics):
        self.slot = int(self.cfg.value("perfil", 1))
        self.controls = dict(px=self.px, ancho=self.widthchat, alto=self.heightchat,
                             letra=self.fontpx, fondo=self.bg, tiempo=self.seconds, intervalo=self.interval)
        row = QHBoxLayout()
        row.addWidget(QLabel("Perfil"))
        self.profiles = QComboBox()
        self.profiles.setMinimumContentsLength(12)
        self.profiles.setSizeAdjustPolicy(QComboBox.AdjustToMinimumContentsLengthWithIcon)
        row.addWidget(self.profiles, 1)
        rename = QPushButton("Renombrar…")
        rename.clicked.connect(self.rename_profile)
        row.addWidget(rename)
        layout.insertLayout(0, row)
        self.profile_menu = menu.addMenu("Perfiles")
        self.refresh_profiles()
        self.profiles.activated.connect(lambda i: self.switch(i+1, editing=True))
        self.shortcuts = QCheckBox("Atajos globales de KDE · Ctrl + Mayús + 1 a 5")
        diagnostics.addRow(self.shortcuts)
        diagnostics.addRow(QLabel("Otros escritorios · asigna Mirador --perfil 1 a 5"))
        self.info = QLabel()
        self.info.setWordWrap(True)
        diagnostics.addRow(self.info)
        self.bus = None
        self.shortcuts.toggled.connect(self.bind_keys)
        self.shortcuts.setChecked(self.cfg.value("atajos", "0") == "1")

    def refresh_profiles(self):
        self.profile_menu.clear()
        self.profiles.clear()
        for i in range(1, 6):
            name = self.cfg.value(f"perfiles/{i}/nombre", f"Perfil {i}")
            title = f"{i} · {name}"
            self.profiles.addItem(title)
            a = self.profile_menu.addAction(title.replace("&", "&&"))
            a.setCheckable(True)
            a.setChecked(i == self.slot)
            a.triggered.connect(lambda checked=False, n=i: self.switch(n))
        self.profiles.setCurrentIndex(self.slot-1)
        self.tray.setToolTip("Mirador · " + self.profiles.currentText())

    def rename_profile(self):
        key = f"perfiles/{self.slot}/nombre"
        name, ok = QInputDialog.getText(self, "Renombrar perfil", "Nombre del juego",
                                        text=self.cfg.value(key, f"Perfil {self.slot}"))
        if ok and name.strip():
            self.cfg.setValue(key, name.strip()[:32])
            self.refresh_profiles()

    def save_profile(self, settings):
        for key in (*self.controls, "pos", "poschat", "color", "chat", "fuente"):
            self.cfg.setValue(f"perfiles/{self.slot}/{key}", settings[key])
        self.cfg.setValue("perfil", self.slot)
        self.cfg.sync()

    def switch(self, n, editing=False):
        if not 1 <= n <= 5 or n == self.slot:
            return
        if self.counter.edit:
            if not editing:
                self.status.setText("Guarda y bloquea antes de usar los atajos.")
                return
            if not self.apply():
                self.profiles.setCurrentIndex(self.slot-1)
                return
        self.slot = n
        prefix = f"perfiles/{n}/"
        if self.cfg.contains(prefix+"px"):
            def get(k):
                return self.cfg.value(prefix+k)
            for k, control in self.controls.items():
                with QSignalBlocker(control):
                    control.setValue(int(get(k)))
            self.color = QColor(get("color"))
            source = get("fuente")
            if self.source.findText(source) < 0:
                self.source.addItem(source)
            self.source.setCurrentText(source)
            self.showchat.setChecked(get("chat") == "1")
            for w, key in [(self.counter, "pos"), (self.chat, "poschat")]:
                w.move(get(key))
                if hasattr(w, "monitors"):
                    with QSignalBlocker(w.monitors):
                        w.monitors.setCurrentText(w.windowHandle().screen().name())
            self.layout_windows()
        self.refresh_profiles()
        self.apply()
        if editing:
            self.edit()

    def bind_keys(self, enabled):
        # KGlobalAccel mantiene las asignaciones personalizadas del usuario.
        self.cfg.setValue("atajos", "0")
        self.info.clear()
        if self.bus:
            self.bus.close()
            self.bus = None
        if not enabled:
            return
        try:
            import dbus
            from dbus.mainloop.glib import DBusGMainLoop
            service = "org.kde.kglobalaccel"
            self.bus = dbus.SessionBus(private=True, mainloop=DBusGMainLoop())
            if not self.bus.name_has_owner(service):
                raise RuntimeError("KGlobalAccel")
            api = dbus.Interface(self.bus.get_object(service, "/kglobalaccel"), "org.kde.KGlobalAccel")
            missing = []
            for n in range(1, 6):
                action = ["mirador", f"perfil{n}", "Mirador", f"Perfil {n}"]
                api.doRegister(action)
                keys = api.setShortcut(action, [0x06000030+n], 2)
                if not any(keys):
                    missing.append(str(n))
            self.bus.add_signal_receiver(self.pressed, "globalShortcutPressed",
                service+".Component", service, api.getComponent("mirador"))
            self.cfg.setValue("atajos", "1")
            self.info.setText("Sin atajo para " + ", ".join(missing) if missing else
                              "Puedes cambiar las teclas en Preferencias del sistema → Atajos → Mirador.")
        except Exception as error:
            self.shortcuts.setChecked(False)
            self.info.setText(f"Atajos de KDE no disponibles ({error}). Asigna ./Mirador --perfil 1 en tu escritorio.")

    def pressed(self, component, action, timestamp):
        if component == "mirador" and action in [f"perfil{i}" for i in range(1, 6)]:
            QTimer.singleShot(0, lambda: self.switch(int(action[-1])))
