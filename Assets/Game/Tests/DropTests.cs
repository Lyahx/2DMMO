using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using Random = System.Random;

// Stage 4b Task 5: what a kill, the chest and the boss give (XP straight away, gold and items as Pickups on the floor) and
// the Pickup itself (hop, auto pick-up, full bag, life). EditMode: Tick by hand, 60 a second. No NavMesh here: drops land
// straight out (Pickup only clamps to the NavMesh where there is one).
public class DropTests
{
    const float Dt = 1f / 60f;
    static readonly Vector3 Home = new Vector3(-900f, 0f, -900f); // away from anything an open scene has at the origin
    static readonly Vector3 Far = Home + new Vector3(0f, 0f, 20f);

    // Always rolls the same number: 0 is the lowest roll (least gold, the item always drops, hops 0.5 straight north).
    sealed class FixedDice : Random
    {
        readonly double value;
        public FixedDice(double value) => this.value = value;
        public override double NextDouble() => value;
        public override int Next(int minValue, int maxValue) => minValue + (int)(value * (maxValue - minValue));
    }

    readonly List<GameObject> made = new List<GameObject>();
    GameObject heroGo;
    HeroCombat hero;
    Random dice, equipmentDice;
    SfxEar ear;

    [SetUp]
    public void Make()
    {
        Session.Reset();
        dice = Pickup.Dice;
        equipmentDice = Pickup.EquipmentDice;
        Pickup.Dice = new FixedDice(0);
        Pickup.EquipmentDice = new FixedDice(0.999);
        heroGo = new GameObject("DropTestHero") { layer = HeroCombat.HeroLayer };
        made.Add(heroGo);
        heroGo.AddComponent<HeroMover>().GetComponent<CharacterController>().radius = 0.25f;
        heroGo.AddComponent<HeroAnimator>();
        heroGo.AddComponent<SpriteFlash>();
        var fx = heroGo.AddComponent<HitFx>();
        var so = new SerializedObject(fx);
        so.FindProperty("sprites").objectReferenceValue = Sprites;
        so.ApplyModifiedPropertiesWithoutUndo();
        hero = heroGo.AddComponent<HeroCombat>();
        PlaceHero(Far);
        ear = new SfxEar();
    }

