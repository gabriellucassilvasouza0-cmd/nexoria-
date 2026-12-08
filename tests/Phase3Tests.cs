using System;
using System.Collections.Generic;
using System.IO;
using Nexoria.Core;

/// <summary>Testes da Fase 3: itens, inventário, equipamento, aprimoramento, atributos, raças, poções, XP, loot, missões e localização.</summary>
public static class Phase3Tests
{
    static Action<bool, string> check;

    static bool Near(double a, double b, double tol) { return Math.Abs(a - b) <= tol; }

    public static void Run(Action<bool, string> c, string ptBrPath)
    {
        check = c;
        RaceCatalog races = RaceCatalog.CreateDefault();
        ItemCatalog items = ItemCatalog.CreateDefault(races);

        Catalog(items, races);
        InventoryRules(items);
        EquipmentAndUpgrade(items);
        RaceStrength();
        Stats(items, races);
        Buffs();
        Xp();
        Loot(items, races);
        Missions();
        AcceptanceFlow(items, races);
        Localization(items, races, ptBrPath);
    }

    static void Catalog(ItemCatalog items, RaceCatalog races)
    {
        float bestCommon = 0f;
        foreach (ItemDefinition d in items.All)
            if (d.Kind == ItemKind.Weapon && d.Rarity != ItemRarity.Legendary) bestCommon = Math.Max(bestCommon, d.Attack + d.Magic);
        bool legendaryOk = ItemIds.LegendaryWeapons.Length == 4;
        foreach (string id in ItemIds.LegendaryWeapons)
        {
            ItemDefinition d = items.Get(id);
            legendaryOk &= d.Rarity == ItemRarity.Legendary && d.Kind == ItemKind.Weapon && d.Attack > bestCommon;
        }
        check(legendaryOk, "4 lendárias do prompt, com dano maior que qualquer arma não lendária");

        string[] forbidden = { "Spear", "Lance", "Crossbow", "Shield" };
        bool noForbidden = true;
        foreach (string name in Enum.GetNames(typeof(WeaponType)))
            foreach (string f in forbidden) if (name == f) noForbidden = false;
        check(noForbidden, "sem lanças, bestas ou escudos");
        check(Enum.GetNames(typeof(ItemRarity)).Length == 6, "6 raridades de item (Comum..Mítica)");

        bool gems = true;
        foreach (RaceDefinition r in races.Races)
        {
            ItemDefinition g = items.Get(r.GemItemId);
            gems &= g.Kind == ItemKind.RaceGem && g.GemRace == r.Id && g.Stackable && g.Tradeable;
        }
        check(gems, "cada raça tem a própria joia, empilhável e negociável");

        int potions = 0;
        foreach (ItemDefinition d in items.All) if (d.Kind == ItemKind.Potion) potions++;
        check(potions == 12, "poções: 3 efeitos × 4 tamanhos");
    }

