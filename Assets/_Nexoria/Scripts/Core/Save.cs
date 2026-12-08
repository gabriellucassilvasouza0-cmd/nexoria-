using System;
using System.Collections.Generic;

namespace Nexoria.Core
{
    /// <summary>
    /// Converte o PlayerState em dados simples (para JSON) e volta.
    /// Usado pelo servidor (conta online) e, depois, pelo modo offline da Unity.
    /// A leitura NÃO confia no arquivo: limita valores, descarta itens desconhecidos e zera atributos impossíveis.
    /// </summary>
    public static class SaveCodec
    {
        public const int Version = 1;
        const int MaxListEntries = 512;

        public static Dictionary<string, object> Capture(PlayerState p)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            CharacterProfile pr = p.Profile;
            d["v"] = Version;
            d["race"] = pr.Race.ToString();
            d["level"] = pr.Level;
            d["xp"] = pr.Xp;
            List<object> attrs = new List<object>();
            for (int i = 0; i < AttributeSet.Count; i++) attrs.Add(pr.Attributes.Get((AttributeType)i));
            d["attrs"] = attrs;
            d["stage"] = pr.Evolution.Stage;
            d["gold"] = pr.Wallet.Gold;
            d["rubies"] = pr.Wallet.Rubies;
            d["raceChanges"] = pr.RaceChangesDone;
            d["inv"] = CaptureInventory(p.Inventory);
            d["chest"] = CaptureInventory(p.Chest);
            List<object> eq = new List<object>();
            for (int i = 0; i < Equipment.SlotCount; i++)
            {
                ItemStack s = p.Equipment.Get((EquipSlot)i);
                eq.Add(s == null ? null : (object)new List<object> { s.ItemId, s.Upgrade });
            }
            d["eq"] = eq;
            d["found"] = new List<object>(p.Exploration.DiscoveredIds);
            Dictionary<string, object> done = new Dictionary<string, object>();
            foreach (KeyValuePair<string, int> kv in p.Missions.CompletedCounts) done[kv.Key] = kv.Value;
            d["done"] = done;
            List<object> buffs = new List<object>();
            foreach (PotionEffect e in new[] { PotionEffect.Strength, PotionEffect.Speed, PotionEffect.Resistance })
            {
                float rem = p.Buffs.RemainingOf(e);
                if (rem > 0f) buffs.Add(new List<object> { (int)e, (double)p.Buffs.MagnitudeOf(e), (double)rem });
            }
            d["buffs"] = buffs;
            d["female"] = p.Female;
            d["cnt"] = new List<object> { p.Counters.EnemyKills, p.Counters.BossKills, p.Counters.PvpWins, p.Counters.Crafted };
            d["sty"] = p.Style;
            d["stys"] = new List<object>(p.LearnedStyles);
            return d;
        }

        static List<object> CaptureInventory(Inventory inv)
        {
            List<object> l = new List<object>();
            for (int i = 0; i < inv.Capacity; i++)
            {
                ItemStack s = inv.Get(i);
                if (s != null) l.Add(new List<object> { i, s.ItemId, s.Quantity, s.Upgrade });
            }
            return l;
        }

