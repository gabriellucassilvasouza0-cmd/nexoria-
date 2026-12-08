using System.Collections.Generic;
using Nexoria.Core;
using UnityEngine;

namespace Nexoria.Gameplay
{
    /// <summary>
    /// Uma masmorra jogável montada com primitivas, longe do mapa aberto (mapa próprio, seção 22):
    /// sala inicial, áreas com portas e a sala do Boss. As regras ficam no DungeonRun (Core):
    /// inimigos não reaparecem sozinhos; o Boss volta em 3 minutos e manda todos ao início.
    /// </summary>
    public sealed class DungeonController : MonoBehaviour
    {
        /// <summary>Masmorra onde o jogador está agora (null = mundo aberto).</summary>
        public static DungeonController Current;
        /// <summary>Onde reaparecer ao cair fora das masmorras (vila inicial).</summary>
        public static Vector3 WorldSpawn;

        const float Width = 20f, StartRoom = 16f, AreaLength = 34f, BossRoom = 40f;

        public DungeonDefinition Def { get; private set; }
        public DungeonRun Run { get; private set; }
        public Vector3 EntrancePosition { get; private set; }
        public BossController Boss { get { return _boss; } }

        PlayerController _player;
        InputReader _reader;
        float[] _bounds;
        GameObject[] _doors;
        Vector3 _exitPad;
        BossController _boss;
        readonly List<EnemyController> _enemies = new List<EnemyController>();
        readonly Dictionary<EnemyController, int> _areaOf = new Dictionary<EnemyController, int>();

        Vector3 _villageCenter;

        public static DungeonController Build(DungeonDefinition def, int index, PlayerController player, InputReader reader, Vector3 villageCenter)
        {
            GameObject root = new GameObject(Loc.T("dungeon." + def.Id + ".name"));
            root.transform.position = new Vector3(1200f + index * 120f, 0f, 0f);
            DungeonController d = root.AddComponent<DungeonController>();
            d.Def = def;
            d._player = player;
            d._reader = reader;
            d.EntrancePosition = new Vector3(def.EntranceX, 0f, def.EntranceZ);
            d._villageCenter = villageCenter;
            // Solo: grupo de 1. Grupos de até 8, modo de loot e PvP opcional entram com o multiplayer (Fase 5).
            d.Run = new DungeonRun(def, 1, DungeonLootMode.Shared, false);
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
            Transform t = transform;

            Prims.Box("Piso", t, new Vector3(0f, -0.5f, total / 2f), new Vector3(Width, 1f, total), floor, true);
            Prims.Box("Parede O", t, new Vector3(-Width / 2f - 0.5f, 3f, total / 2f), new Vector3(1f, 6f, total), wall, true);
            Prims.Box("Parede L", t, new Vector3(Width / 2f + 0.5f, 3f, total / 2f), new Vector3(1f, 6f, total), wall, true);
            Prims.Box("Parede S", t, new Vector3(0f, 3f, -0.5f), new Vector3(Width + 2f, 6f, 1f), wall, true);
            Prims.Box("Parede N", t, new Vector3(0f, 3f, total + 0.5f), new Vector3(Width + 2f, 6f, 1f), wall, true);
            for (float z = 6f; z < total; z += 10f)
            {
                Prims.Box("Tocha", t, new Vector3(-Width / 2f + 0.2f, 3.2f, z), new Vector3(0.3f, 0.5f, 0.3f), torch, false);
                Prims.Box("Tocha", t, new Vector3(Width / 2f - 0.2f, 3.2f, z), new Vector3(0.3f, 0.5f, 0.3f), torch, false);
            }
            _doors = new GameObject[areas + 1];
            for (int k = 0; k < _doors.Length; k++)
                _doors[k] = Prims.Box("Porta " + (k + 1), t, new Vector3(0f, 2.5f, _bounds[k + 1]), new Vector3(Width, 5f, 0.8f), Prims.Hex("#6a4a2e"), true);
            _exitPad = t.position + new Vector3(0f, 0f, 4f);
            Prims.Make(PrimitiveType.Cylinder, "Saída", t, new Vector3(0f, 0.02f, 4f), new Vector3(3.5f, 0.02f, 3.5f), Prims.Hex("#8fd6b8"), false);
        }

        Vector3 StartPosition { get { return transform.position + new Vector3(0f, 1.05f, 8f); } }

