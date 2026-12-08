using System;
using System.Collections.Generic;

namespace Nexoria.Core
{
    // =====================================================================
    // CRAFTING (receitas configuráveis: armas, armaduras, poções, materiais)
    // =====================================================================
    public sealed class Recipe
    {
        public string Id, OutputId;
        public int OutputQty = 1, MinLevel = 1;
        public long Gold;
        public readonly List<ItemDrop> Inputs = new List<ItemDrop>();
        public Recipe(string id, string output, int qty, long gold, int minLevel, params object[] inputs)
        {
            Id = id; OutputId = output; OutputQty = qty; Gold = gold; MinLevel = minLevel;
            for (int i = 0; i + 1 < inputs.Length; i += 2) Inputs.Add(new ItemDrop((string)inputs[i], (int)inputs[i + 1]));
        }
    }

    public enum CraftResult { Ok, UnknownRecipe, LevelTooLow, NotEnoughGold, NotEnoughMaterials, InventoryFull }

    public static class Crafting
    {
        public static List<Recipe> CreateDefault()
        {
            string ore = ItemIds.IronOre, crystal = ItemIds.MagicCrystal;
            return new List<Recipe>
            {
                new Recipe("rcp_crystal", crystal, 1, 20, 1, ore, 10),
                new Recipe("rcp_potion_str_s", "potion_strength_small", 2, 30, 1, ore, 3),
                new Recipe("rcp_potion_spd_s", "potion_speed_small", 2, 30, 1, ore, 3),
                new Recipe("rcp_potion_res_m", "potion_resistance_medium", 1, 120, 10, ore, 5, crystal, 1),
                new Recipe("rcp_potion_str_l", "potion_strength_large", 1, 400, 25, crystal, 3),
                new Recipe("rcp_steel_sword", ItemIds.SteelSword, 1, 300, 5, ore, 25),
                new Recipe("rcp_chain", "arm_chain", 1, 350, 8, ore, 30),
                new Recipe("rcp_knight", ItemIds.KnightArmor, 1, 2500, 20, ore, 60, crystal, 10),
                new Recipe("rcp_mage_cloak", ItemIds.MageCloak, 1, 2000, 18, crystal, 12),
                new Recipe("rcp_moon_katana", ItemIds.MoonKatana, 1, 3000, 22, ore, 40, crystal, 15),
                new Recipe("rcp_rune_staff", "wpn_rune_staff", 1, 3000, 22, crystal, 25),
            };
        }

        public static CraftResult TryCraft(PlayerState p, Recipe r, ItemCatalog items)
        {
            if (r == null || !items.Has(r.OutputId)) return CraftResult.UnknownRecipe;
            if (p.Profile.Level < r.MinLevel) return CraftResult.LevelTooLow;
            if (p.Profile.Wallet.Gold < r.Gold) return CraftResult.NotEnoughGold;
            foreach (ItemDrop i in r.Inputs) if (p.Inventory.CountOf(i.ItemId) < i.Quantity) return CraftResult.NotEnoughMaterials;
            if (!p.Inventory.CanFit(r.OutputId, r.OutputQty, items)) return CraftResult.InventoryFull;
            foreach (ItemDrop i in r.Inputs) p.Inventory.TryRemove(i.ItemId, i.Quantity);
            p.Profile.Wallet.Gold -= r.Gold;
            p.Inventory.Add(r.OutputId, r.OutputQty);
            return CraftResult.Ok;
        }
    }

    // =====================================================================
    // SUPER EVOLUÇÃO (etapa 10) e SUPREMES (etapa 5) — uma por raça
    // =====================================================================
    public sealed class RacePower
    {
        public string SupremeId;
        public float SupremeDamage, SupremeRadius, SupremeMana, SupremeCooldown;
        public float FormAttack = 1f, FormDefense = 1f, FormHealth = 1f, FormSpeed = 1f;
        public bool FormFlight;
    }

