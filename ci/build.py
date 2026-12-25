"""Compila en una copia limpia del commit seleccionado. No modifica las fuentes."""
from pathlib import Path
import os
import re
import shutil
import subprocess
import sys
import tarfile
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[1]


def version(tag):
    if not re.fullmatch(r"v?[0-9]+\.[0-9]+(?:\.[0-9]+)?(?:-[0-9A-Za-z]+(?:[.-][0-9A-Za-z]+)*)?", tag):
        raise ValueError("Se esperaba una etiqueta como v1.10, v2.0.1 o v2.0.1-rc.1")
    return tag.removeprefix("v")


def build(tag, output):
    ver = version(tag)
    win = f"Mirador-{ver}-Windows"
    linux = f"Mirador-{ver}-Linux"
    dotnet = os.environ.get("DOTNET", "dotnet")
    with tempfile.TemporaryDirectory() as work:
        src = Path(work)
        epoch = subprocess.check_output(["git", "show", "-s", "--format=%ct", "HEAD"], cwd=ROOT, text=True).strip()
        subprocess.run(["git", "checkout-index", "--all", f"--prefix={work}/"], cwd=ROOT, check=True)
        (src/"global.json").write_text('{"sdk":{"version":"8.0.100","rollForward":"latestFeature"}}')
        for file in [*src.glob("*.cs"), src/"Linux/mirador.py", src/"LEEME.txt"]:
            text = file.read_text(encoding="utf-8")
            if file.name == "Servicios.cs":
                text = re.sub(r'VersionActual="[^"]+"', 'VersionActual="'+ver.split("-")[0]+'"', text)
            text = re.sub(r"(Mirador[ /]|Windows y Linux )\d+\.\d+(?:\.\d+)?(?:-[\w.-]+)?",
                          lambda m: m[1]+ver, text)
            file.write_text(text, encoding="utf-8")
        env = dict(os.environ, MIRADOR_VERSION=ver, SOURCE_DATE_EPOCH=epoch,
                   DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
        def run(*args):
            subprocess.run(args, cwd=src, env=env, check=True)
        run(dotnet, "build", "ci/Windows.csproj", "-c", "Release", "-p:Version="+ver)
        run(dotnet, "run", "--project", "Pruebas/Pruebas.csproj", "-c", "Release")
        run("sh", "empaquetar.sh", "ci/bin/Release/net48/Mirador.exe")
        dist = src/"dist"
        with zipfile.ZipFile(dist/(win+".zip")) as z:
            if z.testzip() or not z.read(win+"/Mirador.exe").startswith(b"MZ"):
                raise ValueError("Paquete Windows dañado")
        with tarfile.open(dist/(linux+".tar.gz")) as t:
            for path in ("Mirador", "Linux/Mirador"):
                if not t.getmember(linux+"/"+path).mode & 0o111:
                    raise ValueError("Falta el permiso de ejecución")
            for path in ("Linux/mirador.py", "Linux/perfiles.py"):
                compile(t.extractfile(linux+"/"+path).read(), path, "exec")
            t.getmember(linux+"/Linux/Servicio.dll")
        subprocess.run(["sha256sum", "-c", "SHA256SUMS"], cwd=dist, check=True)
        output.mkdir(exist_ok=True, parents=True)
        for file in dist.iterdir():
            shutil.copyfile(file, output/file.name)


if __name__ == "__main__":
    build(sys.argv[1], Path(sys.argv[2]))
