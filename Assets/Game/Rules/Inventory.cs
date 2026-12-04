using System;

namespace Game.Rules
{
    public readonly struct ItemStack
    {
        public readonly ItemId Item;
        public readonly int Count;
        public ItemStack(ItemId item, int count) { Item = item; Count = count; }
    }

    /// <summary>
    /// 20 slots plus a weapon and an armor slot. Every change is all or nothing: a refused call changes nothing,
    /// so items never vanish or appear. Count and Remove only see the slots, never what is worn.
    /// </summary>
    public sealed class Inventory
    {
        readonly ItemStack?[] _slots = new ItemStack?[Tuning.InventorySlots];

        public ItemId? Weapon { get; private set; } = ItemId.IronSword;
        public ItemId? Armor { get; private set; } = ItemId.ClothArmor;

        public ItemStack? this[int slot] => _slots[slot];

        public Inventory() { }

        /// <summary>Rebuilds a saved inventory (Session.Load); SaveSlots.Read already checked the stacks.</summary>
        public Inventory(ItemStack?[] slots, ItemId? weapon, ItemId? armor)
        {
            Array.Copy(slots, _slots, _slots.Length);
            Weapon = weapon;
            Armor = armor;
        }

        public int FreeSlots
        {
            get { int n = 0; foreach (var s in _slots) if (s == null) n++; return n; }
        }

        internal static int StackLimit(ItemId item) => Items.Get(item).Kind == ItemKind.Loot ? Tuning.MaxStack : 1;

        /// <summary>Tops up existing stacks, then fills empty slots in order. False, and nothing added, unless all of it fits.</summary>
        public bool TryAdd(ItemId item, int count = 1)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            int limit = StackLimit(item), room = 0;
            foreach (var s in _slots) room += s == null ? limit : s.Value.Item == item ? limit - s.Value.Count : 0;
            if (room < count) return false;
            for (int pass = 0; pass < 2 && count > 0; pass++) // pass 0 tops up stacks, pass 1 opens empty slots
                for (int i = 0; i < _slots.Length && count > 0; i++)
                {
                    var s = _slots[i];
                    if (pass == 0 ? s == null || s.Value.Item != item : s != null) continue;
                    int have = s?.Count ?? 0, put = Math.Min(count, limit - have);
                    if (put == 0) continue;
                    _slots[i] = new ItemStack(item, have + put);
                    count -= put;
                }
            return true;
        }

        /// <summary>Takes from the last stacks first. False, and nothing taken, when fewer are held.</summary>
        public bool Remove(ItemId item, int count = 1)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (Count(item) < count) return false;
            for (int i = _slots.Length - 1; i >= 0 && count > 0; i--)
            {
                if (_slots[i] is not ItemStack s || s.Item != item) continue;
                int take = Math.Min(count, s.Count);
                _slots[i] = s.Count == take ? null : new ItemStack(item, s.Count - take);
                count -= take;
            }
            return true;
        }

        /// <summary>Takes from this one slot (the shop sells what was clicked). False, and nothing taken, when it holds fewer.</summary>
        public bool RemoveAt(int slot, int count = 1)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (_slots[slot] is not ItemStack s || s.Count < count) return false;
            _slots[slot] = s.Count == count ? null : new ItemStack(s.Item, s.Count - count);
            return true;
        }

        public int Count(ItemId item)
        {
            int n = 0;
            foreach (var s in _slots) if (s?.Item == item) n += s.Value.Count;
            return n;
        }

        /// <summary>Wears the weapon or armor in this slot; what was worn takes its place (an empty hand leaves the slot empty).</summary>
        public bool Equip(int slot)
        {
            if (_slots[slot] is not ItemStack s) return false;
            ItemId? worn;
            switch (Items.Get(s.Item).Kind)
            {
                case ItemKind.Weapon: worn = Weapon; Weapon = s.Item; break;
                case ItemKind.Armor: worn = Armor; Armor = s.Item; break;
                default: return false;
            }
            _slots[slot] = worn is ItemId w ? new ItemStack(w, 1) : null;
            return true;
        }

        /// <summary>Moves the worn weapon or armor into the first empty slot. False with nothing worn or no empty slot.</summary>
        public bool Unequip(ItemKind kind)
        {
            ItemId? worn = kind == ItemKind.Weapon ? Weapon : kind == ItemKind.Armor ? Armor : null;
            int free = Array.IndexOf(_slots, null);
            if (worn == null || free < 0) return false;
            _slots[free] = new ItemStack(worn.Value, 1);
            if (kind == ItemKind.Weapon) Weapon = null; else Armor = null;
            return true;
        }
    }
}
