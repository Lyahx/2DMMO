using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// v1.5 Task 4: gathering in the scene (GatherNode, hold-E HeroGather) and the built floors' nodes. EditMode: Tick is called
// by hand with whether E is held; the node's clock is a test field.
public class GatherTests
{
    static readonly Vector3 Home = new Vector3(-600f, 0f, 600f); // away from anything an open scene has at the origin

    // Always rolls the same number: 0 gives the second item of a yield.
    sealed class FixedDice : System.Random
    {
        readonly double value;
        public FixedDice(double value) => this.value = value;
        public override double NextDouble() => value;
    }

    readonly List<GameObject> made = new List<GameObject>();
    GameObject hero;
    HeroCombat combat;
    HeroInteract interact;
    HeroGather gather;
    Hud hud;
    float now = 100f;

    [SetUp]
    public void MakeHero()
    {
        Session.Reset();
        now = 100f;
        GatherNode.Clock = () => now;
        HeroGather.Dice = new FixedDice(0.99); // one item unless a test says otherwise
        hero = new GameObject("GatherTestHero") { layer = HeroCombat.HeroLayer };
        made.Add(hero);
        hero.AddComponent<HeroMover>().GetComponent<CharacterController>().radius = 0.25f;
        hero.AddComponent<HeroAnimator>();
        hero.AddComponent<SpriteFlash>();
        combat = hero.AddComponent<HeroCombat>();
        interact = hero.AddComponent<HeroInteract>();
        gather = hero.AddComponent<HeroGather>();
        PlaceHero(Home);
        var hudGo = new GameObject("GatherTestHud");
        made.Add(hudGo);
        hud = hudGo.AddComponent<Hud>();
    }

    [TearDown]
    public void Clean()
    {
        foreach (var go in made) if (go != null) Object.DestroyImmediate(go);
        made.Clear();
        GatherNode.Clock = () => Time.time;
        HeroGather.Dice = new System.Random();
        UiLock.Frame = () => Time.frameCount;
        UiLock.Clear(); // the closing frame the panel case left behind would hold the next fixture's hero
        Session.Reset();
    }

    void PlaceHero(Vector3 at)
    {
        var cc = hero.GetComponent<CharacterController>();
        cc.enabled = false;
        hero.transform.position = at;
        cc.enabled = true;
        Physics.SyncTransforms();
    }

    GatherNode MakeNode(ItemId yield, int index = 0)
    {
        var go = new GameObject("TestNode");
        made.Add(go);
        go.transform.position = Home + new Vector3(0.8f, 0f, 0f);
        go.AddComponent<SpriteRenderer>();
        go.AddComponent<SphereCollider>().isTrigger = true;
        var node = go.AddComponent<GatherNode>();
        node.spotId = "Test:" + index;
        node.yield = yield;
        Physics.SyncTransforms();
        return node;
    }

    [Test]
    public void HoldingFillsAndGives()
    {
        using var ear = new SfxEar();
        var copper = MakeNode(ItemId.CopperOre);
        Assert.IsTrue(interact.TryInteract(), "E on a ready node starts the gather");
        Assert.AreSame(copper, gather.Node);
        CollectionAssert.Contains(ear.Heard, SfxId.GatherOre, "the first beat sounds at once");

        gather.Tick(3.0f, true);
        Assert.GreaterOrEqual(Session.Inventory.Count(ItemId.CopperOre), 1);
        Assert.AreEqual(2, Session.GatherSkill);
        Assert.IsFalse(copper.Ready, "used up");
        Assert.IsFalse(copper.CanInteract, "no E hint over a used node");
        Assert.IsNull(gather.Node);
        StringAssert.Contains("Bakır cevheri", hud.RewardText);
        StringAssert.Contains("+1 Toplama", hud.RewardText);
        CollectionAssert.Contains(ear.Heard, SfxId.ItemPickup);
    }

    [Test]
    public void AHerbSoundsLikeAHerb()
    {
        using var ear = new SfxEar();
        gather.Begin(MakeNode(ItemId.HealingHerb));
        CollectionAssert.Contains(ear.Heard, SfxId.GatherHerb);
        CollectionAssert.DoesNotContain(ear.Heard, SfxId.GatherOre);
    }

