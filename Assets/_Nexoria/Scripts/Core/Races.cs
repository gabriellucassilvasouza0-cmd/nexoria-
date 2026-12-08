using System;
using System.Collections.Generic;

namespace Nexoria.Core
{
    public enum RaceId
    {
        Human = 0,
        Elf = 1,
        Orc = 2,
        BeastHumanoid = 3,
        Vampire = 4,
        Angel = 5,
        Demon = 6,
        Dragon = 7
    }

    public enum RaceRarity
    {
        Common = 0,
        Rare = 1,
        Epic = 2,
        Legendary = 3
    }

    /// <summary>Dados de uma raça. BirthWeight é um PESO relativo (ver docs/DECISIONS_PENDING.md, item 1).</summary>
    public sealed class RaceDefinition
    {
        public readonly RaceId Id;
        public readonly RaceRarity Rarity;
        public readonly int BirthWeight;
        public readonly string GemItemId;

        public RaceDefinition(RaceId id, RaceRarity rarity, int birthWeight, string gemItemId)
        {
            if (birthWeight < 0) throw new ArgumentOutOfRangeException("birthWeight");
            if (string.IsNullOrEmpty(gemItemId)) throw new ArgumentException("gemItemId");
            Id = id;
            Rarity = rarity;
            BirthWeight = birthWeight;
            GemItemId = gemItemId;
        }
    }

    public sealed class RaceCatalog
    {
        private readonly Dictionary<RaceId, RaceDefinition> _byId = new Dictionary<RaceId, RaceDefinition>();
        private readonly List<RaceDefinition> _ordered = new List<RaceDefinition>();
        private readonly int _totalWeight;

        public RaceCatalog(IEnumerable<RaceDefinition> races)
        {
            if (races == null) throw new ArgumentNullException("races");
            int total = 0;
            foreach (RaceDefinition r in races)
            {
                if (_byId.ContainsKey(r.Id)) throw new ArgumentException("Raça duplicada: " + r.Id);
                _byId.Add(r.Id, r);
                _ordered.Add(r);
                total += r.BirthWeight;
            }
            if (_ordered.Count == 0 || total <= 0) throw new ArgumentException("Catálogo vazio ou com peso total 0.");
            _totalWeight = total;
        }

        public IList<RaceDefinition> Races { get { return _ordered.AsReadOnly(); } }
        public int TotalWeight { get { return _totalWeight; } }

        public RaceDefinition Get(RaceId id)
        {
            RaceDefinition r;
            if (!_byId.TryGetValue(id, out r)) throw new KeyNotFoundException("Raça não cadastrada: " + id);
            return r;
        }

        /// <summary>Chance efetiva (0..1) = peso / soma dos pesos.</summary>
        public double EffectiveChance(RaceId id)
        {
            return (double)Get(id).BirthWeight / _totalWeight;
        }

        /// <summary>Valores definidos pelo criador em 02/12/2026 (soma 103, tratados como pesos).</summary>
        public static RaceCatalog CreateDefault()
        {
            return new RaceCatalog(new[]
            {
                new RaceDefinition(RaceId.Human,         RaceRarity.Common,    50, "gem_human"),
                new RaceDefinition(RaceId.Elf,           RaceRarity.Rare,      15, "gem_elf"),
                new RaceDefinition(RaceId.Orc,           RaceRarity.Rare,      15, "gem_orc"),
                new RaceDefinition(RaceId.BeastHumanoid, RaceRarity.Rare,       8, "gem_beast"),
                new RaceDefinition(RaceId.Vampire,       RaceRarity.Epic,       3, "gem_vampire"),
                new RaceDefinition(RaceId.Angel,         RaceRarity.Legendary,  2, "gem_angel"),
                new RaceDefinition(RaceId.Demon,         RaceRarity.Legendary,  2, "gem_demon"),
                new RaceDefinition(RaceId.Dragon,        RaceRarity.Epic,       8, "gem_dragon")
            });
        }
    }

    public interface IRandomSource
    {
        /// <summary>Inteiro em [0, maxExclusive).</summary>
        int NextInt(int maxExclusive);
    }

    /// <summary>Fonte determinística para testes e modo offline. No servidor online usar RNG criptográfico.</summary>
    public sealed class SeededRandomSource : IRandomSource
    {
        private readonly Random _rng;
        public SeededRandomSource(int seed) { _rng = new Random(seed); }
        public int NextInt(int maxExclusive) { return _rng.Next(maxExclusive); }
    }

    public static class RaceRoller
    {
        public static RaceDefinition Roll(RaceCatalog catalog, IRandomSource rng)
        {
            int pick = rng.NextInt(catalog.TotalWeight);
            int acc = 0;
            foreach (RaceDefinition r in catalog.Races)
            {
                acc += r.BirthWeight;
                if (pick < acc) return r;
            }
            throw new InvalidOperationException("Sorteio fora do intervalo.");
        }
    }
}
