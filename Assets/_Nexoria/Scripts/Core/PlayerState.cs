using System.Collections.Generic;

namespace Nexoria.Core
{
    public enum EvolveResult { Ok = 0, MaxStage = 1, NotEnoughGems = 2 }
    public enum UseItemResult { Empty = 0, NotUsable = 1, Equipped = 2, PotionApplied = 3, PotionWeakerThanActive = 4, StyleLearned = 5, StyleAlreadyKnown = 6 }

    /// <summary>O que um abate/missão rendeu (a UI mostra; o que não coube no inventário vai em Lost).</summary>
    public sealed class RewardReport
    {
        public long Xp;
        public long Gold;
        public int Rubies;
        public int LevelsGained;
        public readonly List<ItemDrop> Received = new List<ItemDrop>();
        public readonly List<ItemDrop> Lost = new List<ItemDrop>();
        public MissionDefinition MissionCompleted;
    }

    /// <summary>
    /// Estado completo do personagem (raça, nível, atributos, evolução, inventário, baú, equipamento, poções, missões).
    /// Sem Unity: o mesmo código servirá ao modo offline e ao servidor (que será a autoridade online, Fase 5).
    /// StatsVersion muda sempre que algo pode alterar os atributos derivados.
    /// </summary>
    public sealed class PlayerState
    {
        /// <summary>Corpo feminino (só aparência; não muda atributos).</summary>
        public bool Female;
        /// <summary>Contadores para rankings e conquistas.</summary>
        public readonly PlayerCounters Counters = new PlayerCounters();
        /// <summary>Estilo de luta ativo (usado sem arma) e estilos aprendidos. Boxe é o inicial.</summary>
        public string Style = FightingStyles.Default;
        public readonly List<string> LearnedStyles = new List<string> { FightingStyles.Default };
        public int StyleVersion { get; private set; }
        public bool KnowsStyle(string id) { return LearnedStyles.Contains(id); }

        /// <summary>Aprender com mestre (quem chama confere o lugar: vila do reino do mestre).</summary>
        public StyleResult LearnFromMaster(string id)
        {
            FightingStyle s = FightingStyles.Get(id);
            if (s == null) return StyleResult.Unknown;
            if (KnowsStyle(id)) return StyleResult.AlreadyKnown;
            if (s.Learn == LearnMethod.Scroll) return StyleResult.NeedScroll;
            if (Profile.Level < s.MinLevel) return StyleResult.LevelTooLow;
            if (Profile.Wallet.Gold < s.Gold) return StyleResult.NotEnoughGold;
            Profile.Wallet.Gold -= s.Gold;
            LearnedStyles.Add(id); StyleVersion++;
            return StyleResult.Ok;
        }

        public StyleResult SetStyle(string id)
        {
            if (FightingStyles.Get(id) == null) return StyleResult.Unknown;
            if (!KnowsStyle(id)) return StyleResult.NotLearned;
            Style = id; StyleVersion++; StatsVersion++;
            return StyleResult.Ok;
        }

        /// <summary>Só para restaurar o save (valida ids).</summary>
        internal void RestoreStyles(IEnumerable<string> learned, string active)
        {
            LearnedStyles.Clear(); LearnedStyles.Add(FightingStyles.Default);
            foreach (string id in learned) if (FightingStyles.Get(id) != null && !LearnedStyles.Contains(id)) LearnedStyles.Add(id);
            Style = active != null && LearnedStyles.Contains(active) ? active : FightingStyles.Default;
            StyleVersion++;
        }
        internal void AddStyleRaw(string id) { if (FightingStyles.Get(id) != null && !LearnedStyles.Contains(id)) { LearnedStyles.Add(id); StyleVersion++; } }

        public readonly RaceCatalog Races;
        public readonly ItemCatalog Items;
        public readonly LootConfig Loot;
        public readonly IRandomSource Rng;

        public readonly CharacterProfile Profile;
        public readonly Inventory Inventory;
        public readonly Inventory Chest;
        public readonly Equipment Equipment = new Equipment();
        public readonly BuffSet Buffs = new BuffSet();
        public readonly MissionTracker Missions = new MissionTracker();
        public readonly ExplorationState Exploration = new ExplorationState();

        public int StatsVersion { get; private set; }

