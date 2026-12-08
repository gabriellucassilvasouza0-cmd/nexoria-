using System;
using System.Collections.Generic;

namespace Nexoria.Core
{
    /// <summary>Raridades de item definidas no prompt (seção 34).</summary>
    public enum ItemRarity { Common = 0, Uncommon = 1, Rare = 2, Epic = 3, Legendary = 4, Mythic = 5 }

    /// <summary>Weapon/Armor/Cloak têm o mesmo valor numérico de <see cref="EquipSlot"/>.</summary>
    public enum ItemKind { Weapon = 0, Armor = 1, Cloak = 2, Potion = 3, RaceGem = 4, Material = 5 }

    public enum EquipSlot { Weapon = 0, Armor = 1, Cloak = 2 }

    /// <summary>
    /// Armas do prompt (seção 16). Sem lanças, bestas e escudos.
    /// Scythe existe só porque o prompt nomeia a lendária "Shadow Scythe" (ver DECISIONS_PENDING).
    /// </summary>
    public enum WeaponType { Sword, Greatsword, Katana, Axe, Hammer, Dagger, Bow, Staff, Grimoire, Scythe }

    public enum PotionEffect { Strength = 0, Speed = 1, Resistance = 2 }
    public enum PotionSize { Small = 0, Medium = 1, Large = 2, ExtraLarge = 3 }

    public static class ItemIds
    {
        public const string IronSword = "wpn_iron_sword";
        public const string IronGreatsword = "wpn_iron_greatsword";
        public const string IronKatana = "wpn_iron_katana";
        public const string IronAxe = "wpn_iron_axe";
        public const string IronHammer = "wpn_iron_hammer";
        public const string IronDagger = "wpn_iron_dagger";
        public const string HuntingBow = "wpn_hunting_bow";
        public const string OakStaff = "wpn_oak_staff";
        public const string ApprenticeGrimoire = "wpn_apprentice_grimoire";
        public const string SteelSword = "wpn_steel_sword";
        public const string MoonKatana = "wpn_moon_katana";
        public const string RuneStaff = "wpn_rune_staff";

        public const string SuperFireSword = "lgd_super_fire_sword";
        public const string ShadowScythe = "lgd_shadow_scythe";
        public const string CelestialBow = "lgd_celestial_bow";
        public const string GiantAxe = "lgd_giant_axe";

        public const string LeatherArmor = "arm_leather";
        public const string ChainArmor = "arm_chain";
        public const string KnightArmor = "arm_knight";
        public const string TravelerCloak = "clk_traveler";
        public const string MageCloak = "clk_mage";
        public const string MysticCloak = "clk_mystic";

        public const string IronOre = "mat_iron_ore";
        public const string BeastHide = "mat_beast_hide";
        public const string MagicCrystal = "mat_magic_crystal";

        public static readonly string[] LegendaryWeapons = { SuperFireSword, ShadowScythe, CelestialBow, GiantAxe };
        /// <summary>"Armaduras raras e mantos místicos" que Bosses podem dropar (seção 26).</summary>
        public static readonly string[] BossRareGear = { KnightArmor, MysticCloak };

        public static string Potion(PotionEffect e, PotionSize s)
        {
            return "potion_" + e.ToString().ToLowerInvariant() + "_" + s.ToString().ToLowerInvariant();
        }
    }

    public sealed class ItemDefinition
    {
        public readonly string Id;
        public readonly ItemKind Kind;
        public readonly ItemRarity Rarity;
        public readonly int MaxStack;
        /// <summary>Vinculado à conta: não pode ser vendido nem trocado (itens exclusivos de evento).</summary>
        public readonly bool AccountBound;
        /// <summary>Preço de venda para NPC, em ouro.</summary>
        public readonly long SellPrice;

