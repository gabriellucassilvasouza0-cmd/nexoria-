using Nexoria.Core;
using UnityEngine;

namespace Nexoria.App
{
    /// <summary>Aplica o nível gráfico (Baixo/Médio/Alto) com a API embutida da Unity e guarda a escolha.
    /// Não testado em Unity nem em aparelho: compila contra os stubs; os números vêm de GraphicsPresets (Core).</summary>
    public static class GraphicsQuality
    {
        public static GraphicsTier Current { get; private set; }

        public static void LoadAndApply()
        {
            Apply(GraphicsPresets.Parse(PlayerPrefs.GetString(GraphicsPresets.PrefKey, ""), Application.isMobilePlatform), false);
        }

        public static void Apply(GraphicsTier tier, bool save)
        {
            GraphicsPreset p = GraphicsPresets.Get(tier);
            Current = p.Tier;
            Application.targetFrameRate = p.TargetFps;
            QualitySettings.shadows = p.Shadows ? ShadowQuality.All : ShadowQuality.Disable;
            QualitySettings.shadowDistance = p.ShadowDistance;
            QualitySettings.antiAliasing = p.AntiAliasing;
            QualitySettings.lodBias = p.LodBias;
            QualitySettings.pixelLightCount = p.PixelLights;
            if (Camera.main != null) Camera.main.farClipPlane = p.DrawDistance;
            if (save) { PlayerPrefs.SetString(GraphicsPresets.PrefKey, ((int)p.Tier).ToString()); PlayerPrefs.Save(); }
        }

        /// <summary>Botão de opções: Baixo → Médio → Alto → Baixo.</summary>
        public static GraphicsTier Cycle() { Apply(GraphicsPresets.Next(Current), true); return Current; }
    }
}