        /// <summary>Recria o personagem. Lança FormatException se o save for de outra versão ou não tiver raça válida.</summary>
        public static PlayerState Restore(object data, RaceCatalog races, ItemCatalog items, IRandomSource rng, LootConfig loot = null)
        {
            Dictionary<string, object> d = Json.Obj(data);
            if (d == null) throw new FormatException("save não é objeto");
            if (Json.Int(Json.Get(d, "v"), -1) != Version) throw new FormatException("versão de save desconhecida");
            RaceId race;
            string raceName = Json.Str(Json.Get(d, "race"), "");
            if (!Enum.TryParse(raceName, false, out race) || !Enum.IsDefined(typeof(RaceId), race)) throw new FormatException("raça inválida");

            CharacterProfile pr = new CharacterProfile(race);
            pr.RestoreProgress(Json.Int(Json.Get(d, "level"), 1), Json.Long(Json.Get(d, "xp"), 0));
            List<object> attrs = Json.Arr(Json.Get(d, "attrs"));
            if (attrs != null && attrs.Count == AttributeSet.Count)
            {
                long total = 0;
                for (int i = 0; i < AttributeSet.Count; i++) total += Math.Max(0, Json.Long(attrs[i], 0));
                if (total <= pr.TotalAttributePoints)
                    for (int i = 0; i < AttributeSet.Count; i++) pr.Attributes.Add((AttributeType)i, Math.Max(0, Json.Int(attrs[i], 0)));
            }
            pr.Evolution.RestoreStage(Json.Int(Json.Get(d, "stage"), 0));
            pr.Wallet.Gold = Math.Max(0, Json.Long(Json.Get(d, "gold"), 0));
            pr.Wallet.Rubies = Math.Max(0, Json.Int(Json.Get(d, "rubies"), 0));
            pr.RaceChangesDone = Math.Max(0, Json.Int(Json.Get(d, "raceChanges"), 0));

            PlayerState p = new PlayerState(pr, races, items, rng, loot);
            RestoreInventory(p.Inventory, Json.Arr(Json.Get(d, "inv")), items);
            RestoreInventory(p.Chest, Json.Arr(Json.Get(d, "chest")), items);

            List<object> eq = Json.Arr(Json.Get(d, "eq"));
            if (eq != null)
            {
                for (int i = 0; i < Math.Min(eq.Count, Equipment.SlotCount); i++)
                {
                    List<object> e = Json.Arr(eq[i]);
                    if (e == null || e.Count < 2) continue;
                    string id = Json.Str(e[0]);
                    if (!items.Has(id)) continue;
                    ItemDefinition def = items.Get(id);
                    if (!def.IsEquipment || (int)def.Slot != i) continue;
                    p.Equipment.ForceEquip(new ItemStack(id, 1, Clamp(Json.Int(e[1], 0), 0, UpgradeRules.MaxLevel)), items);
                }
            }

            List<object> found = Json.Arr(Json.Get(d, "found"));
            if (found != null)
                for (int i = 0; i < Math.Min(found.Count, MaxListEntries); i++)
                {
                    string id = Json.Str(found[i]);
                    if (id != null && id.Length <= 64) p.Exploration.RestoreDiscovered(id);
                }

            Dictionary<string, object> done = Json.Obj(Json.Get(d, "done"));
            if (done != null)
            {
                int n = 0;
                foreach (KeyValuePair<string, object> kv in done)
                {
                    if (++n > MaxListEntries) break;
                    if (kv.Key.Length <= 64) p.Missions.RestoreCompleted(kv.Key, Clamp(Json.Int(kv.Value, 0), 0, 1000000));
                }
            }

            List<object> buffs = Json.Arr(Json.Get(d, "buffs"));
            if (buffs != null)
                foreach (object o in buffs)
                {
                    List<object> b = Json.Arr(o);
                    if (b == null || b.Count < 3) continue;
                    int e = Json.Int(b[0], -1);
                    if (e < 0 || e > 2) continue;
                    float mag = (float)Math.Max(0, Math.Min(1, Json.Num(b[1], 0)));
                    float rem = (float)Math.Max(0, Math.Min(3600, Json.Num(b[2], 0)));
                    if (mag > 0f && rem > 0f) p.Buffs.Apply((PotionEffect)e, mag, rem);
                }
            p.Female = Json.Bool(Json.Get(d, "female"));
            List<object> cnt = Json.Arr(Json.Get(d, "cnt"));
            if (cnt != null && cnt.Count >= 4)
            {
                p.Counters.EnemyKills = Math.Max(0, Json.Long(cnt[0])); p.Counters.BossKills = Math.Max(0, Json.Long(cnt[1]));
                p.Counters.PvpWins = Math.Max(0, Json.Long(cnt[2])); p.Counters.Crafted = Math.Max(0, Json.Long(cnt[3]));
            }
            List<object> stys = Json.Arr(Json.Get(d, "stys"));
            List<string> learned = new List<string>();
            if (stys != null) for (int k = 0; k < Math.Min(stys.Count, 32); k++) { string id = Json.Str(stys[k]); if (id != null) learned.Add(id); }
            p.RestoreStyles(learned, Json.Str(Json.Get(d, "sty")));   // ids desconhecidos são descartados; Boxe sempre fica
            return p;
        }

        static void RestoreInventory(Inventory inv, List<object> list, ItemCatalog items)
        {
            if (list == null) return;
            for (int k = 0; k < Math.Min(list.Count, MaxListEntries); k++)
            {
                List<object> e = Json.Arr(list[k]);
                if (e == null || e.Count < 4) continue;
                int slot = Json.Int(e[0], -1);
                string id = Json.Str(e[1]);
                if (slot < 0 || slot >= inv.Capacity || !items.Has(id) || inv.Get(slot) != null) continue;
                ItemDefinition def = items.Get(id);
                int qty = Clamp(Json.Int(e[2], 0), 0, def.MaxStack);
                if (qty <= 0) continue;
                int up = def.IsEquipment ? Clamp(Json.Int(e[3], 0), 0, UpgradeRules.MaxLevel) : 0;
                inv.PlaceAt(slot, new ItemStack(id, qty, up));
            }
        }

        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
    }
}
