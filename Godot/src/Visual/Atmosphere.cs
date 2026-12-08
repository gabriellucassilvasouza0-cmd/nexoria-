using Godot;

namespace Nexoria.GodotApp.Visual
{
    /// <summary>Céu, luz do sol, névoa e pós-processamento do visual "anime ensolarado": horizonte quente, sombras frias, cor viva.</summary>
    public static class Atmosphere
    {
        public static void Build(Node parent, out DirectionalLight3D sun)
        {
            ProceduralSkyMaterial sky = new ProceduralSkyMaterial
            {
                SkyTopColor = new Color("#4f9be6"), SkyHorizonColor = new Color("#ffe6c4"),
                GroundHorizonColor = new Color("#ffe6c4"), GroundBottomColor = new Color("#5b7d66"),
                SkyCurve = 0.14f, SunAngleMax = 38f, SunCurve = 0.18f
            };
            global::Godot.Environment e = new global::Godot.Environment
            {
                BackgroundMode = global::Godot.Environment.BGMode.Sky,
                Sky = new Sky { SkyMaterial = sky },
                AmbientLightSource = global::Godot.Environment.AmbientSource.Sky,
                AmbientLightSkyContribution = 0.6f,
                AmbientLightEnergy = 0.30f,
                TonemapMode = global::Godot.Environment.ToneMapper.Filmic,
                TonemapExposure = 0.55f,
                FogEnabled = true,
                FogLightColor = new Color("#cfe4f4"),
                FogDensity = 0.0018f,
                FogAerialPerspective = 0.45f,
                FogSkyAffect = 0.35f,
                AdjustmentEnabled = true,
                AdjustmentSaturation = 1.14f,
                AdjustmentContrast = 1.07f
            };
            // Brilho (bloom) só no PC: no celular o custo em tela cheia pesa; as peças que "brilham" continuam claras sem ele.
            bool mobile = OS.HasFeature("mobile");
            e.GlowEnabled = !mobile;
            e.GlowIntensity = 0.45f;
            e.GlowBloom = 0.08f;
            e.GlowHdrThreshold = 1.5f;
            WorldEnvironment env = new WorldEnvironment { Environment = e, Name = "Atmosfera" };
            parent.AddChild(env);

            sun = new DirectionalLight3D
            {
                Name = "Sol", RotationDegrees = new Vector3(-48f, -35f, 0f), ShadowEnabled = true,
                LightColor = new Color("#fff1d6"), LightEnergy = 0.95f
            };
            parent.AddChild(sun);
        }
    }
}
