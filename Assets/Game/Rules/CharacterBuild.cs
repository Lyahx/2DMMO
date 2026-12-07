using System;
using System.Runtime.Serialization;

namespace Game.Rules
{
    public enum HeroAttribute { Strength, Agility, Vitality }
    public enum PassiveAbility
    {
        Vitality, Footwork, Focus, GreatPoise, KatanaEdge, RapierPrecision, DaggerEdge, ShieldGuard, DualRhythm, DualWield,
        VanguardDiscipline, MeasuredBreath, HammerWeight, StoneIntent, PaperSilk, Afterimage, LongMeasure, ExactPoint,
        SoftLanding, DeepFang, TowerFooting, GuardedResolve, MatchedTempo, ClosingPair
    }

    /// <summary>The complete character build, including empty (-1) or assigned hotbar slots in order.</summary>
    [DataContract]
    public sealed class BuildSnapshot
    {
        [DataMember(IsRequired = true)] public int Strength;
        [DataMember(IsRequired = true)] public int Agility;
        [DataMember(IsRequired = true)] public int Vitality;
        [DataMember(IsRequired = true)] public int Mastery;
        [DataMember(EmitDefaultValue = false)] public int GreatswordMastery;
        [DataMember(EmitDefaultValue = false)] public int KatanaMastery;
        [DataMember(EmitDefaultValue = false)] public int RapierMastery;
        [DataMember(EmitDefaultValue = false)] public int DaggerMastery;
        [DataMember(EmitDefaultValue = false)] public int ShieldMastery;
        [DataMember(EmitDefaultValue = false)] public int DualMastery;
        [DataMember(IsRequired = true)] public int Learned;
        [DataMember(IsRequired = true)] public int Passives;
        [DataMember(IsRequired = true)] public int[] Active;
    }

    /// <summary>Character training and active loadout. Earned points follow level, so there is no balance to award twice.</summary>
    public sealed class CharacterBuild
    {
        public const int ActiveSlotCount = 4;
        public const int StatPointsPerLevel = 3;
        public const int GuardBreakMastery = 20;
        public const int FamilyPassiveMastery = 12;
        public const int MasteryCap = 1000;

        const int AttributeCount = 3, PassiveCount = (int)PassiveAbility.ClosingPair + 1, SkillCount = (int)Skill.TwinTempest + 1;
        const int AllSkillsMask = (int)((1u << SkillCount) - 1u);
        const int AllPassivesMask = (1 << PassiveCount) - 1;
        readonly int[] attributes = new int[AttributeCount];
        readonly Skill?[] active = new Skill?[ActiveSlotCount];
        int learned;
        int passives;

        public int Mastery { get; private set; }
        int greatswordMastery, katanaMastery, rapierMastery, daggerMastery, shieldMastery, dualMastery;
        public bool HasSpend => SpentAttributes > 0 || learned != 0 || passives != 0;

        int SpentAttributes => attributes[0] + attributes[1] + attributes[2];
        int SpentSkills
        {
            get
            {
                int used = 0;
                for (int bits = learned; bits != 0; bits &= bits - 1) used++;
                for (int bits = passives; bits != 0; bits &= bits - 1) used++;
                return used;
            }
        }

        static int EarnedLevels(int level) => Math.Clamp(level, 1, Tuning.MaxLevel) - 1;

        public int Attribute(HeroAttribute attribute) => ValidAttribute(attribute) ? attributes[(int)attribute] : 0;
        public int StatPoints(int level) => Math.Max(0, EarnedLevels(level) * StatPointsPerLevel - SpentAttributes);
        public int SkillPoints(int level) => Math.Max(0, EarnedLevels(level) - SpentSkills);

        public bool Spend(HeroAttribute attribute, int level)
        {
            if (!ValidAttribute(attribute) || StatPoints(level) == 0) return false;
            attributes[(int)attribute]++;
            return true;
        }

