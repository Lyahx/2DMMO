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
}