        public WeaponType Weapon { get; private set; }
        public float Attack { get; private set; }
        public float Magic { get; private set; }
        public float Defense { get; private set; }
        public float Health { get; private set; }
        public PotionEffect PotionEffect { get; private set; }
        public PotionSize PotionSize { get; private set; }
        public RaceId GemRace { get; private set; }

        public bool IsEquipment { get { return Kind == ItemKind.Weapon || Kind == ItemKind.Armor || Kind == ItemKind.Cloak; } }
        public EquipSlot Slot { get { return (EquipSlot)(int)Kind; } }
        public bool Stackable { get { return MaxStack > 1; } }
        public bool Tradeable { get { return !AccountBound; } }

        private ItemDefinition(string id, ItemKind kind, ItemRarity rarity, int maxStack, bool bound, long sellPrice)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("id");
            if (maxStack < 1) throw new ArgumentOutOfRangeException("maxStack");
            if (sellPrice < 0) throw new ArgumentOutOfRangeException("sellPrice");
            Id = id; Kind = kind; Rarity = rarity; MaxStack = maxStack; AccountBound = bound; SellPrice = sellPrice;
        }

        public static ItemDefinition MakeWeapon(string id, ItemRarity r, WeaponType type, float attack, float magic, long sell, bool bound = false)
        {
            ItemDefinition d = new ItemDefinition(id, ItemKind.Weapon, r, 1, bound, sell);
            d.Weapon = type; d.Attack = attack; d.Magic = magic;
            return d;
        }

        public static ItemDefinition MakeArmor(string id, ItemRarity r, float defense, float health, long sell, bool bound = false)
        {
            ItemDefinition d = new ItemDefinition(id, ItemKind.Armor, r, 1, bound, sell);
            d.Defense = defense; d.Health = health;
            return d;
        }

        public static ItemDefinition MakeCloak(string id, ItemRarity r, float defense, float magic, long sell, bool bound = false)
        {
            ItemDefinition d = new ItemDefinition(id, ItemKind.Cloak, r, 1, bound, sell);
            d.Defense = defense; d.Magic = magic;
            return d;
        }

        public static ItemDefinition MakePotion(PotionEffect e, PotionSize s, long sell)
        {
            ItemRarity r = s == PotionSize.Small ? ItemRarity.Common
                : s == PotionSize.Medium ? ItemRarity.Uncommon
                : s == PotionSize.Large ? ItemRarity.Rare : ItemRarity.Epic;
            ItemDefinition d = new ItemDefinition(ItemIds.Potion(e, s), ItemKind.Potion, r, 99, false, sell);
            d.PotionEffect = e; d.PotionSize = s;
            return d;
        }

        public static ItemDefinition MakeGem(string id, RaceId race, long sell)
        {
            ItemDefinition d = new ItemDefinition(id, ItemKind.RaceGem, ItemRarity.Rare, 999, false, sell);
            d.GemRace = race;
            return d;
        }