        public bool Knows(Skill skill) => ValidSkill(skill) && (learned & (1 << (int)skill)) != 0;
        public bool Knows(PassiveAbility passive) => ValidPassive(passive) && (passives & (1 << (int)passive)) != 0;
        public bool Uses(PassiveAbility passive, Inventory inventory) =>
            Knows(passive) && (PassiveStyle(passive) is not WeaponStyle style || inventory.SupportsStyle(style));

        bool MeetsRequirements(Skill skill, int level) => level >= Progression.UnlockLevel(skill) &&
            (skill switch
            {
                Skill.GuardBreak => Mastery >= GuardBreakMastery && Knows(Skill.Spin),
                Skill.DualCross => Knows(PassiveAbility.DualWield),
                _ => SkillStyle(skill) != WeaponStyle.DualWield || Knows(PassiveAbility.DualWield),
            });

        public static WeaponStyle SkillStyle(Skill skill) => skill switch
        {
            Skill.GreatCleave => WeaponStyle.Greatsword,
            Skill.KatanaDraw => WeaponStyle.Katana,
            Skill.RapierThrust => WeaponStyle.Rapier,
            Skill.DaggerFlurry => WeaponStyle.Dagger,
            Skill.ShieldBash => WeaponStyle.Shield,
            Skill.DualCross => WeaponStyle.DualWield,
            _ => WeaponSkillCatalog.Find(skill)?.Style ?? WeaponStyle.OneHanded,
        };

        public static WeaponStyle? PassiveStyle(PassiveAbility passive) => passive switch
        {
            PassiveAbility.GreatPoise => WeaponStyle.Greatsword,
            PassiveAbility.KatanaEdge => WeaponStyle.Katana,
            PassiveAbility.RapierPrecision => WeaponStyle.Rapier,
            PassiveAbility.DaggerEdge => WeaponStyle.Dagger,
            PassiveAbility.ShieldGuard => WeaponStyle.Shield,
            PassiveAbility.DualRhythm => WeaponStyle.DualWield,
            PassiveAbility.DualWield => WeaponStyle.OneHanded,
            _ => WeaponSkillCatalog.Find(passive)?.Style,
        };

        bool MeetsRequirements(PassiveAbility passive, int level) => level >= PassiveUnlockLevel(passive) &&
            (passive switch
            {
                PassiveAbility.GreatPoise => greatswordMastery >= FamilyPassiveMastery && Knows(Skill.GreatCleave),
                PassiveAbility.KatanaEdge => katanaMastery >= FamilyPassiveMastery && Knows(Skill.KatanaDraw),
                PassiveAbility.RapierPrecision => rapierMastery >= FamilyPassiveMastery && Knows(Skill.RapierThrust),
                PassiveAbility.DaggerEdge => daggerMastery >= FamilyPassiveMastery && Knows(Skill.DaggerFlurry),
                PassiveAbility.ShieldGuard => shieldMastery >= FamilyPassiveMastery && Knows(Skill.ShieldBash),
                PassiveAbility.DualRhythm => dualMastery >= FamilyPassiveMastery && Knows(Skill.DualCross),
                PassiveAbility.DualWield => Mastery >= FamilyPassiveMastery,
                _ => WeaponSkillCatalog.Find(passive) is not { } definition ||
                    (MasteryFor(definition.Style) >= PassiveMasteryRequired(passive) &&
                    (definition.Style != WeaponStyle.DualWield || Knows(PassiveAbility.DualWield))),
            });

        public static int PassiveUnlockLevel(PassiveAbility passive) => passive switch
        {
            PassiveAbility.Vitality => 2,
            PassiveAbility.Footwork => 3,
            PassiveAbility.Focus => 4,
            PassiveAbility.GreatPoise or PassiveAbility.KatanaEdge or PassiveAbility.RapierPrecision or PassiveAbility.DaggerEdge or
                PassiveAbility.ShieldGuard or PassiveAbility.DualRhythm or PassiveAbility.DualWield => 4,
            _ => WeaponSkillCatalog.Find(passive) is { } definition ? 2 + 2 * definition.Rank : int.MaxValue,
        };

