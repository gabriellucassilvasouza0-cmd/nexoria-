using System;
using System.Collections.Generic;
using System.Text;
using Nexoria.Core;

namespace Nexoria.Server.Game
{
    /// <summary>
    /// Fase 5B — uma execução de masmorra online. Cada grupo (ou jogador sozinho) recebe a sua instância,
    /// longe do mundo aberto (x ≥ 2000) e a 120 m das outras: o raio de interesse (70 m) separa tudo sem código extra.
    /// O layout é o mesmo da prévia: início 16 m, cada área 34 m, sala do Boss 40 m.
    /// </summary>
    public sealed class DungeonInstance
    {
        public const float StartLen = 16f, AreaLen = 34f, BossLen = 40f, BaseX = 2000f, Spacing = 120f;
        public string Key;
        public int Slot;
        public float X0;
        public DungeonDefinition Def;
        public DungeonRun Run;
        public LootMode Loot;
        public bool Pvp;
        public float[] Bounds;   // divisórias (metros "para dentro"): 0, início, fim de cada área, fim da sala do Boss
        public EnemyEntity Boss;
        public readonly List<PlayerEntity> Members = new List<PlayerEntity>();
        public readonly List<EnemyEntity> Units = new List<EnemyEntity>();

        public float Total { get { return Bounds[Bounds.Length - 1]; } }
        /// <summary>Até onde o jogador pode andar: fim da área atual, ou a sala do Boss quando todas as áreas acabaram.</summary>
        public float OpenedUntil { get { return Run.AllAreasCleared ? Total : Bounds[Run.AreaIndex + 2]; } }

        public static float[] Layout(DungeonDefinition def)
        {
            float[] b = new float[def.EnemiesPerArea.Length + 3];
            b[0] = 0; b[1] = StartLen;
            for (int i = 0; i < def.EnemiesPerArea.Length; i++) b[i + 2] = b[i + 1] + AreaLen;
            b[b.Length - 1] = b[b.Length - 2] + BossLen;
            return b;
        }
    }

    public sealed partial class GameServer
    {
        public const int MaxInstances = 200;
        readonly Dictionary<string, DungeonInstance> _instances = new Dictionary<string, DungeonInstance>();
        readonly DungeonInstance[] _slots = new DungeonInstance[MaxInstances];
        readonly List<MissionDefinition> _missions = MissionCatalog.CreateDefault();
        bool _anyRemoved;

        public int InstanceCount { get { return _instances.Count; } }

        void RegisterPhase5bKinds()
        {
            foreach (DungeonDefinition d in Map.Dungeons)
            {
                if (!_kinds.Contains(d.EnemyKind)) _kinds.Add(d.EnemyKind);
                _kinds.Add("boss:" + d.Id);
            }
            foreach (MissionDefinition m in _missions) if (!_kinds.Contains(m.EnemyKind)) _kinds.Add(m.EnemyKind);
        }

        /// <summary>Inimigo de missão só existe para o dono; masmorra e mundo não se tocam.</summary>
        static bool CanTouch(PlayerEntity p, EnemyEntity e)
        {
            if (e.Owner != null && e.Owner != p) return false;
            return e.Inst == p.Inst;
        }

        static void Dormant(EnemyEntity e) { e.Alive = false; e.Respawn = float.MaxValue; }

        void Remove(EnemyEntity e) { e.Removed = true; Dormant(e); _anyRemoved = true; }

        void StepPhase5b(float dt)
        {
            if (_instances.Count > 0)
                foreach (DungeonInstance inst in new List<DungeonInstance>(_instances.Values))
                    if (inst.Run.Tick(dt)) ResetInstance(inst);
            foreach (PlayerEntity p in _players) UpdateMission(p, dt);
            if (_anyRemoved) { Enemies.RemoveAll(e => e.Removed); _anyRemoved = false; }
        }