    [TearDown]
    public void Clean()
    {
        ear.Dispose();
        foreach (var go in made) if (go != null) Object.DestroyImmediate(go);
        made.Clear();
        foreach (var p in Pickups) Object.DestroyImmediate(p.gameObject);
        foreach (var o in Object.FindObjectsByType<SpriteFx>()) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<HitStop>()) Object.DestroyImmediate(o.gameObject);
        foreach (var m in Object.FindObjectsByType<GroundMarker>()) Object.DestroyImmediate(m.gameObject);
        Time.timeScale = 1f;
        Physics.IgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer, false);
        Pickup.Dice = dice;
        Pickup.EquipmentDice = equipmentDice;
        Session.Reset();
    }

    static FxSprites Sprites => AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset");
    static Pickup[] Pickups => Object.FindObjectsByType<Pickup>();
    static int GoldOnFloor => Pickups.Where(p => p.Item == null).Sum(p => p.Gold);
    static ItemId?[] ItemsOnFloor => Pickups.Where(p => p.Item != null).Select(p => p.Item).ToArray();

    void PlaceHero(Vector3 at)
    {
        var cc = heroGo.GetComponent<CharacterController>();
        cc.enabled = false;
        heroGo.transform.position = at;
        cc.enabled = true;
        Physics.SyncTransforms();
    }

    static void Tick(Pickup p, float seconds)
    {
        for (float t = 0f; t < seconds && p != null; t += Dt) p.Tick(Dt);
    }

    static void TickAll(float seconds)
    {
        foreach (var p in Pickups) Tick(p, seconds);
    }

    Enemy MakeEnemy(Enemy.Species species)
    {
        var spawnGo = new GameObject("DropTestSpawn");
        made.Add(spawnGo);
        spawnGo.transform.position = Home;
        var spawn = spawnGo.AddComponent<EnemySpawn>();
        var go = new GameObject("DropTestEnemy") { layer = HeroCombat.EnemyLayer };
        go.transform.SetParent(spawnGo.transform, false);
        go.AddComponent<CharacterController>();
        var body = new GameObject("Body");
        body.transform.SetParent(go.transform, false);
        var renderer = body.AddComponent<SpriteRenderer>();
        go.AddComponent<SpriteFlash>();
        var enemy = go.AddComponent<Enemy>();
        var so = new SerializedObject(enemy);
        so.FindProperty("body").objectReferenceValue = renderer;
        so.FindProperty("species").enumValueIndex = (int)species;
        so.ApplyModifiedPropertiesWithoutUndo();
        enemy.hero = hero;
        spawn.enemy = enemy;
        Physics.SyncTransforms();
        return enemy;
    }

    static void Kill(Enemy enemy) => Assert.Greater(enemy.TakeHit(new HitInfo { damage = 999, from = enemy.transform.position + Vector3.back }), 0);

    Hud MakeHud()
    {
        var go = new GameObject("DropTestHud");
        made.Add(go);
        var hud = go.AddComponent<Hud>();
        hud.Attach(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Game/UI/Hud.uxml").Instantiate());
        return hud;
    }

    static void FillBag()
    {
        for (int i = 0; i < Tuning.InventorySlots; i++) Assert.IsTrue(Session.Inventory.TryAdd(ItemId.SteelSword));
        Assert.AreEqual(0, Session.Inventory.FreeSlots);
    }

    [Test]
    public void TheBossHeartLiesOnTheFloorWhenTheBagIsFull()
    {
        FillBag();
        var boss = MakeBoss();
        boss.Begin();
        boss.TakeHit(new HitInfo { damage = Tuning.BossHp });
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.ForestHeart));
        CollectionAssert.Contains(ItemsOnFloor, ItemId.ForestHeart);
    }

    // ---- kills (review focus 3) ----

    [Test]
    public void EveryDeathGivesXpAndLootOnceAndAgainAfterTheRespawn()
    {
        var slime = MakeEnemy(Enemy.Species.Slime);
        Kill(slime);
        Assert.AreEqual(10, Session.Progression.Xp);
        Assert.AreEqual(2, GoldOnFloor, "the least slime gold");
        CollectionAssert.AreEqual(new ItemId?[] { ItemId.SlimeJelly }, ItemsOnFloor);

        Assert.AreEqual(0, slime.TakeHit(new HitInfo { damage = 10 }), "the dead take no hits");
        for (float t = 0f; t < Tuning.DeathFade + 0.2f; t += Dt) slime.Tick(Dt); // melts away
        Assert.AreEqual(10, Session.Progression.Xp, "nothing more for the same death");
        Assert.AreEqual(2, Pickups.Length);

        slime.GetComponentInParent<EnemySpawn>().Tick(Tuning.RespawnSeconds + 0.1f);
        Assert.IsTrue(slime.Alive, "back");
        Assert.AreEqual(10, Session.Progression.Xp, "a respawn gives nothing");
        Kill(slime);
        Assert.AreEqual(20, Session.Progression.Xp, "the new death gives again, once");
        Assert.AreEqual(4, GoldOnFloor);
        Assert.AreEqual(2, ItemsOnFloor.Length);
    }

    // (Foe)(int)species: each body rolls its own row
    [TestCase(Enemy.Species.Slime, 10, 2, ItemId.SlimeJelly)]
    [TestCase(Enemy.Species.Wolf, 18, 4, ItemId.WolfPelt)]
    [TestCase(Enemy.Species.Boar, 30, 6, ItemId.BoarTusk)]
    [TestCase(Enemy.Species.Archer, 24, 5, ItemId.ArcherFletching)]
    [TestCase(Enemy.Species.AlphaWolf, 60, 15, ItemId.WolfPelt)]
    public void EachSpeciesDropsItsOwnLoot(Enemy.Species species, int xp, int gold, ItemId? item)
    {
        Kill(MakeEnemy(species));
        Assert.AreEqual(xp, Session.Progression.Xp);
        Assert.AreEqual(gold, GoldOnFloor);
        CollectionAssert.AreEqual(item == null ? new ItemId?[0] : new[] { item }, ItemsOnFloor);
    }

    [Test]
    public void AKillCanLevelTheHeroUp()
    {
        Session.Progression.AddXp(95);
        Kill(MakeEnemy(Enemy.Species.Slime));
        Assert.AreEqual(2, Session.Progression.Level);
        Assert.Greater(hero.LevelUpLeft, 0f, "the scene's hero shows it");
        Assert.AreEqual(1, ear.Heard.Count(id => id == SfxId.LevelUp));
    }

    [Test]
    public void ASlimeKillCountsForTheActiveHunt()
    {
        Kill(MakeEnemy(Enemy.Species.Slime));
        Assert.AreEqual(0, Session.Quests.Progress(QuestId.SlimeHunt), "not taken yet");
        Assert.IsTrue(Session.Quests.Accept());
        var slime = MakeEnemy(Enemy.Species.Slime);
        Kill(slime);
        Kill(MakeEnemy(Enemy.Species.Wolf));
        Assert.AreEqual(1, Session.Quests.Progress(QuestId.SlimeHunt));
    }

    // ---- the pickup ----

    [Test]
    public void DropsHopOutOfTheDeathPointAndLandOnTheFloor()
    {
        Pickup.Dice = new FixedDice(0.5); // half a turn (south), halfway between the shortest and the longest hop
        var gold = Pickup.Spawn(Home, 5, null, hero);
        Assert.AreEqual(Home, gold.transform.position, "starts where it fell");
        Tick(gold, Tuning.PickupHopTime / 2f);
        Assert.Greater(gold.Body.transform.localPosition.y, 0.1f, "in the air mid-hop");
        Tick(gold, Tuning.PickupHopTime);
        float reach = (Tuning.PickupHopMin + Tuning.PickupHopMax) / 2f;
        Assert.Less(Vector3.Distance(Home + Vector3.back * reach, gold.transform.position), 1e-3f);
        Assert.Less(gold.Body.transform.localPosition.y, 0.1f, "landed (only a small bob)");
        Assert.IsTrue(gold.Body.GetComponent<Billboard>() != null, "upright to the camera");
        Assert.IsNotNull(gold.transform.Find("Shadow"), "a contact shadow");
    }

    // On a floor's NavMesh the hop stops at its edge (never into a wall) and lands on the floor, even from a body that died
    // up on another one.
    [Test]
    public void OnTheNavMeshDropsStopAtTheEdgeAndLandOnTheFloor()
    {
        var floor = new GameObject("DropTestFloor");
        made.Add(floor);
        floor.transform.position = Home;
        var box = floor.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, -0.1f, 0f);
        box.size = new Vector3(2f, 0.2f, 20f); // 1 u each side of Home, less the baked radius
        DioramaSceneBuilder.BakeNavMesh(floor, Unity.AI.Navigation.CollectObjects.Children);
        Pickup.Dice = new FixedDice(0.25); // a quarter turn: east, 0.675 out
        var gold = Pickup.Spawn(Home + new Vector3(0.2f, 0.16f, 0f), 3, null, hero);
        Tick(gold, 1f);
        Assert.Less(gold.transform.position.x - Home.x, 0.2f + 0.675f - 0.1f, "stopped at the edge");
        Assert.AreEqual(Home.y, gold.transform.position.y, 0.05f, "on the floor, not up where it fell");
    }

    [Test]
    public void ACoinOrAPileForGoldAndTheItemsOwnIcon()
    {
        var fx = Sprites;
        Assert.IsTrue(fx.coin.Contains(Pickup.Spawn(Home, 9, null, hero).Body.sprite), "1-9: one coin");
        Assert.IsTrue(fx.pile.Contains(Pickup.Spawn(Home, 10, null, hero).Body.sprite), "more: a pile");
        Assert.AreSame(fx.items[(int)ItemId.WolfPelt], Pickup.Spawn(Home, 0, ItemId.WolfPelt, hero).Body.sprite);
        Assert.AreEqual("ui_item_wolf_pelt", fx.items[(int)ItemId.WolfPelt].name);
    }

    [Test]
    public void GoldIsPickedUpWhenTheHeroComesNear()
    {
        var gold = Pickup.Spawn(Home, 7, null, hero);
        Tick(gold, 1f);
        Assert.IsTrue(gold != null, "the hero is far");
        Assert.AreEqual(0, Session.Gold);
        PlaceHero(gold.transform.position + Vector3.right * (Tuning.PickupReach - 0.05f));
        gold.Tick(Dt);
        Assert.IsTrue(gold == null, "picked up");
        Assert.AreEqual(7, Session.Gold);
        CollectionAssert.AreEqual(new[] { SfxId.GoldPickup }, ear.Heard);
        Assert.AreEqual(1, Object.FindObjectsByType<SpriteFx>().Length, "the pickup sparkle");
    }

    [Test]
    public void AnItemGoesIntoTheBag()
    {
        var pelt = Pickup.Spawn(Home, 0, ItemId.WolfPelt, hero);
        PlaceHero(Home + Vector3.forward * Tuning.PickupHopMin);
        Tick(pelt, 1f);
        Assert.IsTrue(pelt == null);
        Assert.AreEqual(1, Session.Inventory.Count(ItemId.WolfPelt));
        CollectionAssert.AreEqual(new[] { SfxId.ItemPickup }, ear.Heard);
    }

    [Test]
    public void NothingIsPickedUpMidHopOrByADeadHero()
    {
        var gold = Pickup.Spawn(Home, 3, null, hero);
        PlaceHero(Home);
        gold.Tick(Dt);
        Assert.IsTrue(gold != null, "still in the air");
        hero.Health.TakeDamage(1000);
        Tick(gold, 1f);
        Assert.IsTrue(gold != null, "the dead pick nothing up");
        Assert.AreEqual(0, Session.Gold);
    }

    [Test]
    public void AFullBagLeavesTheItemOnTheFloorAndWarnsOnce()
    {
        var hud = MakeHud();
        FillBag();
        var jelly = Pickup.Spawn(Home, 0, ItemId.SlimeJelly, hero);
        var gold = Pickup.Spawn(Home, 4, null, hero);
        PlaceHero(Home + Vector3.forward * Tuning.PickupHopMin);
        Tick(jelly, 1f);
        Tick(gold, 1f);
        Assert.IsTrue(jelly != null, "stays on the floor");
        Assert.IsTrue(gold == null, "gold always goes");
        Assert.AreEqual(4, Session.Gold);
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.SlimeJelly));
        Assert.AreEqual(Tuning.WarnSeconds, hud.WarnLeft, 1e-4f, "warned");
        Assert.AreEqual("Envanter dolu", hud.Warning);

        for (float t = 0f; t < Tuning.WarnSeconds + 0.01f; t += Travel.MaxStep) hud.Refresh(Travel.MaxStep);
        Assert.AreEqual(0f, hud.WarnLeft, "1.5 s, then gone");
        Tick(jelly, 1f);
        Assert.AreEqual(0f, hud.WarnLeft, "not again while the hero stands on it");

        PlaceHero(Far);
        jelly.Tick(Dt);
        PlaceHero(Home + Vector3.forward * Tuning.PickupHopMin);
        jelly.Tick(Dt);
        Assert.AreEqual(Tuning.WarnSeconds, hud.WarnLeft, 1e-4f, "again after stepping away and back");

        Assert.IsTrue(Session.Inventory.RemoveAt(0));
        jelly.Tick(Dt);
        Assert.IsTrue(jelly == null, "room again: picked up");
        Assert.AreEqual(1, Session.Inventory.Count(ItemId.SlimeJelly));
    }

    [Test]
    public void LiesSixtySecondsBlinkingForTheLastFive()
    {
        var item = Pickup.Spawn(Home, 0, ItemId.SteelSword, hero);
        bool hidden = false;
        for (float t = 0f; t < Tuning.PickupLife - Tuning.PickupBlink - 0.05f; t += Dt)
        {
            item.Tick(Dt);
            hidden |= !item.Body.enabled;
        }
        Assert.IsFalse(hidden, "steady before 55 s");
        for (float t = 0f; t < 1f; t += Dt)
        {
            item.Tick(Dt);
            hidden |= !item.Body.enabled;
        }
        Assert.IsTrue(hidden, "blinks after 55 s");
        Tick(item, Tuning.PickupBlink - 1.2f);
        Assert.IsTrue(item != null, "still there just before 60 s");
        Tick(item, 0.3f);
        Assert.IsTrue(item == null, "gone at 60 s");
    }

    // ---- the chest and the boss (review focus 3: once for the run) ----

    Chest MakeChest()
    {
        var go = new GameObject("DropTestChest");
        made.Add(go);
        go.transform.position = Home;
        go.AddComponent<SpriteRenderer>();
        go.AddComponent<SphereCollider>().isTrigger = true;
        return go.AddComponent<Chest>();
    }

    [Test]
    public void TheChestGivesGoldOnceAndRestoresItsUnclaimedSword()
    {
        var chest = MakeChest();
        chest.Interact(hero);
        Assert.AreEqual(30, GoldOnFloor);
        CollectionAssert.AreEqual(new ItemId?[] { ItemId.SteelSword }, ItemsOnFloor);
        Assert.AreEqual(0, Session.Progression.Xp);
        chest.Interact(hero);
        Assert.AreEqual(2, Pickups.Length, "opened: nothing more");
        var sword = Pickups.Single(p => p.Item == ItemId.SteelSword).Instance;

        foreach (var p in Pickups) Object.DestroyImmediate(p.gameObject);
        var again = MakeChest(); // Kat1 loaded again in the same run
        typeof(Chest).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(again, null);
        Assert.IsTrue(again.Opened);
        again.Interact(hero);
        Assert.AreEqual(0, GoldOnFloor);
        Assert.AreEqual(sword, Pickups.Single().Instance);
    }

    Boss MakeBoss()
    {
        var go = new GameObject("DropTestBoss");
        made.Add(go);
        go.transform.position = Home;
        var body = new GameObject("Body").AddComponent<SpriteRenderer>();
        body.transform.SetParent(go.transform, false);
        var boss = go.AddComponent<Boss>();
        boss.hero = hero;
        var so = new SerializedObject(boss);
        so.FindProperty("body").objectReferenceValue = body;
        so.FindProperty("fx").objectReferenceValue = Sprites;
        so.ApplyModifiedPropertiesWithoutUndo();
        boss.Brain = new BossBrain(n => 0);
        return boss;
    }

    [Test]
    public void TheBossGivesXpAndGoldOnceAndRestoresItsUnclaimedSword()
    {
        var boss = MakeBoss();
        boss.Begin();
        boss.TakeHit(new HitInfo { damage = Tuning.BossHp });
        Assert.IsFalse(boss.Alive);
        Assert.AreEqual((3, 0), (Session.Progression.Level, Session.Progression.Xp), "300 XP: 100 to Sv 2, 200 more to Sv 3");
        Assert.AreEqual(150, GoldOnFloor);
        Assert.AreEqual(2, ItemsOnFloor.Length);
        CollectionAssert.Contains(ItemsOnFloor, ItemId.ForestSword);
        Assert.AreEqual(1, Session.Inventory.Count(ItemId.ForestHeart), "the heart goes straight into the bag");
        var sword = Pickups.Single(p => p.Item == ItemId.ForestSword).Instance;
        Assert.AreEqual(ItemRarity.Epic, sword.Value.Rarity);
        for (int i = 0; i < 120; i++) boss.Tick(Dt);
        boss.TakeHit(new HitInfo { damage = Tuning.BossHp });
        Assert.AreEqual(3, Pickups.Length, "once");
        Assert.AreEqual(1, Session.Inventory.Count(ItemId.ForestHeart), "once");

        foreach (var p in Pickups) Object.DestroyImmediate(p.gameObject);
        int xp = Session.Progression.Xp, level = Session.Progression.Level;
        var fallen = MakeBoss(); // Kat1 loaded again in the same run
        typeof(Boss).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(fallen, null);
        Assert.AreEqual(BossState.Dead, fallen.State);
        for (int i = 0; i < 60; i++) fallen.Tick(Dt);
        Assert.AreEqual(0, GoldOnFloor);
        Assert.AreEqual(sword, Pickups.Single().Instance);
        Assert.AreEqual((level, xp), (Session.Progression.Level, Session.Progression.Xp));
    }

    // ---- review focus 1: no item lost or doubled on the way from a kill to the bag ----

    [Test]
    public void EveryDroppedItemIsInTheBagOrOnTheFloor()
    {
        Pickup.Dice = new Random(11);
        Pickup.EquipmentDice = new Random(42);
        for (int i = 0; i < Tuning.InventorySlots - 1; i++) Assert.IsTrue(Session.Inventory.TryAdd(ItemId.SteelSword)); // one free slot
        var slime = MakeEnemy(Enemy.Species.Slime);
        var wolf = MakeEnemy(Enemy.Species.Wolf);
        var dropped = new Dictionary<ItemId, int> { [ItemId.SlimeJelly] = 0, [ItemId.WolfPelt] = 0 };
        int goldDropped = 0;
        var seen = new HashSet<Pickup>();
        for (int round = 0; round < 30; round++)
        {
            foreach (var enemy in new[] { slime, wolf })
            {
                if (!enemy.Alive) enemy.Respawn();
                Kill(enemy);
            }
            foreach (var p in Pickups)
            {
                if (!seen.Add(p)) continue;
                if (p.Item is ItemId item) dropped[item] = dropped.TryGetValue(item, out int n) ? n + 1 : 1;
                else goldDropped += p.Gold;
            }
            foreach (var p in Pickups) // the hero walks over every drop
            {
                Tick(p, Tuning.PickupHopTime + Dt);
                if (p == null) continue;
                PlaceHero(p.transform.position);
                p.Tick(Dt);
            }
            PlaceHero(Far);
        }
        Assert.Greater(dropped[ItemId.SlimeJelly], 0);
        Assert.Greater(dropped[ItemId.WolfPelt], 0);
        Assert.AreEqual(goldDropped, Session.Gold, "every coin picked up");
        foreach (var kv in dropped)
            Assert.AreEqual(kv.Value, Session.Inventory.Count(kv.Key) + ItemsOnFloor.Count(i => i == kv.Key), kv.Key.ToString());
        Assert.AreEqual(Tuning.InventorySlots - 1, Session.Inventory.Count(ItemId.SteelSword));
    }

    // ---- v1.6 Task 6: the master recipe ----

    [Test]
    public void FloorOneEliteCanTeachTheMasterRecipe()
    {
        Session.Crafts.Learn(Profession.Smithing); // the recipe is for a smith
        var hud = MakeHud();
        Pickup.EquipmentDice = new FixedDice(0.5); // over 0.08: no recipe
        Pickup.Reward(new Drop(0, 0, null), Home, hero, Foe.Rootbreaker);
        Assert.IsFalse(Session.Crafts.Taught.Contains(RecipeId.GroveFang));
        Pickup.EquipmentDice = new FixedDice(0);
        Pickup.Reward(new Drop(0, 0, null), Home, hero, Foe.Glasshorn);
        Assert.IsFalse(Session.Crafts.Taught.Contains(RecipeId.GroveFang), "a floor-2 elite never teaches it");
        Assert.AreNotEqual("Usta tarifi: Koru Dişi", hud.RewardText);

        Pickup.Reward(new Drop(0, 0, null), Home, hero, Foe.Rootbreaker);
        Assert.IsTrue(Session.Crafts.Taught.Contains(RecipeId.GroveFang), "learnt on the spot");
        Assert.AreEqual("Usta tarifi: Koru Dişi", hud.RewardText);
        Assert.IsFalse(Pickups.Any(p => p.Item == ItemId.GroveFang), "a recipe, not an item on the floor");
    }

    [Test]
    public void EliteTeachesEveryHeldProfessionsRecipe()
    {
        Session.Crafts.Learn(Profession.Smithing);
        Session.Crafts.Learn(Profession.Tailoring);
        var hud = MakeHud();
        Pickup.EquipmentDice = new FixedDice(0);
        Pickup.Reward(new Drop(0, 0, null), Home, hero, Foe.Rootbreaker);
        CollectionAssert.AreEquivalent(new[] { RecipeId.GroveFang, RecipeId.GroveGrip }, Session.Crafts.Taught);
        Assert.AreEqual("Usta tarifi: Koru Pençesi", hud.RewardText, "the last one taught shows");
    }

    [Test]
    public void RecipeDrawIsLast()
    {
        Session.Crafts.Learn(Profession.Smithing); // one profession: one die
        const int seed = 42;
        var reference = new Random(seed);
        var gear = Loot.RollEquipment(Foe.Rootbreaker, reference);
        var material = Loot.RollRareMaterial(Foe.Rootbreaker, reference);
        reference.NextDouble(); // the recipe
        Pickup.EquipmentDice = new Random(seed);
        Pickup.Reward(new Drop(0, 0, null), Home, hero, Foe.Rootbreaker);
        CollectionAssert.AreEquivalent(new[] { gear?.Id, material }.Where(id => id != null), ItemsOnFloor, "the earlier draws are the same");
        if (gear is ItemInstance rolled) Assert.IsTrue(Pickups.Any(p => p.Instance.Equals(rolled)), "the gear rolls the same");
        Assert.AreEqual(reference.NextDouble(), Pickup.EquipmentDice.NextDouble(), "one more draw, the last");
    }
}