    static void InventoryRules(ItemCatalog items)
    {
        Inventory inv = new Inventory(items, Inventory.PlayerCapacity);
        check(inv.Capacity == 100 && inv.FreeSlots == 100, "inventário com 100 slots");

        check(inv.Add(ItemIds.IronOre, 150) == 150 && inv.FreeSlots == 99 && inv.CountOf(ItemIds.IronOre) == 150, "itens idênticos empilham num slot");
        check(inv.Add(ItemIds.IronSword, 2) == 2 && inv.FreeSlots == 97, "equipamentos não empilham");

        Inventory full = new Inventory(items, Inventory.PlayerCapacity);
        check(full.Add(ItemIds.IronSword, 100) == 100 && full.FreeSlots == 0, "100 espadas ocupam 100 slots");
        check(full.Add(ItemIds.IronSword, 1) == 0 && !full.TryAddAll(ItemIds.IronOre, 1), "inventário cheio recusa");

        Inventory part = new Inventory(items, Inventory.PlayerCapacity);
        part.Add(ItemIds.IronSword, 99);
        string pot = ItemIds.Potion(PotionEffect.Speed, PotionSize.Small);
        check(part.Add(pot, 150) == 99 && part.CountOf(pot) == 99, "adição parcial: cabe só uma pilha de 99");
        check(!part.TryAddAll(pot, 1), "TryAddAll é tudo ou nada");

        check(!inv.TryRemove(ItemIds.IronOre, 151) && inv.CountOf(ItemIds.IronOre) == 150, "remover mais do que tem não mexe em nada");
        check(inv.TryRemove(ItemIds.IronOre, 50) && inv.CountOf(ItemIds.IronOre) == 100, "remover por id");

        Inventory s = new Inventory(items, Inventory.PlayerCapacity);
        s.PlaceAt(5, new ItemStack(ItemIds.IronOre, 10));
        s.PlaceAt(9, new ItemStack(ItemIds.IronOre, 20));
        s.PlaceAt(40, new ItemStack(ItemIds.LeatherArmor, 1));
        s.PlaceAt(70, new ItemStack(ItemIds.SuperFireSword, 1));
        s.PlaceAt(71, new ItemStack(ItemIds.IronSword, 1, 3));
        s.Sort();
        check(s.Get(0).ItemId == ItemIds.SuperFireSword && s.Get(1).ItemId == ItemIds.IronSword && s.Get(2).ItemId == ItemIds.LeatherArmor,
            "organizar: armas antes de armaduras, raridade maior primeiro");
        check(s.Get(3).ItemId == ItemIds.IronOre && s.Get(3).Quantity == 30 && s.Get(4) == null, "organizar junta pilhas");
        check(s.Get(1).Upgrade == 3, "organizar preserva o aprimoramento");

        Inventory w = new Inventory(items, 10);
        w.PlaceAt(0, new ItemStack(ItemIds.IronOre, 5));
        w.PlaceAt(1, new ItemStack(ItemIds.IronOre, 7));
        w.Swap(0, 1);
        check(w.Get(0) == null && w.Get(1).Quantity == 12, "arrastar item igual junta as pilhas");
        check(w.Discard(1, 2) == 2 && w.CountOf(ItemIds.IronOre) == 10, "descartar");

        Inventory chest = new Inventory(items, Inventory.ChestCapacity);
        check(Inventory.Transfer(w, 1, chest) && w.Get(1) == null && chest.CountOf(ItemIds.IronOre) == 10, "baú privado recebe a pilha");

        Wallet wallet = new Wallet();
        Inventory sell = new Inventory(items, 10);
        sell.Add("gem_orc", 3);
        check(NpcShop.TrySell(sell, 0, 2, items, wallet) == SellResult.Ok && wallet.Gold == 100 && sell.CountOf("gem_orc") == 1, "vender joia para NPC por ouro");

        ItemCatalog boundCat = new ItemCatalog(new[] { ItemDefinition.MakeCloak("evt_cloak", ItemRarity.Epic, 5, 5, 100, true) });
        Inventory bInv = new Inventory(boundCat, 5);
        bInv.Add("evt_cloak", 1);
        Wallet bw = new Wallet();
        check(NpcShop.TrySell(bInv, 0, 1, boundCat, bw) == SellResult.AccountBound && bw.Gold == 0 && bInv.CountOf("evt_cloak") == 1,
            "item vinculado à conta não pode ser vendido");
        check(bInv.Discard(0, 1) == 1, "item vinculado pode ser descartado");
    }

