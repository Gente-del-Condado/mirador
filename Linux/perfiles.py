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
        self.shortcuts = QCheckBox("Activar atajos globales de KDE")
        diagnostics.addRow(self.shortcuts)
        edit_keys = QPushButton("Configurar atajos…")
        edit_keys.clicked.connect(self.edit_keys)
        diagnostics.addRow(edit_keys)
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
        for key in (*self.controls, *self.style_values, "pos", "poschat", "color", "chat", "fuente"):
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
            self.load_style(prefix)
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
            self.key_api = api
            self.actions = []
            for n in range(1, 6):
                action = ["mirador", f"perfil{n}", "Mirador", f"Perfil {n}"]
                api.doRegister(action)
                self.actions.append(action)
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
            if not getattr(self,"editing_keys",False):
                QTimer.singleShot(0, lambda: self.switch(int(action[-1])))

    def assign_keys(self, values):
        api = self.key_api
        used = [key for key in values if key]
        if len(used) != len(set(used)):
            raise ValueError("Dos perfiles usan la misma combinación.")
        old = [list(api.shortcut(action)) for action in self.actions]
        for i, key in enumerate(values):
            if key and not any(key in seq for seq in old) and not api.isGlobalShortcutAvailable(key, "mirador"):
                raise ValueError(f"El atajo del perfil {i+1} ya está ocupado.")

        def replace(sequences):
            # Liberar primero permite intercambiar dos combinaciones.
            for action in self.actions:
                api.setShortcut(action, [], 6)
            for i, (action, seq) in enumerate(zip(self.actions, sequences)):
                result = api.setShortcut(action, seq, 6)
                if list(filter(bool, result)) != list(filter(bool, seq)):
                    raise ValueError(f"KDE no aceptó el atajo del perfil {i+1}.")
        try:
            replace([[v] if v else [] for v in values])
        except Exception:
            replace(old)
            raise

    def edit_keys(self):
        from PySide6.QtWidgets import QDialog, QFormLayout, QKeySequenceEdit, QDialogButtonBox
        from PySide6.QtGui import QKeySequence
        if not self.bus:
            self.info.setText("Activa los atajos de KDE o asigna Mirador --perfil 1 a 5 en tu escritorio.")
            return
        dialog = QDialog(self)
        dialog.setWindowTitle("Mirador · Atajos de perfiles")
        form = QFormLayout(dialog)
        fields = []
        for i, action in enumerate(self.actions):
            seq = self.key_api.shortcut(action)
            field = QKeySequenceEdit(QKeySequence(int(seq[0])) if seq else QKeySequence())
            field.setMaximumSequenceLength(1)
            field.setClearButtonEnabled(True)
            fields.append(field)
            form.addRow(self.profiles.itemText(i), field)
        error = QLabel()
        error.setWordWrap(True)
        form.addRow(error)
        buttons = QDialogButtonBox()
        reset = buttons.addButton("Restablecer", QDialogButtonBox.ResetRole)
        buttons.addButton("Guardar", QDialogButtonBox.AcceptRole)
        buttons.addButton("Cancelar", QDialogButtonBox.RejectRole)
        form.addRow(buttons)

        def save():
            keys = [k.keySequence()[0].toCombined() if k.keySequence().count() else 0 for k in fields]
            if any(k and not (k & 0x1e000000 or 0x01000030 <= k <= 0x01000052) for k in keys):
                error.setText("Usa una tecla de función o añade Ctrl, Alt, Mayús o Meta.")
                return
            try:
                self.assign_keys(keys)
            except Exception as exc:
                error.setText(str(exc))
                return
            self.info.setText("Atajos guardados en KDE.")
            dialog.accept()

        def defaults():
            for n, field in enumerate(fields, 1):
                field.setKeySequence(QKeySequence(0x06000030+n))
        reset.clicked.connect(defaults)
        buttons.accepted.connect(save)
        buttons.rejected.connect(dialog.reject)
        self.editing_keys = True
        try:
            dialog.exec()
        finally:
            self.editing_keys = False
