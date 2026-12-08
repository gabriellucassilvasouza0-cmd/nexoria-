#!/usr/bin/env bash
# Checagem do porte Godot SEM o editor: compila Core + src contra os stubs e confere as chaves de texto fixas.
set -e
cd "$(dirname "$0")/.."
mcs -nologo -target:library -out:/tmp/nexoria-godot-check.dll -nowarn:0067,0169,0649,0414,0109 \
  $(find ../Assets/_Nexoria/Scripts/Core -name '*.cs') $(find src -name '*.cs') tests/GodotStubs.cs
python3 - <<'PY'
import re,glob,sys
keys=set()
for f in ['../Assets/_Nexoria/Resources/Localization/pt-BR.txt','../tools/preview/src/preview-pt-BR.txt']:
    for l in open(f,encoding='utf-8'):
        if '=' in l and not l.lstrip().startswith('#'): keys.add(l.split('=')[0].strip())
miss=sorted({k for f in glob.glob('src/**/*.cs',recursive=True) for k in re.findall(r'Loc\.[TF]\("([a-z0-9_.]+)"',open(f).read()) if not k.endswith('.') and k not in keys})
print('Chaves de texto fixas faltando:', miss or 'nenhuma'); sys.exit(1 if miss else 0)
PY