    static void EquipmentAndUpgrade(ItemCatalog items)
    {
        Inventory inv = new Inventory(items, Inventory.PlayerCapacity);
        Equipment eq = new Equipment();
        eq.ForceEquip(new ItemStack(ItemIds.IronSword, 1), items);
        inv.PlaceAt(3, new ItemStack(ItemIds.SteelSword, 1));
        check(eq.EquipFrom(inv, 3, items) == EquipResult.Ok && eq.Get(EquipSlot.Weapon).ItemId == ItemIds.SteelSword
              && inv.Get(3).ItemId == ItemIds.IronSword, "equipar troca com o item equipado");
        inv.PlaceAt(4, new ItemStack(ItemIds.IronOre, 5));
        check(eq.EquipFrom(inv, 4, items) == EquipResult.NotEquipment, "material não equipa");
        check(eq.EquipFrom(inv, 50, items) == EquipResult.EmptySlot, "slot vazio");

        Inventory full = new Inventory(items, 2);
        full.Add(ItemIds.IronSword, 2);
        check(eq.Unequip(EquipSlot.Weapon, full) == EquipResult.InventoryFull && eq.Get(EquipSlot.Weapon) != null, "desequipar com inventário cheio falha sem perder o item");
        check(eq.Unequip(EquipSlot.Weapon, inv) == EquipResult.Ok && eq.Get(EquipSlot.Weapon) == null, "desequipar");

        // Aprimoramento: nunca falha, nunca destrói
        Wallet w = new Wallet();
        Inventory mats = new Inventory(items, 20);
        ItemStack sword = new ItemStack(ItemIds.IronSword, 1);
        check(UpgradeRules.TryUpgrade(sword, items, w, mats) == UpgradeResult.NotEnoughGold && sword.Upgrade == 0, "sem ouro: não aprimora");
        w.Gold = 1000000;
        check(UpgradeRules.TryUpgrade(sword, items, w, mats) == UpgradeResult.NotEnoughMaterials && w.Gold == 1000000, "sem material: não cobra ouro");
        mats.Add(ItemIds.IronOre, 500);
        mats.Add(ItemIds.MagicCrystal, 500);
        long expectedGold = 0; int expectedOre = 0, expectedCrystal = 0;
        for (int lvl = 1; lvl <= 10; lvl++)
        {
            expectedGold += UpgradeRules.GoldCost(ItemRarity.Common, lvl);
            if (lvl <= 5) expectedOre += UpgradeRules.MaterialCount(ItemRarity.Common, lvl);
            else expectedCrystal += UpgradeRules.MaterialCount(ItemRarity.Common, lvl);
        }
        bool allOk = true;
        for (int i = 0; i < 10; i++) allOk &= UpgradeRules.TryUpgrade(sword, items, w, mats) == UpgradeResult.Ok;
        check(allOk && sword.Upgrade == 10, "+1 a +10 sem falha");
        check(w.Gold == 1000000 - expectedGold && mats.CountOf(ItemIds.IronOre) == 500 - expectedOre
              && mats.CountOf(ItemIds.MagicCrystal) == 500 - expectedCrystal, "custos cobrados exatamente");
        check(UpgradeRules.TryUpgrade(sword, items, w, mats) == UpgradeResult.MaxLevel, "+10 é o máximo");
        check(UpgradeRules.GoldCost(ItemRarity.Legendary, 5) > UpgradeRules.GoldCost(ItemRarity.Common, 5)
              && UpgradeRules.GoldCost(ItemRarity.Common, 6) > UpgradeRules.GoldCost(ItemRarity.Common, 5), "custo cresce com raridade e nível");
        check(UpgradeRules.TryUpgrade(new ItemStack(ItemIds.IronOre, 1), items, w, mats) == UpgradeResult.NotEquipment, "material não aprimora");
    }

    static void RaceStrength()
    {
        Func<RaceId, float> b = delegate (RaceId id) { return RaceTraitCatalog.Get(id).Budget; };
        check(Near(b(RaceId.Elf), b(RaceId.Orc), 1e-5), "Elfo e Orc têm a mesma força total");
        check(Near(b(RaceId.Angel), b(RaceId.Demon), 1e-5), "Anjo e Demônio têm a mesma força total");
        check(b(RaceId.Angel) > b(RaceId.Elf) + 1e-4, "Anjo/Demônio mais fortes que Elfo/Orc");
        check(Near(b(RaceId.BeastHumanoid), b(RaceId.Elf), 1e-5) && Near(b(RaceId.Vampire), b(RaceId.Dragon), 1e-5), "mesma força dentro da raridade");
        check(b(RaceId.Human) < b(RaceId.Elf) && b(RaceId.Elf) < b(RaceId.Vampire) && b(RaceId.Vampire) < b(RaceId.Angel), "força cresce com a raridade");

        check(RacialWeaponBonus.Applies(RaceId.Orc, 0, ItemIds.GiantAxe) && !RacialWeaponBonus.Applies(RaceId.Human, 10, ItemIds.GiantAxe), "Orc + Giant Axe");
        check(RacialWeaponBonus.Applies(RaceId.Demon, 0, ItemIds.ShadowScythe), "Demônio + Shadow Scythe");
        check(RacialWeaponBonus.Applies(RaceId.Angel, 0, ItemIds.CelestialBow), "Anjo + Celestial Bow em qualquer nível racial");
        check(!RacialWeaponBonus.Applies(RaceId.Elf, 6, ItemIds.CelestialBow) && RacialWeaponBonus.Applies(RaceId.Elf, 7, ItemIds.CelestialBow),
            "Elfo + Celestial Bow só em evolução alta");
    }

