using System.Collections.Generic;

namespace Nexoria.Core
{
    public struct ItemDrop
    {
        public string ItemId;
        public int Quantity;
        public ItemDrop(string id, int qty) { ItemId = id; Quantity = qty; }
    }

    public sealed class LootResult
    {
        public long Xp;
        public long Gold;
        public int Rubies;
        public readonly List<ItemDrop> Items = new List<ItemDrop>();
    }

    /// <summary>
    /// Chances em pontos-base (10000 = 100%).
    /// Definidas pelo prompt: baú de Boss com 1 rubi, 30% de poção, 1% de arma lendária.
    /// O resto é PLACEHOLDER (DECISIONS_PENDING).
    /// </summary>
    public sealed class LootConfig
    {
        public int EnemyMaterialBp = 4000;
        public int EnemyGemBp = 500;
        public int GemOwnRaceBp = 5000;          // metade das joias é da raça de quem deu o golpe final
        public int EnemyEquipmentBp = 300;
        public int EnemySmallPotionBp = 500;

        public int BossChestRubies = 1;          // prompt: "1 rubi no baú"
        public int BossPotionBp = 3000;          // prompt: 30%
        public int BossLegendaryBp = 100;        // prompt: 1%
        public int BossRareGearBp = 1000;        // prompt: "poderão dropar" (chance não definida)
        public int BossGemBp = 2500;
        /// <summary>Pergaminho de estilo (Demoníaco ou Angelical) em Boss: 2%.</summary>
        public int BossStyleScrollBp = 200;
        public int[] BossPotionSizeWeights = { 40, 30, 20, 10 };   // pequena, média, grande, extragrande
    }

    public static class LootRules
    {
        private static bool Roll(IRandomSource rng, int basisPoints) { return rng.NextInt(10000) < basisPoints; }

        private static T Pick<T>(IList<T> list, IRandomSource rng) { return list[rng.NextInt(list.Count)]; }

        private static string RollGem(RaceId killerRace, IRandomSource rng, RaceCatalog races, LootConfig c)
        {
            if (Roll(rng, c.GemOwnRaceBp)) return races.Get(killerRace).GemItemId;
            return Pick(races.Races, rng).GemItemId;
        }

        private static PotionEffect RandomEffect(IRandomSource rng) { return (PotionEffect)rng.NextInt(3); }

        public static LootResult ForEnemy(int level, RaceId killerRace, IRandomSource rng, ItemCatalog items, RaceCatalog races, LootConfig c)
        {
            return ForEnemy(level, false, killerRace, rng, items, races, c);
        }

        /// <summary>Inimigo demoníaco: chance de rubi (seção 19).</summary>
        public static LootResult ForEnemy(int level, bool demonic, RaceId killerRace, IRandomSource rng, ItemCatalog items, RaceCatalog races, LootConfig c)
        {
            LootResult r = new LootResult();
            r.Xp = KillRewards.EnemyXp(level);
            r.Gold = KillRewards.EnemyGold(level);
            if (demonic && Roll(rng, DemonicRules.RubyChanceBp)) r.Rubies = 1;

            if (Roll(rng, c.EnemyMaterialBp))
                r.Items.Add(new ItemDrop(rng.NextInt(2) == 0 ? ItemIds.IronOre : ItemIds.BeastHide, 1 + rng.NextInt(2)));
            if (Roll(rng, c.EnemyGemBp))
                r.Items.Add(new ItemDrop(RollGem(killerRace, rng, races, c), 1));
            if (Roll(rng, c.EnemySmallPotionBp))
                r.Items.Add(new ItemDrop(ItemIds.Potion(RandomEffect(rng), PotionSize.Small), 1));
            if (Roll(rng, c.EnemyEquipmentBp))
            {
                List<ItemDefinition> pool = items.Find(ItemKind.Weapon, ItemRarity.Common);
                pool.AddRange(items.Find(ItemKind.Armor, ItemRarity.Common));
                pool.AddRange(items.Find(ItemKind.Cloak, ItemRarity.Common));
                if (pool.Count > 0) r.Items.Add(new ItemDrop(Pick(pool, rng).Id, 1));
            }
            return r;
        }

        /// <summary>Ouro + XP + baú (seção 26). Todos os participantes qualificados recebem o mesmo (multiplayer: Fase 5).</summary>
        public static LootResult ForBoss(int level, RaceId killerRace, IRandomSource rng, ItemCatalog items, RaceCatalog races, LootConfig c)
        {
            return ForBoss(level, false, killerRace, rng, items, races, c);
        }

        /// <summary>Boss demoníaco: além do rubi do baú, 1 a 5 rubis conforme a força.</summary>
        public static LootResult ForBoss(int level, bool demonic, RaceId killerRace, IRandomSource rng, ItemCatalog items, RaceCatalog races, LootConfig c)
        {
            LootResult r = new LootResult();
            r.Xp = KillRewards.BossXp(level);
            r.Gold = KillRewards.BossGold(level);
            r.Rubies = c.BossChestRubies + (demonic ? DemonicRules.BossRubies(level) : 0);

            if (Roll(rng, c.BossPotionBp))
            {
                int total = 0;
                for (int i = 0; i < c.BossPotionSizeWeights.Length; i++) total += c.BossPotionSizeWeights[i];
                int pick = rng.NextInt(total), acc = 0, size = 0;
                for (int i = 0; i < c.BossPotionSizeWeights.Length; i++)
                {
                    acc += c.BossPotionSizeWeights[i];
                    if (pick < acc) { size = i; break; }
                }
                r.Items.Add(new ItemDrop(ItemIds.Potion(RandomEffect(rng), (PotionSize)size), 1));
            }
            if (Roll(rng, c.BossLegendaryBp)) r.Items.Add(new ItemDrop(Pick(ItemIds.LegendaryWeapons, rng), 1));
            if (Roll(rng, c.BossRareGearBp)) r.Items.Add(new ItemDrop(Pick(ItemIds.BossRareGear, rng), 1));
            if (Roll(rng, c.BossGemBp)) r.Items.Add(new ItemDrop(RollGem(killerRace, rng, races, c), 1 + rng.NextInt(2)));
            r.Items.Add(new ItemDrop(ItemIds.MagicCrystal, 1 + rng.NextInt(3)));
            if (Roll(rng, c.BossStyleScrollBp)) r.Items.Add(new ItemDrop(rng.NextInt(2) == 0 ? FightingStyles.ScrollDemonic : FightingStyles.ScrollAngelic, 1));
            return r;
        }
    }
}
