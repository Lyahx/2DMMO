using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

// v1.7.1 Task 4: the mini boss body. EditMode, built by hand like EnemyTests; MiniBoss.Tick drives its Enemy, 60 frames a second.
// The mini boss stands on its rolled spot on the Kat1 grid; a NavMesh floor is baked round it there.
public class MiniBossTests
{
    const float Dt = 1f / 60f;

    readonly List<GameObject> made = new();
    GameObject hero;
    HeroCombat combat;
    float now;

    [SetUp]
    public void SetUp()
    {
        Session.Reset();
        now = 100f;
        MiniBoss.Clock = () => now;
        MiniBoss.Dice = new System.Random(7);
        hero = new GameObject("MiniBossTestHero") { layer = HeroCombat.HeroLayer };
        made.Add(hero);
        hero.AddComponent<HeroMover>().GetComponent<CharacterController>().radius = 0.25f;
        hero.AddComponent<HeroAnimator>();
        hero.AddComponent<SpriteFlash>();
        combat = hero.AddComponent<HeroCombat>();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var go in made) if (go != null) Object.DestroyImmediate(go);
        made.Clear();
        foreach (var o in Object.FindObjectsByType<Pickup>()) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<Projectile>()) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<HitStop>()) Object.DestroyImmediate(o.gameObject);
        Time.timeScale = 1f;
        MiniBoss.Clock = () => Session.PlayTime;
        MiniBoss.Dice = new System.Random();
        Session.Reset();
    }

    static Vector3 SpotPosition(MiniBossDesign design, int spot)
    {
        var layout = MapLayout.ForScene(design.Floor);
        var (row, column) = design.Spots[spot];
        return new Vector3(layout.WorldX(column), 0f, layout.WorldZ(row));
    }

    GameObject Body(string name, Transform parent, out Enemy enemy, Enemy.Species species)
    {
        var go = new GameObject(name) { layer = HeroCombat.EnemyLayer };
        go.transform.SetParent(parent, false);
        var cc = go.AddComponent<CharacterController>();
        cc.radius = 0.45f;
        cc.height = 0.9f;
        cc.center = new Vector3(0f, 0.45f + cc.skinWidth, 0f);
        var body = new GameObject("Body") { layer = HeroCombat.EnemyLayer };
        body.transform.SetParent(go.transform, false);
        var renderer = body.AddComponent<SpriteRenderer>();
        go.AddComponent<SpriteFlash>();
        go.AddComponent<EliteAttack>();
        enemy = go.AddComponent<Enemy>();
        var so = new SerializedObject(enemy);
        so.FindProperty("body").objectReferenceValue = renderer;
        so.FindProperty("species").intValue = (int)species;
        so.FindProperty("eliteAttack").objectReferenceValue = go.GetComponent<EliteAttack>();
        so.ApplyModifiedPropertiesWithoutUndo();
        enemy.hero = combat;
        return go;
    }

    // The mini boss on its spawn (manual), its roll stored first so Start takes it; a 40x40 NavMesh floor round its spot.
    MiniBoss Make(Foe id, int spot, params MiniBossAffix[] affixes)
    {
        var design = MiniBossRoster.Find(id);
        Session.Store(design.Index, new MiniBossRoll(spot, affixes));
        var spawnGo = new GameObject("TestMiniBossSpawn");
        made.Add(spawnGo);
        var spawn = spawnGo.AddComponent<EnemySpawn>();
        spawn.manual = true;
        var go = Body("TestMiniBoss", spawnGo.transform, out var enemy, (Enemy.Species)id);
        spawn.enemy = enemy;
        var boss = go.AddComponent<MiniBoss>();
        boss.id = id;
        boss.minions = new Enemy[0];
        Floor(SpotPosition(design, spot));
        typeof(MiniBoss).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(boss, null);
        Physics.SyncTransforms();
        return boss;
    }

    void Floor(Vector3 at)
    {
        var root = new GameObject("MiniBossTestFloor");
        made.Add(root);
        root.transform.position = at;
        var box = new GameObject("Box").AddComponent<BoxCollider>();
        box.transform.SetParent(root.transform, false);
        box.transform.localPosition = new Vector3(0f, -0.1f, 0f);
        box.size = new Vector3(40f, 0.2f, 40f);
        DioramaSceneBuilder.BakeNavMesh(root, CollectObjects.Children);
    }

    Enemy[] Pool(Foe summons, int count)
    {
        var pool = new Enemy[count];
        for (int i = 0; i < count; i++)
        {
            var spawnGo = new GameObject("TestMinionSpawn");
            made.Add(spawnGo);
            var spawn = spawnGo.AddComponent<EnemySpawn>();
            spawn.manual = true;
            var go = Body("TestMinion", spawnGo.transform, out var minion, (Enemy.Species)summons);
            spawn.enemy = minion;
            go.SetActive(false); // the scene keeps the pool hidden until a call-up
            pool[i] = minion;
        }
        return pool;
    }

    void PlaceHero(Vector3 at)
    {
        var cc = hero.GetComponent<CharacterController>();
        cc.enabled = false;
        hero.transform.position = at;
        cc.enabled = true;
        Physics.SyncTransforms();
    }

    static Vector3 Position(MiniBoss boss) => boss.transform.position;
    static Enemy Body(MiniBoss boss) => boss.GetComponent<Enemy>();
    static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

    // Ticks with the hero kept alive and hittable; returns the pattern loaded each time a windup (or draw) starts.
    List<ElitePattern> Fight(MiniBoss boss, float seconds, System.Func<bool> until = null)
    {
        var windups = new List<ElitePattern>();
        var enemy = Body(boss);
        var last = enemy.State;
        for (float t = 0f; t < seconds && (until == null || !until()); t += Dt)
        {
            combat.Health.Refill();
            combat.Health.Tick(1f);
            boss.Tick(Dt);
            if (enemy.State != last && enemy.State is EnemyState.Windup or EnemyState.Draw) windups.Add(enemy.Profile.Pattern);
            last = enemy.State;
        }
        return windups;
    }

    static void Hit(MiniBoss boss, int damage) => Body(boss).TakeHit(new HitInfo { damage = damage, from = Position(boss) + Vector3.back });

    [Test]
    public void CyclesItsMovesInOrder()
    {
        var boss = Make(Foe.RedBear, 0);
        PlaceHero(Position(boss) + Vector3.forward * 2f);
        var windups = Fight(boss, 10f);
        Assert.That(windups.Count, Is.GreaterThanOrEqualTo(3));
        Assert.That(windups.Take(3), Is.EqualTo(new[] { ElitePattern.Cleave, ElitePattern.Pounce, ElitePattern.Cleave }));
    }

    [Test]
    public void EnragesOnceAtHalfHealth()
    {
        var boss = Make(Foe.RedBear, 0);
        var enemy = Body(boss);
        float baseSpeed = boss.Design.Moves[0].Profile.ChaseSpeed;
        Assert.AreEqual(baseSpeed, enemy.Profile.ChaseSpeed, 1e-4f);
        Hit(boss, enemy.Health.Max / 2 - 1);
        Assert.IsFalse(boss.Enraged, "just over half");
        Hit(boss, 1);
        Assert.IsTrue(boss.Enraged, "at half");
        Assert.AreEqual(baseSpeed * 1.25f, enemy.Profile.ChaseSpeed, 1e-4f);
        Assert.AreEqual(baseSpeed, boss.Design.Moves[0].Profile.ChaseSpeed, 1e-4f, "the design's profile is never edited");

        enemy.Health.Refill(); // regenerated or walked home
        Hit(boss, enemy.Health.Max / 2 + 10);
        Assert.IsTrue(boss.Enraged);
        Assert.AreEqual(baseSpeed * 1.25f, enemy.Profile.ChaseSpeed, 1e-4f, "once");
        PlaceHero(Position(boss) + Vector3.forward * 2f);
        Fight(boss, 3f);
        Assert.AreEqual(baseSpeed * 1.25f, enemy.Profile.ChaseSpeed, 1e-4f, "the next move is enraged once too");
    }

    [Test]
    public void EnragedChainSkipsRecover()
    {
        var boss = Make(Foe.RotTusk, 0);
        var enemy = Body(boss);
        Hit(boss, enemy.Health.Max / 2);
        Assert.IsTrue(boss.Enraged);
        PlaceHero(Position(boss) + Vector3.forward * 3f);
        Fight(boss, 5f, () => enemy.State == EnemyState.Charge || enemy.State == EnemyState.Recover);
        Assert.AreEqual(ElitePattern.Rush, enemy.Profile.Pattern);
        var states = new List<EnemyState>();
        Fight(boss, 3f, () =>
        {
            states.Add(enemy.State);
            return enemy.State is EnemyState.Windup;
        });
        Assert.That(states, Has.No.Member(EnemyState.Recover), "the rush runs straight into the stomp");
        Assert.AreEqual(EnemyState.Windup, enemy.State);
        Assert.AreEqual(ElitePattern.Stomp, enemy.Profile.Pattern);
    }

    [Test]
    public void SummonNeverExceedsThreeAndMinionsDropNothing()
    {
        var boss = Make(Foe.GreyMane, 0);
        var pool = Pool(Foe.Wolf, 3);
        boss.minions = pool;
        int Alive() => pool.Count(m => m.gameObject.activeInHierarchy && m.Alive);
        PlaceHero(Position(boss) + Vector3.forward * 2f);

        var seen = Fight(boss, 30f, () => Alive() == 3);
        Assert.AreEqual(3, Alive(), "the first call-up raises the whole pool");
        Assert.That(seen.Last(), Is.EqualTo(ElitePattern.Summon));
        foreach (var m in pool) Assert.That(Flat(m.transform.position, Position(boss)), Is.InRange(1f, 2f), "beside the mini boss");

        var whileFull = Fight(boss, 14f);
        Assert.That(whileFull.Count, Is.GreaterThanOrEqualTo(3));
        Assert.That(whileFull, Has.No.Member(ElitePattern.Summon), "a full pool skips the call-up");
        Assert.AreEqual(3, Alive());

        int xp = Session.Progression.Xp, level = Session.Progression.Level, gold = Session.Gold;
        Assert.Greater(pool[0].TakeHit(new HitInfo { damage = 999, from = pool[0].transform.position + Vector3.back }), 0);
        Assert.AreEqual(xp, Session.Progression.Xp);
        Assert.AreEqual(level, Session.Progression.Level);
        Assert.AreEqual(gold, Session.Gold);
        Assert.IsEmpty(Object.FindObjectsByType<Pickup>(), "no gold, no item");

        var again = Fight(boss, 30f, () => Alive() == 3);
        Assert.AreEqual(3, Alive(), "the second call-up fills the one free place");
        Assert.That(again, Has.Member(ElitePattern.Summon));
    }

    [Test]
    public void ArmoredThenShieldOrder()
    {
        var boss = Make(Foe.RedBear, 0, MiniBossAffix.Armored, MiniBossAffix.Shielded);
        var enemy = Body(boss);
        PlaceHero(Position(boss) + Vector3.forward * 6f);
        Fight(boss, Dt * 2);
        Assert.AreEqual(enemy.Health.Max * 15 / 100, boss.Shield, "a shield of 15% at the fight's start");
        float shield = boss.Shield;
        int max = enemy.Health.Max;

        Assert.AreEqual(0, enemy.TakeHit(new HitInfo { damage = 0, from = Position(boss) }), "nothing stays nothing");
        Assert.AreEqual(shield, boss.Shield);
        Hit(boss, 10);
        Assert.AreEqual(shield - 7, boss.Shield, "armor first: 10 -> 7, all on the shield");
        Assert.AreEqual(max, enemy.Health.Current);

        Hit(boss, 200); // 140 after armor: 74 on the shield, 66 on health
        Assert.AreEqual(0f, boss.Shield);
        Assert.AreEqual(max - (140 - (int)(shield - 7)), enemy.Health.Current);
        int before = enemy.Health.Current;
        Hit(boss, 1);
        Assert.AreEqual(before - 1, enemy.Health.Current, "at least 1");
    }

    [Test]
    public void ASoakedHitStillLandsButNeitherHurtsNorStaggers()
    {
        var boss = Make(Foe.RedBear, 0, MiniBossAffix.Shielded);
        var enemy = Body(boss);
        PlaceHero(Position(boss) + Vector3.forward * 6f);
        Fight(boss, Dt * 2);
        Assert.AreEqual(EnemyState.Chase, enemy.State);
        float shield = boss.Shield;
        int dealt = enemy.TakeHit(new HitInfo { damage = 10, from = Position(boss) + Vector3.back, knockback = 2f });
        Assert.AreEqual(10, dealt, "the hero's hit lands (spark, number, mastery): the shield took it");
        Assert.AreEqual(shield - 10, boss.Shield);
        Assert.AreEqual(enemy.Health.Max, enemy.Health.Current);
        Assert.AreEqual(EnemyState.Chase, enemy.State, "no stagger");
        var at = Position(boss);
        boss.Tick(Dt);
        Assert.Less(Flat(Position(boss), at), .2f, "no knockback");
    }

    [Test]
    public void RegeneratesAfterFourQuietSeconds()
    {
        var boss = Make(Foe.RedBear, 0, MiniBossAffix.Regenerating);
        var enemy = Body(boss);
        enemy.hero = null; // nobody to chase: it stands, so only regeneration heals
        Hit(boss, 100);
        int hurt = enemy.Health.Current;
        for (float t = 0f; t < 3.9f; t += Dt) boss.Tick(Dt);
        Assert.AreEqual(hurt, enemy.Health.Current, "not before 4 quiet seconds");
        for (float t = 0f; t < 1.1f; t += Dt) boss.Tick(Dt);
        float perSecond = enemy.Health.Max * .04f;
        Assert.That(enemy.Health.Current - hurt, Is.InRange((int)(perSecond * .8f), (int)(perSecond * 1.2f) + 1), "4% a second");

        Hit(boss, 50);
        hurt = enemy.Health.Current;
        for (float t = 0f; t < 3f; t += Dt) boss.Tick(Dt);
        Assert.AreEqual(hurt, enemy.Health.Current, "a hit starts the quiet over");
    }

    [Test]
    public void PoisonTrailHurtsWhileStanding()
    {
        var boss = Make(Foe.RedBear, 0, MiniBossAffix.PoisonTrail);
        var enemy = Body(boss);
        var start = Position(boss);
        PlaceHero(start + Vector3.forward * 8f);
        for (float t = 0f; t < .3f; t += Dt) boss.Tick(Dt); // chasing: a patch where it started
        Assert.Greater(Flat(Position(boss), start), .5f, "it walked off the first patch");
        enemy.TakeHit(new HitInfo { damage = 1, from = Position(boss), stunSeconds = 10f }); // it stands; the patches stay
        int poison = Stats.IncomingDamage((enemy.Profile.Damage + 3) / 4, Session.Progression, Session.Inventory);

        PlaceHero(start);
        int hp = combat.Health.Current;
        boss.Tick(Dt);
        Assert.AreEqual(hp - poison, combat.Health.Current, "Damage x 0.25, rounded up");
        combat.Health.Tick(1f);
        for (float t = 0f; t < .3f; t += Dt) boss.Tick(Dt);
        Assert.AreEqual(hp - poison, combat.Health.Current, "every 0.5 s, not every frame");
        for (float t = 0f; t < .25f; t += Dt) boss.Tick(Dt);
        Assert.AreEqual(hp - 2 * poison, combat.Health.Current);

        combat.Health.Tick(1f);
        PlaceHero(start + Vector3.left * 3f);
        for (float t = 0f; t < 1f; t += Dt) boss.Tick(Dt);
        Assert.AreEqual(hp - 2 * poison, combat.Health.Current, "outside: nothing");

        for (float t = 0f; t < 2f; t += Dt) boss.Tick(Dt); // the patch is over 3 s old
        PlaceHero(start);
        for (float t = 0f; t < 1f; t += Dt) boss.Tick(Dt);
        Assert.AreEqual(hp - 2 * poison, combat.Health.Current, "a patch lasts 3 s");
    }

    [TestCase(2f, true)]
    [TestCase(3.5f, false)]
    public void DeathBurstHitsInsideRingOnly(float distance, bool hits)
    {
        var boss = Make(Foe.RedBear, 0, MiniBossAffix.DeathBurst);
        var at = Position(boss);
        PlaceHero(at + Vector3.forward * distance);
        Hit(boss, 999);
        int hp = combat.Health.Current;
        for (float t = 0f; t < .95f; t += Dt) boss.Tick(Dt);
        Assert.AreEqual(hp, combat.Health.Current, "a second of warning");
        for (float t = 0f; t < .1f; t += Dt) boss.Tick(Dt);
        int burst = Stats.IncomingDamage((boss.Design.Moves[0].Profile.Damage * 3 + 1) / 2, Session.Progression, Session.Inventory);
        Assert.AreEqual(hits ? hp - burst : hp, combat.Health.Current);
    }

    [Test]
    public void AgileLeapsBesideTheHero()
    {
        var boss = Make(Foe.RedBear, 0, MiniBossAffix.Agile);
        PlaceHero(Position(boss) + Vector3.forward * 6f);
        for (float t = 0f; t < .35f; t += Dt) boss.Tick(Dt);
        Assert.That(Flat(Position(boss), hero.transform.position), Is.InRange(1.2f, 1.8f), "1.5 beside the hero in 0.3 s");
    }

    [Test]
    public void DeadMiniBossStaysHiddenUntilTimerThenMoves()
    {
        var boss = Make(Foe.Huntmaster, 0, MiniBossAffix.Swift);
        var design = boss.Design;
        var enemy = Body(boss);
        Hit(boss, 999);
        for (float t = 0f; t < 1f; t += Dt) boss.Tick(Dt);
        Assert.IsFalse(boss.gameObject.activeSelf, "melted away");
        Assert.AreEqual(700f, Session.MiniBossRespawnAt(design.Index));
        var next = Session.StoredRoll(design.Index).Value;

        now = 699f;
        boss.Tick(Dt);
        Assert.IsFalse(boss.gameObject.activeSelf, "599 s later still gone");
        now = 700f;
        boss.Tick(Dt);
        Assert.IsTrue(boss.gameObject.activeSelf);
        Assert.IsTrue(enemy.Alive);
        Assert.AreEqual(enemy.Health.Max, enemy.Health.Current);
        var home = boss.transform.parent.position;
        Assert.AreEqual(SpotPosition(design, next.Spot).x, home.x, 1e-4f);
        Assert.AreEqual(SpotPosition(design, next.Spot).z, home.z, 1e-4f);
        Assert.That(boss.Affixes, Is.EqualTo(next.Affixes));

        // a floor loaded while it waits keeps it hidden
        Hit(boss, 999);
        now = 800f;
        Assert.AreEqual(1300f, Session.MiniBossRespawnAt(design.Index));
        var reloaded = Make(Foe.Huntmaster, 1, MiniBossAffix.Swift);
        Assert.IsFalse(reloaded.gameObject.activeSelf);
    }

    [Test]
    public void KillGivesTwoMaterialsAndOneGear()
    {
        var boss = Make(Foe.BogWitch, 0, MiniBossAffix.Armored);
        int xp = Session.Progression.Xp;
        Hit(boss, 999);
        var pickups = Object.FindObjectsByType<Pickup>();
        var materials = pickups.Where(p => p.Item is ItemId id && boss.Design.RareMaterials.Contains(id)).ToArray();
        Assert.AreEqual(2, materials.Length);
        Assert.AreNotEqual(materials[0].Item, materials[1].Item);
        Assert.AreEqual(1, pickups.Count(p => p.Item is ItemId id && Items.Get(id).Kind != ItemKind.Loot), "one piece of gear");
        Assert.AreEqual(1, pickups.Count(p => p.Item == null && p.Gold >= boss.Design.Gold), "the gold");
        Assert.IsTrue(Session.Progression.Level > 1 || Session.Progression.Xp > xp, "the XP");
    }
}