    static CharacterProfile Profile(RaceId race) { return new CharacterProfile(race); }

    static float Power(DerivedStats d) { return d.Attack + d.MaxHealth + d.Defense + d.MagicPower + d.MaxMana + d.MoveSpeedMultiplier * 100f; }

    static void Stats(ItemCatalog items, RaceCatalog races)
    {
        CharacterProfile p = Profile(RaceId.Orc);
        Equipment eq = new Equipment();
        DerivedStats bare = StatCalculator.Compute(p, eq, items, null);
        eq.ForceEquip(new ItemStack(ItemIds.IronSword, 1), items);
        DerivedStats sword = StatCalculator.Compute(p, eq, items, null);
        check(sword.Attack > bare.Attack, "arma aumenta o ataque");
        eq.Get(EquipSlot.Weapon).Upgrade = 10;
        DerivedStats up = StatCalculator.Compute(p, eq, items, null);
        check(up.Attack > sword.Attack, "aprimoramento aumenta o ataque");

        eq.ForceEquip(new ItemStack(ItemIds.GiantAxe, 1), items);
        DerivedStats orcAxe = StatCalculator.Compute(p, eq, items, null);
        CharacterProfile h = Profile(RaceId.Human);
        DerivedStats humanAxe = StatCalculator.Compute(h, eq, items, null);
        check(orcAxe.Attack > humanAxe.Attack * 1.1f, "bônus racial do Orc com Giant Axe");

        p.TryAllocate(AttributeType.Strength, 5);
        check(StatCalculator.Compute(p, eq, items, null).Attack > orcAxe.Attack, "Força aumenta dano físico");
        CharacterProfile v = Profile(RaceId.Human);
        float hp0 = StatCalculator.Compute(v, null, items, null).MaxHealth;
        v.TryAllocate(AttributeType.Vitality, 5);
        check(StatCalculator.Compute(v, null, items, null).MaxHealth > hp0, "Vitalidade aumenta vida");

        CharacterProfile m = Profile(RaceId.Human);
        float mp0 = StatCalculator.Compute(m, null, items, null).MagicPower;
        m.TryAllocate(AttributeType.Intelligence, 5);
        check(StatCalculator.Compute(m, null, items, null).MagicPower > mp0, "Inteligência aumenta poder mágico");
        check(StatFormulas.MoveSpeedMultiplier(10000) == 1.5f && StatFormulas.RangedHitChance(10000) == 1f, "Agilidade e Precisão têm teto");

        CharacterProfile e = Profile(RaceId.Orc);
        float atk0 = StatCalculator.Compute(e, null, items, null).Attack;
        int gems = 15;
        e.Evolution.TryEvolve(ref gems); e.Evolution.TryEvolve(ref gems);
        check(StatCalculator.Compute(e, null, items, null).Attack > atk0, "evolução racial fortalece as passivas");

        check(WeaponProfile.For(WeaponType.Staff).Magic && WeaponProfile.For(WeaponType.Staff).ManaCost > 0
              && WeaponProfile.For(WeaponType.Grimoire).StaminaCost == 0f, "cajado/grimório usam mana");
        check(WeaponProfile.For(WeaponType.Bow).Ranged && !WeaponProfile.For(WeaponType.Bow).Magic, "arco é físico à distância");

        Combatant cb = new Combatant(100f, 100f, 20f, 10f, 0f, new CombatConfig());
        float mult;
        check(cb.TryAttack(WeaponProfile.For(WeaponType.Staff), out mult) && cb.Mana == 12f && cb.Stamina == 100f, "ataque de cajado gasta mana, não stamina");
        cb.Tick(5f);
        cb.Rebase(200f, 100f, 20f, 30f, 5f, false);
        check(cb.MaxHealth == 200f && cb.Health == 100f && cb.Attack == 30f, "Rebase muda o máximo sem curar");
        cb.Rebase(200f, 100f, 20f, 30f, 5f, true);
        check(cb.Health == 200f, "Rebase com refill cura");
        cb.ResetToBase();
        check(cb.MaxHealth == 200f && cb.Attack == 30f, "respawn usa os valores novos");

        // Corrida
        CombatConfig scfg = new CombatConfig();
        Combatant r = new Combatant(100f, 100f, 0f, 10f, 0f, scfg);
        check(r.TickSprint(1f, true, true) && r.IsRunning && Math.Abs(r.Stamina - (100f - scfg.SprintStaminaPerSec)) < 1e-3, "correr gasta stamina por segundo");
        check(!r.TickSprint(0.1f, true, false) && !r.IsRunning, "parado não corre");
        check(!r.TickSprint(0.1f, false, true), "sem pedir, não corre");
        r.SetBlocking(true);
        check(!r.TickSprint(0.1f, true, true), "bloqueando não corre");
        r.SetBlocking(false);
        float st0 = r.Stamina;
        r.TickSprint(0.5f, true, true);
        r.Tick(0.5f);
        check(r.Stamina < st0, "correndo, a stamina não regenera");
        int guard = 0;
        while (r.TickSprint(0.1f, true, true) && guard++ < 1000) r.Tick(0.1f);
        check(!r.IsRunning && r.Stamina < scfg.SprintMinStamina, "a corrida para quando a stamina acaba");
        check(!r.TickSprint(0.1f, true, true), "precisa de stamina mínima para voltar a correr");
        r.Tick(3f);
        check(r.TickSprint(0.1f, true, true), "depois de recuperar, corre de novo");
    }