        public static int PassiveMasteryRequired(PassiveAbility passive) => passive switch
        {
            PassiveAbility.GreatPoise or PassiveAbility.KatanaEdge or PassiveAbility.RapierPrecision or PassiveAbility.DaggerEdge or
                PassiveAbility.ShieldGuard or PassiveAbility.DualRhythm or PassiveAbility.DualWield => FamilyPassiveMastery,
            _ => WeaponSkillCatalog.Find(passive) is { } definition ? definition.Rank * 8 : 0,
        };

        public bool CanLearn(Skill skill, int level) =>
            ValidSkill(skill) && !Knows(skill) && MeetsRequirements(skill, level) && SkillPoints(level) > 0;

        public bool CanLearn(PassiveAbility passive, int level) =>
            ValidPassive(passive) && !Knows(passive) && MeetsRequirements(passive, level) && SkillPoints(level) > 0;

        public bool Learn(Skill skill, int level)
        {
            if (!CanLearn(skill, level)) return false;
            learned |= 1 << (int)skill;
            int firstFree = Array.IndexOf(active, (Skill?)null);
            if (firstFree >= 0) active[firstFree] = skill;
            return true;
        }

        public bool Learn(PassiveAbility passive, int level)
        {
            if (!CanLearn(passive, level)) return false;
            passives |= 1 << (int)passive;
            return true;
        }

        public Skill? ActiveSkill(int slot) => ValidSlot(slot) ? active[slot] : null;

        /// <summary>Moves a learned skill to this slot. A null assignment clears it.</summary>
        public bool Assign(int slot, Skill? skill)
        {
            if (!ValidSlot(slot) || skill.HasValue && !Knows(skill.Value)) return false;
            if (skill.HasValue)
            {
                int previous = Array.IndexOf(active, skill);
                if (previous >= 0) active[previous] = null;
            }
            active[slot] = skill;
            return true;
        }

        public int MasteryFor(WeaponStyle style) => style switch
        {
            WeaponStyle.OneHanded => Mastery,
            WeaponStyle.Greatsword => greatswordMastery,
            WeaponStyle.Katana => katanaMastery,
            WeaponStyle.Rapier => rapierMastery,
            WeaponStyle.Dagger => daggerMastery,
            WeaponStyle.Shield => shieldMastery,
            WeaponStyle.DualWield => dualMastery,
            _ => 0,
        };

        public void AwardMastery() => AwardMastery(WeaponStyle.OneHanded);

        public void AwardMastery(WeaponStyle style)
        {
            switch (style)
            {
                case WeaponStyle.OneHanded: if (Mastery < MasteryCap) Mastery++; break;
                case WeaponStyle.Greatsword: if (greatswordMastery < MasteryCap) greatswordMastery++; break;
                case WeaponStyle.Katana: if (katanaMastery < MasteryCap) katanaMastery++; break;
                case WeaponStyle.Rapier: if (rapierMastery < MasteryCap) rapierMastery++; break;
                case WeaponStyle.Dagger: if (daggerMastery < MasteryCap) daggerMastery++; break;
                case WeaponStyle.Shield: if (shieldMastery < MasteryCap) shieldMastery++; break;
                case WeaponStyle.DualWield: if (dualMastery < MasteryCap) dualMastery++; break;
            }
        }

        /// <summary>Returns allocated points. Sword experience stays earned.</summary>
        public void Reset()
        {
            Array.Clear(attributes, 0, attributes.Length);
            Array.Clear(active, 0, active.Length);
            learned = 0;
            passives = 0;
        }

        /// <summary>Preserves the skills and their original key positions in v1 and v1.1 saves.</summary>
        public static CharacterBuild Legacy(int level)
        {
            var build = new CharacterBuild();
            for (int i = 0; i < (int)Skill.GuardBreak; i++)
            {
                var skill = (Skill)i;
                if (!build.Learn(skill, level)) continue;
                build.Assign(i, skill);
            }
            return build;
        }

