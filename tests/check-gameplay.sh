#!/usr/bin/env bash
# Checa SINTAXE e tipos dos scripts de Gameplay contra stubs mínimos (tests/UnityStubs.cs).
# NÃO substitui abrir o projeto na Unity: os stubs são escritos à mão, não são a API real.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p build
# Simula a Development Build para checar também os atalhos de teste.
mcs -target:library -define:DEVELOPMENT_BUILD -out:build/GameplayCheck.dll \
  Assets/_Nexoria/Scripts/Core/*.cs \
  Assets/_Nexoria/Scripts/Gameplay/*.cs \
  Assets/_Nexoria/Scripts/UI/*.cs \
  Assets/_Nexoria/Scripts/App/*.cs \
  tests/UnityStubs.cs
echo "Gameplay/UI/App: compilou contra os stubs."

# Camadas: Gameplay não pode depender de UI/App; UI não pode depender de App (mesma regra dos asmdefs).
if grep -rqE "using Nexoria\.(UI|App)" Assets/_Nexoria/Scripts/Gameplay; then echo "ERRO: Gameplay referencia UI/App"; exit 1; fi
if grep -rq "using Nexoria.App" Assets/_Nexoria/Scripts/UI; then echo "ERRO: UI referencia App"; exit 1; fi
if grep -rqE "using UnityEngine" Assets/_Nexoria/Scripts/Core; then echo "ERRO: Core usa Unity"; exit 1; fi
echo "Camadas: Core <- Gameplay <- UI <- App ok."

# Todo texto em C# com cara de chave ("abc.def") precisa existir no pt-BR (chaves montadas em
# tempo de execução, como item.<id>.name, são cobertas pelos testes do Core).
LOC=Assets/_Nexoria/Resources/Localization/pt-BR.txt
missing=0
for key in $(grep -rhoE '"[a-z]+\.[a-z0-9_.]*[a-z0-9_]"' Assets/_Nexoria/Scripts --include=*.cs | tr -d '"' | grep -v '^nx\.' | sort -u); do   # nx.* = chaves de PlayerPrefs, não de texto
  if ! grep -qE "^${key//./\\.}[[:space:]]*=" "$LOC"; then echo "Falta no pt-BR: $key"; missing=1; fi
done
[ "$missing" = 0 ] && echo "Localização: todas as chaves usadas no código existem no pt-BR." || exit 1
