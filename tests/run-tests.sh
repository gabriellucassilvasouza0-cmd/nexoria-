#!/usr/bin/env bash
# Compila Nexoria.Core (mesmos arquivos usados pela Unity) + testes e roda.
# Requer Mono (mcs + mono).
set -euo pipefail
export LANG=C.UTF-8 LC_ALL=C.UTF-8
cd "$(dirname "$0")/.."
mkdir -p build
mcs -out:build/CoreTests.exe Assets/_Nexoria/Scripts/Core/*.cs tests/CoreTests.cs tests/CombatTests.cs tests/Phase3Tests.cs tests/Phase4Tests.cs tests/Phase5Tests.cs
mono build/CoreTests.exe
