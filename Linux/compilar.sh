#!/bin/sh
set -eu
cd "$(dirname "$0")"
sdk="${DOTNET:-dotnet}"
if ! "$sdk" --list-sdks | grep -Eq '^([89]|[1-9][0-9]+)\.'; then
    sdk=/usr/bin/dotnet
fi
build=$(mktemp -d)
trap 'rm -r "$build"' EXIT
"$sdk" publish Servicio.csproj -c Release --no-self-contained -p:UseAppHost=false -o "$build"
cp "$build"/Servicio.dll "$build"/Servicio.runtimeconfig.json "$build"/Servicio.deps.json .