        public PlayerState(CharacterProfile profile, RaceCatalog races, ItemCatalog items, IRandomSource rng, LootConfig loot = null)
        {
            Profile = profile; Races = races; Items = items; Rng = rng;
            Loot = loot ?? new LootConfig();
            Inventory = new Inventory(items, Inventory.PlayerCapacity);
            Chest = new Inventory(items, Inventory.ChestCapacity);
        }

        /// <summary>Nascimento: raça aleatória pelas probabilidades do criador, sem escolha manual.</summary>
        public static PlayerState CreateNew(RaceCatalog races, ItemCatalog items, IRandomSource rng)
        {
            RaceDefinition race = RaceRoller.Roll(races, rng);
            PlayerState s = new PlayerState(new CharacterProfile(race.Id), races, items, rng);
            s.GiveStarterKit();
            return s;
        }

        /// <summary>Kit do protótipo para testar armas e equipamentos (DECISIONS_PENDING).</summary>
        public void GiveStarterKit()
        {
            Equipment.ForceEquip(new ItemStack(ItemIds.IronSword, 1), Items);
            Inventory.Add(ItemIds.LeatherArmor, 1);
            Inventory.Add(ItemIds.TravelerCloak, 1);
            Inventory.Add(ItemIds.HuntingBow, 1);
            Inventory.Add(ItemIds.OakStaff, 1);
            Inventory.Add(ItemIds.Potion(PotionEffect.Strength, PotionSize.Small), 2);
            StatsVersion++;
        }

        public RaceDefinition Race { get { return Races.Get(Profile.Race); } }
        public int OwnGemCount { get { return Inventory.CountOf(Race.GemItemId); } }

        public DerivedStats ComputeStats() { return StatCalculator.Compute(Profile, Equipment, Items, Buffs); }

        public ItemDefinition EquippedWeapon
        {
            get
            {
                ItemStack s = Equipment.Get(EquipSlot.Weapon);
                return s == null ? null : Items.Get(s.ItemId);
            }
        }

        public WeaponProfile CurrentWeaponProfile
        {
            get
            {
                ItemDefinition w = EquippedWeapon;
                if (w != null) return WeaponProfile.For(w.Weapon);
                FightingStyle st = FightingStyles.Get(Style);   // sem arma: o estilo de luta decide o golpe
                return st != null ? st.Profile : WeaponProfile.Unarmed;
            }
        }

        // ---------- Atributos ----------
        public bool TryAllocate(AttributeType type, int amount)
        {
            if (!Profile.TryAllocate(type, amount)) return false;
            StatsVersion++;
            return true;
        }

        public bool TryResetAttributes()
        {
            if (!Profile.TryResetAttributes()) return false;
            StatsVersion++;
            return true;
        }

        // ---------- Raça ----------
        /// <summary>Evolui uma etapa gastando as joias da raça atual que estão no inventário.</summary>
        public EvolveResult TryEvolve()
        {
            int cost = Profile.Evolution.NextStageCost;
            if (cost < 0) return EvolveResult.MaxStage;
            int gems = OwnGemCount;
            if (gems < cost) return EvolveResult.NotEnoughGems;
            int before = gems;
            Profile.Evolution.TryEvolve(ref gems);
            Inventory.TryRemove(Race.GemItemId, before - gems);
            StatsVersion++;
            return EvolveResult.Ok;
        }

        public RaceChangeResult TryChangeRace()
        {
            RaceChangeResult r = RaceChangeService.TryChange(Profile, Races, Rng);
            if (r == RaceChangeResult.Ok) StatsVersion++;
            return r;
        }

        // ---------- Itens ----------
        public UseItemResult UseItem(int slot)
        {
            ItemStack s = Inventory.Get(slot);
            if (s == null) return UseItemResult.Empty;
            ItemDefinition d = Items.Get(s.ItemId);

            if (d.IsEquipment)
            {
                Equipment.EquipFrom(Inventory, slot, Items);
                StatsVersion++;
                return UseItemResult.Equipped;
            }
            FightingStyle scroll = FightingStyles.ByScroll(d.Id);
            if (scroll != null)   // pergaminho de estilo (drop de Boss): ensina e é consumido
            {
                if (KnowsStyle(scroll.Id)) return UseItemResult.StyleAlreadyKnown;
                Inventory.RemoveAt(slot, 1);
                LearnedStyles.Add(scroll.Id); StyleVersion++;
                return UseItemResult.StyleLearned;
            }
            if (d.Kind == ItemKind.Potion)
            {
                BuffApplyResult b = Buffs.Apply(d.PotionEffect, PotionRules.Magnitude(d.PotionSize), PotionRules.DurationSeconds(d.PotionSize));
                if (b == BuffApplyResult.WeakerThanActive) return UseItemResult.PotionWeakerThanActive;
                Inventory.RemoveAt(slot, 1);
                StatsVersion++;
                return UseItemResult.PotionApplied;
            }
            return UseItemResult.NotUsable;
        }

