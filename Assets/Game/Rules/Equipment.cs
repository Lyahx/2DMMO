using System;

namespace Game.Rules
{
    public enum EquipmentSlot { MainHand, OffHand, Head, Chest, Hands, Feet, Legs, Necklace, Ring1, Ring2 }
    public enum ItemRarity { Common, Uncommon, Rare, Epic }
    /// <summary>The six rolled stats, in ItemInstance's field order.</summary>
    public enum ItemStat { Attack, MaxHp, DamageReduction, CriticalChance, AttackSpeed, HealthRegen }

    /// <summary>The exact item that was obtained. Attack and HP are flat, reduction is flat damage per hit,
    /// critical chance and attack speed are percentage points, and regeneration is HP per second.</summary>
    public readonly struct ItemInstance
    {
        public readonly ItemId Id;
        public readonly ItemRarity Rarity;
        public readonly int Attack, MaxHp, DamageReduction, CriticalChance, AttackSpeed, HealthRegen, Sockets;

        public ItemInstance(ItemId id, ItemRarity rarity, int attack = 0, int maxHp = 0, int damageReduction = 0,
            int criticalChance = 0, int attackSpeed = 0, int healthRegen = 0, int sockets = 0)
        {
            Id = id;
            Rarity = rarity;
            Attack = attack;
            MaxHp = maxHp;
            DamageReduction = damageReduction;
            CriticalChance = criticalChance;
            AttackSpeed = attackSpeed;
            HealthRegen = healthRegen;
            Sockets = sockets;
        }

        /// <summary>Starter, shop and v1 equipment retain their original bonuses without a random roll.</summary>
        public static ItemInstance Standard(ItemId id)
        {
            var definition = Items.Get(id);
            return new ItemInstance(id, ItemRarity.Common,
                attack: definition.Kind == ItemKind.Weapon ? definition.Bonus : 0,
                maxHp: definition.Slot == EquipmentSlot.Chest && EquipmentRoll.PrimaryOf(id) == ItemStat.MaxHp ? definition.Bonus : 0); // a leather chest's Bonus is not max HP
        }

        public int Get(ItemStat stat) => stat switch
        {
            ItemStat.Attack => Attack,
            ItemStat.MaxHp => MaxHp,
            ItemStat.DamageReduction => DamageReduction,
            ItemStat.CriticalChance => CriticalChance,
            ItemStat.AttackSpeed => AttackSpeed,
            _ => HealthRegen,
        };

        /// <summary>A copy with one stat replaced.</summary>
        public ItemInstance With(ItemStat stat, int value) => new ItemInstance(Id, Rarity,
            stat == ItemStat.Attack ? value : Attack, stat == ItemStat.MaxHp ? value : MaxHp,
            stat == ItemStat.DamageReduction ? value : DamageReduction, stat == ItemStat.CriticalChance ? value : CriticalChance,
            stat == ItemStat.AttackSpeed ? value : AttackSpeed, stat == ItemStat.HealthRegen ? value : HealthRegen, Sockets);

        internal bool IsValid()
        {
            if (!Items.Knows(Id) || Rarity is < ItemRarity.Common or > ItemRarity.Epic) return false;
            if (Items.Get(Id).Slot == null)
                return Rarity == ItemRarity.Common && Attack == 0 && MaxHp == 0 && DamageReduction == 0 &&
                    CriticalChance == 0 && AttackSpeed == 0 && HealthRegen == 0 && Sockets == 0;
            // Save bounds leave room for balance changes while keeping derived sums safe on corrupted input.
            return Attack is >= 0 and <= 1000 && MaxHp is >= 0 and <= 1000 && DamageReduction is >= 0 and <= 1000 &&
                CriticalChance is >= 0 and <= 100 && AttackSpeed is >= 0 and <= 100 && HealthRegen is >= 0 and <= 100 &&
                Sockets >= 0 && Sockets <= (Rarity >= ItemRarity.Rare ? 3 : 0);
        }
    }

