using Godot;
using Nexoria.Core;

namespace Nexoria.GodotApp.App
{
    /// <summary>
    /// Aplica Baixo/Médio/Alto (valores no Core, GraphicsPresets) com a API da Godot e guarda a escolha.
    /// A Godot ainda dá escala de resolução 3D de graça (Viewport.Scaling3DScale): Baixo renderiza a 75%.
    /// </summary>
    public static class GraphicsQuality
    {
        public static GraphicsTier Current { get; private set; }
        public static bool IsMobile { get { return OS.HasFeature("mobile"); } }

        static Viewport _viewport;
        static DirectionalLight3D _sun;
        static Camera3D _camera;

        public static void Bind(Viewport viewport, DirectionalLight3D sun, Camera3D camera)
        {
            _viewport = viewport; _sun = sun; _camera = camera;
        }

        public static void LoadAndApply()
        {
            Apply(GraphicsPresets.Parse(Settings.GetString(GraphicsPresets.PrefKey, ""), IsMobile), false);
        }

        public static void Apply(GraphicsTier tier, bool save)
        {
            GraphicsPreset p = GraphicsPresets.Get(tier);
            Current = p.Tier;
            Engine.MaxFps = p.TargetFps;
            if (_sun != null)
            {
                _sun.ShadowEnabled = p.Shadows;
                _sun.DirectionalShadowMaxDistance = Mathf.Max(1f, p.ShadowDistance);
            }
            if (_camera != null) _camera.Far = p.DrawDistance;
            if (_viewport != null)
            {
                _viewport.Msaa3D = p.AntiAliasing >= 4 ? Viewport.Msaa.Msaa4X : p.AntiAliasing >= 2 ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Disabled;
                _viewport.Scaling3DScale = tier == GraphicsTier.Low ? 0.75f : 1f;
                // LOD: valor maior troca para malhas simples mais cedo (o inverso do lodBias da Unity)
                _viewport.MeshLodThreshold = 1f / Mathf.Max(0.1f, p.LodBias);
            }
            if (save) Settings.SetString(GraphicsPresets.PrefKey, ((int)p.Tier).ToString());
        }

        /// <summary>Botão de opções: Baixo → Médio → Alto → Baixo.</summary>
        public static GraphicsTier Cycle() { Apply(GraphicsPresets.Next(Current), true); return Current; }
    }
}
