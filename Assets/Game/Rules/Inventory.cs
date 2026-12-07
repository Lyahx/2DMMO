using System;

namespace Game.Rules
{
    public readonly struct ItemStack
    {
        public readonly ItemInstance Instance;
        public ItemId Item => Instance.Id;
        public readonly int Count;
        public ItemStack(ItemId item, int count) : this(ItemInstance.Standard(item), count) { }
        public ItemStack(ItemInstance instance, int count) { Instance = instance; Count = count; }
    }

    /// <summary>
    /// 20 bag slots plus wearable equipment. Every change is all or nothing: a refused call changes nothing,
    /// so items never vanish or appear. Count and Remove only see the slots, never what is worn.
    /// </summary>
    public sealed class Inventory
    {
        readonly ItemStack?[] _slots = new ItemStack?[Tuning.InventorySlots];
        readonly ItemInstance?[] _equipment = new ItemInstance?[(int)EquipmentSlot.Ring2 + 1];

        public ItemId? Weapon => Equipped(EquipmentSlot.MainHand)?.Id;
        public ItemId? OffHand => Equipped(EquipmentSlot.OffHand)?.Id;
        public ItemId? Armor => Equipped(EquipmentSlot.Chest)?.Id;
        public WeaponStyle PrimaryStyle => Items.IsDualSword(OffHand) ? WeaponStyle.DualWield : Items.Style(Weapon);
        public WeaponStyle? SecondaryStyle => Items.Style(OffHand) switch
        {
            WeaponStyle.Dagger => WeaponStyle.Dagger,
            WeaponStyle.Shield => WeaponStyle.Shield,
            _ => null,
        };

        public bool SupportsStyle(WeaponStyle style) => style == PrimaryStyle || style == SecondaryStyle;

        public ItemStack? this[int slot] => _slots[slot];
        public ItemInstance? Equipped(EquipmentSlot slot) => ValidSlot(slot) ? _equipment[(int)slot] : null;

        public Inventory()
        {
            _equipment[(int)EquipmentSlot.MainHand] = ItemInstance.Standard(ItemId.IronSword);
            _equipment[(int)EquipmentSlot.Chest] = ItemInstance.Standard(ItemId.ClothArmor);
        }

        /// <summary>Rebuilds a saved inventory (Session.Load); SaveSlots.Read already checked the stacks.</summary>
        public Inventory(ItemStack?[] slots, ItemId? weapon, ItemId? armor)
        {
            Array.Copy(slots, _slots, _slots.Length);
            if (weapon is ItemId mainHand) _equipment[(int)EquipmentSlot.MainHand] = ItemInstance.Standard(mainHand);
            if (armor is ItemId chest) _equipment[(int)EquipmentSlot.Chest] = ItemInstance.Standard(chest);
        }

        internal Inventory(ItemStack?[] slots, ItemInstance?[] equipment)
        {
            Array.Copy(slots, _slots, _slots.Length);
            Array.Copy(equipment, _equipment, _equipment.Length);
        }

        public int FreeSlots
        {
            get { int n = 0; foreach (var s in _slots) if (s == null) n++; return n; }
        }

        internal static int StackLimit(ItemId item) => Items.Get(item).Kind == ItemKind.Loot ? Tuning.MaxStack : 1;
        static bool ValidSlot(EquipmentSlot slot) => slot is >= EquipmentSlot.MainHand and <= EquipmentSlot.Ring2;

        public bool TryAdd(ItemId item, int count = 1) => TryAdd(ItemInstance.Standard(item), count);

        /// <summary>How many more of item the bag takes: the room left in its stacks and in the empty slots.</summary>
        public int Room(ItemId item)
        {
            int limit = StackLimit(item), room = 0;
            foreach (var s in _slots) room += s == null ? limit : s.Value.Item == item ? limit - s.Value.Count : 0;
            return room;
        }

