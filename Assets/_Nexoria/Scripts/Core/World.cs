using System;
using System.Collections.Generic;

namespace Nexoria.Core
{
    public enum KingdomId { Human = 0, Elficardia = 1 }

    /// <summary>Ranks iniciais (seção 22). A e S chegam em updates; SS nos reinos futuros de Anjos e Demônios.</summary>
    public enum DungeonRank { E = 0, D = 1, C = 2, B = 3 }

    public enum RegionKind { Wild = 0, Village = 1, Secret = 2 }

    /// <summary>Retângulo no chão (x = leste, z = norte), em metros. Mínimo incluso, máximo excluso.</summary>
    public struct WorldRect
    {
        public readonly float MinX, MinZ, MaxX, MaxZ;

        public WorldRect(float minX, float minZ, float maxX, float maxZ)
        {
            if (maxX <= minX || maxZ <= minZ) throw new ArgumentException("Retângulo vazio.");
            MinX = minX; MinZ = minZ; MaxX = maxX; MaxZ = maxZ;
        }

        public bool Contains(float x, float z) { return x >= MinX && x < MaxX && z >= MinZ && z < MaxZ; }
        public bool Contains(WorldRect r) { return r.MinX >= MinX && r.MaxX <= MaxX && r.MinZ >= MinZ && r.MaxZ <= MaxZ; }
        public float CenterX { get { return (MinX + MaxX) * 0.5f; } }
        public float CenterZ { get { return (MinZ + MaxZ) * 0.5f; } }
        public float Width { get { return MaxX - MinX; } }
        public float Depth { get { return MaxZ - MinZ; } }
    }

    public sealed class KingdomDefinition
    {
        public readonly KingdomId Id;
        public readonly int MinLevel, MaxLevel;
        public readonly WorldRect Bounds;

        public KingdomDefinition(KingdomId id, int minLevel, int maxLevel, WorldRect bounds)
        {
            Id = id; MinLevel = minLevel; MaxLevel = maxLevel; Bounds = bounds;
        }
    }

    public sealed class RegionDefinition
    {
        public readonly string Id;
        public readonly KingdomId Kingdom;
        public readonly RegionKind Kind;
        public readonly int MinLevel, MaxLevel;
        public readonly WorldRect Bounds;

        public RegionDefinition(string id, KingdomId kingdom, RegionKind kind, int minLevel, int maxLevel, WorldRect bounds)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("id");
            Id = id; Kingdom = kingdom; Kind = kind; MinLevel = minLevel; MaxLevel = maxLevel; Bounds = bounds;
        }

