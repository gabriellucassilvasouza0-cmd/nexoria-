using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Nexoria.Core
{
    /// <summary>
    /// JSON mínimo e sem dependências (servidor, saves e Unity usam o mesmo).
    /// Objetos viram Dictionary&lt;string, object&gt;, listas List&lt;object&gt;, números inteiros long, os demais double.
    /// Entrada malformada gera FormatException. Profundidade limitada para não estourar a pilha com dados hostis.
    /// </summary>
    public static class Json
    {
        public const int MaxDepth = 32;

        public static object Parse(string text)
        {
            if (text == null) throw new FormatException("json nulo");
            Reader r = new Reader(text);
            r.SkipWs();
            object v = r.Value(0);
            r.SkipWs();
            if (r.Pos != text.Length) throw new FormatException("sobra depois do json");
            return v;
        }

        public static string Serialize(object value)
        {
            StringBuilder sb = new StringBuilder(256);
            Write(sb, value);
            return sb.ToString();
        }

        public static void Write(StringBuilder sb, object v)
        {
            if (v == null) { sb.Append("null"); return; }
            string s = v as string;
            if (s != null) { WriteString(sb, s); return; }
            if (v is bool) { sb.Append((bool)v ? "true" : "false"); return; }
            if (v is int || v is long || v is short || v is byte) { sb.Append(Convert.ToInt64(v).ToString(CultureInfo.InvariantCulture)); return; }
            if (v is float || v is double)
            {
                double d = Convert.ToDouble(v);
                if (double.IsNaN(d) || double.IsInfinity(d)) d = 0;
                sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            IDictionary<string, object> obj = v as IDictionary<string, object>;
            if (obj != null)
            {
                sb.Append('{');
                bool first = true;
                foreach (KeyValuePair<string, object> kv in obj)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    WriteString(sb, kv.Key);
                    sb.Append(':');
                    Write(sb, kv.Value);
                }
                sb.Append('}');
                return;
            }
            IEnumerable list = v as IEnumerable;
            if (list != null)
            {
                sb.Append('[');
                bool first = true;
                foreach (object o in list)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    Write(sb, o);
                }
                sb.Append(']');
                return;
            }
            if (v is Enum) { WriteString(sb, v.ToString()); return; }
            throw new ArgumentException("tipo sem json: " + v.GetType().Name);
        }

        public static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20 || c == (char)0x2028 || c == (char)0x2029) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        // ---------- leitura tipada (devolve o padrão se faltar ou o tipo não bater) ----------
        public static Dictionary<string, object> Obj(object o) { return o as Dictionary<string, object>; }
        public static List<object> Arr(object o) { return o as List<object>; }
        public static object Get(Dictionary<string, object> d, string key)
        {
            object v;
            return d != null && d.TryGetValue(key, out v) ? v : null;
        }
        public static string Str(object o, string def = null) { string s = o as string; return s ?? def; }
        public static bool Bool(object o, bool def = false) { return o is bool ? (bool)o : def; }
        public static long Long(object o, long def = 0)
        {
            if (o is long) return (long)o;
            if (o is double)
            {
                double d = (double)o;
                if (double.IsNaN(d) || d > long.MaxValue || d < long.MinValue) return def;
                return (long)d;
            }
            return def;
        }
        public static int Int(object o, int def = 0)
        {
            long l = Long(o, def);
            return l > int.MaxValue ? int.MaxValue : l < int.MinValue ? int.MinValue : (int)l;
        }
        public static double Num(object o, double def = 0)
        {
            if (o is double) { double d = (double)o; return double.IsNaN(d) || double.IsInfinity(d) ? def : d; }
            if (o is long) return (long)o;
            return def;
        }

        sealed class Reader
        {
            readonly string _s;
            public int Pos;
            public Reader(string s) { _s = s; }

            public void SkipWs()
            {
                while (Pos < _s.Length && (_s[Pos] == ' ' || _s[Pos] == '\t' || _s[Pos] == '\n' || _s[Pos] == '\r')) Pos++;
            }

            char Peek() { if (Pos >= _s.Length) throw new FormatException("fim inesperado"); return _s[Pos]; }

            public object Value(int depth)
            {
                if (depth > MaxDepth) throw new FormatException("json profundo demais");
                char c = Peek();
                if (c == '{') return Object(depth + 1);
                if (c == '[') return Array(depth + 1);
                if (c == '"') return String();
                if (c == 't') { Expect("true"); return true; }
                if (c == 'f') { Expect("false"); return false; }
                if (c == 'n') { Expect("null"); return null; }
                if (c == '-' || (c >= '0' && c <= '9')) return Number();
                throw new FormatException("caractere inesperado em " + Pos);
            }

            void Expect(string word)
            {
                if (string.CompareOrdinal(_s, Pos, word, 0, word.Length) != 0) throw new FormatException("esperava " + word);
                Pos += word.Length;
            }

            Dictionary<string, object> Object(int depth)
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                Pos++;
                SkipWs();
                if (Peek() == '}') { Pos++; return d; }
                while (true)
                {
                    SkipWs();
                    if (Peek() != '"') throw new FormatException("chave sem aspas em " + Pos);
                    string key = String();
                    SkipWs();
                    if (Peek() != ':') throw new FormatException("faltou ':' em " + Pos);
                    Pos++;
                    SkipWs();
                    d[key] = Value(depth);
                    SkipWs();
                    char c = Peek();
                    Pos++;
                    if (c == '}') return d;
                    if (c != ',') throw new FormatException("faltou ',' em " + Pos);
                }
            }

            List<object> Array(int depth)
            {
                List<object> l = new List<object>();
                Pos++;
                SkipWs();
                if (Peek() == ']') { Pos++; return l; }
                while (true)
                {
                    SkipWs();
                    l.Add(Value(depth));
                    SkipWs();
                    char c = Peek();
                    Pos++;
                    if (c == ']') return l;
                    if (c != ',') throw new FormatException("faltou ',' em " + Pos);
                }
            }

            string String()
            {
                Pos++;
                StringBuilder sb = null;
                int start = Pos;
                while (true)
                {
                    char c = Peek();
                    if (c == '"')
                    {
                        string chunk = _s.Substring(start, Pos - start);
                        Pos++;
                        return sb == null ? chunk : sb.Append(chunk).ToString();
                    }
                    if (c < 0x20) throw new FormatException("controle dentro de string");
                    if (c != '\\') { Pos++; continue; }
                    if (sb == null) sb = new StringBuilder();
                    sb.Append(_s, start, Pos - start);
                    Pos++;
                    char e = Peek();
                    Pos++;
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (Pos + 4 > _s.Length) throw new FormatException("\\u incompleto");
                            int code;
                            if (!int.TryParse(_s.Substring(Pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                throw new FormatException("\\u inválido");
                            sb.Append((char)code);
                            Pos += 4;
                            break;
                        default: throw new FormatException("escape inválido");
                    }
                    start = Pos;
                }
            }

            object Number()
            {
                int start = Pos;
                bool isFloat = false;
                if (_s[Pos] == '-') Pos++;
                while (Pos < _s.Length)
                {
                    char c = _s[Pos];
                    if (c >= '0' && c <= '9') { Pos++; continue; }
                    if (c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-') { isFloat = true; Pos++; continue; }
                    break;
                }
                string t = _s.Substring(start, Pos - start);
                long l;
                if (!isFloat && long.TryParse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out l)) return l;
                double d;
                if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out d) || double.IsInfinity(d))
                    throw new FormatException("número inválido: " + t);
                return d;
            }
        }
    }
}
