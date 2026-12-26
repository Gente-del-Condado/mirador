"""Mide la CPU de la interfaz Qt con un GIF local y ajustes aislados."""
import argparse
import hashlib
import os
from pathlib import Path
import statistics
import sys
import tempfile
import time


def medir(ruta):
    from PySide6.QtTest import QTest
    sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "Linux"))
    import mirador as m

    datos = ruta.read_bytes()
    if not datos.startswith(b"GIF"):
        raise ValueError("Se necesita un GIF animado.")
    print("SHA-256 del GIF", hashlib.sha256(datos).hexdigest())
    m.secret = lambda *args: False
    app = m.app = m.QApplication([])
    app.setQuitOnLastWindowClosed(False)
    ventana = m.Mirador()
    try:
        ventana.showchat.setChecked(True)
        ventana.seconds.setValue(0)
        ventana.chat.mode(False)
        ventana.hide()
        ventana.chat.resize(630, 550)
        QTest.qWait(250)
        ventana.images = {str(i): m.Icono(datos, ventana.chat) for i in range(30)}
        if ventana.images["0"].movie.frameCount() < 2:
            raise ValueError("El GIF debe contener varios fotogramas.")
        print("Opacidad (%) | Contorno | GIF visibles | CPU de 50 capturas (ms) | CPU en 3 s (ms)")
        for opacidad, contorno, cantidad in [(100, 1, 0), (100, 1, 3), (80, 1, 3), (80, 0, 3), (100, 1, 3)]:
            ventana.style_values.update(opacidad=opacidad, contorno=contorno)
            ventana.chat.documents.clear()
            ventana.chat.layers.clear()
            ventana.messages = [
                dict(t=time.monotonic(), nombre=f"Chat{i}", id=str(i), color="#42eecc",
                     roles="[MOD] ", texto="Hola mundo", partes=[dict(texto="Hola mundo ")] +
                     [dict(texto="GIF", id=str(3*i+j)) for j in range(cantidad)])
                for i in range(10)
            ]
            ventana.chat.grab()
            visibles = len(ventana.chat.playing)
            if visibles != 10*cantidad:
                raise RuntimeError(f"Se esperaban {10*cantidad} GIF y se ven {visibles}. Revisa la escala.")
            muestras = []
            for _ in range(3):
                inicio = time.process_time()
                for _ in range(50):
                    ventana.chat.grab()
                muestras.append((time.process_time()-inicio)*1000)
            QTest.qWait(200)
            inicio = time.process_time()
            QTest.qWait(3000)
            cpu = (time.process_time()-inicio)*1000
            print(opacidad, contorno, visibles, round(statistics.median(muestras), 1),
                  round(cpu, 1), sep=" | ", flush=True)
    finally:
        ventana.stop()
        ventana.tray.hide()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("gif", type=Path, help="GIF animado local")
    args = parser.parse_args()
    with tempfile.TemporaryDirectory() as temp:
        os.environ.update(QT_QPA_PLATFORM="offscreen", QT_SCALE_FACTOR="1",
                          XDG_CONFIG_HOME=temp, XDG_CACHE_HOME=temp, XDG_DATA_HOME=temp)
        medir(args.gif)
