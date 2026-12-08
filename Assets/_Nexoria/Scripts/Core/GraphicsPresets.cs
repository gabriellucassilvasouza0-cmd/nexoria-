using System;

namespace Nexoria.Core
{
    public enum GraphicsTier { Low = 0, Medium = 1, High = 2 }

    /// <summary>Valores de um nível de qualidade gráfica. Dado puro (testável fora da Unity); quem aplica é o App.</summary>
    public sealed class GraphicsPreset
    {
        public GraphicsTier Tier;
        public int TargetFps;          // 30 economiza bateria no celular
        public bool Shadows;
        public float ShadowDistance;   // metros
        public float DrawDistance;     // farClipPlane da câmera
        public int AntiAliasing;       // 0, 2, 4 (MSAA)
        public float LodBias;          // <1 troca para modelos simples mais cedo
        public int PixelLights;
    }

    public static class GraphicsPresets
    {
        public const string PrefKey = "nx.gfx";

        public static GraphicsPreset Get(GraphicsTier t)
        {
            switch (t)
            {
                case GraphicsTier.Low: return new GraphicsPreset { Tier = t, TargetFps = 30, Shadows = false, ShadowDistance = 0f, DrawDistance = 120f, AntiAliasing = 0, LodBias = 0.6f, PixelLights = 1 };
                case GraphicsTier.High: return new GraphicsPreset { Tier = t, TargetFps = 60, Shadows = true, ShadowDistance = 70f, DrawDistance = 300f, AntiAliasing = 4, LodBias = 1.5f, PixelLights = 4 };
                default: return new GraphicsPreset { Tier = GraphicsTier.Medium, TargetFps = 60, Shadows = true, ShadowDistance = 35f, DrawDistance = 200f, AntiAliasing = 2, LodBias = 1f, PixelLights = 2 };
            }
        }

        /// <summary>Padrão da primeira abertura: celular começa no Baixo (bateria/calor); PC no Médio.</summary>
        public static GraphicsTier Default(bool mobile) { return mobile ? GraphicsTier.Low : GraphicsTier.Medium; }

        /// <summary>Lê o valor salvo ("0", "1", "2"); qualquer outra coisa cai no padrão.</summary>
        public static GraphicsTier Parse(string saved, bool mobile)
        {
            int v;
            if (!string.IsNullOrEmpty(saved) && int.TryParse(saved, out v) && v >= 0 && v <= 2) return (GraphicsTier)v;
            return Default(mobile);
        }

        public static GraphicsTier Next(GraphicsTier t) { return (GraphicsTier)(((int)t + 1) % 3); }

        /// <summary>Chave de texto do nível (localizada).</summary>
        public static string LabelKey(GraphicsTier t) { return t == GraphicsTier.Low ? "gfx.low" : t == GraphicsTier.High ? "gfx.high" : "gfx.medium"; }
    }
}
