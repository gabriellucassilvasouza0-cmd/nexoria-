using System;
using System.Collections.Generic;
using System.Globalization;

namespace Nexoria.Core
{
    /// <summary>
    /// Tabela de textos de um idioma. Formato editável (um por linha):
    ///   chave = texto      (# comenta; \n vira quebra de linha; {0} recebe parâmetros)
    /// Original em Resources/Localization/pt-BR.txt; os outros 31 idiomas ficam ao lado (en.txt, es.txt…, lista em Languages.cs).
    /// </summary>
    public sealed class LocalizationTable
    {
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>(StringComparer.Ordinal);

        public string Language { get; private set; }
        public int Count { get { return _values.Count; } }
        public IEnumerable<string> Keys { get { return _values.Keys; } }

        public LocalizationTable(string language) { Language = language; }

        /// <summary>Lê o arquivo. Chaves duplicadas e linhas inválidas vão para 'errors' (o validador usa).</summary>
        public static LocalizationTable Parse(string language, string text, List<string> errors)
        {
            LocalizationTable t = new LocalizationTable(language);
            if (text == null) return t;
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (i == 0 && line.Length > 0 && line[0] == '\uFEFF') line = line.Substring(1);
                line = line.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    if (errors != null) errors.Add("linha " + (i + 1) + ": sem '='");
                    continue;
                }
                string key = line.Substring(0, eq).Trim();
                string value = line.Substring(eq + 1).Trim().Replace("\\n", "\n");
                if (t._values.ContainsKey(key))
                {
                    if (errors != null) errors.Add("linha " + (i + 1) + ": chave duplicada " + key);
                    continue;
                }
                t._values.Add(key, value);
            }
            return t;
        }

        public bool Has(string key) { return key != null && _values.ContainsKey(key); }

        /// <summary>Texto da chave; se faltar, devolve a própria chave (fica visível no jogo para corrigir).</summary>
        public string Get(string key)
        {
            string v;
            return key != null && _values.TryGetValue(key, out v) ? v : key;
        }

        /// <summary>Copia por cima as chaves de 'top' (idioma escolhido sobre o fallback). Placeholders conferidos pelo validador.</summary>
        public LocalizationTable Overlay(LocalizationTable top)
        {
            LocalizationTable t = new LocalizationTable(top != null ? top.Language : Language);
            foreach (KeyValuePair<string, string> kv in _values) t._values[kv.Key] = kv.Value;
            if (top != null) foreach (KeyValuePair<string, string> kv in top._values) if (kv.Value.Length > 0) t._values[kv.Key] = kv.Value;
            return t;
        }

        public string Format(string key, params object[] args)
        {
            string pattern = Get(key);
            try { return string.Format(CultureInfo.InvariantCulture, pattern, args); }
            catch (FormatException) { return pattern; }
        }
    }

    /// <summary>Acesso global ao idioma atual.</summary>
    public static class Loc
    {
        public static LocalizationTable Current = new LocalizationTable("none");

        public static string T(string key) { return Current.Get(key); }
        public static string F(string key, params object[] args) { return Current.Format(key, args); }

        public static string RaceName(RaceId id) { return T("race." + id + ".name"); }
        public static string RaceRarityName(RaceRarity r) { return T("racerarity." + r); }
        public static string ItemName(string itemId) { return T("item." + itemId + ".name"); }
        public static string ItemRarityName(ItemRarity r) { return T("rarity." + r); }
        public static string AttributeName(AttributeType a) { return T("attr." + a + ".name"); }
    }
}
