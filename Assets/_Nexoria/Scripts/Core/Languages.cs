using System.Collections.Generic;

namespace Nexoria.Core
{
    /// <summary>
    /// Os 32 idiomas do lançamento (seção 32): os mais falados do mundo somando falantes nativos e de segunda língua
    /// (Ethnologue, 2026). Variedades sem escrita própria padronizada foram juntadas à escrita que seus falantes leem:
    /// árabe egípcio, levantino e sudanês → árabe padrão; wu → chinês simplificado; yue (cantonês) → chinês tradicional.
    /// As vagas liberadas foram para os próximos da lista (guzerate e canarês).
    /// Fallback de texto: idioma → inglês → português (texto original).
    /// </summary>
    public sealed class LanguageInfo
    {
        public readonly string Code, NativeName, Font;
        public readonly bool RightToLeft;
        public LanguageInfo(string code, string nativeName, bool rtl, string font) { Code = code; NativeName = nativeName; RightToLeft = rtl; Font = font; }
    }

    public static class Languages
    {
        public const string Source = "pt-BR", Fallback = "en";

        public static readonly List<LanguageInfo> All = new List<LanguageInfo>
        {
            new LanguageInfo("en", "English", false, null),
            new LanguageInfo("zh-Hans", "简体中文", false, "noto-sans-sc"),
            new LanguageInfo("hi", "हिन्दी", false, "noto-sans-devanagari"),
            new LanguageInfo("es", "Español", false, null),
            new LanguageInfo("ar", "العربية", true, "noto-sans-arabic"),
            new LanguageInfo("fr", "Français", false, null),
            new LanguageInfo("bn", "বাংলা", false, "noto-sans-bengali"),
            new LanguageInfo("pt-BR", "Português (Brasil)", false, null),
            new LanguageInfo("id", "Bahasa Indonesia", false, null),
            new LanguageInfo("ur", "اردو", true, "noto-nastaliq-urdu"),
            new LanguageInfo("ru", "Русский", false, null),
            new LanguageInfo("de", "Deutsch", false, null),
            new LanguageInfo("ja", "日本語", false, "noto-sans-jp"),
            new LanguageInfo("pcm", "Naijá (Pidgin)", false, null),
            new LanguageInfo("mr", "मराठी", false, "noto-sans-devanagari"),
            new LanguageInfo("vi", "Tiếng Việt", false, null),
            new LanguageInfo("te", "తెలుగు", false, "noto-sans-telugu"),
            new LanguageInfo("sw", "Kiswahili", false, null),
            new LanguageInfo("ha", "Hausa", false, null),
            new LanguageInfo("tr", "Türkçe", false, null),
            new LanguageInfo("pnb", "پنجابی", true, "noto-nastaliq-urdu"),
            new LanguageInfo("tl", "Filipino", false, null),
            new LanguageInfo("ta", "தமிழ்", false, "noto-sans-tamil"),
            new LanguageInfo("zh-Hant", "繁體中文", false, "noto-sans-tc"),
            new LanguageInfo("fa", "فارسی", true, "noto-sans-arabic"),
            new LanguageInfo("ko", "한국어", false, "noto-sans-kr"),
            new LanguageInfo("am", "አማርኛ", false, "noto-sans-ethiopic"),
            new LanguageInfo("th", "ไทย", false, "noto-sans-thai"),
            new LanguageInfo("jv", "Basa Jawa", false, null),
            new LanguageInfo("it", "Italiano", false, null),
            new LanguageInfo("gu", "ગુજરાતી", false, "noto-sans-gujarati"),
            new LanguageInfo("kn", "ಕನ್ನಡ", false, "noto-sans-kannada"),
        };

        public static LanguageInfo Get(string code)
        {
            foreach (LanguageInfo l in All) if (l.Code == code) return l;
            return null;
        }

        /// <summary>Escolhe o idioma pelo código do sistema (ex.: "pt-PT" → pt-BR, "zh-TW" → zh-Hant). Sem par: inglês.</summary>
        public static string Match(string system)
        {
            if (string.IsNullOrEmpty(system)) return Fallback;
            string s = system.Replace('_', '-');
            foreach (LanguageInfo l in All) if (string.Equals(l.Code, s, System.StringComparison.OrdinalIgnoreCase)) return l.Code;
            string low = s.ToLowerInvariant();
            if (low.StartsWith("zh")) return low.Contains("tw") || low.Contains("hk") || low.Contains("mo") || low.Contains("hant") ? "zh-Hant" : "zh-Hans";
            if (low.StartsWith("fil")) return "tl";
            string prim = low.Split('-')[0];
            if (prim == "pa" && low.Contains("arab")) return "pnb";
            foreach (LanguageInfo l in All) if (l.Code.ToLowerInvariant().Split('-')[0] == prim) return l.Code;
            return Fallback;
        }
    }
}
