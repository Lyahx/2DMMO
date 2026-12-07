using System;
using System.IO;
using Game.Rules;
using NUnit.Framework;
using Random = System.Random;

// v1.5.1 Task 1: floor bosses come back after BossRespawnSeconds of play time; the respawn times save.
public class BossRespawnTests
{
    sealed class FixedDice : Random
    {
        readonly double value;
        public FixedDice(double value) => this.value = value;
        public override double NextDouble() => value;
    }

    string _dir;

    [SetUp]
    public void SetUp()
    {
        Session.Reset();
        _dir = Path.Combine(Path.GetTempPath(), "2dmmo-respawn-tests-" + Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        Session.Reset();
    }

    [Test]
    public void WaitsTwentyMinutesOfPlayTime()
    {
        Session.BossDefeated = true;
        BossRespawn.Defeat(FloorBoss.Grove, 100f);
        Assert.IsTrue(BossRespawn.Waiting(FloorBoss.Grove, 1299f));
        Assert.IsFalse(BossRespawn.Waiting(FloorBoss.Grove, 1300f));
    }

    [Test]
    public void NotDefeatedNeverWaits()
    {
        Session.SetRespawnAt(FloorBoss.Desert, 5000f);
        Assert.IsFalse(BossRespawn.Waiting(FloorBoss.Desert, 0f));
    }

    [Test]
    public void DefeatedFollowsTheProgressFlag()
    {
        Session.DesertGuardianDefeated = true;
        Assert.IsTrue(BossRespawn.Defeated(FloorBoss.Desert));
        Assert.IsFalse(BossRespawn.Defeated(FloorBoss.Grove));
        Assert.IsFalse(BossRespawn.Defeated(FloorBoss.Frost));
        Session.FrostGuardianDefeated = Session.BossDefeated = true;
        Assert.IsTrue(BossRespawn.Defeated(FloorBoss.Frost));
        Assert.IsTrue(BossRespawn.Defeated(FloorBoss.Grove));
    }

    [Test]
    public void MinutesLeftRoundsUp()
    {
        Session.SetRespawnAt(FloorBoss.Frost, 1000f);
        Assert.AreEqual(2, BossRespawn.MinutesLeft(FloorBoss.Frost, 939f));  // 61 s left
        Assert.AreEqual(1, BossRespawn.MinutesLeft(FloorBoss.Frost, 940f));  // 60 s left
        Assert.AreEqual(1, BossRespawn.MinutesLeft(FloorBoss.Frost, 999f));  // 1 s left
        Assert.AreEqual(1, BossRespawn.MinutesLeft(FloorBoss.Frost, 1000f)); // never shows 0
    }

    [Test]
    public void RepeatHeartIsHalf()
    {
        Assert.IsTrue(BossRespawn.RepeatHeart(new FixedDice(0.49)));
        Assert.IsFalse(BossRespawn.RepeatHeart(new FixedDice(0.51)));
    }

    [Test]
    public void SaveRoundTripsRespawnTimes()
    {
        Session.Scene = Session.Kasaba;
        Session.SetRespawnAt(FloorBoss.Grove, 1300f);
        Session.SetRespawnAt(FloorBoss.Desert, 2500.5f);
        Session.SetRespawnAt(FloorBoss.Frost, 3700f);
        var slots = new SaveSlots(_dir);
        slots.Write(1, Session.ToSave(57));
        Session.Reset();
        Assert.AreEqual(SlotState.Ok, slots.Read(1, out var data));
        Session.Load(data);
        Assert.AreEqual(1300f, Session.RespawnAt(FloorBoss.Grove));
        Assert.AreEqual(2500.5f, Session.RespawnAt(FloorBoss.Desert));
        Assert.AreEqual(3700f, Session.RespawnAt(FloorBoss.Frost));
    }

    [Test]
    public void OldSaveWithDefeatedBossIsReady()
    {
        Session.Scene = Session.Kasaba;
        Session.BossDefeated = true;
        var slots = new SaveSlots(_dir);
        slots.Write(1, Session.ToSave(57)); // no respawn fields: all 0
        Session.Reset();
        Assert.AreEqual(SlotState.Ok, slots.Read(1, out var data));
        Session.Load(data);
        Assert.IsTrue(Session.BossDefeated);
        Assert.IsFalse(BossRespawn.Waiting(FloorBoss.Grove, 0f));
    }

    [Test]
    public void BadRespawnFieldIsRejected()
    {
        Session.Scene = Session.Kasaba;
        var save = Session.ToSave(57);
        var slots = new SaveSlots(_dir);
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f })
        {
            foreach (int which in new[] { 0, 1, 2 })
            {
                save.BossRespawnAt = save.DesertRespawnAt = save.FrostRespawnAt = 0f;
                if (which == 0) save.BossRespawnAt = bad;
                else if (which == 1) save.DesertRespawnAt = bad;
                else save.FrostRespawnAt = bad;
                Assert.Throws<ArgumentException>(() => slots.Write(1, save), $"{bad} in field {which}");
            }
        }
    }

    [Test]
    public void ResetClearsRespawnTimes()
    {
        foreach (FloorBoss boss in Enum.GetValues(typeof(FloorBoss))) Session.SetRespawnAt(boss, 99f);
        Session.Reset();
        foreach (FloorBoss boss in Enum.GetValues(typeof(FloorBoss))) Assert.AreEqual(0f, Session.RespawnAt(boss), boss.ToString());
    }
}
