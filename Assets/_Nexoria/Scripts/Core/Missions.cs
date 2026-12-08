using System;
using System.Collections.Generic;

namespace Nexoria.Core
{
    /// <summary>
    /// Missão de combate individual e repetível (seção 20): 3 a 5 inimigos ativos por ciclo;
    /// novos aparecem até completar a quantidade; ouro e XP entregues automaticamente.
    /// </summary>
    public sealed class MissionDefinition
    {
        public readonly string Id;
        public readonly string EnemyKind;
        public readonly int EnemyLevel;
        public readonly int KillsRequired;
        public readonly int ActiveAtOnce;
        public readonly long RewardGold;
        public readonly long RewardXp;

        /// <summary>Reino da missão: o NPC da vila desse reino oferece a missão.</summary>
        public KingdomId Kingdom = KingdomId.Human;
        /// <summary>Região onde os inimigos nascem espalhados (não num ponto só).</summary>
        public string RegionId = "fields_valtena";

        public MissionDefinition(string id, string enemyKind, int enemyLevel, int killsRequired, int activeAtOnce, long rewardGold, long rewardXp,
                                 KingdomId kingdom, string regionId)
            : this(id, enemyKind, enemyLevel, killsRequired, activeAtOnce, rewardGold, rewardXp)
        {
            Kingdom = kingdom; RegionId = regionId;
        }

        public MissionDefinition(string id, string enemyKind, int enemyLevel, int killsRequired, int activeAtOnce, long rewardGold, long rewardXp)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("id");
            if (activeAtOnce < 3 || activeAtOnce > 5) throw new ArgumentOutOfRangeException("activeAtOnce", "O prompt pede 3 a 5 inimigos ativos por ciclo.");
            if (killsRequired < 1) throw new ArgumentOutOfRangeException("killsRequired");
            if (enemyLevel < 1) throw new ArgumentOutOfRangeException("enemyLevel");
            Id = id; EnemyKind = enemyKind; EnemyLevel = enemyLevel; KillsRequired = killsRequired;
            ActiveAtOnce = activeAtOnce; RewardGold = rewardGold; RewardXp = rewardXp;
        }
    }

    public static class MissionCatalog
    {
        /// <summary>
        /// Missões de combate por reino (o prompt pede pelo menos duas por reino; aqui 7 no Humano e 4 em Elficardia).
        /// Recompensas PLACEHOLDER, ajustáveis. Inimigos nascem espalhados pela região indicada.
        /// </summary>
        public static List<MissionDefinition> CreateDefault()
        {
            KingdomId H = KingdomId.Human, E = KingdomId.Elficardia;
            return new List<MissionDefinition>
            {
                new MissionDefinition("mis_raiders", "raider", 2, 10, 5, 150, 400, H, "fields_valtena"),
                new MissionDefinition("mis_wolves", "wolf", 4, 8, 4, 200, 600, H, "fields_valtena"),
                new MissionDefinition("mis_bandits", "bandit", 7, 12, 5, 300, 1000, H, "fields_valtena"),
                new MissionDefinition("mis_spiders", "forest_spider", 14, 10, 4, 650, 2800, H, "ashen_woods"),
                new MissionDefinition("mis_wraiths", "wraith", 21, 8, 3, 950, 4800, H, "ashen_woods"),
                new MissionDefinition("mis_brutes", "brute", 28, 6, 3, 1400, 8500, H, "old_quarry"),
                new MissionDefinition("mis_skeletons", "skeleton", 38, 10, 4, 1900, 13000, H, "old_quarry"),
                new MissionDefinition("mis_thorns", "thorn_beast", 255, 8, 4, 20000, 150000, E, "lunaris_border"),
                new MissionDefinition("mis_shades", "shade", 280, 8, 3, 26000, 200000, E, "lunaris_border"),
                new MissionDefinition("mis_sentinels", "sentinel", 310, 10, 4, 34000, 280000, E, "lunaris_woods"),
                new MissionDefinition("mis_ghouls", "ghoul", 335, 12, 5, 40000, 330000, E, "lunaris_woods"),
            };
        }

        /// <summary>Compatibilidade com código antigo.</summary>
        public static List<MissionDefinition> CreatePrototype() { return CreateDefault(); }
    }

    public sealed class MissionTracker
    {
        private readonly Dictionary<string, int> _completed = new Dictionary<string, int>();

        public MissionDefinition Active { get; private set; }
        public int Kills { get; private set; }
        public int Alive { get; private set; }
        public int Version { get; private set; }
        /// <summary>Muda a cada aceite: o spawner usa para saber que é um ciclo novo.</summary>
        public int RunId { get; private set; }

        internal IEnumerable<KeyValuePair<string, int>> CompletedCounts { get { return _completed; } }
        /// <summary>Só para testes fora do assembly (o save usa RestoreCompleted).</summary>
        public void RestoreCompletedForTests(string missionId, int times) { RestoreCompleted(missionId, times); }
        internal void RestoreCompleted(string missionId, int times)
        {
            if (string.IsNullOrEmpty(missionId) || times <= 0) return;
            _completed[missionId] = times;
            Version++;
        }

        public int TimesCompleted(string missionId)
        {
            int n;
            return _completed.TryGetValue(missionId, out n) ? n : 0;
        }

        /// <summary>Uma missão por vez.</summary>
        public bool Accept(MissionDefinition def)
        {
            if (def == null || Active != null) return false;
            Active = def; Kills = 0; Alive = 0;
            RunId++;
            Version++;
            return true;
        }

        /// <summary>Abandona. Quem chama remove os inimigos da missão que ainda estiverem vivos.</summary>
        public void Abandon()
        {
            if (Active == null) return;
            Active = null; Kills = 0; Alive = 0;
            Version++;
        }

        /// <summary>
        /// Quantos inimigos devem aparecer agora. Em ciclos (seção 20): a próxima leva só aparece
        /// depois que a atual for derrotada, com até ActiveAtOnce inimigos e sem passar do que falta.
        /// </summary>
        public int SpawnsNeeded()
        {
            if (Active == null || Alive > 0) return 0;
            return Math.Max(0, Math.Min(Active.ActiveAtOnce, Active.KillsRequired - Kills));
        }

        public void OnSpawned(int count)
        {
            if (Active == null || count <= 0) return;
            Alive += count;
        }

        /// <summary>Conta um abate de inimigo da missão. Devolve a missão concluída (ou null).</summary>
        public MissionDefinition OnMissionEnemyKilled()
        {
            if (Active == null || Alive <= 0) return null;
            Alive--;
            Kills++;
            Version++;
            if (Kills < Active.KillsRequired) return null;

            MissionDefinition done = Active;
            int n;
            _completed.TryGetValue(done.Id, out n);
            _completed[done.Id] = n + 1;
            Active = null; Kills = 0; Alive = 0;
            return done;
        }
    }
}
