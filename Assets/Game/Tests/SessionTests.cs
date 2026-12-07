using Game.Rules;
using NUnit.Framework;

public class SessionTests
{
    [SetUp]
    public void ResetSession() => Session.Reset();

    static Health Hurt(int max, int damage)
    {
        var h = new Health(max);
        h.TakeDamage(damage);
        return h;
    }

    // Drinks and waits out the cooldown.
    static bool DrinkAndWait(Health h)
    {
        bool drank = Session.Potions.TryDrink(h);
        Session.Potions.Tick(Tuning.PotionCooldown);
        return drank;
    }

    // ---- Session ----
    [Test]
    public void FreshSessionHasThreePotionsNoFlagsAndTownAndFloor1()
    {
        Assert.AreEqual(3, Tuning.StartPotions);
        Assert.AreEqual(Tuning.StartPotions, Session.Potions.Count);
        Assert.IsFalse(Session.BossDefeated);
        Assert.IsFalse(Session.ChestOpened);
        CollectionAssert.AreEqual(new[] { "Kasaba", "Kat1", "Kat2", "Kat3" }, Session.Places);
        Assert.AreEqual("Kasaba", Session.Kasaba);
        Assert.AreEqual("Kat1", Session.Kat1);
    }

    [Test]
    public void ResetClearsFlagsAndRefillsTheBag()
    {
        Session.BossDefeated = true;
        Session.ChestOpened = true;
        Session.Potions.TryDrink(Hurt(100, 50));
        Session.Reset();
        Assert.IsFalse(Session.BossDefeated);
        Assert.IsFalse(Session.ChestOpened);
        Assert.AreEqual(Tuning.StartPotions, Session.Potions.Count);
        Assert.IsTrue(Session.Potions.CanDrink(Hurt(100, 50)), "cooldown cleared too");
    }

    // Stage 5a Task 3: a death costs a tenth of the gold, rounded down
    [TestCase(0, 0)]
    [TestCase(9, 0)]
    [TestCase(10, 1)]
    [TestCase(125, 12)]
    public void DeathTakesATenthOfTheGoldRoundedDown(int gold, int lost)
    {
        Assert.AreEqual(0.10, Tuning.DeathGoldLoss);
        Session.AddGold(gold);
        Assert.AreEqual(lost, Session.LoseDeathGold());
        Assert.AreEqual(gold - lost, Session.Gold);
    }

    // ---- PotionBag ----
    [Test]
    public void DrinkHealsFortyPercentAndUsesOnePotion()
    {
        var h = Hurt(100, 70);
        Assert.IsTrue(Session.Potions.CanDrink(h));
        Assert.IsTrue(Session.Potions.TryDrink(h));
        Assert.AreEqual(70, h.Current);
        Assert.AreEqual(Tuning.StartPotions - 1, Session.Potions.Count);
    }

    [Test]
    public void HealRoundsToNearestAndNeverPassesMax()
    {
        var odd = Hurt(57, 56); // 57 * 0.4 = 22.8
        Session.Potions.TryDrink(odd);
        Assert.AreEqual(1 + 23, odd.Current);

        Session.Potions.Tick(Tuning.PotionCooldown);
        var nearlyFull = Hurt(100, 10);
        Assert.IsTrue(Session.Potions.TryDrink(nearlyFull));
        Assert.AreEqual(100, nearlyFull.Current);
    }

    [Test]
    public void FullHealthCannotDrink()
    {
        var h = new Health(100);
        Assert.IsFalse(Session.Potions.CanDrink(h));
        Assert.IsFalse(Session.Potions.TryDrink(h));
        Assert.AreEqual(Tuning.StartPotions, Session.Potions.Count);
    }

    [Test]
    public void DeadCannotDrink()
    {
        var h = Hurt(100, 100);
        Assert.IsTrue(h.Dead);
        Assert.IsFalse(Session.Potions.TryDrink(h));
        Assert.AreEqual(0, h.Current);
        Assert.AreEqual(Tuning.StartPotions, Session.Potions.Count);
    }

    [Test]
    public void EmptyBagCannotDrinkUntilAdded()
    {
        var h = Hurt(10000, 9990);
        for (int i = 0; i < Tuning.StartPotions; i++) Assert.IsTrue(DrinkAndWait(h));
        Assert.AreEqual(0, Session.Potions.Count);
        var hurt = Hurt(100, 50);
        Assert.IsFalse(Session.Potions.CanDrink(hurt));
        Assert.IsFalse(Session.Potions.TryDrink(hurt));
        Assert.AreEqual(50, hurt.Current);
        Assert.AreEqual(0, Session.Potions.Count);

        Session.Potions.Add(2);
        Assert.AreEqual(2, Session.Potions.Count);
        Assert.IsTrue(Session.Potions.TryDrink(hurt));
    }

    [Test]
    public void CooldownBlocksTheNextDrinkForOneSecond()
    {
        Assert.AreEqual(1f, Tuning.PotionCooldown);
        var h = Hurt(1000, 990);
        Assert.IsTrue(Session.Potions.TryDrink(h));
        Session.Potions.Tick(0.99f);
        Assert.IsFalse(Session.Potions.CanDrink(h));
        Assert.IsFalse(Session.Potions.TryDrink(h));
        Assert.AreEqual(Tuning.StartPotions - 1, Session.Potions.Count);
        Session.Potions.Tick(0.02f);
        Assert.IsTrue(Session.Potions.TryDrink(h));
    }
}