    /// <summary>Rolls every bonus of a dropped piece, including its primary stat, once when it is created.</summary>
    public static class EquipmentRoll
    {
        /// <summary>The stat a piece makes primary: its own (leather, silk and fur), else its slot's (a bag item with no slot reads as MaxHp; it is never rolled).</summary>
        public static ItemStat PrimaryOf(ItemId id)
        {
            var definition = Items.Get(id);
            if (definition.Primary is ItemStat own) return own;
            return definition.Slot switch
            {
                EquipmentSlot.MainHand => ItemStat.Attack,
                EquipmentSlot.OffHand when definition.Style == WeaponStyle.Dagger => ItemStat.Attack,
                EquipmentSlot.OffHand or EquipmentSlot.Feet => ItemStat.DamageReduction,
                EquipmentSlot.Hands => ItemStat.AttackSpeed,
                EquipmentSlot.Necklace => ItemStat.HealthRegen,
                EquipmentSlot.Ring1 => ItemStat.CriticalChance,
                _ => ItemStat.MaxHp,
            };
        }

        /// <summary>primaryScale multiplies the rolled primary stat (rounded up); the dice are used the same either way, and 1 changes nothing.
        /// The item's floor then scales every stat the same way (Tuning.FloorGearScale), after the dice: floor 1 is x1.</summary>
        public static ItemInstance Roll(ItemId id, ItemRarity rarity, Random dice, double primaryScale = 1)
        {
            if (dice == null) throw new ArgumentNullException(nameof(dice));
            if (rarity is < ItemRarity.Common or > ItemRarity.Epic) throw new ArgumentOutOfRangeException(nameof(rarity));
            var definition = Items.Get(id);
            if (definition.Slot == null) return ItemInstance.Standard(id);

            int tier = (int)rarity;
            var primary = PrimaryOf(id);
            double floorScale = Tuning.FloorGearScale[definition.Floor - 1];
            var values = new int[6];
            values[(int)primary] = (int)Math.Ceiling(Primary(primary, definition.Bonus, tier, dice) * primaryScale * floorScale);

            // Select distinct secondary stats. The primary stays on its own roll.
            var extras = new ItemStat[values.Length - 1];
            for (int i = 0, next = 0; i < values.Length; i++)
                if (i != (int)primary) extras[next++] = (ItemStat)i;
            for (int i = 0; i < tier; i++)
            {
                int index = dice.Next(i, extras.Length);
                var stat = extras[index];
                extras[index] = extras[i];
                values[(int)stat] = (int)Math.Ceiling(Secondary(stat, tier, dice) * floorScale);
            }

            int sockets = rarity switch
            {
                ItemRarity.Rare => 1,
                ItemRarity.Epic => dice.Next(2, 4),
                _ => 0,
            };
            return new ItemInstance(id, rarity, values[0], values[1], values[2], values[3], values[4], values[5], sockets);
        }

        static int Primary(ItemStat stat, int bonus, int tier, Random dice) => stat switch
        {
            ItemStat.Attack => dice.Next(Math.Max(1, bonus - 2) + tier * 2, Math.Max(4, bonus + 3) + tier * 2),
            ItemStat.MaxHp => dice.Next(Math.Max(3, bonus - 3) + tier * 3, Math.Max(8, bonus + 4) + tier * 3),
            ItemStat.DamageReduction => dice.Next(1 + tier / 2, 3 + tier / 2),
            ItemStat.CriticalChance => dice.Next(2 + tier * 2, 5 + tier * 2),
            ItemStat.AttackSpeed => dice.Next(3 + tier * 2, 7 + tier * 2),
            _ => dice.Next(1 + tier / 2, 3 + tier / 2),
        };

        static int Secondary(ItemStat stat, int tier, Random dice) => stat switch
        {
            ItemStat.Attack => dice.Next(1, 2 + tier),
            ItemStat.MaxHp => dice.Next(3 + tier, 6 + tier * 2),
            ItemStat.DamageReduction => dice.Next(1, 2 + tier / 2),
            ItemStat.CriticalChance => dice.Next(1, 3 + tier),
            ItemStat.AttackSpeed => dice.Next(2, 4 + tier),
            _ => dice.Next(1, 2 + tier / 2),
        };
    }
}