        public static ItemDefinition MakeMaterial(string id, ItemRarity r, long sell)
        {
            return new ItemDefinition(id, ItemKind.Material, r, 999, false, sell);
        }
    }

    public sealed class ItemCatalog
    {
        private readonly Dictionary<string, ItemDefinition> _byId = new Dictionary<string, ItemDefinition>();
        private readonly List<ItemDefinition> _all = new List<ItemDefinition>();

        public ItemCatalog(IEnumerable<ItemDefinition> items)
        {
            if (items == null) throw new ArgumentNullException("items");
            foreach (ItemDefinition d in items)
            {
                if (_byId.ContainsKey(d.Id)) throw new ArgumentException("Item duplicado: " + d.Id);
                _byId.Add(d.Id, d);
                _all.Add(d);
            }
        }

        public IList<ItemDefinition> All { get { return _all.AsReadOnly(); } }
        public bool Has(string id) { return id != null && _byId.ContainsKey(id); }

        public ItemDefinition Get(string id)
        {
            ItemDefinition d;
            if (id == null || !_byId.TryGetValue(id, out d)) throw new KeyNotFoundException("Item não cadastrado: " + id);
            return d;
        }

        public List<ItemDefinition> Find(ItemKind kind, ItemRarity rarity)
        {
            List<ItemDefinition> list = new List<ItemDefinition>();
            foreach (ItemDefinition d in _all) if (d.Kind == kind && d.Rarity == rarity) list.Add(d);
            return list;
        }

        /// <summary>
        /// Catálogo do protótipo. Atributos e preços são PLACEHOLDERS de balanceamento.
        /// As 4 lendárias e seus nomes vêm do prompt (seção 16).
        /// </summary>
        public static ItemCatalog CreateDefault(RaceCatalog races)
        {
            List<ItemDefinition> l = new List<ItemDefinition>
            {
                ItemDefinition.MakeWeapon(ItemIds.IronSword, ItemRarity.Common, WeaponType.Sword, 8, 0, 20),
                ItemDefinition.MakeWeapon(ItemIds.IronGreatsword, ItemRarity.Common, WeaponType.Greatsword, 12, 0, 20),
                ItemDefinition.MakeWeapon(ItemIds.IronKatana, ItemRarity.Common, WeaponType.Katana, 9, 0, 20),
                ItemDefinition.MakeWeapon(ItemIds.IronAxe, ItemRarity.Common, WeaponType.Axe, 10, 0, 20),
                ItemDefinition.MakeWeapon(ItemIds.IronHammer, ItemRarity.Common, WeaponType.Hammer, 12, 0, 20),
                ItemDefinition.MakeWeapon(ItemIds.IronDagger, ItemRarity.Common, WeaponType.Dagger, 6, 0, 20),
                ItemDefinition.MakeWeapon(ItemIds.HuntingBow, ItemRarity.Common, WeaponType.Bow, 8, 0, 20),
                ItemDefinition.MakeWeapon(ItemIds.OakStaff, ItemRarity.Common, WeaponType.Staff, 0, 10, 20),
                ItemDefinition.MakeWeapon(ItemIds.ApprenticeGrimoire, ItemRarity.Common, WeaponType.Grimoire, 0, 9, 20),
                ItemDefinition.MakeWeapon(ItemIds.SteelSword, ItemRarity.Uncommon, WeaponType.Sword, 14, 0, 60),
                ItemDefinition.MakeWeapon(ItemIds.MoonKatana, ItemRarity.Rare, WeaponType.Katana, 20, 0, 150),
                ItemDefinition.MakeWeapon(ItemIds.RuneStaff, ItemRarity.Rare, WeaponType.Staff, 0, 20, 150),

                ItemDefinition.MakeWeapon(ItemIds.SuperFireSword, ItemRarity.Legendary, WeaponType.Sword, 60, 0, 2000),
                ItemDefinition.MakeWeapon(ItemIds.ShadowScythe, ItemRarity.Legendary, WeaponType.Scythe, 70, 0, 2000),
                ItemDefinition.MakeWeapon(ItemIds.CelestialBow, ItemRarity.Legendary, WeaponType.Bow, 58, 0, 2000),
                ItemDefinition.MakeWeapon(ItemIds.GiantAxe, ItemRarity.Legendary, WeaponType.Axe, 66, 0, 2000),

                ItemDefinition.MakeArmor(ItemIds.LeatherArmor, ItemRarity.Common, 4, 20, 20),
                ItemDefinition.MakeArmor(ItemIds.ChainArmor, ItemRarity.Uncommon, 8, 40, 60),
                ItemDefinition.MakeArmor(ItemIds.KnightArmor, ItemRarity.Rare, 14, 70, 150),
                ItemDefinition.MakeCloak(ItemIds.TravelerCloak, ItemRarity.Common, 2, 0, 20),
                ItemDefinition.MakeCloak(ItemIds.MageCloak, ItemRarity.Rare, 4, 10, 150),
                ItemDefinition.MakeCloak(ItemIds.MysticCloak, ItemRarity.Epic, 8, 18, 400),

                ItemDefinition.MakeMaterial(ItemIds.IronOre, ItemRarity.Common, 5),
                ItemDefinition.MakeMaterial(ItemIds.BeastHide, ItemRarity.Common, 5),
                ItemDefinition.MakeMaterial(ItemIds.MagicCrystal, ItemRarity.Uncommon, 20),
                // Pergaminhos de estilo (drop raro de Boss): usar ensina o estilo; podem ser vendidos no mercado
                ItemDefinition.MakeMaterial(FightingStyles.ScrollDemonic, ItemRarity.Epic, 500),
                ItemDefinition.MakeMaterial(FightingStyles.ScrollAngelic, ItemRarity.Epic, 500)
            };

            long[] potionPrices = { 15, 40, 90, 180 };
            foreach (PotionEffect e in new[] { PotionEffect.Strength, PotionEffect.Speed, PotionEffect.Resistance })
                foreach (PotionSize s in new[] { PotionSize.Small, PotionSize.Medium, PotionSize.Large, PotionSize.ExtraLarge })
                    l.Add(ItemDefinition.MakePotion(e, s, potionPrices[(int)s]));

            // Cada raça tem a própria joia de evolução (seção 9). O id vem do catálogo de raças.
            foreach (RaceDefinition r in races.Races) l.Add(ItemDefinition.MakeGem(r.GemItemId, r.Id, 50));

            return new ItemCatalog(l);
        }
    }

    /// <summary>Como cada tipo de arma ataca. PLACEHOLDERS de balanceamento.</summary>
    public sealed class WeaponProfile
    {
        public readonly float DamageScale, CooldownScale, StaminaCost, ManaCost, Range;
        public readonly bool Ranged, Magic;

        public WeaponProfile(float damageScale, float cooldownScale, float staminaCost, float manaCost, float range, bool ranged, bool magic)
        {
            DamageScale = damageScale; CooldownScale = cooldownScale; StaminaCost = staminaCost;
            ManaCost = manaCost; Range = range; Ranged = ranged; Magic = magic;
        }

        /// <summary>Sem arma equipada.</summary>
        public static readonly WeaponProfile Unarmed = new WeaponProfile(0.8f, 0.9f, 8f, 0f, 1.2f, false, false);

        public static WeaponProfile For(WeaponType t)
        {
            switch (t)
            {
                case WeaponType.Sword: return new WeaponProfile(1.0f, 1.0f, 10f, 0f, 1.4f, false, false);
                case WeaponType.Greatsword: return new WeaponProfile(1.35f, 1.45f, 16f, 0f, 1.8f, false, false);
                case WeaponType.Katana: return new WeaponProfile(1.05f, 0.9f, 11f, 0f, 1.6f, false, false);
                case WeaponType.Axe: return new WeaponProfile(1.25f, 1.3f, 14f, 0f, 1.5f, false, false);
                case WeaponType.Hammer: return new WeaponProfile(1.4f, 1.5f, 17f, 0f, 1.6f, false, false);
                case WeaponType.Dagger: return new WeaponProfile(0.75f, 0.65f, 7f, 0f, 1.1f, false, false);
                case WeaponType.Scythe: return new WeaponProfile(1.3f, 1.25f, 15f, 0f, 2.0f, false, false);
                // Arco: físico (stamina), acerto depende de Precisão.
                case WeaponType.Bow: return new WeaponProfile(0.95f, 1.1f, 9f, 0f, 22f, true, false);
                // Cajados e grimórios usam mana (seção 18) e escalam com Inteligência.
                case WeaponType.Staff: return new WeaponProfile(1.1f, 1.2f, 0f, 8f, 18f, true, true);
                case WeaponType.Grimoire: return new WeaponProfile(0.95f, 0.9f, 0f, 6f, 16f, true, true);
            }
            return Unarmed;
        }
    }
}