    static void Buffs()
    {
        BuffSet b = new BuffSet();
        check(b.Apply(PotionEffect.Strength, PotionRules.Magnitude(PotionSize.Medium), PotionRules.DurationSeconds(PotionSize.Medium)) == BuffApplyResult.Applied,
            "poção aplicada");
        check(Near(b.Multiplier(PotionEffect.Strength), 1.15, 1e-5), "poção média de força: +15%");
        check(b.Apply(PotionEffect.Strength, PotionRules.Magnitude(PotionSize.Small), 60f) == BuffApplyResult.WeakerThanActive, "poção mais fraca é recusada");
        check(b.Apply(PotionEffect.Strength, PotionRules.Magnitude(PotionSize.Large), 360f) == BuffApplyResult.Applied && Near(b.Remaining(PotionEffect.Strength), 360, 1e-3),
            "poção mais forte substitui");
        check(!b.Tick(359f) && b.Tick(2f) && b.Multiplier(PotionEffect.Strength) == 1f, "efeito expira no tempo");
        check(PotionRules.DurationSeconds(PotionSize.Small) == 60f && PotionRules.DurationSeconds(PotionSize.ExtraLarge) == 600f, "duração de 1 a 10 minutos");
    }

    static void Xp()
    {
        check(XpCurve.ToNext(1) == 100, "nível 1 precisa de 100 XP");
        bool mono = true;
        for (int l = 1; l < GameRules.MaxLevel; l++) mono &= XpCurve.ToNext(l + 1) > XpCurve.ToNext(l);
        check(mono, "curva de XP cresce a cada nível");
        check(KillRewards.BossXp(5) > KillRewards.EnemyXp(5) && KillRewards.EnemyXp(10) > KillRewards.EnemyXp(1), "recompensas crescem com nível e com Boss");
    }

