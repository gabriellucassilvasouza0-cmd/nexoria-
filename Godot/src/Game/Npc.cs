using Godot;
using Nexoria.Core;
using Nexoria.GodotApp.Ui;
using Nexoria.GodotApp.Visual;
using Nexoria.GodotApp.World;

namespace Nexoria.GodotApp.Game
{
    /// <summary>NPC de vila: modelo articulado parado, olha para o jogador de perto; "F" abre a aba do menu dele.</summary>
    public partial class Npc : Node3D
    {
        bool _culled;
        public PlayerBody Player;
        public InputState Reader;
        public GameMenu Menu;
        public GameMenu.Tab Tab;
        public string NameKey;
        public bool Marker;   // losango dourado em cima da cabeça (missões)

        Rig _rig;
        Node3D _marker;
        float _t, _baseYaw;

        public void Build(Look look, float yaw)
        {
            _rig = Humanoid.Build(look);
            _rig.Lite();
            AddChild(_rig.Root);
            _baseYaw = yaw;
            Rotation = new Vector3(0f, yaw, 0f);
            if (Marker)
            {
                _marker = new Node3D { Position = new Vector3(0f, 2.8f, 0f) };
                _marker.AddChild(new MeshInstance3D { Mesh = Rig.Gem(0.28f), MaterialOverride = Toon.Glow("#ffd24a", 2.2f), Scale = new Vector3(1f, 1.5f, 1f) });
                AddChild(_marker);
            }
        }

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            if (Player != null && Culling.IsFar(this, Player.GlobalPosition, ref _culled)) return;
            _t += dt;
            if (_marker != null)
            {
                _marker.Position = new Vector3(0f, 2.8f + Mathf.Sin(_t * 2.2f) * 0.12f, 0f);
                _marker.Rotation = new Vector3(0f, _t * 1.6f, 0f);
            }
            if (_rig != null) Poses.Animate(_rig, GlobalPosition, dt);   // respiração e piscar do rig parado
            if (Player == null || !Player.IsAlive || Menu == null || Menu.IsOpen || Dungeon.Current != null) return;
            Vector3 d = Player.GlobalPosition - GlobalPosition;
            d.Y = 0f;
            float dist = d.Length();
            if (dist > 8f) { Rotation = new Vector3(0f, Mathf.LerpAngle(Rotation.Y, _baseYaw, Mathf.Min(1f, dt * 2f)), 0f); return; }
            Rotation = new Vector3(0f, Mathf.LerpAngle(Rotation.Y, WorldBuilder.YawTo(d), Mathf.Min(1f, dt * 4f)), 0f);   // vira para o jogador
            if (dist > 3.2f) return;
            Hud.SetPrompt(Loc.F("npc.talk", Loc.T(NameKey)));
            if (Reader != null && Reader.InteractPressed) Menu.Show(Tab);
        }
    }
}
