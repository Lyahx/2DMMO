using Game.Rules;
using NUnit.Framework;

public class WeaponFamilyRulesTests
{
    [Test]
    public void SecondSwordNeedsTrainingAndAnotherOneHandedSword()
    {
        var bag = new Inventory();
        var second = new ItemInstance(ItemId.SteelSword, ItemRarity.Rare, attack: 7, sockets: 1);
        Assert.IsTrue(bag.TryAdd(second));
        Assert.IsTrue(bag.TryAdd(ItemId.GuardRapier));
        Assert.IsFalse(bag.Equip(0, EquipmentSlot.OffHand));
        Assert.AreEqual(second, bag[0]?.Instance);

        Assert.IsTrue(bag.Equip(0, EquipmentSlot.OffHand, allowDual: true));
        Assert.AreEqual(WeaponStyle.DualWield, bag.PrimaryStyle);
        Assert.IsNull(bag.SecondaryStyle);
        Assert.AreEqual(second, bag.Equipped(EquipmentSlot.OffHand));
        Assert.IsFalse(bag.Equip(1, EquipmentSlot.MainHand, allowDual: true));
        Assert.IsFalse(bag.Unequip(EquipmentSlot.MainHand));
        Assert.IsTrue(bag.Unequip(EquipmentSlot.OffHand));
        Assert.AreEqual(second, bag[0]?.Instance);
        Assert.AreEqual(WeaponStyle.OneHanded, bag.PrimaryStyle);
    }

    [TestCase(ItemId.GuardDagger, WeaponStyle.Dagger)]
    [TestCase(ItemId.GuardShield, WeaponStyle.Shield)]
    public void SecondHandHasItsOwnFamilyAlongsideRapier(ItemId item, WeaponStyle style)
    {
        var bag = new Inventory();
        Assert.IsTrue(bag.TryAdd(ItemId.GuardRapier));
        Assert.IsTrue(bag.TryAdd(item));
        Assert.IsTrue(bag.Equip(0));
        Assert.IsFalse(bag.Equip(1, EquipmentSlot.MainHand));
        Assert.IsTrue(bag.Equip(1));
        Assert.AreEqual(WeaponStyle.Rapier, bag.PrimaryStyle);
        Assert.AreEqual(style, bag.SecondaryStyle);
        Assert.IsTrue(bag.SupportsStyle(WeaponStyle.Rapier));
        Assert.IsTrue(bag.SupportsStyle(style));
        Assert.IsFalse(bag.SupportsStyle(WeaponStyle.DualWield));
    }

    [Test]
    public void MasteryUnlocksMatchingPassivesAndTrainingCountsTowardSkillBudget()
    {
        var build = new CharacterBuild();
        Assert.IsTrue(build.Learn(Skill.RapierThrust, 4));
        Assert.IsFalse(build.CanLearn(PassiveAbility.RapierPrecision, 4));
        AwardFamilyMastery(build, WeaponStyle.Dagger);
        Assert.IsFalse(build.CanLearn(PassiveAbility.RapierPrecision, 4));
        Assert.IsFalse(build.CanLearn(PassiveAbility.DaggerEdge, 4), "the corresponding active is a prerequisite");
        AwardFamilyMastery(build, WeaponStyle.Rapier);
        Assert.IsTrue(build.Learn(PassiveAbility.RapierPrecision, 4));
        Assert.IsFalse(build.CanLearn(Skill.DualCross, 4));
        Assert.IsFalse(build.CanLearn(PassiveAbility.DualWield, 4));

        AwardFamilyMastery(build, WeaponStyle.OneHanded);
        Assert.IsFalse(build.CanLearn(PassiveAbility.DualWield, 3));
        Assert.IsTrue(build.Learn(PassiveAbility.DualWield, 4));
        Assert.IsFalse(build.CanLearn(Skill.DualCross, 4), "all available points were spent");
        Assert.IsTrue(build.Learn(Skill.DualCross, 5));
    }

    [Test]
    public void LearnedRapierBonusOnlyAppliesWhileRapierIsEquipped()
    {
        var progress = new Progression(4, 0);
        var bag = new Inventory();
        AwardFamilyMastery(progress.Build, WeaponStyle.Rapier);
        Assert.IsTrue(progress.Build.Learn(Skill.RapierThrust, 4));
        Assert.IsTrue(progress.Build.Learn(PassiveAbility.RapierPrecision, 4));
        Assert.AreEqual(0, Stats.CriticalChance(progress, bag));
        Assert.IsTrue(bag.TryAdd(ItemId.GuardRapier));
        Assert.IsTrue(bag.Equip(0));
        Assert.AreEqual(9, Stats.CriticalChance(progress, bag));
    }

    [Test]
    public void RespecWaitsUntilSecondSwordIsUnequipped()
    {
        Session.Reset();
        try
        {
            Session.Progression.AddXp(Tuning.XpPerLevel * 6);
            var build = Session.Progression.Build;
            AwardFamilyMastery(build, WeaponStyle.OneHanded);
            Assert.IsTrue(build.Learn(PassiveAbility.DualWield, Session.Progression.Level));
            Assert.IsTrue(Session.Inventory.TryAdd(ItemId.IronSword));
            Assert.IsTrue(Session.Inventory.Equip(0, EquipmentSlot.OffHand, allowDual: true));
            Session.AddGold(Tuning.RespecPrice);

            Assert.AreEqual(RespecResult.WeaponEquipped, Training.Respec());
            Assert.AreEqual(Tuning.RespecPrice, Session.Gold);
            Assert.IsTrue(Session.Inventory.Unequip(EquipmentSlot.OffHand));
            Assert.AreEqual(RespecResult.Ok, Training.Respec());
            Assert.IsFalse(build.Knows(PassiveAbility.DualWield));
            Assert.AreEqual(CharacterBuild.FamilyPassiveMastery, build.Mastery);
        }
        finally
        {
            Session.Reset();
        }
    }

    static void AwardFamilyMastery(CharacterBuild build, WeaponStyle style)
    {
        for (int hit = 0; hit < CharacterBuild.FamilyPassiveMastery; hit++) build.AwardMastery(style);
    }
}