    static void Loot(ItemCatalog items, RaceCatalog races)
    {
        LootConfig cfg = new LootConfig();
        SeededRandomSource rng = new SeededRandomSource(1234);
        int n = 200000, potion = 0, legendary = 0, rubyOk = 0;
        for (int i = 0; i < n; i++)
        {
            LootResult r = LootRules.ForBoss(5, RaceId.Human, rng, items, races, cfg);
            if (r.Rubies == 1) rubyOk++;
            foreach (ItemDrop d in r.Items)
            {
                ItemDefinition def = items.Get(d.ItemId);
                if (def.Kind == ItemKind.Potion) potion++;
                if (def.Rarity == ItemRarity.Legendary && def.Kind == ItemKind.Weapon) legendary++;
            }
        }
        check(rubyOk == n, "baú do Boss sempre dá 1 rubi");
        check(Near(potion / (double)n, 0.30, 0.01), "Boss: 30% de chance de poção (" + (potion / (double)n).ToString("P2") + ")");
        check(Near(legendary / (double)n, 0.01, 0.0015), "Boss: 1% de chance de arma lendária (" + (legendary / (double)n).ToString("P2") + ")");

        int gemDrops = 0, own = 0;
        for (int i = 0; i < n; i++)
        {
            LootResult r = LootRules.ForEnemy(3, RaceId.Vampire, rng, items, races, cfg);
            if (r.Rubies != 0) { check(false, "inimigo comum não dá rubi (só demoníacos, Fase 4)"); break; }
            foreach (ItemDrop d in r.Items)
            {
                ItemDefinition def = items.Get(d.ItemId);
                if (def.Kind != ItemKind.RaceGem) continue;
                gemDrops++;
                if (def.GemRace == RaceId.Vampire) own++;
            }
        }
        // 50% própria raça + 50% × 1/8 sorteada = 56,25%
        check(Near(own / (double)gemDrops, 0.5625, 0.015), "joias: maioria da raça de quem matou (" + (own / (double)gemDrops).ToString("P1") + ")");
        check(Near(gemDrops / (double)n, 0.05, 0.004), "inimigo: ~5% de joia");
    }

    static void Missions()
    {
        bool threw2 = false, threw6 = false;
        try { new MissionDefinition("x", "e", 1, 10, 2, 0, 0); } catch (ArgumentOutOfRangeException) { threw2 = true; }
        try { new MissionDefinition("x", "e", 1, 10, 6, 0, 0); } catch (ArgumentOutOfRangeException) { threw6 = true; }
        check(threw2 && threw6, "missão exige 3 a 5 inimigos ativos");

        MissionDefinition def = new MissionDefinition("m", "raider", 2, 10, 5, 100, 200);
        MissionTracker t = new MissionTracker();
        check(t.Accept(def) && !t.Accept(def), "uma missão por vez");
        check(t.SpawnsNeeded() == 5, "aparecem 5");
        t.OnSpawned(5);
        check(t.SpawnsNeeded() == 0, "não passa de 5 ativos");
        for (int i = 0; i < 4; i++) t.OnMissionEnemyKilled();
        check(t.SpawnsNeeded() == 0, "nova leva só depois de derrotar a atual");
        t.OnMissionEnemyKilled();
        check(t.Kills == 5 && t.SpawnsNeeded() == 5, "derrotados os 5, aparecem mais 5 (objetivo 10)");
        t.OnSpawned(5);
        MissionDefinition done = null;
        for (int i = 0; i < 5; i++) done = t.OnMissionEnemyKilled();
        check(done == def && t.Active == null && t.TimesCompleted("m") == 1, "10 abates concluem a missão");
        check(t.Accept(def), "missão repetível");

        // Simulação: nunca mais de ActiveAtOnce vivos e total gerado == objetivo
        MissionDefinition d2 = new MissionDefinition("m2", "brute", 4, 13, 3, 0, 0);
        MissionTracker t2 = new MissionTracker();
        t2.Accept(d2);
        SeededRandomSource rng = new SeededRandomSource(7);
        int spawned = 0, maxAlive = 0;
        MissionDefinition fin = null;
        for (int step = 0; step < 1000 && fin == null; step++)
        {
            int need = t2.SpawnsNeeded();
            if (need > 0 && rng.NextInt(2) == 0) { int k = 1 + rng.NextInt(need); t2.OnSpawned(k); spawned += k; }
            maxAlive = Math.Max(maxAlive, t2.Alive);
            if (t2.Alive > 0 && rng.NextInt(2) == 0) fin = t2.OnMissionEnemyKilled();
        }
        check(fin == d2 && spawned == 13 && maxAlive <= 3, "ciclos respeitam o limite e o total (" + spawned + " gerados, máx " + maxAlive + " vivos)");
    }

