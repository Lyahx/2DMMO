using Game.Rules;
using NUnit.Framework;

public class TrainingTests
{
    [SetUp]
    public void SetUp() => Session.Reset();

    [TearDown]
    public void TearDown() => Session.Reset();

    [Test]
    public void RespecRequiresGoldAndAnUnrestrictedWeaponAndKeepsMastery()
    {
        var progression = Session.Progression;
        progression.AddXp(100);
        var build = progression.Build;
        Assert.AreEqual(RespecResult.NothingSpent, Training.Respec());
        Assert.IsTrue(build.Spend(HeroAttribute.Strength, 2));
        Assert.IsTrue(build.Spend(HeroAttribute.Strength, 2));
        Assert.IsTrue(build.Learn(Skill.Dash, 2));
        build.AwardMastery();
        Assert.AreEqual(RespecResult.NotEnoughGold, Training.Respec());

        Session.AddGold(Tuning.RespecPrice + 7);
        Session.Inventory.TryAdd(ItemId.SteelSword);
        Session.Inventory.Equip(0);
        Assert.AreEqual(RespecResult.WeaponEquipped, Training.Respec());
        Assert.AreEqual(Tuning.RespecPrice + 7, Session.Gold);
        Assert.IsTrue(build.Knows(Skill.Dash));

        Session.Inventory.Unequip(EquipmentSlot.MainHand);
        Assert.AreEqual(RespecResult.Ok, Training.Respec());
        Assert.AreEqual(7, Session.Gold);
        Assert.AreEqual(0, build.Attribute(HeroAttribute.Strength));
        Assert.AreEqual(3, build.StatPoints(2));
        Assert.AreEqual(1, build.SkillPoints(2));
        Assert.IsNull(build.ActiveSkill(0));
        Assert.AreEqual(1, build.Mastery);
    }

    // v1.6 Task 6 fix: a crafted greatsword is as restricted as the Guard one.
    [TestCase(ItemId.GuardGreatsword)]
    [TestCase(ItemId.CopperGreatsword)]
    public void RespecRefusedWithARestrictedGreatsword(ItemId sword)
    {
        Session.Progression.AddXp(100);
        Assert.IsTrue(Session.Progression.Build.Spend(HeroAttribute.Strength, 2));
        Session.AddGold(Tuning.RespecPrice);
        Assert.IsTrue(Session.Inventory.TryAdd(sword));
        Assert.IsTrue(Session.Inventory.Equip(0));
        Assert.AreEqual(RespecResult.WeaponEquipped, Training.Respec());
        Assert.AreEqual(Tuning.RespecPrice, Session.Gold, "nothing paid");
    }
}
