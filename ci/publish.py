"""Publica los mismos paquetes en Forgejo y GitHub, sin reemplazar versiones."""
from hashlib import sha256
import json
import os
from pathlib import Path
import secrets
import sys
import urllib.error
import urllib.parse
import urllib.request

from build import version

FORGEJO = "https://gentedelcondado.es/forgejo/api/v1/repos/wolfbelmi88/mirador"
GITHUB = "https://api.github.com/repos/Gente-del-Condado/mirador"


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args):
        return None


class Repo:
    def __init__(self, base, token):
        if not token:
            raise RuntimeError("Falta la credencial de publicación de " + base)
        self.base = base
        self.github = base == GITHUB
        self.auth = ("Bearer " if self.github else "token ") + token
        self.http = urllib.request.build_opener(NoRedirect)

    def call(self, path, data=None, method=None, content_type="application/json", upload=False):
        url = self.base + path
        if upload:
            url = url.replace("https://api.github.com/", "https://uploads.github.com/")
        if isinstance(data, dict):
            data = json.dumps(data).encode()
        headers = {"Authorization": self.auth, "Content-Type": content_type,
                   "User-Agent": "Mirador-Releases", "Accept": "application/json"}
        req = urllib.request.Request(url, data=data, method=method, headers=headers)
        try:
            with self.http.open(req, timeout=60) as response:
                return None if response.status == 204 else json.load(response)
        except urllib.error.HTTPError as e:
            if e.code == 404 and path.startswith("/releases/tags/"):
                return None
            raise RuntimeError(f"{req.get_method()} {url} HTTP {e.code}") from None

    def check_tag(self, tag, commit):
        current = (self.call("/commits/"+tag)["sha"] if self.github
                   else self.call("/tags/"+tag)["commit"]["sha"])
        if current != commit:
            raise RuntimeError(f"{self.base} no tiene {tag} en {commit}")
        print(self.base, tag, current)

    def find(self, tag):
        found = self.call("/releases/tags/" + tag)
        if found:
            return found
        # GitHub puede omitir los borradores en la búsqueda por etiqueta.
        page = 1
        while True:
            batch = self.call(f"/releases?page={page}&limit=50&per_page=50")
            for release in batch:
                if release["tag_name"] == tag:
                    return release
            if len(batch) < 50:
                return None
            page += 1

    def attach(self, release_id, name, data):
        path = f"/releases/{release_id}/assets?name=" + urllib.parse.quote(name)
        if self.github:
            return self.call(path, data, content_type="application/octet-stream", upload=True)
        boundary = secrets.token_hex(24)
        head = (f'--{boundary}\r\nContent-Disposition: form-data; name="attachment"; '
                f'filename="{name}"\r\nContent-Type: application/octet-stream\r\n\r\n')
        body = head.encode()+data+f"\r\n--{boundary}--\r\n".encode()
        return self.call(path, body, content_type="multipart/form-data; boundary="+boundary)

    def verify(self, release, files, partial=False):
        assets = self.call(f"/releases/{release['id']}/assets")
        present = set()
        for asset in assets:
            name = asset["name"]
            if name not in files:
                continue
            data = files[name]
            digest = "sha256:"+sha256(data).hexdigest()
            if (asset["size"] != len(data) or name in present
                    or asset.get("state","uploaded") != "uploaded"
                    or asset.get("digest") not in (None, "", digest)):
                raise RuntimeError("Adjunto distinto o incompleto. Revisa el borrador de "+name)
            present.add(name)
        if not partial and present != set(files):
            raise RuntimeError("Faltan adjuntos en "+self.base)
        return present


def packages(folder, ver):
    names = [f"Mirador-{ver}-Linux.tar.gz", f"Mirador-{ver}-Windows.zip"]
    files = {name:(folder/name).read_bytes() for name in names}
    expected = "".join(f"{sha256(data).hexdigest()}  {name}\n" for name,data in files.items())
    files["SHA256SUMS"] = (folder/"SHA256SUMS").read_bytes()
    if files["SHA256SUMS"] != expected.encode():
        raise ValueError("Los archivos no coinciden con SHA256SUMS")
    return files