    public static class RacePowers
    {
        public const float FormDuration = 30f, FormCooldown = 180f, FormMana = 40f;
        static readonly Dictionary<RaceId, RacePower> P = new Dictionary<RaceId, RacePower>
        {
            // Super Humano Evoluído: +70% em todos os atributos (prompt, seção 10)
            { RaceId.Human, new RacePower { SupremeId = "sup_human_resolve", SupremeDamage = 3.0f, SupremeRadius = 3.5f, SupremeMana = 30, SupremeCooldown = 20, FormAttack = 1.7f, FormDefense = 1.7f, FormHealth = 1.7f, FormSpeed = 1.7f } },
            { RaceId.Elf, new RacePower { SupremeId = "sup_elf_starfall", SupremeDamage = 3.4f, SupremeRadius = 5f, SupremeMana = 35, SupremeCooldown = 22, FormAttack = 1.6f, FormSpeed = 1.5f, FormDefense = 1.2f, FormHealth = 1.2f } },
            { RaceId.Orc, new RacePower { SupremeId = "sup_orc_quake", SupremeDamage = 3.6f, SupremeRadius = 4f, SupremeMana = 35, SupremeCooldown = 22, FormAttack = 1.7f, FormHealth = 1.5f, FormDefense = 1.3f } },
            { RaceId.BeastHumanoid, new RacePower { SupremeId = "sup_beast_frenzy", SupremeDamage = 3.4f, SupremeRadius = 3.5f, SupremeMana = 30, SupremeCooldown = 20, FormAttack = 1.6f, FormSpeed = 1.6f, FormHealth = 1.2f } },
            { RaceId.Vampire, new RacePower { SupremeId = "sup_vampire_crimson", SupremeDamage = 3.8f, SupremeRadius = 4f, SupremeMana = 40, SupremeCooldown = 24, FormAttack = 1.7f, FormHealth = 1.5f, FormSpeed = 1.3f, FormDefense = 1.3f } },
            { RaceId.Dragon, new RacePower { SupremeId = "sup_dragon_breath", SupremeDamage = 4.0f, SupremeRadius = 6f, SupremeMana = 45, SupremeCooldown = 25, FormAttack = 1.8f, FormDefense = 1.5f, FormHealth = 1.5f, FormSpeed = 1.3f, FormFlight = true } },
            { RaceId.Angel, new RacePower { SupremeId = "sup_angel_judgment", SupremeDamage = 4.4f, SupremeRadius = 6f, SupremeMana = 45, SupremeCooldown = 25, FormAttack = 1.8f, FormDefense = 1.7f, FormHealth = 1.7f, FormSpeed = 1.5f } },
            { RaceId.Demon, new RacePower { SupremeId = "sup_demon_hellfire", SupremeDamage = 4.4f, SupremeRadius = 6f, SupremeMana = 45, SupremeCooldown = 25, FormAttack = 2.0f, FormDefense = 1.6f, FormHealth = 1.6f, FormSpeed = 1.4f } },
        };
        public static RacePower For(RaceId r) { return P[r]; }
    }

    public enum PowerResult { Ok, Locked, Cooldown, NoMana, AlreadyActive, Dead }

    /// <summary>Estado das habilidades especiais de um jogador (recargas e forma ativa). Tempo em segundos.</summary>
    public sealed class PowerState
    {
        public float SupremeCooldown, FormCooldown, FormLeft, ArmCooldown;
        public bool FormActive { get { return FormLeft > 0f; } }
        // Voo (só Dragão na super evolução)
        public bool Flying;
        public float Altitude;
        public bool Airborne { get { return Altitude > FlightRules.AirborneAbove; } }

        public void Tick(float dt)
        {
            SupremeCooldown = Math.Max(0, SupremeCooldown - dt);
            FormCooldown = Math.Max(0, FormCooldown - dt);
            FormLeft = Math.Max(0, FormLeft - dt);
            ArmCooldown = Math.Max(0, ArmCooldown - dt);
        }

        /// <summary>Suprema da arma equipada ou, sem arma, do estilo de luta ativo (evolução 5).</summary>
        public PowerResult TryArmSupreme(PlayerState p, Combatant body, out SupremeDef def)
        {
            ItemDefinition w = p.EquippedWeapon;
            FightingStyle st = FightingStyles.Get(p.Style);
            def = w != null ? WeaponSupremes.For(w.Weapon) : (st ?? FightingStyles.Get(FightingStyles.Default)).Supreme;
            if (body.IsDead) return PowerResult.Dead;
            if (!p.Profile.Evolution.SupremeUnlocked) return PowerResult.Locked;
            if (ArmCooldown > 0) return PowerResult.Cooldown;
            if (!body.TrySpendMana(def.Mana)) return PowerResult.NoMana;
            ArmCooldown = def.Cooldown;
            return PowerResult.Ok;
        }

        /// <summary>Liga/desliga o voo. Só com a forma ativa de uma raça que voa.</summary>
        public PowerResult ToggleFlight(PlayerState p, Combatant body)
        {
            if (body.IsDead) return PowerResult.Dead;
            if (Flying) { Flying = false; return PowerResult.Ok; }
            if (!RacePowers.For(p.Profile.Race).FormFlight || !FormActive) return PowerResult.Locked;
            if (body.Stamina <= 1f) return PowerResult.NoMana;
            Flying = true;
            return PowerResult.Ok;
        }

