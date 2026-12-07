using System;
using System.Collections.Generic;
using System.Numerics;
using Game.Rules;
using NUnit.Framework;

public class BossTests
{
    static BossBrain Started(Func<int, int> roll = null)
    {
        var b = new BossBrain(roll ?? (n => 0));
        b.Start();
        Assert.AreEqual(BossState.Telegraph, b.State);
        return b;
    }

    /// <summary>Runs one full cycle (strike, cooldown or roar) to the next telegraph and returns its pattern.</summary>
    static BossPattern Next(BossBrain b)
    {
        for (int i = 0; i < 4 && (i == 0 || b.State != BossState.Telegraph); i++) b.Tick(10f);
        Assert.AreEqual(BossState.Telegraph, b.State);
        return b.Pattern;
    }

    [Test]
    public void TuningMatchesTheExpandedFloor()
    {
        Assert.AreEqual(940, Tuning.BossHp);
        Assert.AreEqual(0.8f, Tuning.BossTelegraph);
        Assert.AreEqual(0.98f, Tuning.BossCooldown);
        Assert.AreEqual(0.55f, Tuning.BossPhase2Cooldown);
        Assert.AreEqual(27, BossBrain.Damage(BossPattern.Cone));
        Assert.AreEqual(23, BossBrain.Damage(BossPattern.Ring));
        Assert.AreEqual(20, BossBrain.Damage(BossPattern.Rain));
    }

    [Test]
    public void IdleUntilStartedAndTakesNoDamage()
    {
        var b = new BossBrain(n => 0);
        b.Tick(10f);
        Assert.AreEqual(BossState.Idle, b.State);
        Assert.AreEqual(0, b.TakeDamage(100));
        Assert.AreEqual(Tuning.BossHp, b.Health.Current);
    }

    [Test]
    public void TelegraphStrikesAfterPoint8ThenCoolsDown()
    {
        var b = Started();
        b.Tick(0.79f);
        Assert.AreEqual(BossState.Telegraph, b.State);
        b.Tick(0.02f);
        Assert.AreEqual(BossState.Strike, b.State, "the area hits on this tick");
        b.Tick(0.01f);
        Assert.AreEqual(BossState.Cooldown, b.State, "one tick of Strike: one hit");
        b.Tick(Tuning.BossCooldown - 0.01f);
        Assert.AreEqual(BossState.Cooldown, b.State);
        b.Tick(0.02f);
        Assert.AreEqual(BossState.Telegraph, b.State);
    }

    [Test]
    public void SamePatternAtMostTwiceInARow()
    {
        var b = Started(n => 0); // always the first allowed pattern
        var seen = new List<BossPattern> { b.Pattern };
        for (int i = 0; i < 6; i++) seen.Add(Next(b));
        CollectionAssert.AreEqual(new[] { BossPattern.Cone, BossPattern.Cone, BossPattern.Ring, BossPattern.Cone, BossPattern.Cone, BossPattern.Ring, BossPattern.Cone }, seen);

        var rng = new Random(7);
        var r = Started(rng.Next);
        var last = new List<BossPattern> { r.Pattern };
        for (int i = 0; i < 300; i++)
        {
            last.Add(Next(r));
            int n = last.Count;
            if (n >= 3) Assert.IsFalse(last[n - 1] == last[n - 2] && last[n - 2] == last[n - 3], $"three {last[n - 1]} at {n}");
        }
    }

    [Test]
    public void HalfHealthRoarsOnceAfterTheStrikeAndEntersPhaseTwo()
    {
        var b = Started();
        b.TakeDamage(Tuning.BossHp / 2 - 1);
        b.Tick(0.81f);
        b.Tick(0.01f);
        Assert.AreEqual(BossState.Cooldown, b.State, "above half: no roar");

        b.Tick(Tuning.BossCooldown); // telegraph
        b.TakeDamage(1); // exactly half
        Assert.AreEqual(BossState.Telegraph, b.State, "the telegraph is not cut");
        Assert.AreEqual(1, b.Phase);
        b.Tick(0.81f);
        Assert.AreEqual(BossState.Strike, b.State, "nor the strike");
        b.Tick(0.01f);
        Assert.AreEqual(BossState.Roar, b.State);
        Assert.AreEqual(2, b.Phase);
        b.Tick(1.19f);
        Assert.AreEqual(BossState.Roar, b.State);
        b.Tick(0.02f);
        Assert.AreEqual(BossState.Telegraph, b.State);

        b.Tick(0.81f);
        b.Tick(0.01f);
        Assert.AreEqual(BossState.Cooldown, b.State);
        b.Tick(Tuning.BossCooldown * Tuning.BossPhase2Cooldown - 0.02f);
        Assert.AreEqual(BossState.Cooldown, b.State);
        b.Tick(0.03f);
        Assert.AreEqual(BossState.Telegraph, b.State, "phase 2 has the shorter cooldown");

        b.TakeDamage(100);
        for (int i = 0; i < 10; i++)
        {
            b.Tick(10f);
            Assert.AreNotEqual(BossState.Roar, b.State, "the roar comes once");
        }
    }

