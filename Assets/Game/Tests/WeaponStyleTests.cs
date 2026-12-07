using Game.Rules;
using NUnit.Framework;

public class WeaponStyleTests
{
    [Test]
    public void GreatswordReservesTheOtherHandInBothDirections()
    {
        var inventory = new Inventory();
        Assert.IsTrue(inventory.TryAdd(ItemId.GuardShield));
        Assert.IsTrue(inventory.Equip(0));
        Assert.IsTrue(inventory.TryAdd(ItemId.GuardGreatsword));
        Assert.IsFalse(inventory.Equip(0));
        Assert.AreEqual(ItemId.IronSword, inventory.Weapon);
        Assert.AreEqual(ItemId.GuardGreatsword, inventory[0].Value.Item);
        Assert.IsTrue(inventory.Unequip(EquipmentSlot.OffHand));
        Assert.IsTrue(inventory.Equip(0));
        Assert.IsFalse(inventory.Equip(1));
        Assert.AreEqual(ItemId.GuardGreatsword, inventory.Weapon);
        Assert.IsNull(inventory.Equipped(EquipmentSlot.OffHand));
        Assert.AreEqual(ItemId.GuardShield, inventory[1].Value.Item);
    }

    [Test]
    public void GreatswordAndKatanaHaveDifferentCadencesAndCoverage()
    {
        var sword = WeaponAttack.For(WeaponStyle.OneHanded);
        var great = WeaponAttack.For(WeaponStyle.Greatsword);
        var katana = WeaponAttack.For(WeaponStyle.Katana);
        for (int step = 0; step < 3; step++)
        {
            Assert.Less(katana.Duration(step), sword.Duration(step));
            Assert.Greater(great.Duration(step), sword.Duration(step));
            Assert.Greater(great.Damage(step), sword.Damage(step));
        }
        Assert.Greater(great.Arc, sword.Arc);
        Assert.Less(katana.Arc, sword.Arc);
        Assert.Greater(great.Reach, katana.Reach);
        Assert.Greater(great.Stagger, 0f);
        Assert.AreEqual(0f, katana.Stagger);
    }

    [Test]
    public void AShortHitStunDoesNotShortenTheBoarWallStun()
    {
        var brain = new EnemyBrain(EnemyProfile.Boar);
        brain.Tick(.1f, 1f, 0f);
        brain.Tick(.1f, 1f, 0f);
        brain.Tick(EnemyProfile.Boar.Windup, 1f, 0f);
        Assert.AreEqual(EnemyState.Charge, brain.State);
        brain.HitWall();
        brain.Tick(.2f, 1f, 0f);
        brain.StunFor(.15f);
        brain.Tick(.2f, 1f, 0f);
        Assert.AreEqual(EnemyState.Stunned, brain.State);
        brain.Die();
        brain.StunFor(1f);
        Assert.AreEqual(EnemyState.Dead, brain.State);
    }
}