def test_upload(repos, commit, files):
    """Prueba manual de escritura sin crear etiquetas ni publicar versiones."""
    tag = "mirador-test-" + secrets.token_hex(16)
    for repo in repos:
        if repo.find(tag):
            raise RuntimeError("El nombre de prueba ya existe")
        draft = repo.call("/releases", dict(tag_name=tag, target_commitish=commit,
                          name=tag, body=tag, draft=True, prerelease=True))
        path = f"/releases/{draft['id']}"
        try:
            if not draft["draft"] or draft["tag_name"] != tag:
                raise RuntimeError("Borrador inesperado")
            for name, data in files.items():
                repo.attach(draft["id"], name, data)
            repo.verify(draft, files)
            print("Tres adjuntos verificados en", repo.base)
        finally:
            current = repo.call(path)
            if current["draft"] and current["tag_name"] == tag and current["name"] == tag:
                repo.call(path, method="DELETE")
            else:
                raise RuntimeError("El borrador cambió durante la prueba. Se conserva.")
        if repo.find(tag):
            raise RuntimeError("El borrador temporal sigue presente")
        print("Borrador temporal retirado de", repo.base)


def publish(repos, tag, commit, files):
    ver = version(tag)
    marker = f"<!-- mirador-ci {commit} {sha256(files['SHA256SUMS']).hexdigest()} -->"
    body = (f"## Mirador {ver}\n\n"
            f"- **Windows 11** — Extrae `Mirador-{ver}-Windows.zip` y abre `Mirador.exe`. "
            "El ejecutable no está firmado.\n"
            f"- **Linux** — Descomprime `Mirador-{ver}-Linux.tar.gz` y ejecuta `./Mirador`. "
            "Necesitas Python 3, PySide6 y el runtime .NET 8 o posterior. "
            "Para la capa nativa de Wayland instala LayerShellQt.\n\n"
            "Consulta `LEEME.txt` para configurar Twitch y OBS. Verifica las descargas con "
            f"`SHA256SUMS`.\n\nCommit de origen `{commit}`\n\n{marker}")
    releases = {}
    for repo in repos:
        repo.check_tag(tag, commit)
        release = repo.find(tag)
        if release and marker not in (release.get("body") or ""):
            raise RuntimeError("Hay una release manual o un paquete distinto. Se conserva sin cambios.")
        releases[repo] = release
    for repo, release in releases.items():
        if not release:
            release = repo.call("/releases", dict(tag_name=tag, target_commitish=commit,
                                name="Mirador "+ver, body=body, draft=True, prerelease="-" in ver))
            releases[repo] = release
        existing = repo.verify(release, files, partial=release["draft"])
        for name,data in files.items():
            if name not in existing:
                print("Subiendo", name, repo.base)
                repo.attach(release["id"], name, data)
        repo.verify(release, files)
    # Ninguna versión se hace pública hasta que ambas tienen los tres archivos.
    for repo in repos:
        repo.check_tag(tag, commit)
    for repo, release in releases.items():
        path = f"/releases/{release['id']}"
        if release["draft"]:
            repo.call(path, {"draft":False}, method="PATCH")
        current = repo.call(path)
        if current["draft"] or current["tag_name"] != tag:
            raise RuntimeError("No se pudo confirmar la publicación en "+repo.base)
        repo.verify(current, files)
        print("Publicada", current["html_url"])


if __name__ == "__main__":
    repos = [Repo(FORGEJO, os.environ.get("FORGEJO_TOKEN")), Repo(GITHUB, os.environ.get("GITHUB_TOKEN"))]
    if sys.argv[1:] == ["--check"]:
        for repo in repos:
            # GITHUB_TOKEN es de instalación. permissions.push describe permisos
            # de usuario y no refleja el permiso contents: write del trabajo.
            if not repo.github and not repo.call("")["permissions"]["push"]:
                raise RuntimeError("Sin autorización de escritura en "+repo.base)
            repo.call("/releases?page=1")
            print("Acceso verificado sin publicar", repo.base)
    elif sys.argv[1] == "--test-upload":
        tag, commit, folder = sys.argv[2:]
        test_upload(repos, commit, packages(Path(folder), version(tag)))
    else:
        tag, commit, folder = sys.argv[1:]
        publish(repos, tag, commit, packages(Path(folder), version(tag)))
