using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Godot;
using Nexoria.Core;

namespace Nexoria.GodotApp.App
{
    /// <summary>
    /// Idioma: texto original (pt-BR, Unity + extras da prévia) → inglês por cima → idioma escolhido por cima.
    /// Os .txt são os mesmos da Unity, embutidos no executável (csproj). Escolha salva em user://settings.cfg.
    /// </summary>
    public static class GameText
    {
        public static string Current { get; private set; } = Languages.Source;

        public static void Load()
        {
            string chosen = Settings.GetString("lang", "");
            if (Languages.Get(chosen) == null) chosen = Languages.Match(OS.GetLocale().Replace('_', '-'));
            if (Languages.Get(chosen) == null) chosen = Languages.Source;
            Apply(chosen);
        }

        /// <summary>Troca o idioma agora (os painéis se remontam ao ver a mudança de versão).</summary>
        public static void Apply(string code)
        {
            LocalizationTable table = Read(Languages.Source).Overlay(Read("extra-pt-BR", Languages.Source));
            if (code != Languages.Source) table = table.Overlay(Read(Languages.Fallback));
            if (code != Languages.Source && code != Languages.Fallback) table = table.Overlay(Read(code));
            Loc.Current = table;
            Current = code;
            Version++;
        }

        /// <summary>Muda a cada troca de idioma (a UI usa para se remontar).</summary>
        public static int Version { get; private set; }

        public static bool IsRtl { get { LanguageInfo l = Languages.Get(Current); return l != null && l.RightToLeft; } }

        static LocalizationTable Read(string code) { return Read(code, code); }

        static LocalizationTable Read(string resource, string code)
        {
            Assembly asm = typeof(GameText).Assembly;
            using (Stream s = asm.GetManifestResourceStream("loc." + resource + ".txt"))
            {
                if (s == null) { GD.PushWarning("Nexoria: idioma não embutido: " + resource); return new LocalizationTable(code); }
                using (StreamReader r = new StreamReader(s))
                {
                    List<string> errors = new List<string>();
                    LocalizationTable t = LocalizationTable.Parse(code, r.ReadToEnd(), errors);
                    foreach (string e in errors) GD.PushWarning("Nexoria (" + resource + "): " + e);
                    return t;
                }
            }
        }
    }

    /// <summary>Preferências do aparelho (idioma, gráfico, mira) em user://settings.cfg.</summary>
    public static class Settings
    {
        const string Path = "user://settings.cfg";
        static ConfigFile _cfg;

        static ConfigFile Cfg
        {
            get
            {
                if (_cfg == null) { _cfg = new ConfigFile(); _cfg.Load(Path); }   // sem arquivo: começa vazio
                return _cfg;
            }
        }

        public static string GetString(string key, string def) { return (string)Cfg.GetValue("nexoria", key, def); }
        public static void SetString(string key, string value) { Cfg.SetValue("nexoria", key, value); Cfg.Save(Path); }
    }
}