        // ------------------------------------------------------------ masmorras
        void OnDungeon(PlayerEntity p, string op, string id)
        {
            if (op == "leave")
            {
                if (p.Inst == null) return;
                float dx = p.X - p.Inst.X0, dz = p.Z + 4f;
                if (dx * dx + dz * dz > 3.5f * 3.5f) { DungeonErr(p, "dng_far"); return; }
                LeaveDungeon(p, true);
                return;
            }
            if (op != "enter") return;
            if (p.Inst != null) { DungeonErr(p, "dng_inside"); return; }
            if (p.Body.IsDead) return;
            DungeonDefinition def = Map.Dungeon(id);
            if (def == null) { DungeonErr(p, "dng_unknown"); return; }
            if (!p.State.Exploration.IsDiscovered(def.Id)) { DungeonErr(p, "dng_unknown"); return; }
            float ex = p.X - def.EntranceX, ez = p.Z + def.EntranceZ;   // posição da cena: z = -z do mundo
            if (ex * ex + ez * ez > 7f * 7f) { DungeonErr(p, "dng_far"); return; }

            Party party = Parties.Of(p.AccountId);
            string key = party != null ? "p" + party.Id + ":" + def.Id : "s" + p.AccountId + ":" + def.Id;
            DungeonInstance inst;
            if (!_instances.TryGetValue(key, out inst))
            {
                int slot = Array.IndexOf(_slots, null);
                if (slot < 0) { DungeonErr(p, "dng_busy"); return; }
                int size = party != null ? Math.Min(DungeonDefinition.MaxPlayers, party.Members.Count) : 1;
                LootMode loot = party != null ? party.Loot : LootMode.Shared;
                bool pvp = party != null && party.DungeonPvp;
                inst = new DungeonInstance
                {
                    Key = key, Slot = slot, X0 = DungeonInstance.BaseX + slot * DungeonInstance.Spacing, Def = def,
                    Run = new DungeonRun(def, size, loot == LootMode.Shared ? DungeonLootMode.Shared : DungeonLootMode.Competitive, pvp),
                    Loot = loot, Pvp = pvp, Bounds = DungeonInstance.Layout(def),
                };
                _slots[slot] = inst;
                _instances[key] = inst;
                SpawnInstanceUnits(inst);
                Log("[masmorra] " + def.Id + " aberta (" + key + ", vaga " + slot + ")");
            }
            if (inst.Members.Count >= DungeonDefinition.MaxPlayers) { DungeonErr(p, "dng_full"); return; }
            p.ReturnX = def.EntranceX; p.ReturnZ = -(def.EntranceZ - 5f);
            p.Inst = inst;
            inst.Members.Add(p);
            p.X = inst.X0; p.Z = -8f; p.DodgeLeft = 0; p.Facing = (float)Math.PI;
            SendDungeon(p, inst, "enter");
        }

        void DungeonErr(PlayerEntity p, string code) { Send(p, "{\"t\":\"err\",\"code\":\"" + code + "\"}"); }

        void SpawnInstanceUnits(DungeonInstance inst)
        {
            DungeonDefinition def = inst.Def;
            for (int a = 0; a < def.EnemiesPerArea.Length; a++)
            {
                float z0 = inst.Bounds[a + 1], z1 = inst.Bounds[a + 2];
                for (int i = 0; i < def.EnemiesPerArea[a]; i++)
                {
                    float x = inst.X0 - 8f + (float)_frand.NextDouble() * 16f;
                    float depth = z0 + 4f + (float)_frand.NextDouble() * (z1 - z0 - 8f);
                    EnemyEntity e = new EnemyEntity { Id = _nextId++, Kind = def.EnemyKind, KindIndex = _kinds.IndexOf(def.EnemyKind), Level = def.EnemyLevel,
                                                      HomeX = x, HomeZ = -depth, Inst = inst, Area = a };
                    inst.Units.Add(e);
                    Enemies.Add(e);
                }
            }
            int n = inst.Bounds.Length;
            inst.Boss = new EnemyEntity { Id = _nextId++, Kind = "boss:" + def.Id, KindIndex = _kinds.IndexOf("boss:" + def.Id), Level = def.BossLevel,
                                          HomeX = inst.X0, HomeZ = -(inst.Bounds[n - 2] + inst.Bounds[n - 1]) / 2f, Inst = inst, IsBoss = true };
            inst.Units.Add(inst.Boss);
            Enemies.Add(inst.Boss);
            foreach (EnemyEntity e in inst.Units) Dormant(e);   // nasce dormindo; só a área atual acorda
            WakeArea(inst);
        }

