using System;

namespace Nexoria.Core
{
    public enum AttributeType
    {
        Strength = 0,     // dano físico
        Vitality = 1,     // vida
        Resistance = 2,   // defesa/mitigação
        Agility = 3,      // velocidade/esquiva
        Intelligence = 4, // poder mágico
        Spirit = 5,       // mana/resistência mágica
        Precision = 6     // ataques à distância
    }

    public sealed class AttributeSet
    {
        public const int Count = 7;
        private readonly int[] _values = new int[Count];

        public int Get(AttributeType type) { return _values[(int)type]; }
        internal void Add(AttributeType type, int amount) { _values[(int)type] += amount; }
        internal void Clear() { Array.Clear(_values, 0, Count); }

        public int Total
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < Count; i++) sum += _values[i];
                return sum;
            }
        }
    }

    public sealed class Wallet
    {
        public long Gold;
        public int Rubies;

        public bool TrySpendRubies(int amount)
        {
            if (amount < 0 || Rubies < amount) return false;
            Rubies -= amount;
            return true;
        }
    }

    public static class GameRules
    {
        public const int MaxLevel = 500;                 // expansível em updates
        public const int AttributePointsPerLevel = 5;
        public const int AttributeResetCostRubies = 100;
        public const int RaceChangeUnlockLevel = 50;
        public const int FirstRaceChangeCostRubies = 50;

        /// <summary>
        /// Custo da troca de raça. Só a PRIMEIRA troca (50 rubis) está definida pelo criador;
        /// as seguintes usam o mesmo valor até decisão (docs/DECISIONS_PENDING.md, item 3).
        /// </summary>
        public static int RaceChangeCost(int changesAlreadyDone)
        {
            return FirstRaceChangeCostRubies;
        }
    }

    public sealed class RacialEvolution
    {
        public const int MaxStage = 10;
        public const int SupremeUnlockStage = 5;
        public static readonly int[] StageCosts = { 5, 10, 15, 20, 25, 30, 35, 40, 45, 50 };

        public int Stage { get; private set; }
        public bool SupremeUnlocked { get { return Stage >= SupremeUnlockStage; } }
        public bool SuperEvolutionUnlocked { get { return Stage >= MaxStage; } }

        public int NextStageCost
        {
            get { return Stage >= MaxStage ? -1 : StageCosts[Stage]; }
        }

        /// <summary>Joias para chegar na etapa (1..10).</summary>
        public static int CostForStage(int stage) { return stage < 1 || stage > MaxStage ? 0 : StageCosts[stage - 1]; }

        public static int TotalCost()
        {
            int sum = 0;
            for (int i = 0; i < StageCosts.Length; i++) sum += StageCosts[i];
            return sum;
        }

        /// <summary>Evolui uma etapa gastando joias da raça. Sem requisito de nível.</summary>
        public bool TryEvolve(ref int gems)
        {
            int cost = NextStageCost;
            if (cost < 0 || gems < cost) return false;
            gems -= cost;
            Stage++;
            return true;
        }

        internal void Reset() { Stage = 0; }
        public void RestoreStageForTests(int stage) { RestoreStage(stage); }
        internal void RestoreStage(int stage) { Stage = Math.Max(0, Math.Min(MaxStage, stage)); }
    }

    public sealed class CharacterProfile
    {
        public RaceId Race { get; internal set; }
        public int Level { get; private set; }
        public long Xp { get; private set; }
        public int RaceChangesDone { get; internal set; }
        public readonly AttributeSet Attributes = new AttributeSet();
        public readonly RacialEvolution Evolution = new RacialEvolution();
        public readonly Wallet Wallet = new Wallet();

        public CharacterProfile(RaceId race)
        {
            Race = race;
            Level = 1;
        }

        /// <summary>Usado só ao carregar um save (SaveCodec), já validado.</summary>
        internal void RestoreProgress(int level, long xp)
        {
            Level = Math.Max(1, Math.Min(GameRules.MaxLevel, level));
            Xp = Level >= GameRules.MaxLevel ? 0 : Math.Max(0, Math.Min(XpCurve.ToNext(Level) - 1, xp));
        }

        public bool XpLocked { get { return Level >= GameRules.MaxLevel; } }

        /// <summary>Pontos totais ganhos: 5 por nível, contando o nível 1 (ver DECISIONS_PENDING, item 2).</summary>
        public int TotalAttributePoints { get { return GameRules.AttributePointsPerLevel * Level; } }
        public int UnspentPoints { get { return TotalAttributePoints - Attributes.Total; } }

        public bool TryAllocate(AttributeType type, int amount)
        {
            if (amount <= 0 || amount > UnspentPoints) return false;
            Attributes.Add(type, amount);
            return true;
        }

        public bool TryResetAttributes()
        {
            if (Attributes.Total == 0) return false;
            if (!Wallet.TrySpendRubies(GameRules.AttributeResetCostRubies)) return false;
            Attributes.Clear();
            return true;
        }

        /// <summary>
        /// Concede XP. No nível máximo o XP fica bloqueado (retorna 0). Ouro e itens não passam por aqui.
        /// xpToNext(level) = XP necessário para sair de 'level'. A curva real ainda é TBD.
        /// </summary>
        public long GainXp(long amount, Func<int, long> xpToNext)
        {
            if (amount <= 0 || XpLocked) return 0;
            long remaining = amount;
            while (remaining > 0 && !XpLocked)
            {
                long need = xpToNext(Level) - Xp;
                if (remaining >= need)
                {
                    remaining -= need;
                    Xp = 0;
                    Level++;
                }
                else
                {
                    Xp += remaining;
                    remaining = 0;
                }
            }
            if (XpLocked) { Xp = 0; return amount - remaining; }
            return amount;
        }
    }

    public enum RaceChangeResult
    {
        Ok = 0,
        LevelTooLow = 1,
        NotEnoughRubies = 2
    }

    public static class RaceChangeService
    {
        /// <summary>
        /// Troca de raça: libera no nível 50, usa as mesmas probabilidades do nascimento.
        /// Mantém nível, XP, atributos e progresso geral; zera a evolução racial da nova raça.
        /// Se o sorteio cair na mesma raça, a evolução é mantida (DECISIONS_PENDING, item 4).
        /// </summary>
        public static RaceChangeResult TryChange(CharacterProfile p, RaceCatalog catalog, IRandomSource rng)
        {
            if (p.Level < GameRules.RaceChangeUnlockLevel) return RaceChangeResult.LevelTooLow;
            int cost = GameRules.RaceChangeCost(p.RaceChangesDone);
            if (!p.Wallet.TrySpendRubies(cost)) return RaceChangeResult.NotEnoughRubies;

            RaceDefinition rolled = RaceRoller.Roll(catalog, rng);
            if (rolled.Id != p.Race)
            {
                p.Race = rolled.Id;
                p.Evolution.Reset();
            }
            p.RaceChangesDone++;
            return RaceChangeResult.Ok;
        }
    }
}
