using System.Collections.Generic;
using Godot;

namespace Nexoria.GodotApp.Game
{
    /// <summary>
    /// A cada 0,3 s escolhe os inimigos comuns mais próximos do jogador (até Culling.MaxActive, dentro de ShowRange)
    /// e oculta/pausa o resto. O mundo tem centenas de inimigos; desenhar todos trava o celular.
    /// </summary>
    public partial class CreatureLod : Node
    {
        public PlayerBody Player;
        public static readonly List<EnemyBody> All = new List<EnemyBody>();
        readonly List<KeyValuePair<float, EnemyBody>> _near = new List<KeyValuePair<float, EnemyBody>>();
        float _t;

        public override void _Process(double delta)
        {
            _t -= (float)delta;
            if (_t > 0f || Player == null) return;
            _t = 0.3f;
            Vector3 pp = Player.GlobalPosition;
            float show = Culling.ShowRange; float show2 = show * show;
            _near.Clear();
            foreach (EnemyBody e in All)
            {
                float d2 = (e.GlobalPosition - pp).LengthSquared();
                if (d2 < show2) _near.Add(new KeyValuePair<float, EnemyBody>(d2, e)); else e.SetLod(false);
            }
            _near.Sort((a, b) => a.Key.CompareTo(b.Key));
            int max = Culling.MaxActive;
            for (int i = 0; i < _near.Count; i++) _near[i].Value.SetLod(i < max);
        }
    }
}
