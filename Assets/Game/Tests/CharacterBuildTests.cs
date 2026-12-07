using Game.Rules;
using NUnit.Framework;

public class CharacterBuildTests
{
    [Test]
    public void MultiLevelGainMakesPointsAvailableOnceAndAppliesAttributes()
    {
        var progression = new Progression();
        var inventory = new Inventory();
        var build = progression.Build;
        Assert.That(build.Spend(HeroAttribute.Strength, progression.Level), Is.False);
        Assert.That(progression.AddXp(Tuning.XpPerLevel * 3), Is.EqualTo(2));
        Assert.That(build.StatPoints(progression.Level), Is.EqualTo(6));
        Assert.That(build.SkillPoints(progression.Level), Is.EqualTo(2));

        Assert.That(build.Spend(HeroAttribute.Strength, progression.Level), Is.True);
        Assert.That(build.Spend(HeroAttribute.Agility, progression.Level), Is.True);
        Assert.That(build.Spend(HeroAttribute.Vitality, progression.Level), Is.True);
        Assert.That(build.Learn(PassiveAbility.Vitality, progression.Level), Is.True);
        Assert.That(build.StatPoints(progression.Level), Is.EqualTo(3));
        Assert.That(build.SkillPoints(progression.Level), Is.EqualTo(1));
        Assert.That(Stats.Attack(progression, inventory), Is.EqualTo(Tuning.HeroAttack + 2 * Tuning.AttackPerLevel + 1));
        Assert.That(Stats.MaxHp(progression, inventory), Is.EqualTo(Tuning.HeroMaxHp + 2 * Tuning.HpPerLevel + 20));
        Assert.That(Stats.CriticalChance(progression, inventory), Is.EqualTo(1));
        Assert.That(Stats.AttackSpeed(progression, inventory), Is.EqualTo(1));
        Assert.That(Stats.SwingTime(1f, progression, inventory), Is.EqualTo(1f / 1.01f).Within(0.001f));
        Assert.That(Stats.RequiredStrength(ItemId.IronSword), Is.Zero);
        Assert.That(Stats.RequiredStrength(ItemId.SteelSword), Is.EqualTo(2));
        Assert.That(Stats.RequiredStrength(ItemId.ForestSword), Is.EqualTo(4));
    }

    // v1.6 Task 6 fix: crafted weapons keep the stat requirements of the weapon they look like (Items.WornAs).
    [TestCase(ItemId.CopperSword, ItemId.SteelSword)]
    [TestCase(ItemId.CopperGreatsword, ItemId.GuardGreatsword)]
    [TestCase(ItemId.CopperKatana, ItemId.GuardKatana)]
    [TestCase(ItemId.CopperRapier, ItemId.GuardRapier)]
    [TestCase(ItemId.CopperDagger, ItemId.GuardDagger)]
    [TestCase(ItemId.GroveFang, ItemId.ForestSword)]
    public void CraftedWeaponsKeepTheirTwinsRequirements(ItemId crafted, ItemId twin)
    {
        Assert.That(Stats.RequiredStrength(twin) + Stats.RequiredAgility(twin), Is.Positive, "the twin has a gate");
        Assert.AreEqual(Stats.RequiredStrength(twin), Stats.RequiredStrength(crafted), "strength");
        Assert.AreEqual(Stats.RequiredAgility(twin), Stats.RequiredAgility(crafted), "agility");
    }

    [Test]
    public void GuardBreakRequiresSpinAndMasteryAndCanMoveToTheFourthSlot()
    {
        var build = new CharacterBuild();
        Assert.That(build.Learn(Skill.Dash, 1), Is.False);
        for (int i = 0; i < CharacterBuild.GuardBreakMastery - 1; i++) build.AwardMastery();
        Assert.That(build.Learn(Skill.Spin, 4), Is.True);
        Assert.That(build.Learn(Skill.GuardBreak, 6), Is.False);
        build.AwardMastery();
        Assert.That(build.CanLearn(Skill.GuardBreak, 4), Is.False);
        Assert.That(build.Learn(Skill.GuardBreak, 5), Is.True);
        Assert.That(build.ActiveSkill(1), Is.EqualTo(Skill.GuardBreak));
        Assert.That(build.Assign(3, Skill.GuardBreak), Is.True);
        Assert.That(build.ActiveSkill(1), Is.Null);
        Assert.That(build.ActiveSkill(3), Is.EqualTo(Skill.GuardBreak));
        Assert.That(build.Assign(3, Skill.Power), Is.False);
        Assert.That(build.ActiveSkill(3), Is.EqualTo(Skill.GuardBreak));
    }

    [Test]
    public void LegacyBuildKeepsMilestoneSlotsAndResetKeepsMastery()
    {
        var oldLevelFour = CharacterBuild.Legacy(4);
        Assert.That(oldLevelFour.ActiveSkill(0), Is.EqualTo(Skill.Dash));
        Assert.That(oldLevelFour.ActiveSkill(1), Is.EqualTo(Skill.Spin));
        Assert.That(oldLevelFour.ActiveSkill(2), Is.Null);
        Assert.That(oldLevelFour.ActiveSkill(3), Is.Null);

        var build = CharacterBuild.Legacy(6);
        Assert.That(build.ActiveSkill(2), Is.EqualTo(Skill.Power));
        Assert.That(build.Knows(Skill.GuardBreak), Is.False);
        Assert.That(build.SkillPoints(6), Is.EqualTo(2));
        build.Spend(HeroAttribute.Strength, 6);
        for (int i = 0; i <= CharacterBuild.MasteryCap; i++) build.AwardMastery();
        build.Reset();
        Assert.That(build.Mastery, Is.EqualTo(CharacterBuild.MasteryCap));
        Assert.That(build.HasSpend, Is.False);
        Assert.That(build.StatPoints(6), Is.EqualTo(15));
        Assert.That(build.SkillPoints(6), Is.EqualTo(5));
        Assert.That(build.ActiveSkill(0), Is.Null);
    }

    [Test]
    public void RestoringRejectsOverspendUnlearnedDuplicateAndMalformedAssignments()
    {
        var build = CharacterBuild.Legacy(6);
        var saved = build.Snapshot();
        Assert.That(CharacterBuild.TryRestore(saved, 6, out var restored), Is.True);
        Assert.That(restored.ActiveSkill(2), Is.EqualTo(Skill.Power));
        saved.Active[3] = (int)Skill.GuardBreak;
        Assert.That(CharacterBuild.TryRestore(saved, 6, out _), Is.False);
        saved.Active[3] = (int)Skill.Dash;
        Assert.That(CharacterBuild.TryRestore(saved, 6, out _), Is.False);
        saved.Active[3] = 32;
        Assert.That(CharacterBuild.TryRestore(saved, 6, out _), Is.False);
        saved.Active[3] = -1;
        saved.Strength = 15;
        saved.Vitality = 1;
        Assert.That(CharacterBuild.TryRestore(saved, 6, out _), Is.False);
        Assert.That(restored.ActiveSkill(3), Is.Null);
    }
}