        /// <summary>Só a área atual fica acordada; as outras esperam a porta abrir. Inimigos de masmorra não reaparecem sozinhos.</summary>
        void WakeArea(DungeonInstance inst)
        {
            foreach (EnemyEntity e in inst.Units)
            {
                bool wake = inst.Run.AllAreasCleared ? e.IsBoss && inst.Run.BossAlive : !e.IsBoss && e.Area == inst.Run.AreaIndex;
                if (wake && !e.Alive) ResetEnemy(e);
            }
        }

        void ResetInstance(DungeonInstance inst)
        {
            foreach (EnemyEntity e in inst.Units) Dormant(e);
            WakeArea(inst);
            foreach (PlayerEntity m in inst.Members) { m.X = inst.X0; m.Z = -8f; m.DodgeLeft = 0; SendDungeon(m, inst, "reset"); }
        }

        void LeaveDungeon(PlayerEntity p, bool notify)
        {
            DungeonInstance inst = p.Inst;
            if (inst == null) return;
            inst.Members.Remove(p);
            p.Inst = null;
            p.X = p.ReturnX; p.Z = p.ReturnZ; p.DodgeLeft = 0;
            if (notify) Send(p, "{\"t\":\"dng\",\"k\":\"left\"}");
            if (inst.Members.Count > 0) { foreach (PlayerEntity m in inst.Members) SendDungeon(m, inst, "state"); return; }
            // vazia: a instância acaba (quem voltar começa do zero)
            foreach (EnemyEntity e in inst.Units) Remove(e);
            _instances.Remove(inst.Key);
            _slots[inst.Slot] = null;
            Log("[masmorra] " + inst.Def.Id + " fechada (" + inst.Key + ")");
        }

        void SendDungeon(PlayerEntity p, DungeonInstance inst, string kind)
        {
            StringBuilder sb = new StringBuilder(160);
            sb.Append("{\"t\":\"dng\",\"k\":\"").Append(kind).Append("\",\"id\":"); Json.WriteString(sb, inst.Def.Id);
            sb.Append(",\"x0\":").AppendFx(inst.X0).Append(",\"a\":").Append(inst.Run.AreaIndex).Append(",\"r\":").Append(inst.Run.RemainingInArea)
              .Append(",\"b\":").Append(inst.Run.BossAlive ? 1 : 0).Append(",\"rs\":").Append((int)Math.Ceiling(Math.Max(0, inst.Run.BossRespawnIn)))
              .Append(",\"loot\":\"").Append(inst.Loot).Append("\",\"pvp\":").Append(inst.Pvp ? "true" : "false").Append(",\"n\":").Append(inst.Members.Count).Append('}');
            Send(p, sb.ToString());
        }

        void KilledSpecial(PlayerEntity p, EnemyEntity e)
        {
            if (e.Owner != null)   // inimigo de missão
            {
                e.Owner.MissionEnemies.Remove(e);
                Remove(e);
                SendReward(p, p.State.GrantEnemyKill(e.Level, true, false));   // entrega da missão é automática (Core)
                return;
            }
            DungeonInstance inst = e.Inst;
            e.Respawn = float.MaxValue;   // na masmorra só volta quando o Boss reaparecer
            if (e.IsBoss)
            {
                if (!inst.Run.OnBossKilled()) return;
                if (inst.Loot == LootMode.Shared)
                    foreach (PlayerEntity m in inst.Members.ToArray()) SendReward(m, m.State.GrantBossKill(e.Level));   // cada um com o seu sorteio
                else SendReward(p, p.State.GrantBossKill(e.Level));   // competitivo: golpe final leva
                foreach (PlayerEntity m in inst.Members) SendDungeon(m, inst, "boss_down");
                return;
            }
            SendReward(p, p.State.GrantEnemyKill(e.Level, false, e.Demonic));
            if (inst.Loot == LootMode.Shared)   // compartilhado: o resto do grupo dentro da instância ganha o XP (sem ouro nem itens)
            {
                long xp = KillRewards.EnemyXp(e.Level);
                foreach (PlayerEntity m in inst.Members)
                    if (m != p && !m.Body.IsDead) SendReward(m, m.State.GrantXpAndGold(xp, 0));
            }
            bool opened = inst.Run.OnEnemyKilled();
            if (opened) WakeArea(inst);
            foreach (PlayerEntity m in inst.Members) SendDungeon(m, inst, opened ? (inst.Run.AllAreasCleared ? "boss_room" : "area") : "state");
        }

