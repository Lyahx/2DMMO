using System.Reflection;
using System.Collections.Generic;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// E interaction (HeroInteract, Chest) and the healing spring. EditMode: Tick and TryInteract are called by hand.
public class InteractTests
{
    static readonly Vector3 Home = new Vector3(-600f, 0f, 600f); // away from anything an open scene has at the origin

    readonly List<GameObject> made = new List<GameObject>();
    readonly HashSet<Pickup> priorPickups = new();
    GameObject hero;
    HeroCombat combat;
    HeroInteract interact;

    [SetUp]
    public void MakeHero()
    {
        Session.Reset();
        priorPickups.UnionWith(Object.FindObjectsByType<Pickup>());
        hero = new GameObject("InteractTestHero") { layer = HeroCombat.HeroLayer };
        made.Add(hero);
        hero.AddComponent<HeroMover>().GetComponent<CharacterController>().radius = 0.25f;
        hero.AddComponent<HeroAnimator>();
        hero.AddComponent<SpriteFlash>();
        combat = hero.AddComponent<HeroCombat>();
        interact = hero.AddComponent<HeroInteract>();
        PlaceHero(Home);
    }

    [TearDown]
    public void Clean()
    {
        foreach (var go in made) if (go != null) Object.DestroyImmediate(go);
        made.Clear();
        foreach (var pickup in Object.FindObjectsByType<Pickup>())
            if (!priorPickups.Contains(pickup)) Object.DestroyImmediate(pickup.gameObject);
        priorPickups.Clear();
        Session.Reset();
        Physics.IgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer, false);
    }

    void PlaceHero(Vector3 at)
    {
        var cc = hero.GetComponent<CharacterController>();
        cc.enabled = false;
        hero.transform.position = at;
        cc.enabled = true;
        Physics.SyncTransforms();
    }

    Chest MakeChest(Vector3 at, Sprite open = null)
    {
        var go = new GameObject("TestChest");
        made.Add(go);
        go.transform.position = at;
        go.AddComponent<SpriteRenderer>();
        go.AddComponent<SphereCollider>().isTrigger = true;
        var chest = go.AddComponent<Chest>();
        var so = new SerializedObject(chest);
        so.FindProperty("open").objectReferenceValue = open;
        so.ApplyModifiedPropertiesWithoutUndo();
        Physics.SyncTransforms();
        return chest;
    }

    HealingSpring MakeSpring(Vector3 at)
    {
        var go = new GameObject("TestSpring");
        made.Add(go);
        go.transform.position = at;
        go.AddComponent<SpriteRenderer>();
        var spring = go.AddComponent<HealingSpring>();
        spring.hero = combat;
        return spring;
    }

    [Test]
    public void PicksTheNearestUsableOneWithinReach()
    {
        var far = MakeChest(Home + new Vector3(1f, 0f, 0f));
        var near = MakeChest(Home + new Vector3(0f, 0f, -0.7f));
        MakeChest(Home + new Vector3(-HeroInteract.Reach - 0.2f, 0f, 0f)); // its collider still overlaps the reach sphere
        Assert.AreSame(near, interact.Nearest());

        Assert.IsTrue(interact.TryInteract());
        Assert.IsTrue(near.Opened);
        Assert.AreSame(far, interact.Nearest(), "an opened chest is skipped");
        Assert.IsTrue(interact.TryInteract());
        Assert.IsTrue(far.Opened);
        Assert.IsNull(interact.Nearest(), "the third chest is out of reach");
        Assert.IsFalse(interact.TryInteract());
    }

    [Test]
    public void AChestOpensOnceAndShowsItsOpenSprite()
    {
        var open = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Floor1/spr_chest_open.png");
        Assert.IsNotNull(open);
        var chest = MakeChest(Home + new Vector3(0.8f, 0f, 0f), open);
        Assert.IsTrue(chest.CanInteract);
        Assert.IsTrue(interact.TryInteract());
        Assert.IsTrue(chest.Opened);
        Assert.IsFalse(chest.CanInteract);
        Assert.AreSame(open, chest.GetComponent<SpriteRenderer>().sprite);
        Assert.IsFalse(interact.TryInteract(), "nothing left to open");
        Assert.IsNull(interact.Nearest(), "no E hint over an opened chest");
    }

    // review focus 2: Kat1 remembers its chest for the run (Session); Start reads it when the floor loads again
    [Test]
    public void AnOpenedChestStaysOpenWhenTheFloorLoadsAgain()
    {
        Session.Reset();
        try
        {
            var open = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Floor1/spr_chest_open.png");
            var first = MakeChest(Home + new Vector3(0.8f, 0f, 0f), open);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(Session.ChestOpened, "remembered");

            using var ear = new SfxEar();
            var again = MakeChest(Home + new Vector3(0f, 0f, 30f), open); // the floor's new chest
            typeof(Chest).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(again, null);
            Assert.IsTrue(again.Opened);
            Assert.IsFalse(again.CanInteract, "no E hint");
            Assert.AreSame(open, again.GetComponent<SpriteRenderer>().sprite);
            CollectionAssert.IsEmpty(ear.Heard, "quiet");

            Session.Reset();
            var fresh = MakeChest(Home + new Vector3(0f, 0f, 60f), open);
            typeof(Chest).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(fresh, null);
            Assert.IsFalse(fresh.Opened, "a new run: shut");
        }
        finally
        {
            Session.Reset();
        }
    }

    [Test]
    public void ENeedsALivingHeroThatIsNotBusy()
    {
        var chest = MakeChest(Home + new Vector3(0.8f, 0f, 0f));
        combat.Dodge();
        Assert.AreEqual(HeroCombat.CombatState.Dodge, combat.State);
        Assert.IsFalse(interact.TryInteract(), "rolling");
        combat.Tick(Tuning.RollDuration + 0.01f);
        combat.Attack();
        Assert.AreEqual(HeroCombat.CombatState.Swing, combat.State);
        Assert.IsFalse(interact.TryInteract(), "swinging");
        combat.Tick(2f);
        Assert.AreEqual(HeroCombat.CombatState.Free, combat.State);
        combat.Health.Tick(10f);
        combat.TakeHit(new HitInfo { damage = Tuning.HeroMaxHp, from = Home });
        Assert.IsFalse(combat.Alive);
        Assert.IsNull(interact.Nearest(), "no hint for the dead");
        Assert.IsFalse(interact.TryInteract(), "dead");
        Assert.IsFalse(chest.Opened);
    }

    [Test]
    public void SpringFillsAWoundedHeroOncePerVisit()
    {
        var spring = MakeSpring(Home + new Vector3(5f, 0f, 0f));
        combat.TakeHit(new HitInfo { damage = 40, from = Home });
        spring.Tick();
        Assert.AreEqual(Tuning.HeroMaxHp - 40, combat.Health.Current, "outside: nothing");

        PlaceHero(spring.transform.position + new Vector3(0.5f, 0f, 0f));
        spring.Tick();
        Assert.AreEqual(Tuning.HeroMaxHp, combat.Health.Current, "stepped in: full");

        combat.Health.Tick(10f);
        combat.TakeHit(new HitInfo { damage = 30, from = Home });
        spring.Tick();
        Assert.AreEqual(Tuning.HeroMaxHp - 30, combat.Health.Current, "still standing in it: no second fill");

        PlaceHero(Home);
        spring.Tick();
        PlaceHero(spring.transform.position);
        spring.Tick();
        Assert.AreEqual(Tuning.HeroMaxHp, combat.Health.Current, "out and back in: full again");
    }

    [Test]
    public void SpringDoesNothingForAFullOrDeadHero()
    {
        var spring = MakeSpring(Home + new Vector3(5f, 0f, 0f));
        PlaceHero(spring.transform.position);
        spring.Tick();
        Assert.AreEqual(Tuning.HeroMaxHp, combat.Health.Current);
        combat.TakeHit(new HitInfo { damage = 30, from = Home });
        spring.Tick();
        Assert.AreEqual(Tuning.HeroMaxHp - 30, combat.Health.Current, "the visit began at full: it is spent");

        PlaceHero(Home);
        spring.Tick();
        combat.Health.Tick(10f);
        combat.TakeHit(new HitInfo { damage = Tuning.HeroMaxHp, from = Home });
        PlaceHero(spring.transform.position);
        spring.Tick();
        Assert.IsFalse(combat.Alive, "the dead are not raised");
        Assert.AreEqual(0, combat.Health.Current);
    }

    [Test]
    public void ChestAndSpringHaveTheirOwnSounds()
    {
        using var ear = new SfxEar();
        MakeChest(Home + new Vector3(0.8f, 0f, 0f));
        Assert.IsTrue(interact.TryInteract());
        CollectionAssert.AreEqual(new[] { SfxId.ChestOpen }, ear.Heard);

        var spring = MakeSpring(Home + new Vector3(5f, 0f, 0f));
        combat.TakeHit(new HitInfo { damage = 40, from = Home });
        ear.Heard.Clear();
        PlaceHero(spring.transform.position);
        spring.Tick();
        CollectionAssert.AreEqual(new[] { SfxId.SpringHeal }, ear.Heard);
    }
}