        /// <summary>Sobe/desce e gasta stamina. Pousa sozinho se a forma acabar ou a stamina zerar.</summary>
        public void TickFlight(Combatant body, float dt)
        {
            if (Flying && (!FormActive || body.IsDead || !body.DrainStamina(FlightRules.StaminaPerSecond * dt))) Flying = false;
            float target = Flying ? FlightRules.MaxAltitude : 0f;
            if (Altitude < target) Altitude = Math.Min(target, Altitude + FlightRules.ClimbSpeed * dt);
            else if (Altitude > target) Altitude = Math.Max(target, Altitude - FlightRules.ClimbSpeed * 1.5f * dt);
        }

        /// <summary>Supreme da raça (desbloqueia na evolução 5). Devolve o multiplicador de dano em área.</summary>
        public PowerResult TrySupreme(PlayerState p, Combatant body, out RacePower power)
        {
            power = RacePowers.For(p.Profile.Race);
            if (body.IsDead) return PowerResult.Dead;
            if (!p.Profile.Evolution.SupremeUnlocked) return PowerResult.Locked;
            if (SupremeCooldown > 0) return PowerResult.Cooldown;
            if (!body.TrySpendMana(power.SupremeMana)) return PowerResult.NoMana;
            SupremeCooldown = power.SupremeCooldown;
            return PowerResult.Ok;
        }

        /// <summary>Super evolução (desbloqueia na evolução 10): forma temporária com bônus de atributos.</summary>
        public PowerResult TryForm(PlayerState p, Combatant body)
        {
            if (body.IsDead) return PowerResult.Dead;
            if (!p.Profile.Evolution.SuperEvolutionUnlocked) return PowerResult.Locked;
            if (FormActive) return PowerResult.AlreadyActive;
            if (FormCooldown > 0) return PowerResult.Cooldown;
            if (!body.TrySpendMana(RacePowers.FormMana)) return PowerResult.NoMana;
            FormLeft = RacePowers.FormDuration; FormCooldown = RacePowers.FormCooldown + RacePowers.FormDuration;
            return PowerResult.Ok;
        }

        /// <summary>Atributos com a forma aplicada (quando ativa).</summary>
        public DerivedStats Apply(DerivedStats s, RaceId race)
        {
            if (!FormActive) return s;
            RacePower f = RacePowers.For(race);
            s.Attack *= f.FormAttack; s.MagicPower *= f.FormAttack; s.Defense *= f.FormDefense; s.MagicResist *= f.FormDefense;
            s.MaxHealth *= f.FormHealth; s.MoveSpeedMultiplier *= f.FormSpeed;
            if (Flying) s.MoveSpeedMultiplier *= FlightRules.SpeedBonus;
            return s;
        }
    }

    // =====================================================================
    // GUILDAS (grupos com nome, símbolo, brasão e membros; sem território)
    // =====================================================================
    public enum GuildResult { Ok, BadName, NameTaken, AlreadyInGuild, NotInGuild, NotLeader, Full, NoInvite, NotFound }

    public sealed class Guild
    {
        public const int MaxMembers = 30;
        public string Name, Symbol, Color, Leader;
        public readonly List<string> Members = new List<string>();
    }

    public sealed class GuildService
    {
        public static readonly string[] Symbols = { "sword", "shield", "dragon", "moon", "sun", "wolf", "crown", "flame" };
        public readonly Dictionary<string, Guild> ByName = new Dictionary<string, Guild>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Guild> _of = new Dictionary<string, Guild>();
        readonly Dictionary<string, string> _invites = new Dictionary<string, string>();
        public int Version;

        public Guild Of(string player) { Guild g; return player != null && _of.TryGetValue(player, out g) ? g : null; }

        public GuildResult Create(string leader, string name, string symbol, string color)
        {
            if (name == null || name.Trim().Length < 3 || name.Trim().Length > 20) return GuildResult.BadName;
            name = name.Trim();
            foreach (char c in name) if (!char.IsLetterOrDigit(c) && c != ' ' && c != '_') return GuildResult.BadName;
            if (Of(leader) != null) return GuildResult.AlreadyInGuild;
            if (ByName.ContainsKey(name)) return GuildResult.NameTaken;
            if (Array.IndexOf(Symbols, symbol) < 0) symbol = Symbols[0];
            if (color == null || color.Length != 7 || color[0] != '#') color = "#d8b45a";
            Guild g = new Guild { Name = name, Symbol = symbol, Color = color, Leader = leader };
            g.Members.Add(leader); ByName[name] = g; _of[leader] = g; Version++;
            return GuildResult.Ok;
        }