    [Test]
    public void ReleasingCancels()
    {
        var copper = MakeNode(ItemId.CopperOre);
        gather.Begin(copper);
        gather.Tick(1f, true);
        Assert.Greater(gather.Progress01, 0f);
        gather.Tick(0.1f, false);
        Assert.IsNull(gather.Node);
        Assert.AreEqual(0f, gather.Progress01);
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.CopperOre));
        Assert.AreEqual(1, Session.GatherSkill);
        Assert.IsTrue(copper.Ready);
    }

    [Test]
    public void HitCancels()
    {
        gather.Begin(MakeNode(ItemId.CopperOre));
        gather.Tick(1f, true);
        Assert.Greater(combat.TakeHit(new HitInfo { damage = 10, from = Home + Vector3.forward }), 0);
        Assert.IsNull(gather.Node);
        gather.Tick(3f, true);
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.CopperOre), "no reward");
    }

    [Test]
    public void WalkingAwayOrPanelCancels()
    {
        var copper = MakeNode(ItemId.CopperOre);
        gather.Begin(copper);
        gather.Tick(0.5f, true);
        PlaceHero(Home + new Vector3(0f, 0f, 0.3f));
        gather.Tick(0.1f, true);
        Assert.IsNull(gather.Node, "walked off");

        PlaceHero(Home);
        UiLock.Frame = () => 1;
        var owner = new GameObject("GatherTestPanel");
        made.Add(owner);
        gather.Begin(copper);
        UiLock.Take(owner);
        try
        {
            gather.Tick(0.1f, true);
            Assert.IsNull(gather.Node, "a panel opened");
        }
        finally
        {
            UiLock.Release(owner);
        }

        UiLock.Frame = () => 2; // past the frame the panel closed in
        gather.Begin(copper);
        Assert.AreSame(copper, gather.Node);
        combat.Attack();
        Assert.AreNotEqual(HeroCombat.CombatState.Free, combat.State);
        gather.Tick(0.1f, true);
        Assert.IsNull(gather.Node, "an attack started");
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.CopperOre));
    }

    [Test]
    public void FullBagWarns()
    {
        for (int i = 0; i < Tuning.InventorySlots; i++) Assert.IsTrue(Session.Inventory.TryAdd(ItemId.SteelSword));
        var copper = MakeNode(ItemId.CopperOre);
        gather.Begin(copper);
        Assert.IsNull(gather.Node, "no room: it does not start");
        Assert.AreEqual("Envanter dolu", hud.Warning);

        Session.Reset();
        for (int i = 0; i < Tuning.InventorySlots - 1; i++) Assert.IsTrue(Session.Inventory.TryAdd(ItemId.SteelSword));
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.CopperOre, Tuning.MaxStack - 1));
        HeroGather.Dice = new FixedDice(0); // a yield of 2
        gather.Begin(copper);
        Assert.AreSame(copper, gather.Node, "a stack with room: it starts");
        gather.Tick(3f, true);
        Assert.AreEqual(Tuning.MaxStack, Session.Inventory.Count(ItemId.CopperOre), "the one that fits goes in, the other is lost");
        StringAssert.Contains("×1", hud.RewardText);
    }

    [Test]
    public void ABagThatFillsDuringTheHoldTakesNothing()
    {
        for (int i = 0; i < Tuning.InventorySlots - 1; i++) Assert.IsTrue(Session.Inventory.TryAdd(ItemId.SteelSword));
        var copper = MakeNode(ItemId.CopperOre);
        gather.Begin(copper);
        Assert.AreSame(copper, gather.Node, "one free slot: it starts");
        gather.Tick(1f, true);
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.SteelSword), "a pickup takes the last slot mid-hold");
        gather.Tick(3f, true);
        Assert.IsNull(gather.Node);
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.CopperOre), "no item");
        Assert.AreEqual(1, Session.GatherSkill, "no skill");
        Assert.IsTrue(copper.Ready, "the node is left for later");
        Assert.AreEqual("Envanter dolu", hud.Warning);
    }

    [Test]
    public void LockedNodeWarns()
    {
        var silver = MakeNode(ItemId.SilverOre);
        Assert.IsTrue(silver.CanInteract, "the hint shows, so the player learns the level");
        silver.Interact(combat);
        Assert.AreEqual("Toplama 30 gerekli", hud.Warning);
        Assert.IsNull(gather.Node);
    }

    [Test]
    public void NodeComesBack()
    {
        var copper = MakeNode(ItemId.CopperOre);
        gather.Begin(copper);
        gather.Tick(3f, true);
        Assert.IsFalse(copper.Ready);
        now += Tuning.GatherRespawn - 1f;
        Assert.IsFalse(copper.Ready);
        now += 1f;
        Assert.IsTrue(copper.Ready);
        Assert.IsTrue(copper.CanInteract);
    }

    [TestCase(Session.Kat1)]
    [TestCase(Session.Kat2)]
    [TestCase(Session.Kat3)]
    public void FloorSceneHasTwelveNodes(string name)
    {
        var path = $"Assets/Scenes/{name}.unity";
        var scene = SceneManager.GetSceneByPath(path);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            var nodes = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GatherNode>(true)).ToArray();
            var spots = Gathering.Spots(name);
            Assert.AreEqual(12, nodes.Length);
            var layout = MapLayout.ForScene(name);
            for (int i = 0; i < spots.Count; i++)
            {
                var node = nodes.Single(n => n.spotId == name + ":" + i);
                Assert.AreEqual(spots[i].Yield, node.yield, node.spotId);
                Assert.AreEqual(layout.WorldX(spots[i].Column), node.transform.position.x, 0.01f, node.spotId);
                Assert.AreEqual(layout.WorldZ(spots[i].Row), node.transform.position.z, 0.01f, node.spotId);
                Assert.IsNotNull(node.full, node.spotId);
                Assert.IsNotNull(node.empty, node.spotId);
                Assert.IsNotNull(node.GetComponentInChildren<Collider>(), node.spotId + ": HeroInteract finds it");
            }
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