    /// <summary>Critério de aceite da Fase 3: nascer → lutar → subir de nível → distribuir pontos → evoluir com joias.</summary>
    static void AcceptanceFlow(ItemCatalog items, RaceCatalog races)
    {
        PlayerState s = PlayerState.CreateNew(races, items, new SeededRandomSource(99));
        check(s.Profile.Level == 1 && s.Profile.UnspentPoints == 5, "nasce no nível 1 com 5 pontos");
        check(s.EquippedWeapon != null && s.EquippedWeapon.Id == ItemIds.IronSword, "nasce com espada equipada (kit do protótipo)");

        int kills = 0;
        while (s.Profile.Level < 3 && kills < 1000) { s.GrantEnemyKill(1, false); kills++; }
        check(s.Profile.Level == 3 && s.Profile.Wallet.Gold > 0, "subiu ao nível 3 lutando (" + kills + " abates)");
        check(s.Profile.UnspentPoints == 15, "5 pontos por nível");

        float atk0 = s.ComputeStats().Attack;
        check(s.TryAllocate(AttributeType.Strength, 15) && s.Profile.UnspentPoints == 0, "distribuiu os pontos");
        check(s.ComputeStats().Attack > atk0, "pontos em Força aumentaram o ataque");
        check(!s.TryAllocate(AttributeType.Vitality, 1), "sem pontos livres, não distribui");

        int armorSlot = -1;
        for (int i = 0; i < s.Inventory.Capacity; i++)
            if (s.Inventory.Get(i) != null && s.Inventory.Get(i).ItemId == ItemIds.LeatherArmor) armorSlot = i;
        float def0 = s.ComputeStats().Defense;
        check(armorSlot >= 0 && s.UseItem(armorSlot) == UseItemResult.Equipped && s.ComputeStats().Defense > def0, "equipar armadura aumenta a defesa");

        int potSlot = -1;
        string pot = ItemIds.Potion(PotionEffect.Strength, PotionSize.Small);
        for (int i = 0; i < s.Inventory.Capacity; i++)
            if (s.Inventory.Get(i) != null && s.Inventory.Get(i).ItemId == pot) potSlot = i;
        float atk1 = s.ComputeStats().Attack;
        int potBefore = s.Inventory.CountOf(pot);
        check(s.UseItem(potSlot) == UseItemResult.PotionApplied && s.Inventory.CountOf(pot) == potBefore - 1 && s.ComputeStats().Attack > atk1, "poção de força consumida e ativa");

        // Joias: remove as que vieram de drops para controlar a conta
        string gem = s.Race.GemItemId;
        s.Inventory.TryRemove(gem, s.OwnGemCount);
        check(s.TryEvolve() == EvolveResult.NotEnoughGems, "sem joias não evolui");
        s.Inventory.Add(gem, 5);
        float power0 = Power(s.ComputeStats());
        check(s.TryEvolve() == EvolveResult.Ok && s.Profile.Evolution.Stage == 1 && s.OwnGemCount == 0, "evoluiu para a etapa 1 gastando 5 joias");
        check(Power(s.ComputeStats()) > power0, "evolução fortaleceu o personagem");
        s.Inventory.Add(gem, RacialEvolution.TotalCost() - 5);
        int evolutions = 0;
        while (s.TryEvolve() == EvolveResult.Ok) evolutions++;
        check(evolutions == 9 && s.Profile.Evolution.Stage == 10 && s.OwnGemCount == 0 && s.Profile.Evolution.SupremeUnlocked
              && s.Profile.Evolution.SuperEvolutionUnlocked, "275 joias completam as 10 etapas");
        check(s.TryEvolve() == EvolveResult.MaxStage, "etapa 10 é a última");

        int rubies = s.Profile.Wallet.Rubies;
        RewardReport boss = s.GrantBossKill(5);
        check(boss.Rubies == 1 && s.Profile.Wallet.Rubies == rubies + 1 && boss.Gold > 0 && boss.Xp > 0, "Boss: ouro, XP e 1 rubi");

        // Missão: recompensa automática
        MissionDefinition m = MissionCatalog.CreatePrototype()[0];
        s.Missions.Accept(m);
        RewardReport last = null;
        long goldBefore = s.Profile.Wallet.Gold;
        int killsDone = 0;
        while (s.Missions.Active != null && killsDone < 100)
        {
            s.Missions.OnSpawned(s.Missions.SpawnsNeeded());
            last = s.GrantEnemyKill(m.EnemyLevel, true);
            killsDone++;
        }
        check(killsDone == m.KillsRequired && last.MissionCompleted == m && s.Profile.Wallet.Gold >= goldBefore + m.RewardGold,
            "missão concluída entrega ouro e XP automaticamente");

        // Inventário cheio: o que não cabe é informado
        PlayerState fullState = PlayerState.CreateNew(races, items, new SeededRandomSource(5));
        fullState.Inventory.Add(ItemIds.IronSword, fullState.Inventory.FreeSlots);
        RewardReport fr = fullState.GrantBossKill(3);
        check(fr.Lost.Count > 0 && fr.Received.Count == 0 && fr.Gold > 0, "inventário cheio: itens perdidos são informados, ouro entra");

        // Troca de raça no nível 50
        PlayerState rc = PlayerState.CreateNew(races, items, new SeededRandomSource(11));
        check(rc.TryChangeRace() == RaceChangeResult.LevelTooLow, "troca de raça bloqueada antes do nível 50");
        long need = 0;
        for (int l = 1; l < 50; l++) need += XpCurve.ToNext(l);
        rc.Profile.GainXp(need, XpCurve.ToNext);
        rc.Profile.Wallet.Rubies = 50;
        check(rc.Profile.Level == 50 && rc.TryChangeRace() == RaceChangeResult.Ok && rc.Profile.Wallet.Rubies == 0, "troca de raça no nível 50 por 50 rubis");

        // Nível 500: XP trava, ouro continua
        PlayerState max = PlayerState.CreateNew(races, items, new SeededRandomSource(3));
        long toMax = 0;
        for (int l = 1; l < GameRules.MaxLevel; l++) toMax += XpCurve.ToNext(l);
        max.Profile.GainXp(toMax, XpCurve.ToNext);
        long g0 = max.Profile.Wallet.Gold;
        RewardReport mr = max.GrantEnemyKill(10, false);
        check(max.Profile.Level == 500 && mr.Xp == 0 && max.Profile.Wallet.Gold > g0, "nível 500: XP bloqueado, ouro continua");
    }

