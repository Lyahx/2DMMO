using System;

namespace Game.Rules
{
    /// <summary>Stable learned ability IDs. Hotbar assignments store these independently of position.</summary>
    public enum Skill
    {
        Dash = 0, Spin = 1, Power = 2, GuardBreak = 3, GreatCleave = 4, KatanaDraw = 5,
        RapierThrust = 6, DaggerFlurry = 7, ShieldBash = 8, DualCross = 9,
        VanguardCut, TurningGuard, SilverLine,
        IronDescent, FractureMarch, CrownSweep,
        PetalStep, MoonReturn, EchoBlossom,
        QuillLunge, NeedleRiposte, PiercingTempo,
        ShadeStep, ViperFan, TwinFang,
        RampartMarch, AegisPulse, LastBastion,
        ScissorDash, ReversalWeave, TwinTempest,
    }

    /// <summary>Level 1-10. Xp counts toward the next level and stays 0 at the cap.</summary>
    public sealed class Progression
    {
        public int Level { get; private set; } = 1;
        public int Xp { get; private set; }
        public CharacterBuild Build { get; }
        public int XpToNext => Level * Tuning.XpPerLevel;
        public bool AtMaxLevel => Level >= Tuning.MaxLevel;

        public Progression() : this(1, 0) { }

        /// <summary>A loaded save's level, XP and optional character build.</summary>
        public Progression(int level, int xp, CharacterBuild build = null)
        {
            Level = level;
            Xp = xp;
            Build = build ?? new CharacterBuild();
        }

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

        /// <summary>Level eligibility only. Combat uses the learned and assigned skill from Build.</summary>
        public bool IsUnlocked(Skill skill) => Level >= UnlockLevel(skill);

        public static int UnlockLevel(Skill skill) => skill switch
        {
            Skill.Dash => Tuning.DashUnlockLevel,
            Skill.Spin => Tuning.SpinUnlockLevel,
            Skill.Power => Tuning.PowerUnlockLevel,
            Skill.GuardBreak => 5,
            Skill.GreatCleave or Skill.KatanaDraw or Skill.RapierThrust or Skill.DaggerFlurry or Skill.ShieldBash or Skill.DualCross => 3,
            _ => WeaponSkillCatalog.Find(skill) is { } ability ? 1 + 2 * ability.Rank : int.MaxValue,
        };
    }

    /// <summary>Base hero progression plus the rolled bonuses of every equipped item.</summary>
    public static class Stats
    {
        static readonly EquipmentSlot[] Slots = (EquipmentSlot[])Enum.GetValues(typeof(EquipmentSlot));

        public static int MaxHp(Progression progression, Inventory inventory) =>
            Tuning.HeroMaxHp + (progression.Level - 1) * Tuning.HpPerLevel + Sum(inventory, item => item.MaxHp) +
            5 * progression.Build.Attribute(HeroAttribute.Vitality) +
            (progression.Build.Knows(PassiveAbility.Vitality) ? 15 : 0);

        public static int Attack(Progression progression, Inventory inventory) =>
            Tuning.HeroAttack + (progression.Level - 1) * Tuning.AttackPerLevel + Sum(inventory, item => item.Attack) +
            progression.Build.Attribute(HeroAttribute.Strength);

        public static int DamageReduction(Inventory inventory) => Sum(inventory, item => item.DamageReduction);
        public static int CriticalChance(Inventory inventory) => Math.Min(Tuning.MaxGearPercent, Sum(inventory, item => item.CriticalChance));
        public static int AttackSpeed(Inventory inventory) => Math.Min(Tuning.MaxGearPercent, Sum(inventory, item => item.AttackSpeed));
        public static int HealthRegen(Inventory inventory) => Sum(inventory, item => item.HealthRegen);

        // Crafted weapons keep the gates of the weapon they look like (Items.WornAs), times the floor they are made for; Training and the item tooltips follow.
        public static int RequiredStrength(ItemId item) => Items.Get(item).Floor * (Items.WornAs(item) switch
        {
            ItemId.SteelSword => 2,
            ItemId.ForestSword => 4,
            ItemId.GuardGreatsword => 5,
            _ => 0,
        });

        public static int RequiredAgility(ItemId item) => Items.Get(item).Floor * (Items.WornAs(item) switch
        {
            ItemId.GuardKatana => 5,
            ItemId.GuardRapier => 4,
            ItemId.GuardDagger => 2,
            _ => 0,
        });

        public static bool MeetsWeaponRequirements(Progression progression, ItemId item) =>
            progression.Build.Attribute(HeroAttribute.Strength) >= RequiredStrength(item) &&
            progression.Build.Attribute(HeroAttribute.Agility) >= RequiredAgility(item);

        public static int DamageReduction(Progression progression, Inventory inventory) =>
            DamageReduction(inventory) + (inventory.SupportsStyle(WeaponStyle.Greatsword) &&
                progression.Build.Knows(PassiveAbility.GreatPoise) ? 2 : 0) +
            (inventory.SupportsStyle(WeaponStyle.Shield) && progression.Build.Knows(PassiveAbility.ShieldGuard) ? 2 : 0);

        public static int CriticalChance(Progression progression, Inventory inventory) =>
            Math.Min(Tuning.MaxGearPercent, CriticalChance(inventory) + progression.Build.Attribute(HeroAttribute.Agility)
                + (progression.Build.Knows(PassiveAbility.Focus) ? 4 : 0)
                + (inventory.SupportsStyle(WeaponStyle.Katana) && progression.Build.Knows(PassiveAbility.KatanaEdge) ? 4 : 0)
                + (inventory.SupportsStyle(WeaponStyle.Rapier) ? 5 + (progression.Build.Knows(PassiveAbility.RapierPrecision) ? 4 : 0) : 0));

        public static int AttackSpeed(Progression progression, Inventory inventory) =>
            Math.Min(Tuning.MaxGearPercent, AttackSpeed(inventory) + progression.Build.Attribute(HeroAttribute.Agility) +
                (inventory.SupportsStyle(WeaponStyle.DualWield) && progression.Build.Knows(PassiveAbility.DualRhythm) ? 6 : 0));

        public static int IncomingDamage(int amount, Inventory inventory) =>
            amount > 0 ? Math.Max(1, amount - DamageReduction(inventory)) : amount;

        public static int IncomingDamage(int amount, Progression progression, Inventory inventory) =>
            amount > 0 ? Math.Max(1, amount - DamageReduction(progression, inventory)) : amount;

        public static float SwingTime(float duration, Inventory inventory) => duration / (1f + AttackSpeed(inventory) / 100f);

        public static float SwingTime(float duration, Progression progression, Inventory inventory) =>
            duration / (1f + AttackSpeed(progression, inventory) / 100f);

        static int Sum(Inventory inventory, Func<ItemInstance, int> select)
        {
            int total = 0;
            foreach (var slot in Slots)
                if (inventory.Equipped(slot) is ItemInstance item) total += select(item);
            return total;
        }
    }
}
