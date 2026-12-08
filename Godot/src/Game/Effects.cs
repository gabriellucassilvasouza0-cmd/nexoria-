using Godot;
using Nexoria.GodotApp.World;

namespace Nexoria.GodotApp.Game
{
    /// <summary>Efeitos rápidos que somem sozinhos (traço de flecha/magia, área de suprema).</summary>
    public partial class Fx : MeshInstance3D
    {
        float _life, _total;
        StandardMaterial3D _mat;
        Color _color;

        public static void Tracer(Node parent, Vector3 from, Vector3 to, Color color)
        {
            Vector3 d = to - from;
            if (d.LengthSquared() < 0.01f) return;
            Fx f = Make(parent, PrimShape.Box, color, 0.12f);
            f.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(d.X, d.Z)) * Basis.FromScale(new Vector3(0.08f, 0.08f, d.Length())), (from + to) * 0.5f);
        }

        /// <summary>Disco no chão (suprema em círculo ou em volta do jogador).</summary>
        public static void Ring(Node parent, Vector3 center, float radius, Color color, float seconds = 0.45f)
        {
            Fx f = Make(parent, PrimShape.Cylinder, color, seconds);
            f.Transform = new Transform3D(Basis.FromScale(new Vector3(radius * 2f, 0.03f, radius * 2f)), center + new Vector3(0f, 0.06f, 0f));
        }

        /// <summary>Faixa no chão (suprema em linha ou cone, desenhada como retângulo/leque simples).</summary>
        public static void Strip(Node parent, Vector3 from, float yaw, float length, float width, Color color, float seconds = 0.45f)
        {
            Fx f = Make(parent, PrimShape.Box, color, seconds);
            Vector3 dir = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            f.Transform = new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(width, 0.04f, length)), from + dir * (length * 0.5f) + new Vector3(0f, 0.07f, 0f));
        }

        static Fx Make(Node parent, PrimShape shape, Color color, float seconds)
        {
            Fx f = new Fx();
            f.Mesh = Prims.MeshOf(shape);
            f._color = color;
            f._mat = new StandardMaterial3D { AlbedoColor = color, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
            f.MaterialOverride = f._mat;
            f.CastShadow = ShadowCastingSetting.Off;
            f._life = f._total = seconds;
            parent.AddChild(f);
            return f;
        }

        public override void _Process(double delta)
        {
            _life -= (float)delta;
            if (_life <= 0f) { QueueFree(); return; }
            Color c = _color;
            c.A = _color.A * (_life / _total);
            _mat.AlbedoColor = c;
        }
    }
}
