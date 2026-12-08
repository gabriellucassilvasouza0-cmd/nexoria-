using System.Collections.Generic;
using Godot;
using Nexoria.Core;
using Nexoria.GodotApp.World;

using Nexoria.GodotApp.Ui;

namespace Nexoria.GodotApp.Game
{
    /// <summary>
    /// Masmorra jogável, longe do mapa aberto (mapa próprio, seção 22): sala inicial, áreas com portas e a sala do Boss.
    /// Regras no DungeonRun (Core): inimigos não reaparecem sozinhos; o Boss volta em 3 minutos e manda todos ao início.
    /// </summary>
    public partial class Dungeon : Node3D
    {
        /// <summary>Masmorra onde o jogador está agora (null = mundo aberto).</summary>
        public static Dungeon Current;
        /// <summary>Onde reaparecer ao cair fora das masmorras (vila inicial).</summary>
        public static Vector3 WorldSpawn;

        const float Width = 20f, StartRoom = 16f, AreaLength = 34f, BossRoom = 40f;

        public DungeonDefinition Def { get; private set; }
        public DungeonRun Run { get; private set; }
        public Vector3 EntrancePosition { get; private set; }
        public BossBody Boss { get { return _boss; } }

        PlayerBody _player;
        InputState _reader;
        float[] _bounds;
        MeshInstance3D[] _doors;
        Vector3 _exitPad, _villageCenter;
        BossBody _boss;
        readonly RandomNumberGenerator _rng = new RandomNumberGenerator();
        readonly List<EnemyBody> _enemies = new List<EnemyBody>();
        readonly Dictionary<EnemyBody, int> _areaOf = new Dictionary<EnemyBody, int>();

        public static Dungeon Build(Node3D world, DungeonDefinition def, int index, PlayerBody player, InputState reader, Vector3 villageCenter)
        {
            Dungeon d = new Dungeon { Name = "Masmorra " + def.Id, Position = new Vector3(1200f + index * 120f, 0f, 0f) };
            world.AddChild(d);
            d.Def = def;
            d._player = player;
            d._reader = reader;
            d.EntrancePosition = new Vector3(def.EntranceX, 0f, def.EntranceZ);
            d._villageCenter = villageCenter;
            d.Run = new DungeonRun(def, 1, DungeonLootMode.Shared, false);   // offline: grupo de 1
            d.BuildRooms();
            d.SpawnUnits();
            return d;
        }

        void BuildRooms()
        {
            int areas = Def.EnemiesPerArea.Length;
            _bounds = new float[areas + 3];
            _bounds[0] = 0f;
            _bounds[1] = StartRoom;
            for (int i = 0; i < areas; i++) _bounds[i + 2] = _bounds[i + 1] + AreaLength;
            _bounds[areas + 2] = _bounds[areas + 1] + BossRoom;
            float total = _bounds[areas + 2];

            bool elf = Def.VillageId == "village_lunaris";
            Color floor = elf ? Prims.Hex("#203a3e") : Prims.Hex("#2b2630");
            Color wall = elf ? Prims.Hex("#4d6f70") : Prims.Hex("#4a4048");
            Color torch = elf ? Prims.Hex("#8ff0e0") : Prims.Hex("#ffb347");

            Prims.Box("Piso", this, new Vector3(0f, -0.5f, total / 2f), new Vector3(Width, 1f, total), floor, true);
            Prims.Box("Parede O", this, new Vector3(-Width / 2f - 0.5f, 3f, total / 2f), new Vector3(1f, 6f, total), wall, true);
            Prims.Box("Parede L", this, new Vector3(Width / 2f + 0.5f, 3f, total / 2f), new Vector3(1f, 6f, total), wall, true);
            Prims.Box("Parede S", this, new Vector3(0f, 3f, -0.5f), new Vector3(Width + 2f, 6f, 1f), wall, true);
            Prims.Box("Parede N", this, new Vector3(0f, 3f, total + 0.5f), new Vector3(Width + 2f, 6f, 1f), wall, true);
            for (float z = 6f; z < total; z += 10f)
            {
                Prims.Box("Tocha", this, new Vector3(-Width / 2f + 0.2f, 3.2f, z), new Vector3(0.3f, 0.5f, 0.3f), torch, false);
                Prims.Box("Tocha", this, new Vector3(Width / 2f - 0.2f, 3.2f, z), new Vector3(0.3f, 0.5f, 0.3f), torch, false);
            }
            _doors = new MeshInstance3D[areas + 1];
            for (int k = 0; k < _doors.Length; k++)
                _doors[k] = Prims.Box("Porta " + (k + 1), this, new Vector3(0f, 2.5f, _bounds[k + 1]), new Vector3(Width, 5f, 0.8f), Prims.Hex("#6a4a2e"), true);
            _exitPad = Position + new Vector3(0f, 0f, 4f);
            Prims.Make(PrimShape.Cylinder, "Saída", this, new Vector3(0f, 0.02f, 4f), new Vector3(3.5f, 0.02f, 3.5f), Prims.Hex("#8fd6b8"), false);
            // luz própria (o sol não entra; não fica um breu)
            AddChild(new OmniLight3D { Position = new Vector3(0f, 5f, total * 0.3f), OmniRange = total, LightEnergy = 0.6f, LightColor = torch });
        }

