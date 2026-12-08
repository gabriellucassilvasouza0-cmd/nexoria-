using System;

namespace Nexoria.Core
{
    public enum EquipResult { Ok = 0, EmptySlot = 1, NotEquipment = 2, InventoryFull = 3 }

    /// <summary>Slots: arma, armadura e manto (os três tipos de equipamento citados no prompt).</summary>
    public sealed class Equipment
    {
        public const int SlotCount = 3;
        private readonly ItemStack[] _slots = new ItemStack[SlotCount];

        public int Version { get; private set; }

        public ItemStack Get(EquipSlot slot) { return _slots[(int)slot]; }

        /// <summary>Equipa o item do slot do inventário; o item que estava equipado volta para o mesmo slot.</summary>
        public EquipResult EquipFrom(Inventory inv, int invSlot, ItemCatalog cat)
        {
            ItemStack s = inv.Get(invSlot);
            if (s == null) return EquipResult.EmptySlot;
            ItemDefinition d = cat.Get(s.ItemId);
            if (!d.IsEquipment) return EquipResult.NotEquipment;

            ItemStack taken = inv.TakeAt(invSlot);
            int i = (int)d.Slot;
            ItemStack previous = _slots[i];
            _slots[i] = taken;
            if (previous != null) inv.PlaceAt(invSlot, previous);   // o slot acabou de ficar vazio
            Version++;
            return EquipResult.Ok;
        }

        public EquipResult Unequip(EquipSlot slot, Inventory inv)
        {
            ItemStack s = _slots[(int)slot];
            if (s == null) return EquipResult.EmptySlot;
            if (!inv.TryAddStack(s)) return EquipResult.InventoryFull;
            _slots[(int)slot] = null;
            Version++;
            return EquipResult.Ok;
        }

        /// <summary>Coloca direto no slot (kit inicial / testes). Devolve o que estava lá.</summary>
        public ItemStack ForceEquip(ItemStack stack, ItemCatalog cat)
        {
            ItemDefinition d = cat.Get(stack.ItemId);
            if (!d.IsEquipment) throw new ArgumentException("Não é equipamento: " + stack.ItemId);
            int i = (int)d.Slot;
            ItemStack prev = _slots[i];
            _slots[i] = stack;
            Version++;
            return prev;
        }

        internal void Touch() { Version++; }
    }

    public enum UpgradeResult { Ok = 0, NotEquipment = 1, MaxLevel = 2, NotEnoughGold = 3, NotEnoughMaterials = 4 }

    /// <summary>
    /// Aprimoramento +1..+10 (seção 35): nunca falha, nunca destrói; consome ouro e materiais;
    /// custo cresce com o nível e a raridade. Valores são PLACEHOLDERS.
    /// </summary>
    public static class UpgradeRules
    {
        public const int MaxLevel = 10;
        private static readonly int[] RarityFactor = { 1, 2, 4, 8, 16, 32 };

        public static long GoldCost(ItemRarity r, int nextLevel)
        {
            return 40L * RarityFactor[(int)r] * nextLevel * nextLevel;
        }

        public static string MaterialFor(int nextLevel)
        {
            return nextLevel <= 5 ? ItemIds.IronOre : ItemIds.MagicCrystal;
        }

        public static int MaterialCount(ItemRarity r, int nextLevel)
        {
            return nextLevel + 2 * (int)r;
        }

        /// <summary>+8% nos atributos do item por nível de aprimoramento (+10 = ×1,8).</summary>
        public static float StatMultiplier(int level)
        {
            return 1f + 0.08f * Math.Max(0, Math.Min(MaxLevel, level));
        }

        public static UpgradeResult Check(ItemStack item, ItemCatalog cat, Wallet wallet, Inventory inv)
        {
            ItemDefinition d = cat.Get(item.ItemId);
            if (!d.IsEquipment) return UpgradeResult.NotEquipment;
            if (item.Upgrade >= MaxLevel) return UpgradeResult.MaxLevel;
            int next = item.Upgrade + 1;
            if (wallet.Gold < GoldCost(d.Rarity, next)) return UpgradeResult.NotEnoughGold;
            if (inv.CountOf(MaterialFor(next)) < MaterialCount(d.Rarity, next)) return UpgradeResult.NotEnoughMaterials;
            return UpgradeResult.Ok;
        }

        /// <summary>Verifica tudo antes de gastar: ou aprimora e cobra, ou não mexe em nada.</summary>
        public static UpgradeResult TryUpgrade(ItemStack item, ItemCatalog cat, Wallet wallet, Inventory inv)
        {
            UpgradeResult r = Check(item, cat, wallet, inv);
            if (r != UpgradeResult.Ok) return r;
            ItemDefinition d = cat.Get(item.ItemId);
            int next = item.Upgrade + 1;
            inv.TryRemove(MaterialFor(next), MaterialCount(d.Rarity, next));
            wallet.Gold -= GoldCost(d.Rarity, next);
            item.Upgrade = next;
            return UpgradeResult.Ok;
        }
    }
}