        public BuildSnapshot Snapshot()
        {
            var saved = new BuildSnapshot
            {
                Strength = Attribute(HeroAttribute.Strength),
                Agility = Attribute(HeroAttribute.Agility),
                Vitality = Attribute(HeroAttribute.Vitality),
                Mastery = Mastery,
                GreatswordMastery = greatswordMastery,
                KatanaMastery = katanaMastery,
                RapierMastery = rapierMastery,
                DaggerMastery = daggerMastery,
                ShieldMastery = shieldMastery,
                DualMastery = dualMastery,
                Learned = learned,
                Passives = passives,
                Active = new int[ActiveSlotCount],
            };
            for (int i = 0; i < active.Length; i++) saved.Active[i] = (int?)active[i] ?? -1;
            return saved;
        }

        /// <summary>Validates external data before giving it to the live session.</summary>
        public static bool TryRestore(BuildSnapshot saved, int level, out CharacterBuild restored)
        {
            restored = null;
            if (saved == null || level < 1 || level > Tuning.MaxLevel ||
                saved.Mastery < 0 || saved.Mastery > MasteryCap ||
                saved.GreatswordMastery < 0 || saved.GreatswordMastery > MasteryCap ||
                saved.KatanaMastery < 0 || saved.KatanaMastery > MasteryCap ||
                saved.RapierMastery < 0 || saved.RapierMastery > MasteryCap ||
                saved.DaggerMastery < 0 || saved.DaggerMastery > MasteryCap ||
                saved.ShieldMastery < 0 || saved.ShieldMastery > MasteryCap ||
                saved.DualMastery < 0 || saved.DualMastery > MasteryCap ||
                (saved.Learned & ~AllSkillsMask) != 0 || (saved.Passives & ~AllPassivesMask) != 0 ||
                saved.Active == null || saved.Active.Length != ActiveSlotCount) return false;

            int statBudget = EarnedLevels(level) * StatPointsPerLevel;
            if (saved.Strength < 0 || saved.Strength > statBudget ||
                saved.Agility < 0 || saved.Agility > statBudget ||
                saved.Vitality < 0 || saved.Vitality > statBudget ||
                saved.Strength + saved.Agility + saved.Vitality > statBudget) return false;

            var build = new CharacterBuild
            {
                Mastery = saved.Mastery,
                greatswordMastery = saved.GreatswordMastery,
                katanaMastery = saved.KatanaMastery,
                rapierMastery = saved.RapierMastery,
                daggerMastery = saved.DaggerMastery,
                shieldMastery = saved.ShieldMastery,
                dualMastery = saved.DualMastery,
                learned = saved.Learned,
                passives = saved.Passives,
            };
            if (build.SpentSkills > EarnedLevels(level)) return false;
            build.attributes[(int)HeroAttribute.Strength] = saved.Strength;
            build.attributes[(int)HeroAttribute.Agility] = saved.Agility;
            build.attributes[(int)HeroAttribute.Vitality] = saved.Vitality;

            for (int i = 0; i < SkillCount; i++)
            {
                var skill = (Skill)i;
                if (build.Knows(skill) && !build.MeetsRequirements(skill, level)) return false;
            }
            for (int i = 0; i < PassiveCount; i++)
            {
                var passive = (PassiveAbility)i;
                if (build.Knows(passive) && !build.MeetsRequirements(passive, level)) return false;
            }
            int assigned = 0;
            for (int i = 0; i < saved.Active.Length; i++)
            {
                if (saved.Active[i] == -1) continue;
                var skill = (Skill)saved.Active[i];
                if (!build.Knows(skill)) return false;
                int bit = 1 << (int)skill;
                if ((assigned & bit) != 0) return false;
                assigned |= bit;
                build.active[i] = skill;
            }
            restored = build;
            return true;
        }

        static bool ValidAttribute(HeroAttribute attribute) => (uint)attribute < AttributeCount;
        static bool ValidSkill(Skill skill) => (uint)skill < SkillCount;
        static bool ValidPassive(PassiveAbility passive) => (uint)passive < PassiveCount;
        static bool ValidSlot(int slot) => (uint)slot < ActiveSlotCount;
    }
}