        // ------------------------------------------------------------ missões online
        void OnMission(PlayerEntity p, string op, string id)
        {
            MissionTracker t = p.State.Missions;
            if (op == "abandon") { t.Abandon(); ClearMission(p); p.MissionSent = -1; return; }
            if (op != "accept") return;
            MissionDefinition def = _missions.Find(m => m.Id == id);
            if (def == null) { DungeonErr(p, "mis_unknown"); return; }
            if (t.Active != null) { DungeonErr(p, "mis_busy"); return; }
            RegionDefinition reg = p.Inst == null ? Map.RegionAt(p.X, -p.Z) : null;
            // aceitar só com a NPC: dentro da vila do reino da missão
            if (reg == null || reg.Kind != RegionKind.Village || reg.Kingdom != def.Kingdom) { DungeonErr(p, "mis_npc"); return; }
            t.Accept(def);
            p.MissionCd = 0.5f;
            p.MissionSent = -1;
        }

        void ClearMission(PlayerEntity p)
        {
            foreach (EnemyEntity e in p.MissionEnemies) Remove(e);
            p.MissionEnemies.Clear();
        }

        void UpdateMission(PlayerEntity p, float dt)
        {
            MissionTracker t = p.State.Missions;
            int sig = t.Version * 1000 + t.RunId;
            if (sig != p.MissionSent)
            {
                p.MissionSent = sig;
                StringBuilder sb = new StringBuilder(96);
                sb.Append("{\"t\":\"mis\",\"id\":");
                if (t.Active == null) sb.Append("null"); else Json.WriteString(sb, t.Active.Id);
                sb.Append(",\"k\":").Append(t.Kills).Append('}');
                Send(p, sb.ToString());
            }
            if (t.Active == null) { if (p.MissionEnemies.Count > 0) ClearMission(p); return; }
            if (p.Inst != null) return;   // dentro da masmorra não nasce inimigo de missão
            p.MissionCd -= dt;
            if (p.MissionCd > 0) return;
            int need = t.SpawnsNeeded();
            if (need <= 0) return;
            RegionDefinition reg = Map.Region(t.Active.RegionId) ?? Map.Region("fields_valtena");
            WorldRect b = reg.Bounds;
            for (int i = 0; i < need; i++)
            {
                float x = 0, wz = 0;
                for (int k = 0; k < 40; k++)   // ponto livre da região, espalhado (longe da estrada central)
                {
                    x = b.MinX + 6f + (float)_frand.NextDouble() * (b.MaxX - b.MinX - 12f);
                    wz = b.MinZ + 6f + (float)_frand.NextDouble() * (b.MaxZ - b.MinZ - 12f);
                    if (Map.RegionAt(x, wz) == reg && Math.Abs(x) > 8f) break;
                }
                EnemyEntity e = new EnemyEntity { Id = _nextId++, Kind = t.Active.EnemyKind, KindIndex = _kinds.IndexOf(t.Active.EnemyKind),
                                                  Level = t.Active.EnemyLevel, HomeX = x, HomeZ = -wz, Owner = p };
                ResetEnemy(e);
                Enemies.Add(e);
                p.MissionEnemies.Add(e);
            }
            t.OnSpawned(need);
            p.MissionCd = 1.5f;
        }
    }
}
