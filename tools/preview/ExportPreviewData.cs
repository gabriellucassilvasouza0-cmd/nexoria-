using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Nexoria.Core;

/// <summary>
/// Exporta os dados do Core (raças, itens, mundo, constantes) e valores de referência ("golden") para a prévia web.
/// Assim a prévia usa os MESMOS números do jogo, e o check-rules.mjs confere se as fórmulas portadas batem.
/// Uso: mono ExportPreviewData.exe saida.json
/// </summary>
public static class ExportPreviewData
{
    /// <summary>Escritor de JSON mínimo (o Mono usado nos testes não tem System.Text.Json).</summary>
    sealed class J
    {
        readonly StringBuilder _sb = new StringBuilder();
        readonly Stack<int> _counts = new Stack<int>();
        bool _afterKey;

        void Before()
        {
            if (_afterKey) { _afterKey = false; return; }
            if (_counts.Count == 0) return;
            if (_counts.Peek() > 0) _sb.Append(',');
            _counts.Push(_counts.Pop() + 1);
        }

        public J Obj() { Before(); _sb.Append('{'); _counts.Push(0); return this; }
        public J EndObj() { _counts.Pop(); _sb.Append('}'); return this; }
        public J Arr() { Before(); _sb.Append('['); _counts.Push(0); return this; }
        public J EndArr() { _counts.Pop(); _sb.Append(']'); return this; }

        public J Key(string k)
        {
            if (_counts.Peek() > 0) _sb.Append(',');
            _counts.Push(_counts.Pop() + 1);
            _sb.Append(Quote(k)).Append(':');
            _afterKey = true;
            return this;
        }

        J Raw(string v) { Before(); _sb.Append(v); return this; }
        public J RawJson(string v) { return Raw(v); }
        public J Val(string v) { return Raw(v == null ? "null" : Quote(v)); }
        public J Val(double v) { return Raw(v.ToString("R", CultureInfo.InvariantCulture)); }
        public J Val(float v) { return Raw(((double)v).ToString("R", CultureInfo.InvariantCulture)); }
        public J Val(long v) { return Raw(v.ToString(CultureInfo.InvariantCulture)); }
        public J Val(int v) { return Raw(v.ToString(CultureInfo.InvariantCulture)); }
        public J Val(bool v) { return Raw(v ? "true" : "false"); }

        public J KV(string k, string v) { return Key(k).Val(v); }
        public J KV(string k, double v) { return Key(k).Val(v); }
        public J KV(string k, float v) { return Key(k).Val(v); }
        public J KV(string k, long v) { return Key(k).Val(v); }
        public J KV(string k, int v) { return Key(k).Val(v); }
        public J KV(string k, bool v) { return Key(k).Val(v); }

        static string Quote(string s)
        {
            StringBuilder b = new StringBuilder("\"");
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c == '\n') b.Append("\\n");
                else if (c < 32) b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }

