using System;

namespace Game.Rules
{
    /// <summary>Same order as HeroCombat's skill indices (Dash = 0, Spin = 1, Power = 2).</summary>
    public enum Skill { Dash, Spin, Power }

    /// <summary>Level 1-10. Xp counts toward the next level and stays 0 at the cap.</summary>
    public sealed class Progression
    {
        public int Level { get; private set; } = 1;
        public int Xp { get; private set; }
        public int XpToNext => Level * Tuning.XpPerLevel;
        public bool AtMaxLevel => Level >= Tuning.MaxLevel;

        public Progression() { }
        /// <summary>A loaded save's level and XP.</summary>
        public Progression(int level, int xp) { Level = level; Xp = xp; }

        /// <summary>Returns how many levels this gain climbed (one kill can climb several).</summary>
        public int AddXp(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            int start = Level;
            Xp += amount;
            while (!AtMaxLevel && Xp >= XpToNext)
            {
                Xp -= XpToNext;
                Level++;
            }
            if (AtMaxLevel) Xp = 0;
            return Level - start;
        }

        public bool IsUnlocked(Skill skill) => Level >= UnlockLevel(skill);

        public static int UnlockLevel(Skill skill) => skill switch
        {
            Skill.Dash => Tuning.DashUnlockLevel,
            Skill.Spin => Tuning.SpinUnlockLevel,
            _ => Tuning.PowerUnlockLevel,
        };
    }

    /// <summary>The hero's max health and attack, the only place they are worked out.</summary>
    public static class Stats
    {
        public static int MaxHp(Progression progression, Inventory inventory) =>
            Tuning.HeroMaxHp + (progression.Level - 1) * Tuning.HpPerLevel + Bonus(inventory.Armor);

        public static int Attack(Progression progression, Inventory inventory) =>
            Tuning.HeroAttack + (progression.Level - 1) * Tuning.AttackPerLevel + Bonus(inventory.Weapon);

        static int Bonus(ItemId? worn) => worn is ItemId id ? Items.Get(id).Bonus : 0;
    }
}
