#!/bin/sh
set -eu
exe=$(realpath "${1:?Indica la ruta de Mirador.exe para Windows}")
test -r "$exe"
cd "$(dirname "$0")"
./Linux/compilar.sh
version=${MIRADOR_VERSION:-2.3}
case "$version" in ""|*[!0-9A-Za-z.-]*) echo "Versión no válida" >&2; exit 1;; esac
linux=Mirador-$version-Linux
win=Mirador-$version-Windows
mkdir -p dist
stage=$(mktemp -d)
trap 'rm -r "$stage"' EXIT
mkdir -p "$stage/$linux/Linux" "$stage/$win"
cp "$exe" "$stage/$win/Mirador.exe"
for dir in "$stage/$linux" "$stage/$win"; do cp LEEME.txt PRUEBAS.md "$dir"; done
cp Linux/Mirador Linux/perfil.txt Linux/opciones.txt Linux/estudio.py Linux/focus.js Linux/Mirador.ico Linux/Layer.qml Linux/mirador.py Linux/perfiles.py Linux/Servicio.dll Linux/Servicio.runtimeconfig.json Linux/Servicio.deps.json "$stage/$linux/Linux/"
cat >"$stage/$linux/Mirador" <<'LAUNCH'
#!/bin/sh
cd "$(dirname "$0")" || exit 1
exec ./Linux/Mirador "$@"
LAUNCH
chmod +x "$stage/$linux/Mirador" "$stage/$linux/Linux/Mirador"
(
    cd "$stage"
    if [ -n "${SOURCE_DATE_EPOCH:-}" ]; then
        export TZ=UTC
        find "$linux" "$win" -exec touch -d "@$SOURCE_DATE_EPOCH" {} +
        tar --sort=name --owner=0 --group=0 --numeric-owner -czf "$linux.tar.gz" "$linux"
    else
        tar czf "$linux.tar.gz" "$linux"
    fi
    find "$win" -type f | LC_ALL=C sort | zip -qX "$win.zip" -@
    sha256sum "$linux.tar.gz" "$win.zip" > SHA256SUMS
)
cp "$stage/$linux.tar.gz" "$stage/$win.zip" "$stage/SHA256SUMS" dist/