        public override string ToString() { return _sb.ToString(); }
    }

    static void WriteSup(J j, SupremeDef d)
    {
        j.Obj().KV("id", d.Id).KV("shape", d.Shape.ToString()).KV("dmg", d.Damage).KV("reach", d.Reach).KV("offset", d.Offset)
            .KV("mana", d.Mana).KV("cd", d.Cooldown).KV("stun", d.Stun).KV("magic", d.Magic).KV("color", d.Color).EndObj();
    }

    static void Stats(J j, DerivedStats d)
    {
        j.Obj().KV("maxHealth", d.MaxHealth).KV("maxStamina", d.MaxStamina).KV("maxMana", d.MaxMana).KV("attack", d.Attack)
            .KV("defense", d.Defense).KV("magicPower", d.MagicPower).KV("magicResist", d.MagicResist)
            .KV("moveSpeed", d.MoveSpeedMultiplier).KV("rangedHit", d.RangedHitChance).EndObj();
    }

    static void Rect(J j, WorldRect r)
    {
        j.Obj().KV("minX", r.MinX).KV("minZ", r.MinZ).KV("maxX", r.MaxX).KV("maxZ", r.MaxZ).EndObj();
    }

    public static int Main(string[] args)
    {
        string outPath = args.Length > 0 ? args[0] : "preview-data.json";
        RaceCatalog races = RaceCatalog.CreateDefault();
        ItemCatalog items = ItemCatalog.CreateDefault(races);
        WorldMap world = WorldMap.CreateDefault();
        CombatConfig cfg = new CombatConfig();
        LootConfig loot = new LootConfig();
        J j = new J();
        j.Obj();

        j.Key("rules").Obj()
            .KV("maxLevel", GameRules.MaxLevel).KV("pointsPerLevel", GameRules.AttributePointsPerLevel)
            .KV("resetCost", GameRules.AttributeResetCostRubies).KV("raceChangeLevel", GameRules.RaceChangeUnlockLevel)
            .KV("raceChangeCost", GameRules.FirstRaceChangeCostRubies).KV("supremeStage", RacialEvolution.SupremeUnlockStage)
            .KV("maxStage", RacialEvolution.MaxStage).KV("upgradeMax", UpgradeRules.MaxLevel)
            .KV("inventoryCapacity", Inventory.PlayerCapacity);
        j.Key("evolutionCosts").Arr();
        foreach (int cost in RacialEvolution.StageCosts) j.Val(cost);
        j.EndArr().EndObj();

        j.Key("combat").Obj()
            .KV("staminaRegen", cfg.StaminaRegenPerSec).KV("staminaRegenDelay", cfg.StaminaRegenDelay).KV("manaRegen", cfg.ManaRegenPerSec)
            .KV("attackStamina", cfg.AttackStaminaCost).KV("attackCooldown", cfg.AttackCooldown).KV("comboWindow", cfg.ComboWindow)
            .KV("dodgeStamina", cfg.DodgeStaminaCost).KV("dodgeDuration", cfg.DodgeDuration).KV("dodgeCooldown", cfg.DodgeCooldown)
            .KV("parryWindow", cfg.ParryWindow).KV("blockReduction", cfg.BlockReduction).KV("blockStaminaPerDamage", cfg.BlockStaminaPerDamage)
            .KV("defenseConstant", cfg.DefenseConstant).KV("sprintSpeed", cfg.SprintSpeedMultiplier)
            .KV("sprintStamina", cfg.SprintStaminaPerSec).KV("sprintMin", cfg.SprintMinStamina);
        j.Key("comboMultipliers").Arr();
        foreach (float m in cfg.ComboMultipliers) j.Val(m);
        j.EndArr();
        FuryProfile fn = FuryProfile.Normal(), fe = FuryProfile.Event();
        j.Key("furyNormal").Obj().KV("maxHealthScale", fn.MaxHealthScale).KV("attackScale", fn.AttackScale).KV("defenseScale", fn.DefenseScale).KV("windupScale", fn.WindupScale).EndObj();
        j.Key("furyEvent").Obj().KV("maxHealthScale", fe.MaxHealthScale).KV("attackScale", fe.AttackScale).KV("defenseScale", fe.DefenseScale).KV("windupScale", fe.WindupScale).EndObj();
        MeleeBrain mb = new MeleeBrain();
        j.Key("meleeBrain").Obj().KV("aggro", mb.AggroRange).KV("range", mb.AttackRange).KV("windup", mb.WindupTime).KV("recover", mb.RecoverTime).EndObj();
        BossBrain bb = new BossBrain();
        j.Key("bossBrain").Obj().KV("aggro", bb.AggroRange).KV("slashRange", bb.SlashRange).KV("slamRadius", bb.SlamRadius)
            .KV("slashWindup", bb.SlashWindup).KV("slamWindup", bb.SlamWindup).KV("recover", bb.RecoverTime)
            .KV("slashMult", bb.SlashMultiplier).KV("slamMult", bb.SlamMultiplier).EndObj();
        j.EndObj();

        j.Key("races").Arr();
        foreach (RaceDefinition r in races.Races)
        {
            RaceTraits t = RaceTraitCatalog.Get(r.Id);
            j.Obj().KV("id", r.Id.ToString()).KV("rarity", r.Rarity.ToString()).KV("weight", r.BirthWeight).KV("gem", r.GemItemId);
            j.Key("traits").Obj().KV("health", t.Health).KV("attack", t.Attack).KV("defense", t.Defense).KV("magic", t.Magic)
                .KV("speed", t.Speed).KV("mana", t.Mana).EndObj();
            j.EndObj();
        }
        j.EndArr();

        j.Key("items").Arr();
        foreach (ItemDefinition d in items.All)
        {
            j.Obj().KV("id", d.Id).KV("kind", d.Kind.ToString()).KV("rarity", d.Rarity.ToString()).KV("maxStack", d.MaxStack)
                .KV("bound", d.AccountBound).KV("sell", d.SellPrice).KV("weapon", d.Weapon.ToString())
                .KV("attack", d.Attack).KV("magic", d.Magic).KV("defense", d.Defense).KV("health", d.Health)
                .KV("potionEffect", d.PotionEffect.ToString()).KV("potionSize", d.PotionSize.ToString()).KV("gemRace", d.GemRace.ToString())
                .EndObj();
        }
        j.EndArr();

        j.Key("weapons").Obj();
        foreach (WeaponType t in (WeaponType[])Enum.GetValues(typeof(WeaponType)))
        {
            WeaponProfile w = WeaponProfile.For(t);
            j.Key(t.ToString()).Obj().KV("damage", w.DamageScale).KV("cooldown", w.CooldownScale).KV("stamina", w.StaminaCost)
                .KV("mana", w.ManaCost).KV("range", w.Range).KV("ranged", w.Ranged).KV("magic", w.Magic).EndObj();
        }
        WeaponProfile u = WeaponProfile.Unarmed;
        j.Key("Unarmed").Obj().KV("damage", u.DamageScale).KV("cooldown", u.CooldownScale).KV("stamina", u.StaminaCost)
            .KV("mana", u.ManaCost).KV("range", u.Range).KV("ranged", u.Ranged).KV("magic", u.Magic).EndObj();
        j.EndObj();

        j.Key("missions").Arr();
        foreach (MissionDefinition m in MissionCatalog.CreatePrototype())
            j.Obj().KV("id", m.Id).KV("enemyKind", m.EnemyKind).KV("enemyLevel", m.EnemyLevel).KV("kills", m.KillsRequired)
                .KV("active", m.ActiveAtOnce).KV("gold", m.RewardGold).KV("xp", m.RewardXp)
                .KV("kingdom", m.Kingdom.ToString()).KV("region", m.RegionId).EndObj();
        j.EndArr();

        j.Key("loot").Obj().KV("enemyMaterial", loot.EnemyMaterialBp).KV("enemyGem", loot.EnemyGemBp).KV("gemOwnRace", loot.GemOwnRaceBp)
            .KV("enemyEquipment", loot.EnemyEquipmentBp).KV("enemySmallPotion", loot.EnemySmallPotionBp).KV("bossRubies", loot.BossChestRubies)
            .KV("bossPotion", loot.BossPotionBp).KV("bossLegendary", loot.BossLegendaryBp).KV("bossRareGear", loot.BossRareGearBp)
            .KV("bossGem", loot.BossGemBp).KV("bossStyleScroll", loot.BossStyleScrollBp);
        j.Key("bossPotionSizeWeights").Arr();
        foreach (int wgt in loot.BossPotionSizeWeights) j.Val(wgt);
        j.EndArr();
        j.Key("legendaryWeapons").Arr();
        foreach (string id in ItemIds.LegendaryWeapons) j.Val(id);
        j.EndArr();
        j.Key("bossRareGear").Arr();
        foreach (string id in ItemIds.BossRareGear) j.Val(id);
        j.EndArr();
        j.EndObj();

        j.Key("demonic").Obj().KV("spawnChance", DemonicRules.SpawnChanceBp).KV("health", DemonicRules.HealthScale)
            .KV("attack", DemonicRules.AttackScale).KV("defense", DemonicRules.DefenseScale).KV("rubyChance", DemonicRules.RubyChanceBp).EndObj();

        j.Key("potions").Obj();
        j.Key("magnitude").Arr();
        foreach (PotionSize s in (PotionSize[])Enum.GetValues(typeof(PotionSize))) j.Val(PotionRules.Magnitude(s));
        j.EndArr();
        j.Key("duration").Arr();
        foreach (PotionSize s in (PotionSize[])Enum.GetValues(typeof(PotionSize))) j.Val(PotionRules.DurationSeconds(s));
        j.EndArr();
        j.EndObj();

        j.KV("racialWeaponBonus", RacialWeaponBonus.Multiplier).KV("elfBowStage", RacialWeaponBonus.ElfCelestialBowMinStage);

        // ---------- Mundo ----------
        j.Key("world").Obj().KV("spawnX", world.SpawnX).KV("spawnZ", world.SpawnZ)
            .KV("missionX", world.MissionAreaX).KV("missionZ", world.MissionAreaZ).KV("missionRadius", world.MissionAreaRadius)
            .KV("discoverRadius", world.DungeonDiscoverRadius).KV("dungeonRespawn", DungeonDefinition.BossRespawnSeconds)
            .KV("dungeonMaxPlayers", DungeonDefinition.MaxPlayers);
        j.Key("kingdoms").Arr();
        foreach (KingdomDefinition k in world.Kingdoms)
        {
            j.Obj().KV("id", k.Id.ToString()).KV("minLevel", k.MinLevel).KV("maxLevel", k.MaxLevel);
            j.Key("bounds"); Rect(j, k.Bounds);
            j.EndObj();
        }
        j.EndArr();
        j.Key("regions").Arr();
        foreach (RegionDefinition r in world.Regions)
        {
            j.Obj().KV("id", r.Id).KV("kingdom", r.Kingdom.ToString()).KV("kind", r.Kind.ToString()).KV("minLevel", r.MinLevel).KV("maxLevel", r.MaxLevel);
            j.Key("bounds"); Rect(j, r.Bounds);
            j.EndObj();
        }
        j.EndArr();
        j.Key("dungeons").Arr();
        foreach (DungeonDefinition d in world.Dungeons)
        {
            j.Obj().KV("id", d.Id).KV("village", d.VillageId).KV("rank", d.Rank.ToString()).KV("enemyKind", d.EnemyKind)
                .KV("enemyLevel", d.EnemyLevel).KV("bossLevel", d.BossLevel).KV("x", d.EntranceX).KV("z", d.EntranceZ);
            j.Key("areas").Arr();
            foreach (int a in d.EnemiesPerArea) j.Val(a);
            j.EndArr().EndObj();
        }
        j.EndArr();
        j.Key("spawns").Arr();
        foreach (SpawnGroup s in world.Spawns)
            j.Obj().KV("region", s.RegionId).KV("kind", s.EnemyKind).KV("minLevel", s.MinLevel).KV("maxLevel", s.MaxLevel)
                .KV("count", s.Count).KV("x", s.CenterX).KV("z", s.CenterZ).KV("radius", s.Radius).EndObj();
        j.EndArr();
        j.Key("fieldBosses").Arr();
        foreach (FieldBossDefinition b in world.FieldBosses)
            j.Obj().KV("id", b.Id).KV("region", b.RegionId).KV("level", b.Level).KV("x", b.X).KV("z", b.Z).KV("respawn", b.RespawnSeconds).EndObj();
        j.EndArr();
        j.Key("quests").Arr();
        foreach (ProgressionQuestDefinition q in world.ProgressionQuests)
            j.Obj().KV("id", q.Id).KV("kingdom", q.Kingdom.ToString()).KV("level", q.RequiredLevel).EndObj();
        j.EndArr();
        j.EndObj();

        // ---------- Valores de referência ----------
        // Fase 6: receitas e poderes das raças
        j.Key("recipes").Arr();
        foreach (Recipe rc in Crafting.CreateDefault())
        {
            j.Obj().KV("id", rc.Id).KV("out", rc.OutputId).KV("qty", rc.OutputQty).KV("gold", rc.Gold).KV("lvl", rc.MinLevel).Key("in").Arr();
            foreach (ItemDrop i in rc.Inputs) { j.Arr().Val(i.ItemId).Val(i.Quantity).EndArr(); }
            j.EndArr().EndObj();
        }
        j.EndArr();
        j.Key("powers").Obj().KV("formDuration", RacePowers.FormDuration).KV("formCooldown", RacePowers.FormCooldown).KV("formMana", RacePowers.FormMana);
        foreach (RaceId r in Enum.GetValues(typeof(RaceId)))
        {
            RacePower pw = RacePowers.For(r);
            j.Key(r.ToString()).Obj().KV("sup", pw.SupremeId).KV("dmg", pw.SupremeDamage).KV("rad", pw.SupremeRadius).KV("mana", pw.SupremeMana).KV("cd", pw.SupremeCooldown)
                .KV("atk", pw.FormAttack).KV("def", pw.FormDefense).KV("hp", pw.FormHealth).KV("spd", pw.FormSpeed).KV("fly", pw.FormFlight).EndObj();
        }
        j.EndObj();

        // Fase 6B: estilos de luta, supremes de arma/estilo e voo
        j.Key("styles").Arr();
        foreach (FightingStyle fs in FightingStyles.All)
        {
            WeaponProfile w = fs.Profile;
            j.Obj().KV("id", fs.Id).KV("learn", fs.Learn.ToString()).KV("lvl", fs.MinLevel).KV("gold", fs.Gold).KV("kingdom", fs.MasterKingdom.ToString()).KV("scroll", fs.ScrollId)
                .Key("profile").Obj().KV("damage", w.DamageScale).KV("cooldown", w.CooldownScale).KV("stamina", w.StaminaCost).KV("mana", w.ManaCost).KV("range", w.Range).KV("ranged", w.Ranged).KV("magic", w.Magic).EndObj();
            WriteSup(j.Key("sup"), fs.Supreme);
            j.EndObj();
        }
        j.EndArr();
        j.Key("weaponSupremes").Obj();
        foreach (KeyValuePair<WeaponType, SupremeDef> kv in WeaponSupremes.AllTypes) WriteSup(j.Key(kv.Key.ToString()), kv.Value);
        j.EndObj();
        j.Key("flight").Obj().KV("maxAlt", FlightRules.MaxAltitude).KV("climb", FlightRules.ClimbSpeed).KV("stamina", FlightRules.StaminaPerSecond)
            .KV("speed", FlightRules.SpeedBonus).KV("airborne", FlightRules.AirborneAbove).KV("coneHalf", SupremeArea.ConeHalfAngle).KV("lineHalf", SupremeArea.LineHalfWidth).EndObj();

        j.Key("languages").Arr();
        foreach (LanguageInfo l in Languages.All) j.Obj().KV("code", l.Code).KV("name", l.NativeName).KV("rtl", l.RightToLeft).KV("font", l.Font).EndObj();
        j.EndArr();
        j.Key("golden").Obj();
        // geometria das supremes: casos de referência (o JS precisa dar o mesmo resultado)
        j.Key("supHits").Arr();
        {
            Random gr = new Random(7);
            List<SupremeDef> defs = new List<SupremeDef>();
            foreach (FightingStyle fs in FightingStyles.All) defs.Add(fs.Supreme);
            foreach (KeyValuePair<WeaponType, SupremeDef> kv in WeaponSupremes.AllTypes) defs.Add(kv.Value);
            foreach (SupremeDef d in defs)
                for (int k = 0; k < 12; k++)
                {
                    float yaw = (float)(gr.NextDouble() * 6.28 - 3.14), ex = (float)(gr.NextDouble() * 24 - 12), ez = (float)(gr.NextDouble() * 24 - 12), r = (float)(0.4 + gr.NextDouble());
                    j.Arr().Val(d.Id).Val(yaw).Val(ex).Val(ez).Val(r).Val(SupremeArea.Hits(d, 0, 0, yaw, ex, ez, r)).EndArr();
                }
        }
        j.EndArr();
        j.Key("xpToNext").Arr();
        for (int l = 1; l <= GameRules.MaxLevel; l++) j.Val(XpCurve.ToNext(l));
        j.EndArr();
        int[] levels = { 1, 2, 3, 5, 8, 10, 25, 50, 250, 300, 360 };
        j.Key("byLevel").Arr();
        foreach (int l in levels)
        {
            EnemyStats es = EnemyScaling.For(l), bs = BossScaling.For(l);
            j.Obj().KV("level", l).KV("enemyXp", KillRewards.EnemyXp(l)).KV("enemyGold", KillRewards.EnemyGold(l))
                .KV("bossXp", KillRewards.BossXp(l)).KV("bossGold", KillRewards.BossGold(l))
                .KV("enemyHealth", es.Health).KV("enemyAttack", es.Attack).KV("enemyDefense", es.Defense)
                .KV("bossHealth", bs.Health).KV("bossAttack", bs.Attack).KV("bossDefense", bs.Defense)
                .KV("demonicBossRubies", DemonicRules.BossRubies(l)).EndObj();
        }
        j.EndArr();

        j.Key("upgrade").Arr();
        foreach (ItemRarity r in (ItemRarity[])Enum.GetValues(typeof(ItemRarity)))
            for (int lvl = 1; lvl <= UpgradeRules.MaxLevel; lvl++)
                j.Obj().KV("rarity", r.ToString()).KV("level", lvl).KV("gold", UpgradeRules.GoldCost(r, lvl))
                    .KV("material", UpgradeRules.MaterialFor(lvl)).KV("count", UpgradeRules.MaterialCount(r, lvl))
                    .KV("mult", UpgradeRules.StatMultiplier(lvl)).EndObj();
        j.EndArr();

        // Personagens de exemplo -> atributos derivados
        j.Key("stats").Arr();
        object[][] cases =
        {
            new object[] { RaceId.Human, 1, 0, new[] { 0, 0, 0, 0, 0, 0, 0 }, null, 0, PotionSize.Small, false },
            new object[] { RaceId.Orc, 12, 3, new[] { 30, 20, 5, 5, 0, 0, 0 }, ItemIds.GiantAxe, 4, PotionSize.Medium, true },
            new object[] { RaceId.Elf, 60, 7, new[] { 10, 50, 20, 40, 120, 50, 10 }, ItemIds.CelestialBow, 10, PotionSize.Large, true },
            new object[] { RaceId.Angel, 200, 10, new[] { 100, 300, 100, 200, 200, 50, 50 }, ItemIds.CelestialBow, 2, PotionSize.ExtraLarge, false },
            new object[] { RaceId.Demon, 33, 5, new[] { 80, 40, 20, 10, 5, 5, 5 }, ItemIds.ShadowScythe, 7, PotionSize.Small, true },
            new object[] { RaceId.Dragon, 5, 1, new[] { 5, 10, 10, 0, 0, 0, 0 }, ItemIds.OakStaff, 0, PotionSize.Medium, false }
        };
        foreach (object[] cs in cases)
        {
            RaceId race = (RaceId)cs[0];
            int level = (int)cs[1], stage = (int)cs[2];
            int[] attrs = (int[])cs[3];
            string weapon = (string)cs[4];
            int upgrade = (int)cs[5];
            PotionSize size = (PotionSize)cs[6];
            bool buffs = (bool)cs[7];

            CharacterProfile p = new CharacterProfile(race);
            long need = 0;
            for (int l = 1; l < level; l++) need += XpCurve.ToNext(l);
            p.GainXp(need, XpCurve.ToNext);
            for (int a = 0; a < attrs.Length; a++) if (attrs[a] > 0) p.TryAllocate((AttributeType)a, attrs[a]);
            int gems = 1000;
            for (int s = 0; s < stage; s++) p.Evolution.TryEvolve(ref gems);
            Equipment eq = new Equipment();
            if (weapon != null) eq.ForceEquip(new ItemStack(weapon, 1, upgrade), items);
            eq.ForceEquip(new ItemStack(ItemIds.ChainArmor, 1, upgrade / 2), items);
            eq.ForceEquip(new ItemStack(ItemIds.MageCloak, 1, 1), items);
            BuffSet b = new BuffSet();
            if (buffs)
            {
                b.Apply(PotionEffect.Strength, PotionRules.Magnitude(size), 60f);
                b.Apply(PotionEffect.Speed, PotionRules.Magnitude(PotionSize.Small), 60f);
                b.Apply(PotionEffect.Resistance, PotionRules.Magnitude(PotionSize.Large), 60f);
            }
            j.Obj().KV("race", race.ToString()).KV("level", p.Level).KV("stage", p.Evolution.Stage).KV("weapon", weapon).KV("upgrade", upgrade)
                .KV("armorUpgrade", upgrade / 2).KV("buffs", buffs).KV("strengthPotion", size.ToString());
            j.Key("attrs").Arr();
            for (int a = 0; a < 7; a++) j.Val(p.Attributes.Get((AttributeType)a));
            j.EndArr();
            j.Key("result"); Stats(j, StatCalculator.Compute(p, eq, items, b));
            j.EndObj();
        }
        j.EndArr();

        // Sequência de combate: a prévia repete e compara
        j.Key("combat").Arr();
        Combatant c = new Combatant(100f, 100f, 50f, 10f, 5f, cfg);
        string[][] ops =
        {
            new[] { "attack" }, new[] { "tick", "0.4" }, new[] { "attack" }, new[] { "tick", "0.4" }, new[] { "attack" },
            new[] { "tick", "1.0" }, new[] { "block", "1" }, new[] { "hit", "20" }, new[] { "tick", "0.5" }, new[] { "hit", "20" },
            new[] { "block", "0" }, new[] { "tick", "1.0" }, new[] { "dodge" }, new[] { "hit", "30" }, new[] { "tick", "1.0" },
            new[] { "hit", "30" }, new[] { "weapon", "Staff" }, new[] { "tick", "0.5" }, new[] { "weapon", "Greatsword" },
            new[] { "tick", "2.0" }, new[] { "sprint", "0.5" }, new[] { "tick", "0.2" }, new[] { "sprint", "0.5" }, new[] { "tick", "1.5" },
            new[] { "block", "1" }, new[] { "tick", "0.3" }, new[] { "hit", "500" }, new[] { "block", "0" },
            new[] { "hit", "90" }, new[] { "hit", "90" }
        };
        foreach (string[] op in ops)
        {
            j.Obj().KV("op", op[0]).KV("arg", op.Length > 1 ? op[1] : null);
            float mult = 0f;
            bool ok = true;
            string outcome = null;
            float dmg = 0f;
            switch (op[0])
            {
                case "attack": ok = c.TryAttack(out mult); break;
                case "weapon": ok = c.TryAttack(WeaponProfile.For((WeaponType)Enum.Parse(typeof(WeaponType), op[1])), out mult); break;
                case "tick": c.Tick(float.Parse(op[1], CultureInfo.InvariantCulture)); break;
                case "dodge": ok = c.TryDodge(); break;
                case "sprint": ok = c.TickSprint(float.Parse(op[1], CultureInfo.InvariantCulture), true, true); break;
                case "block": c.SetBlocking(op[1] == "1"); break;
                case "hit":
                    HitResult hr = c.ReceiveHit(float.Parse(op[1], CultureInfo.InvariantCulture));
                    outcome = hr.Outcome.ToString(); dmg = hr.DamageTaken; break;
            }
            j.KV("ok", ok).KV("mult", mult).KV("outcome", outcome).KV("damage", dmg)
                .KV("health", c.Health).KV("stamina", c.Stamina).KV("mana", c.Mana).EndObj();
        }
        j.EndArr();

        // Saves (SaveCodec): a prévia online carrega e precisa chegar nos mesmos atributos
        j.Key("saves").Arr();
        foreach (int seed in new[] { 7, 77, 777, 7777 })
        {
            SeededRandomSource srng = new SeededRandomSource(seed);
            PlayerState sp = PlayerState.CreateNew(races, items, srng);
            sp.GrantXpAndGold(XpCurve.ToNext(1) * (seed % 5 + 1) + seed, seed * 3);
            sp.TryAllocate(AttributeType.Strength, sp.Profile.UnspentPoints / 2);
            sp.TryAllocate((AttributeType)(seed % 7), sp.Profile.UnspentPoints);
            sp.Inventory.Add(sp.Race.GemItemId, 6 * (seed % 3 + 1));
            sp.TryEvolve();
            for (int i = 0; i < sp.Inventory.Capacity; i++)
            {
                ItemStack s = sp.Inventory.Get(i);
                if (s != null && items.Get(s.ItemId).Kind == ItemKind.Potion) { sp.UseItem(i); break; }
            }
            sp.UpgradeEquipped(EquipSlot.Weapon);
            j.Obj().Key("save").RawJson(Json.Serialize(SaveCodec.Capture(sp))).Key("result");
            Stats(j, sp.ComputeStats());
            j.EndObj();
        }
        j.EndArr();

        // Regiões em pontos do mapa
        j.Key("regionAt").Arr();
        for (float x = -170f; x <= 170f; x += 17f)
            for (float z = -170f; z <= 410f; z += 23f)
            {
                RegionDefinition r = world.RegionAt(x, z);
                KingdomDefinition k = world.KingdomAt(x, z);
                j.Obj().KV("x", x).KV("z", z).KV("region", r == null ? null : r.Id).KV("kingdom", k == null ? null : k.Id.ToString()).EndObj();
            }
        j.EndArr();
        j.EndObj();

        j.EndObj();
        File.WriteAllText(outPath, j.ToString(), new UTF8Encoding(false));
        Console.WriteLine("Exportado: " + outPath);
        return 0;
}
}
