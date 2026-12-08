using System;
using System.Collections.Generic;

namespace Nexoria.Core
{
    public sealed class ItemStack
    {
        public readonly string ItemId;
        public int Quantity;
        /// <summary>Aprimoramento +0..+10 (só equipamentos).</summary>
        public int Upgrade;

        public ItemStack(string itemId, int quantity, int upgrade = 0)
        {
            if (string.IsNullOrEmpty(itemId)) throw new ArgumentException("itemId");
            if (quantity < 1) throw new ArgumentOutOfRangeException("quantity");
            ItemId = itemId; Quantity = quantity; Upgrade = upgrade;
        }
    }

    /// <summary>
    /// Inventário de slots (100 para o jogador, seção 34). Itens idênticos empilham até MaxStack.
    /// Também serve de baú privado (outra instância). Version muda a cada alteração (a UI usa para redesenhar).
    /// </summary>
    public sealed class Inventory
    {
        public const int PlayerCapacity = 100;
        public const int ChestCapacity = 100;

        private readonly ItemCatalog _cat;
        private readonly ItemStack[] _slots;

        public int Version { get; private set; }
        public int Capacity { get { return _slots.Length; } }

        public Inventory(ItemCatalog catalog, int capacity)
        {
            if (catalog == null) throw new ArgumentNullException("catalog");
            if (capacity < 1) throw new ArgumentOutOfRangeException("capacity");
            _cat = catalog;
            _slots = new ItemStack[capacity];
        }

        public ItemStack Get(int slot) { return _slots[slot]; }

        /// <summary>Para mudanças feitas dentro de uma pilha (ex.: aprimoramento).</summary>
        internal void MarkChanged() { Version++; }

