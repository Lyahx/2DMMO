using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class Kat2MapTests
{
    [Test]
    public void RouteConnectsCampDungeonAndArena()
    {
        var map = MapLayout.ForScene(Session.Kat2);
        var rows = map.CopyRows();
        Assert.That(map.Width, Is.EqualTo(49));
        Assert.That(map.Height, Is.EqualTo(57));
        Assert.That(rows.All(row => row.Length == map.Width), Is.True);
        var start = ((int)map.Row(0), (int)map.Column(0));
        var open = new Queue<(int row, int col)>();
        var visited = new HashSet<(int, int)> { start };
        open.Enqueue(start);
        while (open.Count > 0)
        {
            var (r, c) = open.Dequeue();
            Try(r + 1, c);
            Try(r - 1, c);
            Try(r, c + 1);
            Try(r, c - 1);
        }
        Assert.AreEqual(rows.Sum(row => row.Count(c => c != '#')), visited.Count);
        Assert.That(visited.Count, Is.EqualTo(1402));
        string cells = string.Concat(rows);
        CollectionAssert.AreEqual(new[] { 9, 5, 4, 3, 3 }, "SWFAV".Select(pack => cells.Count(cell => cell == pack)));
        Assert.AreEqual(1, rows.Sum(row => row.Count(c => c == 'K')));
        Assert.That(rows[(int)map.Row(2f)][(int)map.Column(-4f)], Is.EqualTo('X'));
        Assert.That(rows[(int)map.Row(70f)][(int)map.Column(2f)], Is.EqualTo('K'));
        Assert.That(rows[(int)map.Row(74f)][(int)map.Column(10f)], Is.EqualTo('U'));
        CollectionAssert.AreEquivalent(new[] { MapMarkerKind.Crystal, MapMarkerKind.Exit, MapMarkerKind.Exit, MapMarkerKind.BossGate },
            map.Markers.Select(marker => marker.Kind));
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(Kat2SceneBuilder.ScenePath));

        void Try(int row, int col)
        {
            if (map.Tile(row, col) is MapTile.Outside or MapTile.Wall || !visited.Add((row, col))) return;
            open.Enqueue((row, col));
        }
    }
}