        public EquipResult Unequip(EquipSlot slot)
        {
            EquipResult r = Equipment.Unequip(slot, Inventory);
            if (r == EquipResult.Ok) StatsVersion++;
            return r;
        }

        public UpgradeResult UpgradeInInventory(int slot)
        {
            ItemStack s = Inventory.Get(slot);
            if (s == null) return UpgradeResult.NotEquipment;
            UpgradeResult r = UpgradeRules.TryUpgrade(s, Items, Profile.Wallet, Inventory);
            if (r == UpgradeResult.Ok) Inventory.MarkChanged();
            return r;
        }

        public UpgradeResult UpgradeEquipped(EquipSlot slot)
        {
            ItemStack s = Equipment.Get(slot);
            if (s == null) return UpgradeResult.NotEquipment;
            UpgradeResult r = UpgradeRules.TryUpgrade(s, Items, Profile.Wallet, Inventory);
            if (r == UpgradeResult.Ok) { Equipment.Touch(); StatsVersion++; }
            return r;
        }

        /// <summary>Avança as poções ativas. Devolve true quando alguma acabou.</summary>
        public bool TickBuffs(float dt)
        {
            if (!Buffs.Tick(dt)) return false;
            StatsVersion++;
            return true;
        }

        // ---------- Recompensas ----------
        /// <summary>Inimigo comum: só quem deu o golpe final chama isto (seção 21).</summary>
        public RewardReport GrantEnemyKill(int enemyLevel, bool missionEnemy)
        {
            return GrantEnemyKill(enemyLevel, missionEnemy, false);
        }

        public RewardReport GrantEnemyKill(int enemyLevel, bool missionEnemy, bool demonic)
        {
            Counters.EnemyKills++;
            RewardReport rep = Apply(LootRules.ForEnemy(enemyLevel, demonic, Profile.Race, Rng, Items, Races, Loot));
            if (missionEnemy)
            {
                MissionDefinition done = Missions.OnMissionEnemyKilled();
                if (done != null)
                {
                    rep.MissionCompleted = done;
                    AddXpAndGold(rep, done.RewardXp, done.RewardGold);   // entrega automática
                }
            }
            return rep;
        }

        /// <summary>XP/ouro de outras fontes (masmorras, torneios e eventos, nas próximas fases).</summary>
        public RewardReport GrantXpAndGold(long xp, long gold)
        {
            RewardReport rep = new RewardReport();
            AddXpAndGold(rep, xp, gold);
            return rep;
        }

        public RewardReport GrantBossKill(int bossLevel)
        {
            return GrantBossKill(bossLevel, false);
        }

        public RewardReport GrantBossKill(int bossLevel, bool demonic)
        {
            Counters.BossKills++;
            return Apply(LootRules.ForBoss(bossLevel, demonic, Profile.Race, Rng, Items, Races, Loot));
        }

        private RewardReport Apply(LootResult loot)
        {
            RewardReport rep = new RewardReport();
            AddXpAndGold(rep, loot.Xp, loot.Gold);
            if (loot.Rubies > 0)
            {
                Profile.Wallet.Rubies += loot.Rubies;
                rep.Rubies += loot.Rubies;
            }
            foreach (ItemDrop d in loot.Items)
            {
                int added = Inventory.Add(d.ItemId, d.Quantity);
                if (added > 0) rep.Received.Add(new ItemDrop(d.ItemId, added));
                if (added < d.Quantity) rep.Lost.Add(new ItemDrop(d.ItemId, d.Quantity - added));
            }
            return rep;
        }

        /// <summary>No nível 500 o XP fica bloqueado, mas o ouro continua (seção 12).</summary>
        private void AddXpAndGold(RewardReport rep, long xp, long gold)
        {
            int before = Profile.Level;
            rep.Xp += Profile.GainXp(xp, XpCurve.ToNext);
            Profile.Wallet.Gold += gold;
            rep.Gold += gold;
            int gained = Profile.Level - before;
            if (gained > 0)
            {
                rep.LevelsGained += gained;
                StatsVersion++;
            }
        }
    }
}
