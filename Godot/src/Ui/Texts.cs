using System.Collections.Generic;
using System.Text;
using Godot;
using Nexoria.Core;

namespace Nexoria.GodotApp.Ui
{
    /// <summary>Monta textos da interface a partir do Core e da tabela de idioma (BBCode da Godot para cor/negrito).</summary>
    public static class Texts
    {
        public static string Passives(RaceId race, int stage)
        {
            RaceTraits t = RaceTraitCatalog.Get(race).Scaled(RaceTraitCatalog.EvolutionScale(stage));
            List<string> parts = new List<string>();
            Add(parts, "stat.health", t.Health);
            Add(parts, "stat.attack", t.Attack);
            Add(parts, "stat.defense", t.Defense);
            Add(parts, "stat.magic", t.Magic);
            Add(parts, "stat.speed", t.Speed);
            Add(parts, "stat.mana", t.Mana);
            return string.Join("   ·   ", parts.ToArray());
        }

        static void Add(List<string> parts, string key, float value)
        {
            if (value <= 0f) return;
            parts.Add(Loc.T(key) + " +" + Ui.Percent(value));
        }

        public static string Stats(DerivedStats d)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Loc.T("stat.health") + ": " + Mathf.RoundToInt(d.MaxHealth));
            sb.AppendLine(Loc.T("stat.attack") + ": " + Mathf.RoundToInt(d.Attack));
            sb.AppendLine(Loc.T("stat.defense") + ": " + Mathf.RoundToInt(d.Defense));
            sb.AppendLine(Loc.T("stat.magic") + ": " + Mathf.RoundToInt(d.MagicPower));
            sb.AppendLine(Loc.T("stat.mana") + ": " + Mathf.RoundToInt(d.MaxMana));
            sb.AppendLine(Loc.T("stat.stamina") + ": " + Mathf.RoundToInt(d.MaxStamina));
            sb.AppendLine(Loc.T("stat.speed") + ": " + Ui.Percent(d.MoveSpeedMultiplier));
            sb.Append(Loc.T("stat.ranged_hit") + ": " + Ui.Percent(d.RangedHitChance));
            return sb.ToString();
        }

        public static string ItemTitle(ItemDefinition d, ItemStack s)
        {
            string name = Loc.ItemName(d.Id);
            if (s != null && s.Upgrade > 0) name += " +" + s.Upgrade;
            return name;
        }

        public static string ItemType(ItemDefinition d)
        {
            string type;
            switch (d.Kind)
            {
                case ItemKind.Weapon: type = Loc.T("weapon." + d.Weapon); break;
                case ItemKind.Armor: type = Loc.T("slot.Armor"); break;
                case ItemKind.Cloak: type = Loc.T("slot.Cloak"); break;
                case ItemKind.Potion: type = Loc.T("kind.Potion"); break;
                case ItemKind.RaceGem: type = Loc.T("kind.RaceGem"); break;
                default: type = Loc.T("kind.Material"); break;
            }
            string line = Loc.ItemRarityName(d.Rarity) + "  ·  " + type;
            if (d.AccountBound) line += "  ·  " + Loc.T("item.bound");
            return line;
        }

        /// <summary>Detalhes em BBCode.</summary>
        public static string ItemDetails(ItemDefinition d, ItemStack s, PlayerState state)
        {
            StringBuilder sb = new StringBuilder();
            float k = s != null ? UpgradeRules.StatMultiplier(s.Upgrade) : 1f;
            if (d.Attack > 0f) sb.AppendLine(Loc.T("stat.attack") + " +" + Mathf.RoundToInt(d.Attack * k));
            if (d.Magic > 0f) sb.AppendLine(Loc.T("stat.magic") + " +" + Mathf.RoundToInt(d.Magic * k));
            if (d.Defense > 0f) sb.AppendLine(Loc.T("stat.defense") + " +" + Mathf.RoundToInt(d.Defense * k));
            if (d.Health > 0f) sb.AppendLine(Loc.T("stat.health") + " +" + Mathf.RoundToInt(d.Health * k));
            if (d.Kind == ItemKind.Weapon)
            {
                WeaponProfile w = WeaponProfile.For(d.Weapon);
                sb.AppendLine(Ui.Escape(w.Magic ? Loc.F("item.uses_mana", w.ManaCost) : Loc.F("item.uses_stamina", w.StaminaCost)));
                if (w.Ranged) sb.AppendLine(Ui.Escape(Loc.F("item.range", w.Range)));
                if (RacialWeaponBonus.Applies(state.Profile.Race, state.Profile.Evolution.Stage, d.Id))
                    sb.AppendLine(Ui.Colored(Loc.F("item.racial_bonus", Ui.Percent(RacialWeaponBonus.Multiplier - 1f)), UiTheme.Success));
            }
            if (d.Kind == ItemKind.Potion)
                sb.AppendLine(Ui.Escape(Loc.F("item.potion_effect", Loc.T("effect." + d.PotionEffect),
                    Ui.Percent(PotionRules.Magnitude(d.PotionSize)), Mathf.RoundToInt(PotionRules.DurationSeconds(d.PotionSize) / 60f))));
            if (d.Kind == ItemKind.RaceGem) sb.AppendLine(Ui.Escape(Loc.F("item.gem_for", Loc.RaceName(d.GemRace))));
            FightingStyle scroll = FightingStyles.ByScroll(d.Id);
            if (scroll != null) sb.AppendLine(Ui.Escape(Loc.T("style." + scroll.Id + ".desc")));
            if (d.IsEquipment && s != null)
            {
                if (s.Upgrade >= UpgradeRules.MaxLevel) sb.AppendLine(Ui.Escape(Loc.T("item.upgrade_max")));
                else
                {
                    int next = s.Upgrade + 1;
                    sb.AppendLine(Ui.Escape(Loc.F("item.upgrade_cost", next, UpgradeRules.GoldCost(d.Rarity, next),
                        UpgradeRules.MaterialCount(d.Rarity, next), Loc.ItemName(UpgradeRules.MaterialFor(next)),
                        state.Inventory.CountOf(UpgradeRules.MaterialFor(next)))));
                }
            }
            sb.Append(Ui.Escape(Loc.F("item.sell_price", d.SellPrice)));
            return sb.ToString();
        }

        public static string UpgradeMessage(UpgradeResult r)
        {
            switch (r)
            {
                case UpgradeResult.Ok: return Loc.T("msg.upgrade_ok");
                case UpgradeResult.MaxLevel: return Loc.T("item.upgrade_max");
                case UpgradeResult.NotEnoughGold: return Loc.T("msg.not_enough_gold");
                case UpgradeResult.NotEnoughMaterials: return Loc.T("msg.not_enough_materials");
            }
            return Loc.T("msg.not_equipment");
        }
    }
}