        public GuildResult Invite(string leader, string target)
        {
            Guild g = Of(leader);
            if (g == null) return GuildResult.NotInGuild;
            if (g.Leader != leader) return GuildResult.NotLeader;
            if (Of(target) != null) return GuildResult.AlreadyInGuild;
            if (g.Members.Count >= Guild.MaxMembers) return GuildResult.Full;
            _invites[target] = g.Name;
            return GuildResult.Ok;
        }

        public GuildResult Accept(string player)
        {
            string n; Guild g;
            if (!_invites.TryGetValue(player, out n)) return GuildResult.NoInvite;
            _invites.Remove(player);
            if (!ByName.TryGetValue(n, out g)) return GuildResult.NotFound;
            if (Of(player) != null) return GuildResult.AlreadyInGuild;
            if (g.Members.Count >= Guild.MaxMembers) return GuildResult.Full;
            g.Members.Add(player); _of[player] = g; Version++;
            return GuildResult.Ok;
        }

        public string PendingInvite(string player) { string n; return _invites.TryGetValue(player, out n) ? n : null; }

        public GuildResult Leave(string player)
        {
            Guild g = Of(player);
            if (g == null) return GuildResult.NotInGuild;
            g.Members.Remove(player); _of.Remove(player); Version++;
            if (g.Members.Count == 0) ByName.Remove(g.Name);
            else if (g.Leader == player) g.Leader = g.Members[0];
            return GuildResult.Ok;
        }

        public GuildResult Kick(string leader, string target)
        {
            Guild g = Of(leader);
            if (g == null) return GuildResult.NotInGuild;
            if (g.Leader != leader) return GuildResult.NotLeader;
            if (target == leader || Of(target) != g) return GuildResult.NotFound;
            return Leave(target);
        }

        public void Restore(Guild g) { ByName[g.Name] = g; foreach (string m in g.Members) _of[m] = g; }
    }

    // =====================================================================
    // RANKINGS e CONQUISTAS
    // =====================================================================
    public sealed class RankEntry { public string Name; public long Value; }

    public static class Rankings
    {
        public static readonly string[] Categories = { "level", "pvp", "bosses", "wealth", "evolution" };

        public static long ValueOf(string cat, PlayerState p)
        {
            switch (cat)
            {
                case "level": return p.Profile.Level * 1000000000L + p.Profile.Xp;
                case "pvp": return p.Counters.PvpWins;
                case "bosses": return p.Counters.BossKills;
                case "wealth": return p.Profile.Wallet.Gold;
                case "evolution": return p.Profile.Evolution.Stage;
            }
            return 0;
        }

        public static List<RankEntry> Top(string cat, IEnumerable<KeyValuePair<string, PlayerState>> players, int n = 20)
        {
            List<RankEntry> l = new List<RankEntry>();
            foreach (KeyValuePair<string, PlayerState> kv in players) l.Add(new RankEntry { Name = kv.Key, Value = ValueOf(cat, kv.Value) });
            l.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Name, b.Name));
            if (l.Count > n) l.RemoveRange(n, l.Count - n);
            return l;
        }
    }

    /// <summary>Contadores para rankings e conquistas (salvos com o personagem).</summary>
    public sealed class PlayerCounters
    {
        public long EnemyKills, BossKills, PvpWins, Crafted;
    }

    public static class Achievements
    {
        // id, condição -> título
        public static readonly string[] Ids = { "ach_first_blood", "ach_hunter", "ach_boss_slayer", "ach_duelist", "ach_crafter", "ach_evolved", "ach_super", "ach_rich", "ach_lv50" };

        public static bool Has(string id, PlayerState p)
        {
            switch (id)
            {
                case "ach_first_blood": return p.Counters.EnemyKills >= 1;
                case "ach_hunter": return p.Counters.EnemyKills >= 500;
                case "ach_boss_slayer": return p.Counters.BossKills >= 10;
                case "ach_duelist": return p.Counters.PvpWins >= 10;
                case "ach_crafter": return p.Counters.Crafted >= 10;
                case "ach_evolved": return p.Profile.Evolution.Stage >= 5;
                case "ach_super": return p.Profile.Evolution.Stage >= RacialEvolution.MaxStage;
                case "ach_rich": return p.Profile.Wallet.Gold >= 100000;
                case "ach_lv50": return p.Profile.Level >= 50;
            }
            return false;
        }
    }
}
