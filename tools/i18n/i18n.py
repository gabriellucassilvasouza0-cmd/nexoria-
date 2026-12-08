"""Ferramentas de idioma do Nexoria (Fase 8).
  source   -> gera tools/i18n/source.txt (N|texto), na ordem das chaves, para traduzir
  apply L F -> lê F (linhas N|texto traduzido) e grava Assets/_Nexoria/Resources/Localization/L.txt (chave = texto)
  check    -> confere os 32 idiomas: arquivo existe, cobertura, {0}{1} iguais ao original, sem chaves estranhas
  json OUT -> gera OUT/<L>.json para a prévia: original pt-BR, inglês por cima, idioma por cima
O original é o português; as traduções são automáticas e revisáveis (prompt, seção 32)."""
import json, os, re, sys
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
LOC = os.path.join(ROOT, 'Assets/_Nexoria/Resources/Localization')
SOURCES = [os.path.join(LOC, 'pt-BR.txt'), os.path.join(ROOT, 'tools/preview/src/preview-pt-BR.txt')]
LANGS = ['en', 'zh-Hans', 'hi', 'es', 'ar', 'fr', 'bn', 'pt-BR', 'id', 'ur', 'ru', 'de', 'ja', 'pcm', 'mr', 'vi', 'te', 'sw', 'ha', 'tr',
         'pnb', 'tl', 'ta', 'zh-Hant', 'fa', 'ko', 'am', 'th', 'jv', 'it', 'gu', 'kn']
PH = re.compile(r'\{\d+\}')

def parse(path):
    out = {}
    for i, raw in enumerate(open(path, encoding='utf-8-sig').read().splitlines()):
        line = raw.strip()
        if not line or line.startswith('#'): continue
        k, sep, v = line.partition('=')
        k = k.strip()
        if not sep or not k: raise SystemExit(f'{path}:{i + 1}: linha sem "="')
        if k in out: raise SystemExit(f'{path}:{i + 1}: chave duplicada {k}')
        out[k] = v.strip().replace('\\n', '\n')
    return out

def source():
    src = {}
    for p in SOURCES:
        for k, v in parse(p).items():
            if k in src: raise SystemExit('chave nos dois arquivos de origem: ' + k)
            src[k] = v
    return src

def lang_path(code): return os.path.join(LOC, code + '.txt')

def main():
    cmd = sys.argv[1] if len(sys.argv) > 1 else 'check'
    src = source(); keys = list(src)
    if cmd == 'source':
        with open(os.path.join(ROOT, 'tools/i18n/source.txt'), 'w', encoding='utf-8') as f:
            for n, k in enumerate(keys): f.write(f'{n}|' + src[k].replace('\n', '\\n') + '\n')
        print(len(keys), 'textos em tools/i18n/source.txt')
    elif cmd == 'apply':
        code, path = sys.argv[2], sys.argv[3]
        tr = {}
        for raw in open(path, encoding='utf-8-sig').read().splitlines():
            if not raw.strip() or raw.startswith('#'): continue
            n, sep, v = raw.partition('|')
            if not sep or not n.strip().isdigit(): raise SystemExit('linha inválida: ' + raw[:60])
            tr[int(n)] = v.strip()
        first = {}
        for n, k in enumerate(keys): first.setdefault(src[k], n)
        for n, k in enumerate(keys):   # texto repetido no original: usa a tradução da primeira ocorrência
            if n not in tr and first[src[k]] in tr: tr[n] = tr[first[src[k]]]
        with open(lang_path(code), 'w', encoding='utf-8') as f:
            f.write(f'# Nexoria — {code}. Tradução automática a partir do português (pt-BR.txt); revisar antes do lançamento.\n')
            f.write('# Formato: chave = texto ({0} recebe valores; \\n quebra linha). Chave ausente usa o inglês e depois o português.\n')
            for n, k in enumerate(keys):
                if n in tr and tr[n]: f.write(f'{k} = {tr[n]}\n')
        print(code, len(tr), 'linhas aplicadas')
    elif cmd == 'check':
        bad = 0
        for code in LANGS:
            if code == 'pt-BR': continue
            if not os.path.exists(lang_path(code)): print(f'{code}: FALTA o arquivo'); bad += 1; continue
            t = parse(lang_path(code))
            extra = [k for k in t if k not in src]
            ph = [k for k in t if sorted(PH.findall(t[k])) != sorted(PH.findall(src[k]))] if not extra else []
            cov = sum(1 for k in keys if k in t) / len(keys)
            status = 'ok' if not extra and not ph and cov == 1 else 'PROBLEMA'
            if status != 'ok': bad += 1
            print(f'{code:8} {cov * 100:5.1f}%  chaves estranhas {len(extra)}  placeholders diferentes {len(ph)} {ph[:3]}  {status}')
        print('Idiomas: 32 no total (pt-BR é o original).', 'Tudo certo.' if not bad else f'{bad} com problema.')
        sys.exit(1 if bad else 0)
    elif cmd == 'json':
        out = sys.argv[2]; os.makedirs(out, exist_ok=True)
        en = parse(lang_path('en')) if os.path.exists(lang_path('en')) else {}
        for code in LANGS:
            d = dict(src)
            if code != 'pt-BR':
                d.update({k: v for k, v in en.items() if k in src})
                if code != 'en' and os.path.exists(lang_path(code)): d.update({k: v for k, v in parse(lang_path(code)).items() if k in src})
            json.dump(d, open(os.path.join(out, code + '.json'), 'w', encoding='utf-8'), ensure_ascii=False, separators=(',', ':'))
        print('json de', len(LANGS), 'idiomas em', out)

if __name__ == '__main__': main()
