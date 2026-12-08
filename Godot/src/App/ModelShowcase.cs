using Godot;
using Nexoria.GodotApp.Visual;

namespace Nexoria.GodotApp.App
{
    /// <summary>Vitrine de testes (só com NX_SHOW definido): mostra raças, monstros ou chefes em fila para conferir os modelos.</summary>
    public partial class ModelShowcase : Node3D
    {
        public static bool Active { get { return !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("NX_SHOW")); } }

        readonly System.Collections.Generic.List<Rig> _rigs = new System.Collections.Generic.List<Rig>();
        readonly System.Collections.Generic.List<float> _x0 = new System.Collections.Generic.List<float>();
        float _t;
        bool _anim, _atk;

        public override void _Process(double delta)
        {
            if (!_anim) return;
            float dt = (float)delta;
            _t += dt;
            for (int i = 0; i < _rigs.Count; i++)
            {
                _rigs[i].Root.Position = new Vector3(_x0[i], 0f, -3f + _t * 2.2f);
                if (_atk && _t > 0.5f && _rigs[i].LastStrike < _t - 1f) { _rigs[i].Swing = 0.25f; _rigs[i].LastStrike = _t; }
                Poses.Animate(_rigs[i], _rigs[i].Root.GlobalPosition, dt);
            }
        }

        public override void _Ready()
        {
            string mode = System.Environment.GetEnvironmentVariable("NX_SHOW");
            _anim = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("NX_ANIM"));
            _atk = System.Environment.GetEnvironmentVariable("NX_ANIM") == "atk";
            string only = System.Environment.GetEnvironmentVariable("NX_ONLY");
            if (string.IsNullOrEmpty(only)) only = null;
            Atmosphere.Build(this, out DirectionalLight3D sun);
            AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(200f, 200f) }, MaterialOverride = Toon.Ground(new Color("#93b15c")) });
            string[] ids;
            float step = 3f;
            if (mode == "races") ids = new[] { "Human", "Elf", "Orc", "BeastHumanoid", "Vampire", "Angel", "Demon", "Dragon" };
            else if (mode == "racesf") ids = new[] { "Human", "Elf", "Orc", "BeastHumanoid", "Vampire", "Angel", "Demon", "Dragon" };
            else if (mode == "enemies") ids = new[] { "bandit", "raider", "brute", "skeleton", "ghoul", "sentinel", "giant_orc", "wolf", "thorn_beast", "forest_spider", "wraith", "shade" };
            else { ids = new[] { "dng_valtena_catacombs", "dng_valtena_mine", "dng_valtena_crypt", "dng_lunaris_roots", "dng_lunaris_sanctum", "dng_lunaris_abyss" }; step = 7f; }
            for (int i = 0; i < ids.Length; i++)
            {
                Rig r = mode == "races" ? Races.Player(ids[i], false) : mode == "racesf" ? Races.Player(ids[i], true) : mode == "enemies" ? Creatures.Enemy(ids[i]) : Bosses.For(ids[i]);
                if (r == null) continue;
                if (only != null && ids[i] != only) continue;
                _rigs.Add(r);
                _x0.Add(only != null ? 0f : (i - (ids.Length - 1) * 0.5f) * step);
                r.Root.Position = new Vector3(_x0[_x0.Count - 1], 0f, 0f);
                AddChild(r.Root);
            }
            Camera3D cam = new Camera3D { Far = 300f, Fov = 40f };
            AddChild(cam);
            float w = ids.Length * step;
            cam.Position = new Vector3(0f, 1.8f, w * 0.62f + 2f);
            cam.LookAt(new Vector3(0f, 1.2f, 0f), Vector3.Up);
            if (only != null)
            {
                float d = mode == "bosses" ? 16f : 4.2f;
                cam.Position = new Vector3(2.2f, 1.7f, d);
                cam.LookAt(new Vector3(0f, mode == "bosses" ? 2.2f : 1.0f, 0f), Vector3.Up);
            }
            cam.MakeCurrent();
        }
    }
}