        void SpawnUnits()
        {
            for (int i = 0; i < _enemies.Count; i++) if (_enemies[i] != null) Destroy(_enemies[i].gameObject);
            _enemies.Clear();
            _areaOf.Clear();
            if (_boss != null) Destroy(_boss.gameObject);

            for (int a = 0; a < Def.EnemiesPerArea.Length; a++)
            {
                float z0 = _bounds[a + 1], z1 = _bounds[a + 2];
                for (int i = 0; i < Def.EnemiesPerArea[a]; i++)
                {
                    Vector3 p = transform.position + new Vector3(Random.Range(-8f, 8f), 0f, Random.Range(z0 + 4f, z1 - 4f));
                    EnemyController e = EnemyFactory.Create(Def.EnemyKind, Def.EnemyLevel, p, _player, false, DemonicRules.RollDemonic(EnemyFactory.Rng));
                    e.DespawnOnDeath = true;            // só voltam junto com o Boss
                    e.Dormant = a != 0;                 // áreas fechadas esperam a porta abrir
                    e.Died += OnEnemyDied;
                    _enemies.Add(e);
                    _areaOf[e] = a;
                }
            }

            int last = _bounds.Length - 1;
            GameObject b = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            b.name = Loc.T("boss." + Def.Id);
            b.transform.localScale = new Vector3(2.4f, 2.4f, 2.4f);
            b.transform.position = transform.position + new Vector3(0f, 2.4f, (_bounds[last - 1] + _bounds[last]) / 2f);
            _boss = b.AddComponent<BossController>();
            _boss.Init(_player, "boss." + Def.Id, Def.BossLevel, BossScaling.For(Def.BossLevel), Prims.Hex("#5a3a6a"));
            _boss.Dormant = true;
            _boss.ManagedRespawn = true;
            _boss.Died += OnBossDied;
            UpdateDoors();
        }

        void OnEnemyDied(EnemyController e)
        {
            _enemies.Remove(e);
            int area;
            if (!_areaOf.TryGetValue(e, out area)) return;
            _areaOf.Remove(e);
            if (area != Run.AreaIndex || !Run.OnEnemyKilled()) return;

            if (Run.AllAreasCleared)
            {
                _boss.Dormant = false;
                HudController.Toast(Loc.T("dungeon.boss_room"));
            }
            else
            {
                foreach (KeyValuePair<EnemyController, int> kv in _areaOf) if (kv.Value == Run.AreaIndex) kv.Key.Dormant = false;
                HudController.Toast(Loc.T("dungeon.area_clear"));
            }
            UpdateDoors();
        }

        void OnBossDied(BossController b) { Run.OnBossKilled(); }

        void UpdateDoors()
        {
            // A porta k separa a seção k da k+1. A sala inicial e a área atual ficam abertas.
            for (int k = 0; k < _doors.Length; k++) _doors[k].SetActive(!Run.AllAreasCleared && k >= Run.AreaIndex + 1);
        }

        public void Enter()
        {
            Current = this;
            _player.Teleport(StartPosition);
            _player.SetRespawnPoint(StartPosition);
            HudController.Banner(Loc.T("rank." + Def.Rank), Loc.T("dungeon." + Def.Id + ".name"), Loc.F("dungeon.group", DungeonDefinition.MaxPlayers));
        }

        void Exit()
        {
            Current = null;
            Vector3 toVillage = _villageCenter - EntrancePosition;
            toVillage.y = 0f;
            Vector3 outside = EntrancePosition + (toVillage.sqrMagnitude > 0.01f ? toVillage.normalized : Vector3.forward) * 4f;
            _player.Teleport(new Vector3(outside.x, 1.05f, outside.z));
            _player.SetRespawnPoint(WorldSpawn);
        }

        void Update()
        {
            if (Run.Tick(Time.deltaTime))
            {
                SpawnUnits();
                if (Current == this)
                {
                    _player.Teleport(StartPosition);
                    HudController.Toast(Loc.T("dungeon.reset"));
                }
            }
            if (Current != this || _player == null) return;
            Vector3 d = _player.transform.position - _exitPad;
            d.y = 0f;
            if (d.magnitude < 2.6f)
            {
                HudController.SetPrompt(Loc.T("dungeon.exit_prompt"));
                if (_reader != null && _reader.InteractPressed) Exit();
            }
        }
    }

    /// <summary>Arco de pedra no mundo aberto: chegando perto, aparece a opção de entrar na masmorra.</summary>
    public sealed class DungeonPortal : MonoBehaviour
    {
        public DungeonController Dungeon;
        public PlayerController Player;
        public InputReader Reader;

        void Update()
        {
            if (Dungeon == null || Player == null || DungeonController.Current != null || !Player.IsAlive) return;
            Vector3 d = Player.transform.position - transform.position;
            d.y = 0f;
            if (d.magnitude > 5f) return;
            DungeonDefinition def = Dungeon.Def;
            HudController.SetPrompt(Loc.F("dungeon.enter_prompt", Loc.T("dungeon." + def.Id + ".name"), Loc.T("rank." + def.Rank), def.EnemyLevel));
            if (Reader != null && Reader.InteractPressed) Dungeon.Enter();
        }
    }
}
