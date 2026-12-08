#!/usr/bin/env bash
# Monta a prévia web em build/preview: exporta os dados do Core (C#), confere as regras JS e copia os arquivos.
set -euo pipefail
cd "$(dirname "$0")/../.."
mkdir -p build/preview/js build/preview/data
mcs -out:build/Export.exe Assets/_Nexoria/Scripts/Core/*.cs tools/preview/ExportPreviewData.cs
mono build/Export.exe build/preview/data/preview-data.json
node tools/preview/check-rules.mjs build/preview/data/preview-data.json
python3 tools/preview/loc2json.py Assets/_Nexoria/Resources/Localization/pt-BR.txt tools/preview/src/preview-pt-BR.txt > build/preview/data/pt-BR.json
# Fase 8: 32 idiomas — aplica as traduções (tools/i18n/tr/<idioma>.txt), confere e gera um JSON por idioma
for f in tools/i18n/tr/*.txt; do [ -e "$f" ] && python3 tools/i18n/i18n.py apply "$(basename "$f" .txt)" "$f" >/dev/null; done
(python3 tools/i18n/i18n.py check || true) | tail -1
python3 tools/i18n/i18n.py json build/preview/data/lang
cp tools/preview/src/index.html build/preview/index.html
cp tools/preview/src/js/*.js build/preview/js/
cp tools/preview/src/rules.js build/preview/js/rules.js
echo "Prévia pronta em build/preview"
