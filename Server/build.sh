#!/usr/bin/env bash
# Compila o servidor (Core + Server) num .exe que roda no Windows (.NET Framework 4.8) e no Linux (Mono).
set -euo pipefail
export LANG=C.UTF-8 LC_ALL=C.UTF-8
cd "$(dirname "$0")/.."
mkdir -p build/server
mcs -nologo -warn:4 -optimize+ -target:exe -out:build/server/Nexoria.Server.exe \
  -r:System.dll -r:System.Core.dll \
  Assets/_Nexoria/Scripts/Core/*.cs $(find Server -name '*.cs' | sort)
echo "Servidor: build/server/Nexoria.Server.exe"

# Cliente web servido pelo servidor: mesma prévia, com o Three.js local (funciona sem internet na rede de casa).
if [ -d build/preview ]; then
  rm -rf build/server/web && mkdir -p build/server/web/vendor
  cp -r build/preview/. build/server/web/
  cp tools/preview/vendor/three.module.js tools/preview/vendor/three-LICENSE.txt build/server/web/vendor/
  sed -i 's#https://cdn.jsdelivr.net/npm/three@0.160.0/build/three.module.js#./vendor/three.module.js#' build/server/web/index.html
  grep -q './vendor/three.module.js' build/server/web/index.html
  echo "Cliente web: build/server/web"
fi