    [Test]
    public void CrossingHalfDuringCooldownRoarsAtOnce()
    {
        var b = Started();
        b.Tick(0.81f);
        b.Tick(0.01f);
        Assert.AreEqual(BossState.Cooldown, b.State);
        b.TakeDamage(Tuning.BossHp / 2);
        b.Tick(0.01f);
        Assert.AreEqual(BossState.Roar, b.State);
    }

    [Test]
    public void PhaseTwoAlwaysPairsRainWithEitherConeOrRing()
    {
        var b = Started(new Random(3).Next);
        Assert.IsNull(b.SecondaryPattern);
        b.TakeDamage(Tuning.BossHp / 2);
        Assert.IsNull(b.SecondaryPattern, "phase one telegraph stays single while it is active");
        Next(b);
        Assert.AreEqual(2, b.Phase);
        var primary = new HashSet<BossPattern>();
        for (int i = 0; i < 60; i++)
        {
            Assert.AreEqual(BossState.Telegraph, b.State);
            Assert.AreEqual(BossPattern.Rain, b.SecondaryPattern);
            primary.Add(b.Pattern);
            Next(b);
        }
        CollectionAssert.AreEquivalent(new[] { BossPattern.Cone, BossPattern.Ring }, primary);
    }

    [Test]
    public void DeadMakesNoMorePatterns()
    {
        var b = Started();
        b.TakeDamage(Tuning.BossHp);
        Assert.AreEqual(BossState.Dead, b.State);
        for (int i = 0; i < 5; i++) b.Tick(10f);
        Assert.AreEqual(BossState.Dead, b.State);
        b.Start();
        Assert.AreEqual(BossState.Dead, b.State, "the boss does not come back");
        Assert.AreEqual(0, b.TakeDamage(10));
    }

    [Test]
    public void ConeIs90DegreesAnd4UnitsAhead()
    {
        var o = new Vector2(1f, 1f);
        var f = new Vector2(0f, 2f); // not normalised
        Assert.IsTrue(BossBrain.InCone(o, f, o));
        Assert.IsTrue(BossBrain.InCone(o, f, o + new Vector2(0f, 4f)));
        Assert.IsFalse(BossBrain.InCone(o, f, o + new Vector2(0f, 4.01f)));
        Assert.IsTrue(BossBrain.InCone(o, f, o + At(44f, 3f)));
        Assert.IsTrue(BossBrain.InCone(o, f, o + At(-44f, 3f)));
        Assert.IsFalse(BossBrain.InCone(o, f, o + At(46f, 3f)));
        Assert.IsFalse(BossBrain.InCone(o, f, o + At(-46f, 3f)));
        Assert.IsFalse(BossBrain.InCone(o, f, o - new Vector2(0f, 1f)), "behind");
    }

    static Vector2 At(float degreesFromUp, float r)
    {
        double a = degreesFromUp * Math.PI / 180.0;
        return new Vector2((float)Math.Sin(a) * r, (float)Math.Cos(a) * r);
    }

    [Test]
    public void RingIsFrom1Point5To4Units()
    {
        var o = new Vector2(-2f, 3f);
        Assert.IsFalse(BossBrain.InRing(o, o));
        Assert.IsFalse(BossBrain.InRing(o, o + new Vector2(1.49f, 0f)));
        Assert.IsTrue(BossBrain.InRing(o, o + new Vector2(0f, 1.5f)));
        Assert.IsTrue(BossBrain.InRing(o, o + new Vector2(-4f, 0f)));
        Assert.IsFalse(BossBrain.InRing(o, o + new Vector2(0f, -4.01f)));
    }

    [Test]
    public void RainHasSevenSeparatedPointsOneOnTheHero()
    {
        var b = new BossBrain(new Random(1).Next);
        var hero = new Vector2(3f, -2f);
        var pts = b.RainPoints(hero);
        Assert.AreEqual(7, pts.Length);
        Assert.AreEqual(hero, pts[0]);
        for (int i = 1; i < pts.Length; i++)
        {
            Assert.AreEqual(Tuning.BossRainSpread, Vector2.Distance(hero, pts[i]), 1e-4f);
            for (int j = 0; j < i; j++)
                Assert.Greater(Vector2.Distance(pts[i], pts[j]), 2f * Tuning.BossRainRadius, "the drops don't overlap");
        }
    }

    [Test]
    public void DefeatedIsDeadFromTheStartAndStaysSo()
    {
        var b = new BossBrain(n => 0);
        b.Defeat();
        Assert.AreEqual(BossState.Dead, b.State);
        Assert.IsTrue(b.Health.Dead);
        Assert.Greater(b.StateTime, 60f, "its fall long over");
        b.Start();
        b.Tick(5f);
        Assert.AreEqual(BossState.Dead, b.State);
        Assert.AreEqual(0, b.TakeDamage(10));
    }
}
