using Godot;

namespace Nexoria.GodotApp.Visual
{
    /// <summary>Faz o grupo de nuvens derivar devagar e dar a volta (sem custo de física).</summary>
    public partial class CloudDrift : Node3D
    {
        public override void _Process(double delta)
        {
            foreach (Node n in GetChildren())
            {
                Node3D c = n as Node3D;
                if (c == null) continue;
                Vector3 p = c.Position;
                p.X += (float)delta * 1.4f;
                if (p.X > 380f) p.X = -380f;
                c.Position = p;
            }
        }
    }
}
