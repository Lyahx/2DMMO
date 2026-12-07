using Game.Rules;
using NUnit.Framework;

public class EnemyVariantTests
{
    [Test]
    public void BulwarkChargesAndCanBeStunnedByAWall()
    {
        var profile = EnemyProfile.Scorpion.WithVariant(EnemyVariant.Bulwark);
        Assert.Greater(profile.MaxHp, EnemyProfile.Scorpion.MaxHp);
        Assert.AreEqual(EnemyKind.Melee, EnemyProfile.Scorpion.Kind);
        var brain = new EnemyBrain(profile);
        brain.Tick(.02f, 3f, 0f);
        brain.Tick(.02f, 3f, 0f);
        Assert.AreEqual(EnemyState.Windup, brain.State);
        brain.Tick(profile.Windup, 3f, 0f);
        Assert.AreEqual(EnemyState.Charge, brain.State);
        brain.HitWall();
        Assert.AreEqual(EnemyState.Stunned, brain.State);
    }

    [Test]
    public void VolleyAddsSpreadToAnArcherAndWidensAnExistingFan()
    {
        Assert.Zero(EnemyProfile.Archer.FanAngle);
        Assert.Greater(EnemyProfile.Archer.WithVariant(EnemyVariant.Volley).FanAngle, 0f);
        Assert.Greater(EnemyProfile.Shardkin.WithVariant(EnemyVariant.Volley).FanAngle, EnemyProfile.Shardkin.FanAngle);
        Assert.Zero(EnemyProfile.Frostfang.WithVariant(EnemyVariant.Volley).FanAngle);
    }
}
