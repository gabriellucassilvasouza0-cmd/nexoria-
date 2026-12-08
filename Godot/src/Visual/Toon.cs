using System.Collections.Generic;
using Godot;

namespace Nexoria.GodotApp.Visual
{
    /// <summary>Fábrica e cache dos materiais de anime. Tudo compartilhado por parâmetros: poucos materiais, poucas trocas de estado.</summary>
    public static class Toon
    {
        static readonly Dictionary<string, Shader> _shaders = new Dictionary<string, Shader>();
        static readonly Dictionary<string, ShaderMaterial> _mats = new Dictionary<string, ShaderMaterial>();
        static ShaderMaterial _outline;

        static Shader Sh(string key, string code)
        {
            Shader s;
            if (!_shaders.TryGetValue(key, out s)) { s = new Shader { Code = code }; _shaders[key] = s; }
            return s;
        }

        /// <summary>Contorno compartilhado (cor escura arroxeada, espessura fina).</summary>
        public static ShaderMaterial OutlineMat()
        {
            if (_outline != null) return _outline;
            _outline = new ShaderMaterial { Shader = Sh("outline", ShaderLib.Outline) };
            return _outline;
        }

        /// <summary>
        /// Material toon. rim = luz de borda; spec = brilho especular em faixa (cabelo, metal); outline = contorno;
        /// twoSided para capas e saias; alpha &lt; 1 para fantasmas (único caso que usa o pipeline translúcido).
        /// </summary>
        public static ShaderMaterial Mat(Color c, float rim = 0.30f, float spec = 0f, bool outline = false, bool twoSided = false, float glow = 0f, float sway = 0f)
        {
            string key = c.ToHtml() + "|" + rim + "|" + spec + "|" + outline + "|" + twoSided + "|" + glow + "|" + sway;
            ShaderMaterial m;
            if (_mats.TryGetValue(key, out m)) return m;
            bool alpha = c.A < 0.999f;
            m = new ShaderMaterial { Shader = Sh("toon" + alpha + twoSided, ShaderLib.Toon(alpha, twoSided)) };
            m.SetShaderParameter("albedo", c);
            m.SetShaderParameter("rim_amount", rim);
            m.SetShaderParameter("spec_amount", spec);
            m.SetShaderParameter("glow_amount", glow);
            m.SetShaderParameter("sway", sway);
            if (outline) m.NextPass = OutlineMat();
            _mats[key] = m;
            return m;
        }

        public static ShaderMaterial Mat(string hex, float rim = 0.30f, float spec = 0f, bool outline = false, bool twoSided = false, float glow = 0f, float sway = 0f)
        {
            return Mat(Color.FromHtml(hex), rim, spec, outline, twoSided, glow, sway);
        }

        /// <summary>Cor que brilha (olhos de monstro, cristais, lâminas mágicas).</summary>
        public static ShaderMaterial Glow(Color c, float intensity = 1.6f)
        {
            string key = "glow|" + c.ToHtml() + "|" + intensity;
            ShaderMaterial m;
            if (_mats.TryGetValue(key, out m)) return m;
            m = new ShaderMaterial { Shader = Sh("glow", ShaderLib.Glow) };
            m.SetShaderParameter("albedo", c);
            m.SetShaderParameter("intensity", intensity);
            _mats[key] = m;
            return m;
        }

        public static ShaderMaterial Glow(string hex, float intensity = 1.6f) { return Glow(Color.FromHtml(hex), intensity); }

        /// <summary>Cor somada por cima da malha (acerto branco, golpe telegrafado vermelho, atordoado azul).</summary>
        public static ShaderMaterial Overlay(Color c, float strength = 0.55f)
        {
            string key = "ov|" + c.ToHtml() + "|" + strength;
            ShaderMaterial m;
            if (_mats.TryGetValue(key, out m)) return m;
            m = new ShaderMaterial { Shader = Sh("overlay", ShaderLib.Overlay) };
            m.SetShaderParameter("tint", c);
            m.SetShaderParameter("strength", strength);
            _mats[key] = m;
            return m;
        }

        /// <summary>Chão de uma região: cor base, cor das manchas e cor dos pontinhos.</summary>
        public static ShaderMaterial Ground(Color baseColor, float speck = 0.5f)
        {
            string key = "gr|" + baseColor.ToHtml() + "|" + speck;
            ShaderMaterial m;
            if (_mats.TryGetValue(key, out m)) return m;
            m = new ShaderMaterial { Shader = Sh("ground", ShaderLib.Ground()) };
            Color alt = new Color(baseColor.R * 0.86f, baseColor.G * 0.9f, baseColor.B * 0.84f);
            Color spk = new Color(Mathf.Min(1f, baseColor.R * 1.25f + 0.08f), Mathf.Min(1f, baseColor.G * 1.2f + 0.1f), Mathf.Min(1f, baseColor.B * 1.1f + 0.05f));
            m.SetShaderParameter("base_color", baseColor);
            m.SetShaderParameter("alt_color", alt);
            m.SetShaderParameter("speck_color", spk);
            m.SetShaderParameter("speck_amount", speck);
            _mats[key] = m;
            return m;
        }
    }
}
