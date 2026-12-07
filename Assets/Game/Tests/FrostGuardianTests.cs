using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class FrostGuardianTests
{
    static readonly Vector3 Home = new(-620f, 0f, 610f);
    static readonly Vector3 FirstTarget = Home + Vector3.back * 5f;

    GameObject heroObject, bossObject;
    HeroCombat hero;
    FrostGuardian boss;

    [SetUp]
    public void SetUp()
    {
        Session.Reset();
        heroObject = new GameObject("Frost test hero");
        heroObject.AddComponent<HeroMover>();
        hero = heroObject.AddComponent<HeroCombat>();
        heroObject.transform.position = FirstTarget;
        bossObject = new GameObject("Frost test boss");
        bossObject.transform.position = Home;
        boss = bossObject.AddComponent<FrostGuardian>();
        CallLifecycle(boss, "Awake");

        var fields = new SerializedObject(boss);
        fields.FindProperty("hero").objectReferenceValue = hero;
        fields.FindProperty("fx").objectReferenceValue = AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset");
        fields.ApplyModifiedPropertiesWithoutUndo();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(bossObject);
        Object.DestroyImmediate(heroObject);
        foreach (var p in Object.FindObjectsByType<Pickup>()) Object.DestroyImmediate(p.gameObject);
        Session.Reset();
    }

    [Test]
    public void ChargeKeepsItsWarnedCourseAndRetreatResetsTheFight()
    {
        boss.Tick(.02f);
        boss.Tick(.7f);
        Assert.That(boss.WarningCount, Is.EqualTo(1));
        Assert.That(boss.TakeHit(new HitInfo { damage = 120 }), Is.EqualTo(120));

        boss.Tick(1f);
        Assert.That(bossObject.transform.position, Is.EqualTo(Home));
        heroObject.transform.position += Vector3.right * 4f;
        boss.Tick(.2f);
        Assert.That(boss.Charging, Is.True);
        boss.Tick(.55f);
        Assert.That(bossObject.transform.position, Is.EqualTo(Home + Vector3.back * 7f));
        Assert.That(hero.Health.Current, Is.EqualTo(hero.Health.Max));

        heroObject.transform.position = Home + Vector3.back * 20f;
        boss.Tick(.02f);
        Assert.That(boss.Fighting, Is.False);
        Assert.That(boss.Health.Current, Is.EqualTo(FrostGuardian.MaximumHp));
        Assert.That(bossObject.transform.position, Is.EqualTo(Home));
        Assert.That(boss.WarningCount, Is.Zero);
    }

    [Test]
    public void HalfHealthAddsASeparateIceWarningAtTheOriginalTarget()
    {
        boss.Tick(.02f);
        boss.TakeHit(new HitInfo { damage = FrostGuardian.MaximumHp / 2 });
        boss.Tick(.7f);
        heroObject.transform.position += Vector3.right * 4f;
        boss.Tick(.94f);
        Assert.That(boss.WarningCount, Is.EqualTo(1));
        boss.Tick(.15f);
        Assert.That(boss.WarningCount, Is.EqualTo(2));
        var ice = Object.FindObjectsByType<GroundMarker>().Single(marker => Vector3.Distance(marker.transform.position, Home) < 10f);
        Assert.That(ice.transform.position, Is.EqualTo(FirstTarget));
        Assert.That(hero.Health.Current, Is.EqualTo(hero.Health.Max));
        boss.Tick(1f);
        Assert.That(hero.Health.Current, Is.EqualTo(hero.Health.Max));
    }

    [TestCase(0f, true)]
    [TestCase(1.62f, false)]
    public void FinalPhaseFracturesLeaveADodgeableGap(float sideStep, bool takesDamage)
    {
        boss.Tick(.02f);
        boss.TakeHit(new HitInfo { damage = FrostGuardian.MaximumHp * 3 / 4 });
        boss.Tick(.7f);
        Assert.That(boss.WarningCount, Is.EqualTo(3));

        heroObject.transform.position += Vector3.right * sideStep;
        boss.Tick(1f);
        Assert.That(hero.Health.Current, Is.EqualTo(hero.Health.Max));
        Assert.That(boss.WarningCount, Is.EqualTo(3));

        boss.Tick(.2f);
        Assert.That(boss.WarningCount, Is.Zero);
        Assert.That(hero.Health.Current < hero.Health.Max, Is.EqualTo(takesDamage));
    }

    [Test]
    public void VictoryClearsWarningsAndOnlyPaysOnce()
    {
        boss.Tick(.02f);
        boss.Tick(.7f);
        boss.TakeHit(new HitInfo { damage = FrostGuardian.MaximumHp });

        Assert.That(Session.FrostGuardianDefeated, Is.True);
        Assert.That(boss.Alive, Is.False);
        Assert.That(boss.WarningCount, Is.Zero);
        Assert.That(bossObject.GetComponent<BoxCollider>().enabled, Is.False);
        Assert.That(Session.Gold, Is.EqualTo(260));
        Assert.That(boss.TakeHit(new HitInfo { damage = 50 }), Is.Zero);
        Assert.That(Session.Inventory.Count(ItemId.FrostHeart), Is.EqualTo(1), "the heart goes into the bag, once");
        Assert.That(Object.FindObjectsByType<Pickup>(), Is.Empty);

        var reloaded = new GameObject("Frost test reloaded boss");
        try
        {
            var fallen = reloaded.AddComponent<FrostGuardian>();
            CallLifecycle(fallen, "Start");
            Assert.That(fallen.Alive, Is.False);
            Assert.That(Session.Gold, Is.EqualTo(260));
        }
        finally
        {
            Object.DestroyImmediate(reloaded);
        }
    }

    static void CallLifecycle(FrostGuardian guardian, string method) =>
        typeof(FrostGuardian).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(guardian, null);
}
