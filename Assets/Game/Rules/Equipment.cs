using System;

namespace Game.Rules
{
    public enum EquipmentSlot { MainHand, OffHand, Head, Chest, Hands, Feet, Legs, Necklace, Ring1, Ring2 }
    public enum ItemRarity { Common, Uncommon, Rare, Epic }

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
                maxHp: definition.Slot == EquipmentSlot.Chest ? definition.Bonus : 0);
        }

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
        enum Stat { Attack, MaxHp, DamageReduction, CriticalChance, AttackSpeed, HealthRegen }

        public static ItemInstance Roll(ItemId id, ItemRarity rarity, Random dice)
        {
            if (dice == null) throw new ArgumentNullException(nameof(dice));
            if (rarity is < ItemRarity.Common or > ItemRarity.Epic) throw new ArgumentOutOfRangeException(nameof(rarity));
            var definition = Items.Get(id);
            if (definition.Slot == null) return ItemInstance.Standard(id);

            int tier = (int)rarity;
            var primary = definition.Slot switch
            {
                EquipmentSlot.MainHand => Stat.Attack,
                EquipmentSlot.OffHand when definition.Style == WeaponStyle.Dagger => Stat.Attack,
                EquipmentSlot.OffHand or EquipmentSlot.Feet => Stat.DamageReduction,
                EquipmentSlot.Hands => Stat.AttackSpeed,
                EquipmentSlot.Necklace => Stat.HealthRegen,
                EquipmentSlot.Ring1 => Stat.CriticalChance,
                _ => Stat.MaxHp,
            };
            var values = new int[6];
            values[(int)primary] = Primary(primary, definition.Bonus, tier, dice);

            // Select distinct secondary stats. The primary stays on its own roll.
            var extras = new Stat[values.Length - 1];
            for (int i = 0, next = 0; i < values.Length; i++)
                if (i != (int)primary) extras[next++] = (Stat)i;
            for (int i = 0; i < tier; i++)
            {
                int index = dice.Next(i, extras.Length);
                Stat stat = extras[index];
                extras[index] = extras[i];
                values[(int)stat] = Secondary(stat, tier, dice);
            }

            int sockets = rarity switch
            {
                ItemRarity.Rare => 1,
                ItemRarity.Epic => dice.Next(2, 4),
                _ => 0,
            };
            return new ItemInstance(id, rarity, values[0], values[1], values[2], values[3], values[4], values[5], sockets);
        }

        static int Primary(Stat stat, int bonus, int tier, Random dice) => stat switch
        {
            Stat.Attack => dice.Next(Math.Max(1, bonus - 2) + tier * 2, Math.Max(4, bonus + 3) + tier * 2),
            Stat.MaxHp => dice.Next(Math.Max(3, bonus - 3) + tier * 3, Math.Max(8, bonus + 4) + tier * 3),
            Stat.DamageReduction => dice.Next(1 + tier / 2, 3 + tier / 2),
            Stat.CriticalChance => dice.Next(2 + tier * 2, 5 + tier * 2),
            Stat.AttackSpeed => dice.Next(3 + tier * 2, 7 + tier * 2),
            _ => dice.Next(1 + tier / 2, 3 + tier / 2),
        };

        static int Secondary(Stat stat, int tier, Random dice) => stat switch
        {
            Stat.Attack => dice.Next(1, 2 + tier),
            Stat.MaxHp => dice.Next(3 + tier, 6 + tier * 2),
            Stat.DamageReduction => dice.Next(1, 2 + tier / 2),
            Stat.CriticalChance => dice.Next(1, 3 + tier),
            Stat.AttackSpeed => dice.Next(2, 4 + tier),
            _ => dice.Next(1, 2 + tier / 2),
        };
    }
}
