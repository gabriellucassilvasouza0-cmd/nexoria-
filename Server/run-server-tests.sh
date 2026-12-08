#!/usr/bin/env bash
set -euo pipefail
export LANG=C.UTF-8 LC_ALL=C.UTF-8
cd "$(dirname "$0")/.."
mkdir -p build
mcs -nologo -out:build/ServerTests.exe -r:System.dll -r:System.Core.dll \
  Assets/_Nexoria/Scripts/Core/*.cs $(find Server -name '*.cs' ! -name Program.cs | sort) tests/ServerTests.cs 2>&1 | grep -v "warning CS" || true
mono build/ServerTests.exe