        /// <summary>Vilas e áreas secretas ficam por cima das regiões abertas.</summary>
        public int Priority { get { return Kind == RegionKind.Wild ? 0 : 1; } }
    }

    public sealed class DungeonDefinition
    {
        public const int MinPlayers = 1;
        public const int MaxPlayers = 8;
        public const float BossRespawnSeconds = 180f;   // Boss normal de masmorra: 3 minutos

        public readonly string Id;
        public readonly string VillageId;
        public readonly DungeonRank Rank;
        public readonly string EnemyKind;
        public readonly int EnemyLevel;
        public readonly int BossLevel;
        /// <summary>Inimigos por área (10 a 20 cada, seção 22). O Boss fica na sala final.</summary>
        public readonly int[] EnemiesPerArea;
        public readonly float EntranceX, EntranceZ;

        public DungeonDefinition(string id, string villageId, DungeonRank rank, string enemyKind, int enemyLevel, int bossLevel,
            int[] enemiesPerArea, float entranceX, float entranceZ)
        {
            Id = id; VillageId = villageId; Rank = rank; EnemyKind = enemyKind; EnemyLevel = enemyLevel; BossLevel = bossLevel;
            EnemiesPerArea = enemiesPerArea; EntranceX = entranceX; EntranceZ = entranceZ;
        }

        public int TotalEnemies
        {
            get { int n = 0; foreach (int a in EnemiesPerArea) n += a; return n; }
        }
    }

    /// <summary>Grupo de inimigos comuns do mundo (compartilhados, respawn de 30 s).</summary>
    public sealed class SpawnGroup
    {
        public readonly string RegionId;
        public readonly string EnemyKind;
        public readonly int MinLevel, MaxLevel, Count;
        public readonly float CenterX, CenterZ, Radius;

        public SpawnGroup(string regionId, string enemyKind, int minLevel, int maxLevel, int count, float centerX, float centerZ, float radius)
        {
            RegionId = regionId; EnemyKind = enemyKind; MinLevel = minLevel; MaxLevel = maxLevel; Count = count;
            CenterX = centerX; CenterZ = centerZ; Radius = radius;
        }
    }

    public sealed class FieldBossDefinition
    {
        public readonly string Id;
        public readonly string RegionId;
        public readonly int Level;
        public readonly float X, Z;
        public readonly float RespawnSeconds;

        public FieldBossDefinition(string id, string regionId, int level, float x, float z, float respawnSeconds)
        {
            Id = id; RegionId = regionId; Level = level; X = x; Z = z; RespawnSeconds = respawnSeconds;
        }
    }

    /// <summary>Missões principais de Elficardia (seção 7): a entrada no reino é livre, as missões exigem nível.</summary>
    public sealed class ProgressionQuestDefinition
    {
        public readonly string Id;
        public readonly KingdomId Kingdom;
        public readonly int RequiredLevel;

        public ProgressionQuestDefinition(string id, KingdomId kingdom, int requiredLevel)
        {
            Id = id; Kingdom = kingdom; RequiredLevel = requiredLevel;
        }

        public bool CanStart(int playerLevel) { return playerLevel >= RequiredLevel; }
    }

    /// <summary>
    /// Mapa do mundo contínuo: reinos encostados um no outro (sem portal), regiões com nível recomendado,
    /// vilas (PvP desligado), masmorras (3 por vila), áreas secretas, grupos de inimigos e Bosses de campo.
    /// Posições e níveis são PLACEHOLDERS de level design (DECISIONS_PENDING).
    /// </summary>
    public sealed class WorldMap
    {
        public readonly List<KingdomDefinition> Kingdoms = new List<KingdomDefinition>();
        public readonly List<RegionDefinition> Regions = new List<RegionDefinition>();
        public readonly List<DungeonDefinition> Dungeons = new List<DungeonDefinition>();
        public readonly List<SpawnGroup> Spawns = new List<SpawnGroup>();
        public readonly List<FieldBossDefinition> FieldBosses = new List<FieldBossDefinition>();
        public readonly List<ProgressionQuestDefinition> ProgressionQuests = new List<ProgressionQuestDefinition>();

        public float SpawnX, SpawnZ;
        /// <summary>Área onde aparecem os inimigos das missões da primeira vila.</summary>
        public float MissionAreaX, MissionAreaZ, MissionAreaRadius;
        /// <summary>Distância para descobrir a entrada de uma masmorra.</summary>
        public float DungeonDiscoverRadius = 30f;

        public KingdomDefinition Kingdom(KingdomId id)
        {
            foreach (KingdomDefinition k in Kingdoms) if (k.Id == id) return k;
            throw new KeyNotFoundException("Reino: " + id);
        }

        public RegionDefinition Region(string id)
        {
            foreach (RegionDefinition r in Regions) if (r.Id == id) return r;
            throw new KeyNotFoundException("Região: " + id);
        }

        public DungeonDefinition Dungeon(string id)
        {
            foreach (DungeonDefinition d in Dungeons) if (d.Id == id) return d;
            throw new KeyNotFoundException("Masmorra: " + id);
        }

        public KingdomDefinition KingdomAt(float x, float z)
        {
            foreach (KingdomDefinition k in Kingdoms) if (k.Bounds.Contains(x, z)) return k;
            return null;
        }

        /// <summary>Região mais específica no ponto (vila/área secreta antes da região aberta). Null fora do mundo.</summary>
        public RegionDefinition RegionAt(float x, float z)
        {
            RegionDefinition best = null;
            foreach (RegionDefinition r in Regions)
            {
                if (!r.Bounds.Contains(x, z)) continue;
                if (best == null || r.Priority > best.Priority) best = r;
            }
            return best;
        }

        public List<DungeonDefinition> DungeonsOf(string villageId)
        {
            List<DungeonDefinition> list = new List<DungeonDefinition>();
            foreach (DungeonDefinition d in Dungeons) if (d.VillageId == villageId) list.Add(d);
            return list;
        }

        /// <summary>Confere as regras do prompt sobre os dados. Lista vazia = tudo certo.</summary>
        public List<string> Validate()
        {
            List<string> p = new List<string>();
            foreach (RegionDefinition r in Regions)
            {
                if (!Kingdom(r.Kingdom).Bounds.Contains(r.Bounds)) p.Add("região fora do reino: " + r.Id);
                if (r.Kind == RegionKind.Village && DungeonsOf(r.Id).Count != 3) p.Add("vila sem exatamente 3 masmorras: " + r.Id);
                if (r.MinLevel < 1 || r.MaxLevel > GameRules.MaxLevel || r.MinLevel > r.MaxLevel) p.Add("níveis inválidos: " + r.Id);
            }
            foreach (KingdomDefinition k in Kingdoms)
            {
                bool hasVillage = false;
                foreach (RegionDefinition r in Regions) if (r.Kingdom == k.Id && r.Kind == RegionKind.Village) hasVillage = true;
                if (!hasVillage) p.Add("reino sem vila: " + k.Id);
                string hole = FirstHole(k);
                if (hole != null) p.Add("buraco no reino " + k.Id + " em " + hole);
            }
            foreach (DungeonDefinition d in Dungeons)
            {
                if (d.EnemiesPerArea == null || d.EnemiesPerArea.Length == 0) p.Add("masmorra sem áreas: " + d.Id);
                else foreach (int n in d.EnemiesPerArea) if (n < 10 || n > 20) p.Add("área com " + n + " inimigos (10 a 20): " + d.Id);
                RegionDefinition at = RegionAt(d.EntranceX, d.EntranceZ);
                if (at == null || at.Kind == RegionKind.Village) p.Add("entrada de masmorra fora da área aberta: " + d.Id);
                else if (at.Kingdom != Region(d.VillageId).Kingdom) p.Add("entrada de masmorra em outro reino: " + d.Id);
            }
            foreach (SpawnGroup s in Spawns)
            {
                RegionDefinition r = Region(s.RegionId);
                if (r.Kind == RegionKind.Village) p.Add("inimigos dentro de vila: " + s.RegionId);
                if (!r.Bounds.Contains(new WorldRect(s.CenterX - s.Radius, s.CenterZ - s.Radius, s.CenterX + s.Radius, s.CenterZ + s.Radius)))
                    p.Add("grupo de inimigos saindo da região: " + s.RegionId + " " + s.EnemyKind);
            }
            RegionDefinition spawnRegion = RegionAt(SpawnX, SpawnZ);
            if (spawnRegion == null || spawnRegion.Kingdom != KingdomId.Human || spawnRegion.Kind != RegionKind.Village)
                p.Add("o jogador precisa nascer numa vila do Reino Humano");
            RegionDefinition missionRegion = RegionAt(MissionAreaX, MissionAreaZ);
            if (missionRegion == null || missionRegion.Kind == RegionKind.Village) p.Add("área de missões dentro de vila");
            return p;
        }

        /// <summary>Todo ponto do reino precisa estar numa região dele (sem buracos no mapa). Amostra a cada 5 m.</summary>
        private string FirstHole(KingdomDefinition k)
        {
            for (float x = k.Bounds.MinX + 0.5f; x < k.Bounds.MaxX; x += 5f)
                for (float z = k.Bounds.MinZ + 0.5f; z < k.Bounds.MaxZ; z += 5f)
                {
                    RegionDefinition r = RegionAt(x, z);
                    if (r == null || r.Kingdom != k.Id) return x + "," + z;
                }
            return null;
        }

        public static WorldMap CreateDefault()
        {
            WorldMap w = new WorldMap();
            w.Kingdoms.Add(new KingdomDefinition(KingdomId.Human, 1, 250, new WorldRect(-160, -160, 160, 160)));
            w.Kingdoms.Add(new KingdomDefinition(KingdomId.Elficardia, 250, 500, new WorldRect(-160, 160, 160, 400)));

            // Reino Humano (níveis 1 a 250; este é o primeiro trecho)
            w.Regions.Add(new RegionDefinition("village_valtena", KingdomId.Human, RegionKind.Village, 1, 10, new WorldRect(-25, -25, 25, 25)));
            w.Regions.Add(new RegionDefinition("fields_valtena", KingdomId.Human, RegionKind.Wild, 1, 10, new WorldRect(-160, -160, 160, 40)));
            w.Regions.Add(new RegionDefinition("ashen_woods", KingdomId.Human, RegionKind.Wild, 10, 25, new WorldRect(-160, 40, 0, 160)));
            w.Regions.Add(new RegionDefinition("old_quarry", KingdomId.Human, RegionKind.Wild, 25, 50, new WorldRect(0, 40, 160, 160)));
            w.Regions.Add(new RegionDefinition("hidden_grotto", KingdomId.Human, RegionKind.Secret, 18, 25, new WorldRect(125, -155, 155, -125)));

            // Elficardia (níveis 250 a 500), encostada no norte do Reino Humano
            w.Regions.Add(new RegionDefinition("lunaris_border", KingdomId.Elficardia, RegionKind.Wild, 250, 300, new WorldRect(-160, 160, 160, 280)));
            w.Regions.Add(new RegionDefinition("village_lunaris", KingdomId.Elficardia, RegionKind.Village, 300, 350, new WorldRect(-25, 295, 25, 345)));
            w.Regions.Add(new RegionDefinition("lunaris_woods", KingdomId.Elficardia, RegionKind.Wild, 300, 350, new WorldRect(-160, 280, 160, 400)));

            w.Dungeons.Add(new DungeonDefinition("dng_valtena_catacombs", "village_valtena", DungeonRank.E, "skeleton", 3, 6, new[] { 10, 12 }, -45, -5));
            w.Dungeons.Add(new DungeonDefinition("dng_valtena_mine", "village_valtena", DungeonRank.D, "ghoul", 12, 16, new[] { 12, 14, 16 }, 45, -5));
            w.Dungeons.Add(new DungeonDefinition("dng_valtena_crypt", "village_valtena", DungeonRank.C, "wraith", 28, 34, new[] { 14, 16, 18 }, 0, -45));
            w.Dungeons.Add(new DungeonDefinition("dng_lunaris_roots", "village_lunaris", DungeonRank.C, "thorn_beast", 260, 270, new[] { 14, 16, 18 }, -45, 320));
            w.Dungeons.Add(new DungeonDefinition("dng_lunaris_sanctum", "village_lunaris", DungeonRank.B, "sentinel", 300, 320, new[] { 16, 18, 20 }, 45, 320));
            w.Dungeons.Add(new DungeonDefinition("dng_lunaris_abyss", "village_lunaris", DungeonRank.B, "shade", 340, 360, new[] { 18, 20, 20 }, 0, 375));

            w.Spawns.Add(new SpawnGroup("fields_valtena", "bandit", 1, 3, 6, 40, -55, 16));
            w.Spawns.Add(new SpawnGroup("fields_valtena", "bandit", 2, 4, 5, -45, -85, 18));
            w.Spawns.Add(new SpawnGroup("fields_valtena", "wolf", 5, 8, 6, 70, -100, 22));
            w.Spawns.Add(new SpawnGroup("fields_valtena", "wolf", 7, 10, 5, -115, -20, 22));
            w.Spawns.Add(new SpawnGroup("ashen_woods", "wolf", 10, 15, 6, -80, 85, 28));
            w.Spawns.Add(new SpawnGroup("ashen_woods", "forest_spider", 15, 22, 6, -120, 130, 22));
            w.Spawns.Add(new SpawnGroup("old_quarry", "raider", 25, 35, 6, 60, 90, 25));
            w.Spawns.Add(new SpawnGroup("old_quarry", "brute", 35, 50, 5, 120, 130, 22));
            w.Spawns.Add(new SpawnGroup("hidden_grotto", "wraith", 18, 22, 3, 140, -140, 8));
            w.Spawns.Add(new SpawnGroup("lunaris_border", "thorn_beast", 250, 270, 6, -60, 215, 28));
            w.Spawns.Add(new SpawnGroup("lunaris_border", "thorn_beast", 260, 280, 6, 70, 235, 28));
            w.Spawns.Add(new SpawnGroup("lunaris_woods", "sentinel", 300, 330, 6, -95, 350, 28));
            w.Spawns.Add(new SpawnGroup("lunaris_woods", "sentinel", 320, 350, 5, 100, 365, 25));

            w.FieldBosses.Add(new FieldBossDefinition("boss.stone_guardian", "fields_valtena", 8, 0, -120, 180f));

            w.ProgressionQuests.Add(new ProgressionQuestDefinition("quest_elficardia_1", KingdomId.Elficardia, 250));
            w.ProgressionQuests.Add(new ProgressionQuestDefinition("quest_elficardia_2", KingdomId.Elficardia, 350));
            w.ProgressionQuests.Add(new ProgressionQuestDefinition("quest_elficardia_3", KingdomId.Elficardia, 425));

            w.SpawnX = 0f; w.SpawnZ = -8f;   // na praça, ao sul da fonte
            w.MissionAreaX = -70f; w.MissionAreaZ = -50f; w.MissionAreaRadius = 8f;
            return w;
        }
    }

    public sealed class RegionChange
    {
        public RegionDefinition Region;
        public KingdomDefinition Kingdom;
        public bool KingdomChanged;
        public bool FirstVisit;
    }

    /// <summary>Por jogador: região atual (para a mensagem na tela) e o que já foi descoberto (para o mapa).</summary>
    public sealed class ExplorationState
    {
        private readonly HashSet<string> _discovered = new HashSet<string>();

        public RegionDefinition CurrentRegion { get; private set; }
        public KingdomDefinition CurrentKingdom { get; private set; }
        public int Version { get; private set; }

        public bool IsDiscovered(string id) { return _discovered.Contains(id); }
        internal IEnumerable<string> DiscoveredIds { get { return _discovered; } }
        internal void RestoreDiscovered(string id) { if (!string.IsNullOrEmpty(id) && _discovered.Add(id)) Version++; }
        public int DiscoveredCount { get { return _discovered.Count; } }

        /// <summary>
        /// Chame com a posição do jogador. Devolve a troca de região (ou null) e preenche as masmorras descobertas agora.
        /// </summary>
        public RegionChange Update(WorldMap map, float x, float z, List<DungeonDefinition> newDungeons)
        {
            foreach (DungeonDefinition d in map.Dungeons)
            {
                if (_discovered.Contains(d.Id)) continue;
                float dx = d.EntranceX - x, dz = d.EntranceZ - z;
                if (dx * dx + dz * dz > map.DungeonDiscoverRadius * map.DungeonDiscoverRadius) continue;
                _discovered.Add(d.Id);
                Version++;
                if (newDungeons != null) newDungeons.Add(d);
            }

            RegionDefinition r = map.RegionAt(x, z);
            if (r == null || r == CurrentRegion) return null;

            RegionChange c = new RegionChange();
            c.Region = r;
            c.Kingdom = map.KingdomAt(x, z);
            c.KingdomChanged = CurrentKingdom == null || c.Kingdom.Id != CurrentKingdom.Id;
            c.FirstVisit = _discovered.Add(r.Id);
            CurrentRegion = r;
            CurrentKingdom = c.Kingdom;
            Version++;
            return c;
        }
    }

    /// <summary>PvP por zona (seção 27). Duelos e proteção de 15 min entram com o multiplayer (Fase 5).</summary>
    public static class PvpRules
    {
        public const float ProtectionSecondsAfterDefeat = 15f * 60f;

        /// <summary>Vilas: sem PvP. Áreas abertas: PvP livre. Masmorras: só se o grupo ligar.</summary>
        public static bool Allowed(RegionDefinition region, bool insideDungeon, bool dungeonPvpEnabled)
        {
            if (insideDungeon) return dungeonPvpEnabled;
            return region != null && region.Kind != RegionKind.Village;
        }
    }

    public enum DemonicBehavior { Attack = 0, Ignore = 1, Flee = 2 }

    /// <summary>Inimigos demoníacos (seção 19). Multiplicadores e chance de rubi são PLACEHOLDERS.</summary>
    public static class DemonicRules
    {
        public const int SpawnChanceBp = 1000;           // aproximadamente 1 em 10
        public const float HealthScale = 1.6f;
        public const float AttackScale = 1.4f;
        public const float DefenseScale = 1.4f;
        public const float StaminaScale = 1.3f;
        public const int RubyChanceBp = 2000;            // "poderão dropar rubis"

        public static bool RollDemonic(IRandomSource rng) { return rng.NextInt(10000) < SpawnChanceBp; }

        public static EnemyStats Apply(EnemyStats s)
        {
            s.Health *= HealthScale;
            s.Attack *= AttackScale;
            s.Defense *= DefenseScale;
            return s;
        }

        /// <summary>Não atacam a raça Demônio; fogem da raça Anjo.</summary>
        public static DemonicBehavior BehaviorToward(RaceId playerRace)
        {
            if (playerRace == RaceId.Demon) return DemonicBehavior.Ignore;
            if (playerRace == RaceId.Angel) return DemonicBehavior.Flee;
            return DemonicBehavior.Attack;
        }

        /// <summary>Bosses demoníacos: 1 a 5 rubis conforme a força (1 a cada 100 níveis).</summary>
        public static int BossRubies(int bossLevel) { return Math.Max(1, Math.Min(5, 1 + bossLevel / 100)); }
    }

    public enum DungeonLootMode { Shared = 0, Competitive = 1 }

    /// <summary>
    /// Uma execução de masmorra (seção 22): grupo de 1 a 8 formado antes de entrar; áreas com 10 a 20 inimigos
    /// que NÃO reaparecem sozinhos; a sala do Boss abre quando as áreas acabam. Depois da derrota, o Boss volta
    /// em 3 minutos e, quando volta, todos são mandados ao início e os inimigos reaparecem junto.
    /// </summary>
    public sealed class DungeonRun
    {
        public readonly DungeonDefinition Def;
        public readonly int GroupSize;
        public readonly DungeonLootMode LootMode;
        public readonly bool PvpEnabled;

        public int AreaIndex { get; private set; }
        public int RemainingInArea { get; private set; }
        public bool BossAlive { get; private set; }
        public float BossRespawnIn { get; private set; }
        public int ResetCount { get; private set; }
        public int Version { get; private set; }

        public static bool CanEnter(int groupSize)
        {
            return groupSize >= DungeonDefinition.MinPlayers && groupSize <= DungeonDefinition.MaxPlayers;
        }

        public DungeonRun(DungeonDefinition def, int groupSize, DungeonLootMode lootMode, bool pvpEnabled)
        {
            if (!CanEnter(groupSize)) throw new ArgumentOutOfRangeException("groupSize", "Masmorras aceitam de 1 a 8 jogadores.");
            Def = def; GroupSize = groupSize; LootMode = lootMode; PvpEnabled = pvpEnabled;
            ResetAll();
            ResetCount = 0;
        }

        public bool AllAreasCleared { get { return AreaIndex >= Def.EnemiesPerArea.Length; } }

        /// <summary>Conta um inimigo da área atual. Devolve true quando a área acabou de ser limpa (abre a próxima porta).</summary>
        public bool OnEnemyKilled()
        {
            if (AllAreasCleared || RemainingInArea <= 0) return false;
            RemainingInArea--;
            Version++;
            if (RemainingInArea > 0) return false;
            AreaIndex++;
            RemainingInArea = AllAreasCleared ? 0 : Def.EnemiesPerArea[AreaIndex];
            return true;
        }

        public bool OnBossKilled()
        {
            if (!BossAlive || !AllAreasCleared) return false;
            BossAlive = false;
            BossRespawnIn = DungeonDefinition.BossRespawnSeconds;
            Version++;
            return true;
        }

        /// <summary>Avança o relógio do Boss. Devolve true quando ele reaparece: mande todos ao início.</summary>
        public bool Tick(float dt)
        {
            if (BossAlive) return false;
            BossRespawnIn -= dt;
            if (BossRespawnIn > 0f) return false;
            ResetAll();
            return true;
        }

        private void ResetAll()
        {
            AreaIndex = 0;
            RemainingInArea = Def.EnemiesPerArea[0];
            BossAlive = true;
            BossRespawnIn = 0f;
            ResetCount++;
            Version++;
        }
    }
}