        Vector3 StartPosition { get { return Position + new Vector3(0f, 0.1f, 8f); } }

        void SpawnUnits()
        {
            foreach (EnemyBody e in _enemies) if (IsInstanceValid(e)) e.QueueFree();
            _enemies.Clear();
            _areaOf.Clear();
            if (_boss != null) _boss.QueueFree();

            for (int a = 0; a < Def.EnemiesPerArea.Length; a++)
            {
                float z0 = _bounds[a + 1], z1 = _bounds[a + 2];
                for (int i = 0; i < Def.EnemiesPerArea[a]; i++)
                {
                    Vector3 p = Position + new Vector3(_rng.RandfRange(-8f, 8f), 0f, _rng.RandfRange(z0 + 4f, z1 - 4f));
                    EnemyBody e = EnemyFactory.Create(GetParent(), Def.EnemyKind, Def.EnemyLevel, p, _player, false, DemonicRules.RollDemonic(EnemyFactory.Rng));
                    e.DespawnOnDeath = true;            // só voltam junto com o Boss
                    e.Dormant = a != 0;                 // áreas fechadas esperam a porta abrir
                    e.Died += OnEnemyDied;
                    _enemies.Add(e);
                    _areaOf[e] = a;
                }
            }

            int last = _bounds.Length - 1;
            _boss = new BossBody { Name = "Boss " + Def.Id, Position = Position + new Vector3(0f, 0f, (_bounds[last - 1] + _bounds[last]) / 2f) };
            GetParent().AddChild(_boss);
            _boss.Init(_player, "boss." + Def.Id, Def.BossLevel, BossScaling.For(Def.BossLevel), Prims.Hex("#5a3a6a"), 2.4f);
            _boss.Dormant = true;
            _boss.ManagedRespawn = true;
            _boss.Died += OnBossDied;
            UpdateDoors();
        }

        void OnEnemyDied(EnemyBody e)
        {
            _enemies.Remove(e);
            int area;
            if (!_areaOf.TryGetValue(e, out area)) return;
            _areaOf.Remove(e);
            if (area != Run.AreaIndex || !Run.OnEnemyKilled()) return;

            if (Run.AllAreasCleared)
            {
                _boss.Dormant = false;
                Hud.Toast(Loc.T("dungeon.boss_room"));
            }
            else
            {
                foreach (KeyValuePair<EnemyBody, int> kv in _areaOf) if (kv.Value == Run.AreaIndex) kv.Key.Dormant = false;
                Hud.Toast(Loc.T("dungeon.area_clear"));
            }
            UpdateDoors();
        }

        void OnBossDied(BossBody b) { Run.OnBossKilled(); }

        void UpdateDoors()
        {
            // A porta k separa a seção k da k+1. A sala inicial e a área atual ficam abertas.
            for (int k = 0; k < _doors.Length; k++) Prims.SetSolidActive(_doors[k], !Run.AllAreasCleared && k >= Run.AreaIndex + 1);
        }

        public void Enter()
        {
            Current = this;
            _player.Teleport(StartPosition);
            _player.SetRespawnPoint(StartPosition);
            Hud.Banner(Loc.T("rank." + Def.Rank), Loc.T("dungeon." + Def.Id + ".name"), Loc.F("dungeon.group", DungeonDefinition.MaxPlayers));
        }

        void Exit()
        {
            Current = null;
            Vector3 toVillage = _villageCenter - EntrancePosition;
            toVillage.Y = 0f;
            Vector3 outside = EntrancePosition + (toVillage.LengthSquared() > 0.01f ? toVillage.Normalized() : Vector3.Back) * 4f;
            _player.Teleport(new Vector3(outside.X, 0.1f, outside.Z));
            _player.SetRespawnPoint(WorldSpawn);
        }

        public override void _Process(double delta)
        {
            if (Run.Tick((float)delta))
            {
                SpawnUnits();
                if (Current == this) { _player.Teleport(StartPosition); Hud.Toast(Loc.T("dungeon.reset")); }
            }
            if (Current != this || _player == null) return;
            Vector3 d = _player.GlobalPosition - _exitPad;
            d.Y = 0f;
            if (d.Length() < 2.6f)
            {
                Hud.SetPrompt(Loc.T("dungeon.exit_prompt"));
                if (_reader != null && _reader.InteractPressed) Exit();
            }
        }
    }

    /// <summary>Arco de pedra no mundo aberto: chegando perto, aparece a opção de entrar na masmorra.</summary>
    public partial class DungeonPortal : Node3D
    {
        public Dungeon Target;
        public PlayerBody Player;
        public InputState Reader;

        public override void _Process(double delta)
        {
            if (Target == null || Player == null || Dungeon.Current != null || !Player.IsAlive) return;
            Vector3 d = Player.GlobalPosition - GlobalPosition;
            d.Y = 0f;
            if (d.Length() > 5f) return;
            DungeonDefinition def = Target.Def;
            Hud.SetPrompt(Loc.F("dungeon.enter_prompt", Loc.T("dungeon." + def.Id + ".name"), Loc.T("rank." + def.Rank), def.EnemyLevel));
            if (Reader != null && Reader.InteractPressed) Target.Enter();
        }
    }
}
