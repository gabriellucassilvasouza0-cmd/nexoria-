"""Converte arquivos de idioma (chave = texto) em um JSON para a prévia. Mesmas regras do LocalizationTable (C#)."""
import json, sys
out = {}
for path in sys.argv[1:]:
    for i, raw in enumerate(open(path, encoding='utf-8-sig').read().splitlines()):
        line = raw.strip()
        if not line or line.startswith('#'):
            continue
        k, sep, v = line.partition('=')
        k = k.strip()
        if not sep or not k:
            sys.exit(f'{path}:{i + 1}: linha sem "="')
        if k in out:
            sys.exit(f'{path}:{i + 1}: chave duplicada {k}')
        out[k] = v.strip().replace('\\n', '\n')
json.dump(out, sys.stdout, ensure_ascii=False, separators=(',', ':'))
