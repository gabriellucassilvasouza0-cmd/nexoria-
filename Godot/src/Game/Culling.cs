using System.Collections.Generic;
using Godot;
using Nexoria.Core;
using Nexoria.GodotApp.App;

namespace Nexoria.GodotApp.Game
{
    /// <summary>
    /// Corte por distância: cada criatura é um rig de ~64 malhas (cada uma com contorno = 2 desenhos).
    /// Longe do jogador ela fica oculta e parada, o que tira centenas de desenhos por quadro no celular.
    /// </summary>
    public static class Culling
    {
        /// <summary>Quantas criaturas comuns ficam ativas ao mesmo tempo (as mais próximas), por nível gráfico.</summary>
        public static int MaxActive
        {
            get { switch (GraphicsQuality.Current) { case GraphicsTier.Low: return 12; case GraphicsTier.High: return 40; default: return 22; } }
        }

        /// <summary>Distância (m) até onde criaturas aparecem, por nível gráfico.</summary>
        public static float ShowRange
        {
            get
            {
                switch (GraphicsQuality.Current)
                {
                    case GraphicsTier.Low: return 45f;
                    case GraphicsTier.High: return 100f;
                    default: return 70f;
                }
            }
        }

        /// <summary>Atualiza a visibilidade; devolve true se a criatura está longe (pule IA e animação).</summary>
        public static bool IsFar(Node3D n, Vector3 targetPos, ref bool culled)
        {
            float d2 = (targetPos - n.GlobalPosition).LengthSquared();
            float show = ShowRange, hide = show + 10f;
            if (culled) { if (d2 < show * show) { culled = false; n.Visible = true; } }
            else if (d2 > hide * hide) { culled = true; n.Visible = false; }
            return culled;
        }
    }
}