    static void Localization(ItemCatalog items, RaceCatalog races, string path)
    {
        List<string> errors = new List<string>();
        LocalizationTable t0 = LocalizationTable.Parse("x", "\uFEFF# comentário\na = 1\nb = linha\\nnova\nsem igual\na = 2\nf = Olá {0}", errors);
        check(t0.Get("a") == "1" && t0.Get("b") == "linha\nnova" && errors.Count == 2, "parser: comentário, quebra de linha, erros reportados");
        check(t0.Format("f", "mestre") == "Olá mestre" && t0.Get("nao.existe") == "nao.existe", "parser: formatação e chave ausente visível");

        if (!File.Exists(path)) { check(false, "arquivo pt-BR existe: " + path); return; }
        errors.Clear();
        LocalizationTable t = LocalizationTable.Parse("pt-BR", File.ReadAllText(path), errors);
        check(errors.Count == 0, "pt-BR sem erros de formato" + (errors.Count > 0 ? ": " + errors[0] : ""));

        List<string> required = new List<string>();
        foreach (ItemDefinition d in items.All) required.Add("item." + d.Id + ".name");
        foreach (RaceDefinition r in races.Races) { required.Add("race." + r.Id + ".name"); required.Add("race." + r.Id + ".desc"); }
        foreach (string n in Enum.GetNames(typeof(RaceRarity))) required.Add("racerarity." + n);
        foreach (string n in Enum.GetNames(typeof(ItemRarity))) required.Add("rarity." + n);
        foreach (string n in Enum.GetNames(typeof(AttributeType))) { required.Add("attr." + n + ".name"); required.Add("attr." + n + ".desc"); }
        foreach (string n in Enum.GetNames(typeof(WeaponType))) required.Add("weapon." + n);
        foreach (string n in Enum.GetNames(typeof(EquipSlot))) required.Add("slot." + n);
        foreach (string n in Enum.GetNames(typeof(PotionEffect))) required.Add("effect." + n);
        foreach (MissionDefinition m in MissionCatalog.CreatePrototype()) { required.Add("mission." + m.Id + ".title"); required.Add("mission." + m.Id + ".desc"); }

        List<string> missing = new List<string>();
        foreach (string k in required) if (!t.Has(k)) missing.Add(k);
        check(missing.Count == 0, "pt-BR cobre itens, raças, raridades, atributos, armas, slots, efeitos e missões"
              + (missing.Count > 0 ? " (faltam " + missing.Count + ", ex.: " + missing[0] + ")" : ""));
    }
}