        /// <summary>Tops up existing stacks, then fills empty slots in order. False, and nothing added, unless all of it fits.</summary>
        public bool TryAdd(ItemInstance instance, int count = 1)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (!instance.IsValid()) return false;
            ItemId item = instance.Id;
            int limit = StackLimit(item);
            if (Room(item) < count) return false;
            for (int pass = 0; pass < 2 && count > 0; pass++) // pass 0 tops up stacks, pass 1 opens empty slots
                for (int i = 0; i < _slots.Length && count > 0; i++)
                {
                    var s = _slots[i];
                    if (pass == 0 ? s == null || s.Value.Item != item : s != null) continue;
                    int have = s?.Count ?? 0, put = Math.Min(count, limit - have);
                    if (put == 0) continue;
                    _slots[i] = new ItemStack(instance, have + put);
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
                _slots[i] = s.Count == take ? null : new ItemStack(s.Instance, s.Count - take);
                count -= take;
            }
            return true;
        }

        /// <summary>Takes from this one slot (the shop sells what was clicked). False, and nothing taken, when it holds fewer.</summary>
        public bool RemoveAt(int slot, int count = 1)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (_slots[slot] is not ItemStack s || s.Count < count) return false;
            _slots[slot] = s.Count == count ? null : new ItemStack(s.Instance, s.Count - count);
            return true;
        }

        public int Count(ItemId item)
        {
            int n = 0;
            foreach (var s in _slots) if (s?.Item == item) n += s.Value.Count;
            return n;
        }

        /// <summary>Wears a bag item in its own slot. Rings fill vacant slots before replacing the first ring.</summary>
        public bool Equip(int slot)
        {
            if (_slots[slot] is not ItemStack s || Items.Get(s.Item).Slot is not EquipmentSlot target) return false;
            if (target == EquipmentSlot.Ring1 && Equipped(EquipmentSlot.Ring1) != null && Equipped(EquipmentSlot.Ring2) == null)
                target = EquipmentSlot.Ring2;
            return Equip(slot, target);
        }

        /// <summary>Swaps exact item instances between bag and equipment, even when the bag is full.</summary>
        public bool Equip(int slot, EquipmentSlot target, bool allowDual = false)
        {
            if (!ValidSlot(target) || _slots[slot] is not ItemStack s || !Items.Get(s.Item).Fits(target) ||
                !CanEquipHands(s.Item, target, allowDual)) return false;
            var worn = Equipped(target);
            _equipment[(int)target] = s.Instance;
            _slots[slot] = worn is ItemInstance instance ? new ItemStack(instance, 1) : null;
            return true;
        }

        /// <summary>A greatsword uses both hands. A second sword requires training and a compatible blade in the main hand.</summary>
        public bool CanEquipHands(ItemId item, EquipmentSlot target, bool allowDual = false) => target switch
        {
            EquipmentSlot.MainHand => HandsCompatible(item, OffHand, allowDual),
            EquipmentSlot.OffHand => HandsCompatible(Weapon, item, allowDual),
            _ => true,
        };

        internal static bool HandsCompatible(ItemId? main, ItemId? offHand, bool allowDual = false)
        {
            if (offHand == null) return true;
            if (Items.IsDualSword(offHand)) return allowDual && Items.IsDualSword(main);
            return main == null || !Items.Get(main.Value).TwoHanded;
        }

        public bool Unequip(ItemKind kind) =>
            kind == ItemKind.Weapon ? Unequip(EquipmentSlot.MainHand) : kind == ItemKind.Armor && Unequip(EquipmentSlot.Chest);

        /// <summary>Moves the exact equipped item into the first free bag slot, if one exists.</summary>
        public bool Unequip(EquipmentSlot slot)
        {
            if (Equipped(slot) is not ItemInstance worn) return false;
            if (slot == EquipmentSlot.MainHand && Items.IsDualSword(OffHand)) return false;
            int free = Array.IndexOf(_slots, null);
            if (free < 0) return false;
            _slots[free] = new ItemStack(worn, 1);
            _equipment[(int)slot] = null;
            return true;
        }
    }
}