        public int FreeSlots
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _slots.Length; i++) if (_slots[i] == null) n++;
                return n;
            }
        }

        public int CountOf(string itemId)
        {
            int n = 0;
            for (int i = 0; i < _slots.Length; i++)
                if (_slots[i] != null && _slots[i].ItemId == itemId) n += _slots[i].Quantity;
            return n;
        }

        /// <summary>Quantas unidades ainda cabem.</summary>
        public long SpaceFor(string itemId)
        {
            ItemDefinition d = _cat.Get(itemId);
            long space = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                ItemStack s = _slots[i];
                if (s == null) space += d.MaxStack;
                else if (d.Stackable && s.ItemId == itemId) space += d.MaxStack - s.Quantity;
            }
            return space;
        }

        /// <summary>Adiciona o que couber e devolve quanto entrou (o resto fica de fora).</summary>
        /// <summary>Cabe a quantidade inteira? (para trocas: só mexe se couber tudo)</summary>
        public bool CanFit(string itemId, int quantity, ItemCatalog items = null)
        {
            ItemDefinition d = (items ?? _cat).Get(itemId);
            long room = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                ItemStack s = _slots[i];
                if (s == null) room += d.MaxStack;
                else if (d.Stackable && s.ItemId == itemId) room += d.MaxStack - s.Quantity;
                if (room >= quantity) return true;
            }
            return room >= quantity;
        }

        public int Add(string itemId, int quantity, int upgrade = 0)
        {
            if (quantity <= 0) return 0;
            ItemDefinition d = _cat.Get(itemId);
            int left = quantity;

            if (d.Stackable)
            {
                for (int i = 0; i < _slots.Length && left > 0; i++)
                {
                    ItemStack s = _slots[i];
                    if (s == null || s.ItemId != itemId || s.Quantity >= d.MaxStack) continue;
                    int put = Math.Min(left, d.MaxStack - s.Quantity);
                    s.Quantity += put;
                    left -= put;
                }
            }
            for (int i = 0; i < _slots.Length && left > 0; i++)
            {
                if (_slots[i] != null) continue;
                int put = Math.Min(left, d.MaxStack);
                _slots[i] = new ItemStack(itemId, put, d.IsEquipment ? upgrade : 0);
                left -= put;
            }
            int added = quantity - left;
            if (added > 0) Version++;
            return added;
        }

        /// <summary>Tudo ou nada.</summary>
        public bool TryAddAll(string itemId, int quantity, int upgrade = 0)
        {
            if (quantity <= 0 || SpaceFor(itemId) < quantity) return false;
            Add(itemId, quantity, upgrade);
            return true;
        }

        /// <summary>Recebe uma pilha inteira (ex.: equipamento desequipado). Tudo ou nada.</summary>
        public bool TryAddStack(ItemStack stack)
        {
            return TryAddAll(stack.ItemId, stack.Quantity, stack.Upgrade);
        }

        /// <summary>Remove a quantidade pedida por id. Tudo ou nada.</summary>
        public bool TryRemove(string itemId, int quantity)
        {
            if (quantity <= 0 || CountOf(itemId) < quantity) return false;
            int left = quantity;
            for (int i = _slots.Length - 1; i >= 0 && left > 0; i--)
            {
                ItemStack s = _slots[i];
                if (s == null || s.ItemId != itemId) continue;
                int take = Math.Min(left, s.Quantity);
                s.Quantity -= take;
                left -= take;
                if (s.Quantity == 0) _slots[i] = null;
            }
            Version++;
            return true;
        }

        /// <summary>Remove até 'quantity' do slot. Devolve quanto saiu.</summary>
        public int RemoveAt(int slot, int quantity)
        {
            ItemStack s = _slots[slot];
            if (s == null || quantity <= 0) return 0;
            int take = Math.Min(quantity, s.Quantity);
            s.Quantity -= take;
            if (s.Quantity == 0) _slots[slot] = null;
            Version++;
            return take;
        }

        /// <summary>Descarte de itens (seção 34). Itens vinculados também podem ser descartados.</summary>
        public int Discard(int slot, int quantity) { return RemoveAt(slot, quantity); }

        public ItemStack TakeAt(int slot)
        {
            ItemStack s = _slots[slot];
            if (s == null) return null;
            _slots[slot] = null;
            Version++;
            return s;
        }

        public bool PlaceAt(int slot, ItemStack stack)
        {
            if (stack == null || _slots[slot] != null) return false;
            _slots[slot] = stack;
            Version++;
            return true;
        }

        /// <summary>Troca dois slots; se forem o mesmo item empilhável, junta no destino.</summary>
        public void Swap(int a, int b)
        {
            if (a == b) return;
            ItemStack sa = _slots[a], sb = _slots[b];
            if (sa != null && sb != null && sa.ItemId == sb.ItemId)
            {
                ItemDefinition d = _cat.Get(sa.ItemId);
                if (d.Stackable)
                {
                    int put = Math.Min(sa.Quantity, d.MaxStack - sb.Quantity);
                    sb.Quantity += put;
                    sa.Quantity -= put;
                    if (sa.Quantity == 0) _slots[a] = null;
                    Version++;
                    return;
                }
            }
            _slots[a] = sb;
            _slots[b] = sa;
            Version++;
        }

        /// <summary>Organizar: junta pilhas e ordena por tipo, raridade (maior primeiro), id e aprimoramento.</summary>
        public void Sort()
        {
            Dictionary<string, long> stackTotals = new Dictionary<string, long>();
            List<ItemStack> singles = new List<ItemStack>();
            for (int i = 0; i < _slots.Length; i++)
            {
                ItemStack s = _slots[i];
                if (s == null) continue;
                if (_cat.Get(s.ItemId).Stackable)
                {
                    long t;
                    stackTotals.TryGetValue(s.ItemId, out t);
                    stackTotals[s.ItemId] = t + s.Quantity;
                }
                else singles.Add(s);
                _slots[i] = null;
            }

            List<ItemStack> all = new List<ItemStack>(singles);
            foreach (KeyValuePair<string, long> kv in stackTotals)
            {
                int max = _cat.Get(kv.Key).MaxStack;
                long left = kv.Value;
                while (left > 0)
                {
                    int q = (int)Math.Min(left, max);
                    all.Add(new ItemStack(kv.Key, q));
                    left -= q;
                }
            }

            all.Sort(delegate (ItemStack x, ItemStack y)
            {
                ItemDefinition dx = _cat.Get(x.ItemId), dy = _cat.Get(y.ItemId);
                int c = ((int)dx.Kind).CompareTo((int)dy.Kind);
                if (c != 0) return c;
                c = ((int)dy.Rarity).CompareTo((int)dx.Rarity);
                if (c != 0) return c;
                c = string.CompareOrdinal(x.ItemId, y.ItemId);
                if (c != 0) return c;
                c = y.Upgrade.CompareTo(x.Upgrade);
                if (c != 0) return c;
                return y.Quantity.CompareTo(x.Quantity);
            });

            // Juntar nunca precisa de mais slots do que havia antes.
            for (int i = 0; i < all.Count; i++) _slots[i] = all[i];
            Version++;
        }

        /// <summary>Move a pilha inteira de um inventário para outro (ex.: baú privado). Tudo ou nada.</summary>
        public static bool Transfer(Inventory from, int slot, Inventory to)
        {
            ItemStack s = from.Get(slot);
            if (s == null || from == to) return false;
            if (!to.TryAddStack(s)) return false;
            from.TakeAt(slot);
            return true;
        }
    }

    public enum SellResult { Ok = 0, EmptySlot = 1, AccountBound = 2, InvalidQuantity = 3 }

    /// <summary>Venda para NPC por ouro (lojas das vilas chegam na Fase 4; a regra já vale aqui).</summary>
    public static class NpcShop
    {
        public static SellResult TrySell(Inventory inv, int slot, int quantity, ItemCatalog cat, Wallet wallet)
        {
            ItemStack s = inv.Get(slot);
            if (s == null) return SellResult.EmptySlot;
            if (quantity <= 0 || quantity > s.Quantity) return SellResult.InvalidQuantity;
            ItemDefinition d = cat.Get(s.ItemId);
            if (d.AccountBound) return SellResult.AccountBound;
            inv.RemoveAt(slot, quantity);
            wallet.Gold += d.SellPrice * quantity;
            return SellResult.Ok;
        }
    }
}
