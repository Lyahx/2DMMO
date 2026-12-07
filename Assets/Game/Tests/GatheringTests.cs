using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using Random = System.Random;

// v1.5 Task 2: the gathering rules, the gather skill and its save field.
public class GatheringTests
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
        _dir = Path.Combine(Path.GetTempPath(), "2dmmo-gather-tests-" + Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        Session.Reset();
    }

    [Test]
    public void DurationShrinksWithSkill()
    {
        Assert.AreEqual(3f, Gathering.Duration(1), 0.02f);
        Assert.AreEqual(1.5f, Gathering.Duration(100), 0.02f);
        Assert.Less(Gathering.Duration(60), Gathering.Duration(59));
    }

    [Test]
    public void YieldIsOneOrTwo()
    {
        Assert.AreEqual(1, Gathering.Yield(1, new FixedDice(0.99)));
        Assert.AreEqual(2, Gathering.Yield(100, new FixedDice(0.0)));
        Assert.AreEqual(1, Gathering.Yield(50, new FixedDice(0.5)));
    }

    [Test]
    public void GainStopsPastTheWindow()
    {
        var copper = Gathering.Node(ItemId.CopperOre);
        Assert.AreEqual(1, Gathering.Gain(copper, 30));
        Assert.AreEqual(0, Gathering.Gain(copper, 31));
        Assert.AreEqual(0, Gathering.Gain(Gathering.Node(ItemId.FrostCrystal), 100));
    }

    [Test]
    public void RareNodesNeedSkill()
    {
        var silver = Gathering.Node(ItemId.SilverOre);
        Assert.IsFalse(Gathering.Unlocked(silver, 29));
        Assert.IsTrue(Gathering.Unlocked(silver, 30));
        Assert.IsTrue(Gathering.Unlocked(Gathering.Node(ItemId.CopperOre), 1));
    }

    // Each node trains the skill up to its level + the window; the next step must be reachable from there.
    [Test]
    public void ChainReachesHundred()
    {
        int Ceiling(ItemId yield)
        {
            var node = Gathering.Node(yield);
            int skill = 1;
            while (Gathering.Gain(node, skill) > 0) skill++;
            return skill;
        }
        (ItemId Common, ItemId Rare)[] floors =
        {
            (ItemId.CopperOre, ItemId.SilverOre), (ItemId.IronOre, ItemId.Sunstone), (ItemId.FrostIron, ItemId.FrostCrystal),
        };
        for (int i = 0; i < floors.Length; i++)
        {
            Assert.GreaterOrEqual(Ceiling(floors[i].Common), Gathering.Node(floors[i].Rare).Level, floors[i].Common.ToString());
            if (i + 1 == floors.Length) continue;
            Assert.GreaterOrEqual(Ceiling(floors[i].Common), Gathering.Node(floors[i + 1].Common).Level, floors[i].Common.ToString());
            Assert.GreaterOrEqual(Ceiling(floors[i].Rare), Gathering.Node(floors[i + 1].Rare).Level, floors[i].Rare.ToString());
        }
        Assert.AreEqual(Tuning.GatherSkillMax, Ceiling(ItemId.FrostCrystal));
    }

    [TestCase(Session.Kat1, ItemId.CopperOre, ItemId.HealingHerb, ItemId.SilverOre)]
    [TestCase(Session.Kat2, ItemId.IronOre, ItemId.DesertSage, ItemId.Sunstone)]
    [TestCase(Session.Kat3, ItemId.FrostIron, ItemId.SnowBloom, ItemId.FrostCrystal)]
    public void SpotsSitOnOpenGround(string scene, ItemId ore, ItemId herb, ItemId rare)
    {
        var spots = Gathering.Spots(scene);
        var map = MapLayout.ForScene(scene);
        Assert.AreEqual(12, spots.Count);
        Assert.AreEqual(5, spots.Count(s => s.Yield == ore));
        Assert.AreEqual(5, spots.Count(s => s.Yield == herb));
        Assert.AreEqual(2, spots.Count(s => s.Yield == rare));
        Assert.AreEqual(Gathering.Node(ore).Floor, scene);
        Assert.AreEqual(GatherKind.Ore, Gathering.Node(ore).Kind);
        Assert.AreEqual(GatherKind.Herb, Gathering.Node(herb).Kind);
        Assert.IsTrue(Gathering.Node(rare).Rare);
        Assert.IsFalse(Gathering.Node(ore).Rare || Gathering.Node(herb).Rare);

        static int Apart(int row, int column, int otherRow, int otherColumn) =>
            Math.Max(Math.Abs(row - otherRow), Math.Abs(column - otherColumn));
        for (int i = 0; i < spots.Count; i++)
        {
            var s = spots[i];
            Assert.That(map.Tile(s.Row, s.Column), Is.EqualTo(MapTile.Floor).Or.EqualTo(MapTile.Path), $"{scene}:{i}");
            for (int j = i + 1; j < spots.Count; j++)
                Assert.GreaterOrEqual(Apart(s.Row, s.Column, spots[j].Row, spots[j].Column), 4, $"{scene}:{i} and {j}");
            foreach (var elite in EliteRoster.All.Where(e => e.Floor == scene))
                Assert.GreaterOrEqual(Distance(s.Row, s.Column, elite.Row, elite.Column), elite.Profile.Notice + Margin, $"{scene}:{i} and {elite.Id}");
        }
    }

    // Notice is plain distance, so a hero gathering inside a creature's Notice wakes its pack. Every pack character on a floor
    // (the scene builders' pack tables) with the widest Notice among its members; a member stands up to PackSpread from its cell.
    // A captain's +0.75 is never the widest in a pack. Margin is the room between the gatherer and that edge.
    const float PackSpread = 1.7f, Margin = 1f;
    static readonly Dictionary<string, (string Marks, float Notice)[]> Packs = new()
    {
        [Session.Kat1] = new[] { ("127h", EnemyProfile.Slime.Notice), ("3456gkaAE", EnemyProfile.Wolf.Notice), ("89bcefmnpq", EnemyProfile.Archer.Notice) },
        [Session.Kat2] = new[] { ("SF", EnemyProfile.Scorpion.Notice), ("WAV", EnemyProfile.MirageWeaver.Notice) },
        [Session.Kat3] = new[] { ("FA", EnemyProfile.Frostfang.Notice), ("WBC", EnemyProfile.Shardkin.Notice) },
    };

    // World units between two map cells.
    static float Distance(int row, int column, int otherRow, int otherColumn) =>
        (float)Math.Sqrt((row - otherRow) * (row - otherRow) + (column - otherColumn) * (column - otherColumn)) * MapLayout.TileSize;

    [TestCase(Session.Kat1)]
    [TestCase(Session.Kat2)]
    [TestCase(Session.Kat3)]
    public void SpotsStayOutOfPackNotice(string scene)
    {
        var rows = MapLayout.ForScene(scene).CopyRows();
        int packs = 0;
        foreach (var (marks, notice) in Packs[scene])
            for (int row = 0; row < rows.Length; row++)
                for (int column = 0; column < rows[row].Length; column++)
                {
                    if (!marks.Contains(rows[row][column])) continue;
                    packs++;
                    var spots = Gathering.Spots(scene);
                    for (int i = 0; i < spots.Count; i++)
                        Assert.GreaterOrEqual(Distance(spots[i].Row, spots[i].Column, row, column), notice + PackSpread + Margin,
                            $"{scene}:{i} and the pack '{rows[row][column]}' at ({row}, {column})");
                }
        Assert.Greater(packs, 0, scene);
    }

    [Test]
    public void DepletedSpotWaitsForRespawn()
    {
        Gathering.Deplete("Kat1:0", 10f);
        Assert.IsFalse(Gathering.IsReady("Kat1:0", 249f));
        Assert.IsTrue(Gathering.IsReady("Kat1:0", 250f));
        Assert.IsTrue(Gathering.IsReady("Kat1:1", 11f));
        Assert.IsTrue(Gathering.IsReady("Kat2:0", 11f));
        Gathering.Deplete("Kat1:0", 300f);
        Gathering.ResetSpots();
        Assert.IsTrue(Gathering.IsReady("Kat1:0", 301f));
    }

    [Test]
    public void ResetAndLoadMakeEverySpotReady()
    {
        Gathering.Deplete("Kat1:0", 10f);
        Session.Reset();
        Assert.IsTrue(Gathering.IsReady("Kat1:0", 11f));
        Gathering.Deplete("Kat1:0", 10f);
        Session.Scene = Session.Kasaba;
        var save = Session.ToSave(57);
        Session.Load(save);
        Assert.IsTrue(Gathering.IsReady("Kat1:0", 11f));
    }

    [Test]
    public void SaveRoundTripsGatherSkill()
    {
        Assert.AreEqual(1, Session.GatherSkill);
        Session.Scene = Session.Kasaba;
        Session.GatherSkill = 42;
        var slots = new SaveSlots(_dir);
        slots.Write(1, Session.ToSave(57));
        Session.Reset();
        Assert.AreEqual(SlotState.Ok, slots.Read(1, out var data));
        Session.Load(data);
        Assert.AreEqual(42, Session.GatherSkill);

        // A save without the field (0) reads as skill 1, and the range is 1..100.
        var old = Session.ToSave(57);
        old.Gathering = 0;
        slots.Write(2, old);
        Assert.AreEqual(SlotState.Ok, slots.Read(2, out data));
        Session.Load(data);
        Assert.AreEqual(1, Session.GatherSkill);
        foreach (int bad in new[] { 101, -1 })
        {
            old.Gathering = bad;
            Assert.Throws<ArgumentException>(() => slots.Write(3, old), bad.ToString());
        }
        Session.GatherSkill = 500;
        Assert.AreEqual(Tuning.GatherSkillMax, Session.GatherSkill);
    }
}