public sealed class DesertGuardianPatternTests
{
    [TestCase(0f, true)]
    [TestCase(2f, false)]
    public void EnragedCrossChecksBothAxesThenTelegraphsTheEcho(float depthDodge, bool takesDamage)
    {
        Session.Reset();
        var heroObject = new GameObject("Desert pattern test hero");
        var bossObject = new GameObject("Desert pattern test boss");
        try
        {
            var home = new Vector3(620f, 0f, 610f);
            var target = home + new Vector3(-4f, 0f, -1f);
            heroObject.AddComponent<HeroMover>();
            var hero = heroObject.AddComponent<HeroCombat>();
            var boss = bossObject.AddComponent<DesertGuardian>();
            heroObject.transform.position = target;
            bossObject.transform.position = home;
            var fields = new SerializedObject(boss);
            fields.FindProperty("hero").objectReferenceValue = hero;
            fields.FindProperty("fx").objectReferenceValue = AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset");
            fields.ApplyModifiedPropertiesWithoutUndo();

            boss.Tick(.02f);
            boss.TakeHit(new HitInfo { damage = DesertGuardian.MaximumHp / 2 });
            for (int i = 0; i < 2; i++)
            {
                boss.Tick(.6f);
                heroObject.transform.position = target + new Vector3(6f, 0f, 2f);
                boss.Tick(1f);
                boss.Tick(.5f);
                heroObject.transform.position = target;
            }
            Assert.That(hero.Health.Current, Is.EqualTo(hero.Health.Max));
            boss.Tick(.6f);
            Assert.That(boss.WarningCount, Is.EqualTo(2));
            heroObject.transform.position = target + new Vector3(3f, 0f, depthDodge);
            boss.Tick(1f);
            Assert.That(hero.Health.Current < hero.Health.Max, Is.EqualTo(takesDamage));

            boss.Tick(.5f);
            Assert.That(boss.WarningCount, Is.EqualTo(4));
            var firstWell = boss.GetComponentsInChildren<GroundMarker>()[0];
            Assert.That(firstWell.transform.position, Is.EqualTo(heroObject.transform.position));
        }
        finally
        {
            Object.DestroyImmediate(bossObject);
            Object.DestroyImmediate(heroObject);
            Session.Reset();
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void DefeatGivesTheDesertHeartToTheBagOrTheFloorIfItIsFull(bool fullBag)
    {
        Session.Reset();
        if (fullBag) for (int i = 0; i < Tuning.InventorySlots; i++) Assert.IsTrue(Session.Inventory.TryAdd(ItemId.SteelSword));
        var heroObject = new GameObject("Desert heart test hero");
        var bossObject = new GameObject("Desert heart test boss");
        try
        {
            var boss = bossObject.AddComponent<DesertGuardian>();
            var fields = new SerializedObject(boss);
            heroObject.AddComponent<HeroMover>();
            fields.FindProperty("hero").objectReferenceValue = heroObject.AddComponent<HeroCombat>();
            fields.ApplyModifiedPropertiesWithoutUndo();
            boss.Tick(.02f); // the hero stands in the arena: the fight starts
            boss.TakeHit(new HitInfo { damage = DesertGuardian.MaximumHp });
            boss.TakeHit(new HitInfo { damage = 50 });
            Assert.That(Session.Inventory.Count(ItemId.DesertHeart), Is.EqualTo(fullBag ? 0 : 1), "once");
            Assert.That(Object.FindObjectsByType<Pickup>().Select(p => p.Item),
                Is.EqualTo(fullBag ? new ItemId?[] { ItemId.DesertHeart } : new ItemId?[0]));
        }
        finally
        {
            foreach (var p in Object.FindObjectsByType<Pickup>()) Object.DestroyImmediate(p.gameObject);
            Object.DestroyImmediate(bossObject);
            Object.DestroyImmediate(heroObject);
            Session.Reset();
        }
    }

    // v1.5.1: the sentinel comes back after BossRespawnSeconds of play time; a repeat kill pays XP and gold, the heart on a half chance.
    GameObject heroObject, bossObject;
    DesertGuardian boss;
    float now;

    [SetUp]
    public void Make()
    {
        Session.Reset();
        heroObject = new GameObject("Desert respawn test hero");
        bossObject = new GameObject("Desert respawn test boss");
        boss = bossObject.AddComponent<DesertGuardian>();
        heroObject.AddComponent<HeroMover>();
        var fields = new SerializedObject(boss);
        fields.FindProperty("hero").objectReferenceValue = heroObject.AddComponent<HeroCombat>();
        fields.ApplyModifiedPropertiesWithoutUndo();
        DesertGuardian.Clock = () => now;
    }

    [TearDown]
    public void Clean()
    {
        foreach (var p in Object.FindObjectsByType<Pickup>()) Object.DestroyImmediate(p.gameObject);
        Object.DestroyImmediate(bossObject);
        Object.DestroyImmediate(heroObject);
        Session.Reset();
        DesertGuardian.Clock = () => Session.PlayTime;
        DesertGuardian.HeartDice = new System.Random();
    }

    void Kill()
    {
        boss.Tick(.02f); // the hero stands in the arena: the fight starts
        boss.TakeHit(new HitInfo { damage = DesertGuardian.MaximumHp });
        Assert.That(boss.Alive, Is.False);
    }

    void CallStart() => typeof(DesertGuardian).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(boss, null);

    [Test]
    public void FirstKillUnchanged()
    {
        now = 100f;
        Kill();
        Assert.That(Session.Gold, Is.EqualTo(180));
        Assert.That(Session.Inventory.Count(ItemId.DesertHeart), Is.EqualTo(1));
        Assert.That(Session.RespawnAt(FloorBoss.Desert), Is.EqualTo(100f + Tuning.BossRespawnSeconds));
    }

    [Test]
    public void WaitingBossStaysFallen()
    {
        Session.DesertGuardianDefeated = true;
        Session.SetRespawnAt(FloorBoss.Desert, 1300f);
        now = 500f;
        CallStart();
        boss.Tick(.02f);
        Assert.That(boss.Alive, Is.False);
        Assert.That(boss.Fighting, Is.False);
    }

    [TestCase(0f)]
    [TestCase(1300f)]
    public void ReadyBossIsAlive(float respawnAt)
    {
        Session.DesertGuardianDefeated = true;
        Session.SetRespawnAt(FloorBoss.Desert, respawnAt);
        now = 1300f;
        CallStart();
        Assert.That(boss.Alive, Is.True);
        boss.Tick(.02f);
        Assert.That(boss.Fighting, Is.True);
    }

    [Test]
    public void RevivesInPlace()
    {
        now = 0f;
        Kill();
        boss.Tick(.5f);
        Assert.That(boss.Alive, Is.False);
        now = Tuning.BossRespawnSeconds;
        boss.Tick(.02f);
        Assert.That(boss.Alive, Is.True);
        Assert.That(boss.Health.Current, Is.EqualTo(DesertGuardian.MaximumHp));
        Assert.That(bossObject.GetComponent<BoxCollider>().enabled, Is.True);
        Assert.That(typeof(DesertGuardian).GetField("hurt", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(boss),
            Is.EqualTo(0f), "not stuck in the killing blow's hurt frame");
        boss.Tick(.02f);
        Assert.That(boss.Fighting, Is.True, "it fights again");
    }

    [TestCase(0.49, 1)]
    [TestCase(0.51, 0)]
    public void RepeatKillGivesNoSwordAndHalfHeart(double roll, int hearts)
    {
        Session.DesertGuardianDefeated = true;
        now = 5000f;
        DesertGuardian.HeartDice = new FixedDice(roll);
        Kill();
        Assert.That(Session.Inventory.Count(ItemId.DesertHeart), Is.EqualTo(hearts));
        Assert.That(Session.Gold, Is.EqualTo(180));
        Assert.That(Session.Progression.Level > 1 || Session.Progression.Xp > 0, "XP");
        Assert.That(Object.FindObjectsByType<Pickup>(), Is.Empty, "no equipment drop");
        Assert.That(Session.RespawnAt(FloorBoss.Desert), Is.EqualTo(5000f + Tuning.BossRespawnSeconds));
        Assert.That(Session.DesertGuardianDefeated, Is.True);
    }
}
