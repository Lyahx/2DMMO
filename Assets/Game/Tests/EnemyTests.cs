using System.Collections.Generic;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

// Enemy bodies, spawns and the hero's respawn. EditMode: Tick is called by hand, 60 frames a second.
public class EnemyTests
{
    const float Dt = 1f / 60f;
    static readonly Vector3 Home = new Vector3(600f, 0f, 600f); // away from anything an open scene has at the origin

    readonly List<GameObject> made = new List<GameObject>();
    GameObject hero, floor;
    HeroCombat combat;

    static void Call(Object component, string message) =>
        component.GetType().GetMethod(message, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, null);

    [SetUp]
    public void MakeHero()
    {
        hero = new GameObject("EnemyTestHero") { layer = HeroCombat.HeroLayer };
        made.Add(hero);
        hero.AddComponent<HeroMover>().GetComponent<CharacterController>().radius = 0.25f;
        hero.AddComponent<HeroAnimator>();
        hero.AddComponent<SpriteFlash>();
        combat = hero.AddComponent<HeroCombat>();
        PlaceHero(Home + new Vector3(0f, 0f, 30f)); // out of notice range
        floor = Floor(40f, 40f); // enemies chase along the NavMesh
    }

    // A box floor at Home (top at Home.y), walls standing on it, and the NavMesh baked the way the Diorama bakes it.
    GameObject Floor(float sizeX, float sizeZ, params (Vector3 at, Vector3 size)[] walls)
    {
        var root = new GameObject("TestFloor");
        made.Add(root);
        root.transform.position = Home;
        void Box(Vector3 centre, Vector3 size)
        {
            var box = new GameObject("Box").AddComponent<BoxCollider>();
            box.transform.SetParent(root.transform, false);
            box.transform.localPosition = centre;
            box.size = size;
        }
        Box(new Vector3(0f, -0.1f, 0f), new Vector3(sizeX, 0.2f, sizeZ));
        foreach (var (at, size) in walls) Box(at + Vector3.up * size.y / 2f, size);
        DioramaSceneBuilder.BakeNavMesh(root, CollectObjects.Children);
        return root;
    }

    [TearDown]
    public void Clean()
    {
        foreach (var go in made) if (go != null) Object.DestroyImmediate(go);
        made.Clear();
        foreach (var o in Object.FindObjectsByType<HitStop>()) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<Projectile>()) Object.DestroyImmediate(o.gameObject);
        Time.timeScale = 1f;
        foreach (var o in Object.FindObjectsByType<Pickup>()) Object.DestroyImmediate(o.gameObject); // kills drop loot and XP (Stage 4b)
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

    Enemy MakeSlime(Vector3 at, string group = "A")
    {
        var spawnGo = new GameObject("TestSpawn");
        made.Add(spawnGo);
        spawnGo.transform.position = at;
        var spawn = spawnGo.AddComponent<EnemySpawn>();
        spawn.group = group;

        var go = new GameObject("TestSlime") { layer = HeroCombat.EnemyLayer };
        go.transform.SetParent(spawnGo.transform, false);
        var cc = go.AddComponent<CharacterController>();
        cc.radius = 0.35f;
        cc.height = 0.7f;
        cc.center = new Vector3(0f, 0.35f + cc.skinWidth, 0f);
        var body = new GameObject("Body") { layer = HeroCombat.EnemyLayer };
        body.transform.SetParent(go.transform, false);
        var renderer = body.AddComponent<SpriteRenderer>();
        go.AddComponent<SpriteFlash>();
        var enemy = go.AddComponent<Enemy>();
        var so = new SerializedObject(enemy);
        so.FindProperty("body").objectReferenceValue = renderer;
        so.ApplyModifiedPropertiesWithoutUndo();
        enemy.hero = combat;
        spawn.enemy = enemy;
        Physics.SyncTransforms();
        return enemy;
    }

    Enemy MakeBoar(Vector3 at)
    {
        var boar = MakeSlime(at, "");
        boar.GetComponent<CharacterController>().radius = 0.45f;
        var so = new SerializedObject(boar);
        so.FindProperty("species").enumValueIndex = (int)Enemy.Species.Boar;
        so.ApplyModifiedPropertiesWithoutUndo();
        return boar;
    }

    // As the scene builds it: the wolf's body, the whole enemy scaled up, the sprite darkened.
    Enemy MakeAlphaWolf(Vector3 at)
    {
        var alpha = MakeSlime(at, "");
        alpha.GetComponent<CharacterController>().radius = 0.45f;
        alpha.transform.localScale = Vector3.one * 1.5f;
        alpha.Body.color = new Color(0.5f, 0.5f, 0.55f);
        var so = new SerializedObject(alpha);
        so.FindProperty("species").enumValueIndex = (int)Enemy.Species.AlphaWolf;
        so.ApplyModifiedPropertiesWithoutUndo();
        Physics.SyncTransforms();
        return alpha;
    }

    Enemy MakeArcher(Vector3 at)
    {
        var archer = MakeSlime(at, "");
        var so = new SerializedObject(archer);
        so.FindProperty("species").enumValueIndex = (int)Enemy.Species.Archer;
        so.ApplyModifiedPropertiesWithoutUndo();
        return archer;
    }

    static Projectile Arrow(Vector3 from, Vector3 direction) =>
        Projectile.Spawn(null, null, from, direction, Tuning.ArrowSpeed, Tuning.ArrowRange, new HitInfo { damage = Tuning.ArcherDamage, from = from });

    static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

    static void RunUntil(Enemy enemy, EnemyState state, float maxSeconds = 5f)
    {
        for (float t = 0f; t < maxSeconds && enemy.State != state; t += Dt) enemy.Tick(Dt);
        Assert.AreEqual(state, enemy.State);
    }

    // A boar winds up only on a clear line, and the charge locks onto where the hero stood when it starts: the hero waits
    // in the open at `lure` until the pawing starts, then stands behind the wall, so the charge runs into it.
    void LureIntoTheWall(Enemy boar, Vector3 lure)
    {
        PlaceHero(lure);
        RunUntil(boar, EnemyState.Windup);
        PlaceHero(Home + new Vector3(0f, 0f, 4.5f)); // behind the wall
    }

    // ---- notice, windup, lunge ----

    [Test]
    public void NoticesChasesThenLungesAfterTheWindupAndHitsOnce()
    {
        var slime = MakeSlime(Home);
        PlaceHero(Home + new Vector3(0f, 0f, 3f));
        slime.Tick(Dt);
        Assert.AreEqual(EnemyState.Chase, slime.State);
        RunUntil(slime, EnemyState.Windup);
        Assert.Greater(slime.transform.position.z, Home.z + 0.5f, "chased towards the hero");

        float windup = 0f;
        for (; windup < 2f && slime.State == EnemyState.Windup; windup += Dt) slime.Tick(Dt);
        Assert.AreEqual(EnemyState.Lunge, slime.State);
        Assert.AreEqual(Tuning.SlimeWindup, windup, 2 * Dt, "the slime crouches 0.5 s, then leaps");

        // keep the hero hittable every frame: a second landing of the same lunge would show
        while (slime.State == EnemyState.Lunge)
        {
            combat.Health.Tick(1f);
            slime.Tick(Dt);
        }
        Assert.AreEqual(EnemyState.Recover, slime.State);
        Assert.AreEqual(Tuning.HeroMaxHp - Tuning.SlimeDamage, combat.Health.Current, "one lunge, one hit");
    }

    [Test]
    public void AlphaWolfIsTheWolfWithMoreHealthAndABiteThatReachesPastItsBiggerBody()
    {
        var alpha = MakeAlphaWolf(Home);
        Assert.AreSame(EnemyProfile.AlphaWolf, alpha.Profile);
        Assert.AreEqual(150, alpha.Health.Max);
        Assert.Greater(EnemyProfile.AlphaWolf.AttackRange, EnemyProfile.Wolf.AttackRange, "the reach grows with the body");
        PlaceHero(Home + new Vector3(0f, 0f, 3f));
        alpha.Tick(Dt);
        RunUntil(alpha, EnemyState.Lunge);
        while (alpha.State == EnemyState.Lunge)
        {
            combat.Health.Tick(1f);
            alpha.Tick(Dt);
        }
        Assert.AreEqual(Tuning.HeroMaxHp - 16, combat.Health.Current, "the 1.5x body stops the lunge farther out: it must still land");
    }

    [Test]
    public void AlphaWolfStaysDarkAfterAHitFlashAndBlink()
    {
        var alpha = MakeAlphaWolf(Home);
        var dark = alpha.Body.color;
        var flash = alpha.GetComponent<SpriteFlash>();
        flash.Flash(Color.white, 0.1f);
        flash.Blink(0.3f);
        flash.Tick(0.15f);
        flash.Tick(0.3f);
        Assert.AreEqual(dark, alpha.Body.color);
        alpha.TakeHit(new HitInfo { damage = 1000, from = Home });
        for (int i = 0; i < 120; i++) alpha.Tick(Dt);
        alpha.Respawn();
        Assert.AreEqual(dark, alpha.Body.color, "respawn keeps the tint");
        Assert.AreEqual(Vector3.one * 1.5f, alpha.transform.localScale, "and the size");
    }

    [Test]
    public void ARollDodgesTheLunge()
    {
        var slime = MakeSlime(Home);
        PlaceHero(Home + new Vector3(0f, 0f, 1.2f));
        RunUntil(slime, EnemyState.Lunge);
        combat.Dodge();
        Assert.AreEqual(HeroCombat.CombatState.Dodge, combat.State);
        for (float t = 0f; t < 0.3f; t += Dt) slime.Tick(Dt); // within the roll
        Assert.AreEqual(Tuning.HeroMaxHp, combat.Health.Current);
    }

    [Test]
    public void AHitCutsTheLungeAndKnocksTheSlimeBack()
    {
        var slime = MakeSlime(Home);
        PlaceHero(Home + new Vector3(0f, 0f, 1.2f));
        RunUntil(slime, EnemyState.Lunge);
        var before = slime.transform.position;
        int dealt = slime.TakeHit(new HitInfo { damage = 10, from = hero.transform.position, knockback = 0.5f });
        Assert.AreEqual(10, dealt);
        Assert.AreEqual(EnemyState.Hurt, slime.State);
        Assert.AreEqual(20, slime.Health.Current);
        for (float t = 0f; t < Tuning.EnemyKnockbackTime + 0.05f; t += Dt) slime.Tick(Dt);
        Assert.AreEqual(before.z - 0.5f, slime.transform.position.z, 0.05f, "pushed 0.5 units away from the hero");
        for (float t = 0f; t < 0.3f; t += Dt) slime.Tick(Dt);
        Assert.AreEqual(Tuning.HeroMaxHp, combat.Health.Current, "the cut lunge never landed");
    }

    [Test]
    public void ALaunchFliesItsDistanceInAnArc()
    {
        var slime = MakeSlime(Home);
        slime.TakeHit(new HitInfo { damage = 1, from = Home + Vector3.back, launch = 3f });
        var body = slime.Body.transform;
        for (float t = 0f; t < Tuning.LaunchTime / 2f - Dt / 2f; t += Dt) slime.Tick(Dt);
        Assert.AreEqual(Tuning.LaunchHeight, body.localPosition.y, 0.05f, "peaks half way");
        for (float t = 0f; t < Tuning.LaunchTime / 2f + Dt; t += Dt) slime.Tick(Dt);
        Assert.AreEqual(Home.z + 3f, slime.transform.position.z, 0.05f);
        Assert.AreEqual(0f, body.localPosition.y, 1e-4f, "lands");
    }

    [Test]
    public void NeverRidesUpOnAnotherBody() // Play showed a slime chasing over its mate and staying 1.2 units up
    {
        var slime = MakeSlime(Home);
        var cc = slime.GetComponent<CharacterController>();
        cc.enabled = false;
        slime.transform.position = Home + Vector3.up * 0.7f;
        cc.enabled = true;
        slime.Tick(Dt);
        Assert.AreEqual(Home.y, slime.transform.position.y, 1e-3f);
    }

    // ---- the boar's charge ----

    [Test]
    public void BoarPawsThenChargesEightUnitsAtNinePerSecond()
    {
        var boar = MakeBoar(Home);
        Assert.AreEqual(Tuning.BoarHp, boar.Health.Current);
        PlaceHero(Home + new Vector3(0f, 0f, 5.5f));
        RunUntil(boar, EnemyState.Windup);
        float windup = 0f;
        for (; windup < 2f && boar.State == EnemyState.Windup; windup += Dt) boar.Tick(Dt);
        Assert.AreEqual(EnemyState.Charge, boar.State);
        Assert.AreEqual(Tuning.BoarWindup, windup, 2 * Dt, "paws 0.6 s");

        PlaceHero(Home + new Vector3(10f, 0f, 5.5f)); // stepped aside: the charge keeps its line and hits nothing
        var start = boar.transform.position - boar.Facing * Tuning.BoarChargeSpeed * Dt; // the entering tick already moved
        var before = boar.transform.position;
        boar.Tick(Dt);
        Assert.AreEqual(Tuning.BoarChargeSpeed * Dt, Flat(boar.transform.position, before), 1e-3f, "9 u/s");
        for (float t = 0f; t < 3f && boar.State == EnemyState.Charge; t += Dt) boar.Tick(Dt);
        Assert.AreEqual(EnemyState.Recover, boar.State);
        Assert.AreEqual(Tuning.BoarChargeMax, Flat(boar.transform.position, start), 0.2f, "a charge runs 8 units");
        Assert.AreEqual(start.x, boar.transform.position.x, 0.05f, "straight at where the hero stood");
        Assert.AreEqual(Tuning.HeroMaxHp, combat.Health.Current);
    }

    [Test]
    public void BoarChargingIntoAWallIsStunnedForOneAndAHalfSeconds()
    {
        Object.DestroyImmediate(floor);
        Floor(20f, 20f, (new Vector3(0f, 0f, 3f), new Vector3(8f, 1f, 0.4f)));
        var boar = MakeBoar(Home);
        LureIntoTheWall(boar, Home + new Vector3(0f, 0f, 2.5f));
        RunUntil(boar, EnemyState.Charge);
        RunUntil(boar, EnemyState.Stunned, 1f);
        Assert.Less(boar.transform.position.z, Home.z + 2.8f - 0.4f, "stopped at the wall");
        float stun = 0f;
        for (; stun < 3f && boar.State == EnemyState.Stunned; stun += Dt) boar.Tick(Dt);
        Assert.AreEqual(Tuning.BoarStun, stun, 2 * Dt);
        Assert.AreEqual(EnemyState.Chase, boar.State);
        Assert.AreEqual(Tuning.HeroMaxHp, combat.Health.Current);
    }

    [Test]
    public void BoarChargingIntoTheHeroHitsOnceAndPushesWithoutAStun()
    {
        var boar = MakeBoar(Home);
        PlaceHero(Home + new Vector3(0f, 0f, 5f));
        RunUntil(boar, EnemyState.Charge);
        for (float t = 0f; t < 3f && boar.State == EnemyState.Charge; t += Dt)
        {
            combat.Health.Tick(1f); // keep the hero hittable: a second hit of the same charge would show
            boar.Tick(Dt);
        }
        Assert.AreEqual(EnemyState.Recover, boar.State, "no stun");
        Assert.AreEqual(Tuning.HeroMaxHp - Tuning.BoarDamage, combat.Health.Current);
        Assert.Less(boar.transform.position.z, Home.z + 5f, "the charge ended at the hero");
        var push = (Vector3)typeof(HeroMover).GetField("pushVelocity", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(hero.GetComponent<HeroMover>());
        Assert.Greater(push.z, 0f, "pushed on, away from the boar");
        for (float t = 0f; t < 2f; t += Dt) boar.Tick(Dt);
        Assert.AreEqual(Tuning.HeroMaxHp - Tuning.BoarDamage, combat.Health.Current);
    }

    [Test]
    public void BoarChargesThroughARollingHero()
    {
        var boar = MakeBoar(Home);
        PlaceHero(Home + new Vector3(0f, 0f, 4f));
        RunUntil(boar, EnemyState.Charge);
        while (boar.State == EnemyState.Charge && Flat(boar.transform.position, hero.transform.position) > 1.2f) boar.Tick(Dt);
        combat.Dodge();
        Assert.AreEqual(HeroCombat.CombatState.Dodge, combat.State);
        for (float t = 0f; t < 3f && boar.State == EnemyState.Charge; t += Dt) boar.Tick(Dt);
        Assert.AreEqual(EnemyState.Recover, boar.State);
        Assert.AreEqual(Tuning.HeroMaxHp, combat.Health.Current, "the roll's i-frames");
        Assert.Greater(boar.transform.position.z, hero.transform.position.z + 2f, "ran on through the hero");
    }

    // Play: a boar with a tree between it and the hero pawed, charged, crashed and was stunned, over and over.
    [Test]
    public void BoarWalksAroundAWallBeforeItChargesAndHitsTheHeroNotTheWall()
    {
        Object.DestroyImmediate(floor);
        Floor(20f, 20f, (new Vector3(0f, 0f, 2f), new Vector3(4f, 1f, 0.4f)));
        var boar = MakeBoar(Home);
        PlaceHero(Home + new Vector3(0f, 0f, 4f)); // inside the charge range, straight behind the wall
        boar.Tick(Dt);
        Assert.AreEqual(EnemyState.Chase, boar.State);
        RunUntil(boar, EnemyState.Windup, 10f);
        Assert.Greater(Mathf.Abs(boar.transform.position.x - Home.x), 1.5f, "went round the wall's end first");
        for (float t = 0f; t < 3f && boar.State is EnemyState.Windup or EnemyState.Charge; t += Dt) boar.Tick(Dt);
        Assert.AreEqual(EnemyState.Recover, boar.State, "no stun: nothing solid was in the way");
        Assert.AreEqual(Tuning.HeroMaxHp - Tuning.BoarDamage, combat.Health.Current);
    }

    // ---- the archer and its arrow ----

    [Test]
    public void ArcherBacksOffInsideThreeThenDrawsAtFive()
    {
        var archer = MakeArcher(Home);
        Assert.AreEqual(Tuning.ArcherHp, archer.Health.Current);
        PlaceHero(Home + new Vector3(0f, 0f, 2f));
        RunUntil(archer, EnemyState.Retreat, 0.2f);
        RunUntil(archer, EnemyState.Draw, 5f);
        Assert.That(Flat(archer.transform.position, hero.transform.position), Is.InRange(Tuning.ArcherSafe - 0.05f, Tuning.ArcherRange));
        Assert.Less(archer.transform.position.z, Home.z - 2.5f, "walked away from the hero");
        archer.Tick(Dt);
        Assert.Greater(archer.Facing.z, 0.99f, "turned to the hero to draw");
        Assert.AreEqual(0, Object.FindObjectsByType<Projectile>().Length, "nothing shot yet");
    }

    [Test]
    public void CorneredArcherDrawsInsteadOfBackingOff()
    {
        Object.DestroyImmediate(floor);
        Floor(20f, 20f, (new Vector3(0f, 0f, -0.8f), new Vector3(20f, 1f, 0.4f))); // a wall right behind it
        var archer = MakeArcher(Home);
        PlaceHero(Home + new Vector3(0f, 0f, 2f));
        RunUntil(archer, EnemyState.Draw, 0.2f); // at 2 u only a cornered retreat draws (a free one backs off to 5), same tick
        Assert.Less(Flat(archer.transform.position, Home), 0.05f, "did not grind into the wall");
    }

    [Test]
    public void ArcherShootsOneArrowFromBowHeightThatHitsTheHeroForTen()
    {
        var archer = MakeArcher(Home);
        PlaceHero(Home + new Vector3(6f, 0f, 0f));
        RunUntil(archer, EnemyState.Draw);
        float draw = 0f;
        for (; draw < 2f && archer.State == EnemyState.Draw; draw += Dt) archer.Tick(Dt);
        Assert.AreEqual(EnemyState.Shoot, archer.State);
        Assert.AreEqual(Tuning.ArcherDraw, draw, 2 * Dt, "draws 0.6 s");
        var arrows = Object.FindObjectsByType<Projectile>();
        Assert.AreEqual(1, arrows.Length);
        var arrow = arrows[0];
        Assert.AreEqual(Home.y + 0.6f, arrow.transform.position.y, 1e-3f, "leaves the bow");
        archer.Tick(Dt);
        Assert.AreEqual(EnemyState.Recover, archer.State);
        Assert.AreEqual(1, Object.FindObjectsByType<Projectile>().Length, "one arrow a shot");

        var before = arrow.transform.position;
        arrow.Tick(Dt);
        Assert.AreEqual(Tuning.ArrowSpeed * Dt, Flat(arrow.transform.position, before), 1e-4f, "8 u/s");
        Assert.AreEqual(Home.z, arrow.transform.position.z, 1e-3f, "straight at the hero");
        for (float t = 0f; t < 2f && !arrow.Done; t += Dt) arrow.Tick(Dt);
        Assert.IsTrue(arrow.Done);
        Assert.AreEqual(Tuning.HeroMaxHp - Tuning.ArcherDamage, combat.Health.Current);
        Assert.Less(arrow.transform.position.x, hero.transform.position.x, "stopped at the hero");
    }

    [Test]
    public void ArcherDoesNotShootIntoAWallButWalksOutToSeeTheHero()
    {
        Object.DestroyImmediate(floor);
        Floor(20f, 20f, (new Vector3(0f, 0f, 3f), new Vector3(4f, 1f, 0.4f)));
        var archer = MakeArcher(Home);
        PlaceHero(Home + new Vector3(0f, 0f, 6f)); // in bow range, straight behind the wall
        archer.Tick(Dt);
        Assert.AreEqual(EnemyState.Chase, archer.State);
        RunUntil(archer, EnemyState.Shoot, 10f);
        Assert.Greater(Mathf.Abs(archer.transform.position.x - Home.x), 1.5f, "walked out past the wall's end first");
        var arrow = Object.FindObjectsByType<Projectile>()[0];
        for (float t = 0f; t < 2f && !arrow.Done; t += Dt) arrow.Tick(Dt);
        Assert.AreEqual(Tuning.HeroMaxHp - Tuning.ArcherDamage, combat.Health.Current, "the arrow reached the hero");
    }

    // The hero close behind a fence corner (task 12: Archer_2 went Chase <-> Retreat for ~4 s): backing off without a line
    // only loses the hero again. It walks on round the corner and backs off only once it can see the hero.
    [Test]
    public void ArcherBehindACornerWalksOnInsteadOfBackingOffBlind()
    {
        Object.DestroyImmediate(floor);
        Floor(20f, 20f, (new Vector3(0f, 0f, 1f), new Vector3(4f, 1f, 0.4f)));
        var archer = MakeArcher(Home);
        PlaceHero(Home + new Vector3(0f, 0f, 2.2f)); // closer than 3, straight behind the wall
        int solid = ~((1 << HeroCombat.HeroLayer) | (1 << HeroCombat.EnemyLayer));
        bool Sees()
        {
            var from = archer.transform.position + Vector3.up * 0.6f; // bow height
            var to = hero.transform.position + Vector3.up * 0.6f;
            return !Physics.Raycast(from, to - from, Vector3.Distance(from, to), solid, QueryTriggerInteraction.Ignore);
        }
        var last = archer.State;
        for (float t = 0f; t < 6f && archer.State != EnemyState.Shoot; t += Dt)
        {
            archer.Tick(Dt);
            if (archer.State == EnemyState.Retreat && last != EnemyState.Retreat) Assert.IsTrue(Sees(), $"backed off blind at {t:F2} s");
            last = archer.State;
        }
        Assert.AreEqual(EnemyState.Shoot, archer.State, "found a line and shot");
    }

    // A hit-stop sets timeScale 0, so a charging boar ticks with dt 0 and WallAhead casts a zero step (final review).
    [Test]
    public void FrozenChargeInTheOpenNeitherCrashesNorMoves()
    {
        var boar = MakeBoar(Home);
        PlaceHero(Home + new Vector3(0f, 0f, 6f));
        RunUntil(boar, EnemyState.Charge, 10f);
        using var ear = new SfxEar();
        var at = boar.transform.position;
        for (int i = 0; i < 10; i++) boar.Tick(0f);
        Assert.AreEqual(EnemyState.Charge, boar.State, "no wall here");
        CollectionAssert.DoesNotContain(ear.Heard, SfxId.BoarCrash);
        Assert.AreEqual(at, boar.transform.position);
        boar.Tick(Dt);
        Assert.AreEqual(EnemyState.Charge, boar.State, "runs on when time does");
    }

    [Test]
    public void ArrowFliesThroughEnemiesAndARollingHeroAndBreaksOnAWall()
    {
        Object.DestroyImmediate(floor);
        Floor(20f, 20f, (new Vector3(0f, 0f, 8f), new Vector3(8f, 1f, 0.4f)));
        var slime = MakeSlime(Home + new Vector3(0f, 0f, 1f));
        PlaceHero(Home + new Vector3(0f, 0f, 2.5f));
        combat.Dodge();
        Assert.AreEqual(HeroCombat.CombatState.Dodge, combat.State);
        var arrow = Arrow(Home + Vector3.up * 0.6f, Vector3.forward);
        for (float t = 0f; t < 2f && !arrow.Done; t += Dt) arrow.Tick(Dt);
        Assert.IsTrue(arrow.Done);
        Assert.AreEqual(Tuning.HeroMaxHp, combat.Health.Current, "the roll's i-frames");
        Assert.AreEqual(slime.Profile.MaxHp, slime.Health.Current, "enemies are not in its way");
        Assert.AreEqual(Home.z + 7.8f, arrow.transform.position.z, 0.15f, "broke on the wall");
    }

    [Test]
    public void ArrowThatHitsNothingFallsAfterTwelveUnits()
    {
        var from = Home + Vector3.up * 0.6f;
        var arrow = Arrow(from, Vector3.left);
        for (float t = 0f; t < Tuning.ArrowRange / Tuning.ArrowSpeed - 0.05f; t += Dt) arrow.Tick(Dt);
        Assert.IsFalse(arrow.Done);
        for (float t = 0f; t < 0.1f && !arrow.Done; t += Dt) arrow.Tick(Dt);
        Assert.IsTrue(arrow.Done);
        Assert.AreEqual(Tuning.ArrowRange, Flat(arrow.transform.position, from), 0.01f); // float steps 600 u out drift ~0.003
    }

    // ---- NavMesh pathing, separation ----

    [Test]
    public void WalksAroundAWallToReachTheHero()
    {
        Object.DestroyImmediate(floor);
        Floor(20f, 20f, (new Vector3(0f, 0f, 2f), new Vector3(4f, 1f, 0.4f)));
        var slime = MakeSlime(Home);
        PlaceHero(Home + new Vector3(0f, 0f, 4f)); // straight behind the wall
        RunUntil(slime, EnemyState.Windup, 10f);
        Assert.Less(Flat(slime.transform.position, hero.transform.position), slime.Profile.AttackRange + 0.05f);
    }

    [Test]
    public void GoesHomeWhenNoPathReachesTheHero()
    {
        Object.DestroyImmediate(floor);
        Floor(6f, 12f, (new Vector3(0f, 0f, 2f), new Vector3(8f, 1f, 0.4f))); // the wall cuts the floor in two
        var slime = MakeSlime(Home);
        PlaceHero(Home + new Vector3(0f, 0f, 4f));
        RunUntil(slime, EnemyState.Return, 0.5f);
        Assert.Less(Flat(slime.transform.position, Home), 0.3f, "turned back before walking into the wall");
    }

    [Test]
    public void TwoSlimesOnTopOfEachOtherSpreadApart()
    {
        var a = MakeSlime(Home);
        var b = MakeSlime(Home + new Vector3(0.1f, 0f, 0f));
        for (float t = 0f; t < 1f; t += Dt)
        {
            a.Tick(Dt);
            b.Tick(Dt);
        }
        Assert.AreEqual(EnemyState.Idle, a.State, "hero out of notice range");
        Assert.Greater(Flat(a.transform.position, b.transform.position), 0.7f, "the bodies (radius 0.35) no longer overlap");
    }

    // ---- group, leash ----

    [Test]
    public void GroupMatesWithinFourUnitsJoinTheChase()
    {
        var noticer = MakeSlime(Home);
        var mate = MakeSlime(Home + new Vector3(3f, 0f, 0f));
        var farMate = MakeSlime(Home + new Vector3(4.5f, 0f, 0f));
        var stranger = MakeSlime(Home + new Vector3(1f, 0f, 3.5f), "B");
        PlaceHero(Home + new Vector3(-4f, 0f, 0f)); // only the noticer sees it (5 units)
        noticer.Tick(Dt);
        Assert.AreEqual(EnemyState.Chase, noticer.State);
        Assert.AreEqual(EnemyState.Chase, mate.State);
        Assert.AreEqual(EnemyState.Idle, farMate.State, "same group but 4.5 units away");
        Assert.AreEqual(EnemyState.Idle, stranger.State, "another group");
    }

    [Test]
    public void AWiderAlertRadiusWakesFartherMates() // the elite group
    {
        var noticer = MakeSlime(Home, "Elite");
        var mate = MakeSlime(Home + new Vector3(4f, 0f, 4f), "Elite"); // 5.66 away
        foreach (var e in new[] { noticer, mate }) e.GetComponentInParent<EnemySpawn>().alertRadius = Tuning.EliteAlertRadius;
        PlaceHero(Home + new Vector3(-4f, 0f, 0f));
        noticer.Tick(Dt);
        Assert.AreEqual(EnemyState.Chase, noticer.State);
        Assert.AreEqual(EnemyState.Chase, mate.State);
    }

    [Test]
    public void GivesUpPastTwelveUnitsWalksHomeAndHeals()
    {
        var slime = MakeSlime(Home);
        slime.TakeHit(new HitInfo { damage = 10, from = Home + Vector3.back });
        var cc = slime.GetComponent<CharacterController>();
        cc.enabled = false;
        slime.transform.position = Home + new Vector3(12.5f, 0f, 0f);
        cc.enabled = true;
        PlaceHero(Home + new Vector3(14f, 0f, 0f));
        RunUntil(slime, EnemyState.Return);
        int hp = slime.Health.Current;
        float x = slime.transform.position.x;
        for (float t = 0f; t < 1f; t += Dt) slime.Tick(Dt);
        Assert.AreEqual(hp + 6, slime.Health.Current, 1, "20% of 30 a second");
        Assert.Less(slime.transform.position.x, x - 2f, "walks home at 2.5 u/s");
        RunUntil(slime, EnemyState.Idle, 10f);
        Assert.Less(Flat(slime.transform.position, Home), Tuning.HomeArrive + 0.05f);
        Assert.AreEqual(30, slime.Health.Current);
    }

    // ---- death and respawn ----

    [Test]
    public void DiesMeltsAwayAndComesBackThirtySecondsLater()
    {
        var slime = MakeSlime(Home);
        var spawn = slime.GetComponentInParent<EnemySpawn>();
        Assert.AreEqual(30, slime.TakeHit(new HitInfo { damage = 30, from = Home + Vector3.back }));
        Assert.IsFalse(slime.Alive);
        Assert.AreEqual(EnemyState.Dead, slime.State);
        Assert.IsFalse(slime.GetComponent<CharacterController>().enabled, "no collider while it melts");
        Assert.AreEqual(0, slime.TakeHit(new HitInfo { damage = 10 }), "the dead take no hits");

        for (float t = 0f; t < Tuning.DeathFade - 0.05f; t += Dt) slime.Tick(Dt);
        Assert.IsTrue(slime.gameObject.activeSelf, "still melting");
        for (float t = 0f; t < 0.1f; t += Dt) slime.Tick(Dt);
        Assert.IsFalse(slime.gameObject.activeSelf, "gone after 0.4 s");

        spawn.Tick(Tuning.RespawnSeconds - 0.5f);
        Assert.IsFalse(slime.gameObject.activeSelf);
        spawn.Tick(1f);
        Assert.IsTrue(slime.gameObject.activeSelf);
        Assert.IsTrue(slime.Alive);
        Assert.AreEqual(30, slime.Health.Current);
        Assert.AreEqual(EnemyState.Idle, slime.State);
        Assert.IsTrue(slime.GetComponent<CharacterController>().enabled);
        Assert.AreEqual(Vector3.one, slime.Body.transform.localScale);
        Assert.Less(Flat(slime.transform.position, Home), 1e-3f);
    }

    [Test]
    public void AnimatorFramesFollowTheState()
    {
        var loop = new DirectionalClips.Clip { loop = true, fps = 10f };
        Assert.AreEqual(2, EnemyAnimator.FrameOf(loop, 4, 0.25f, 0f));
        Assert.AreEqual(1, EnemyAnimator.FrameOf(loop, 4, 0.55f, 0f), "loops");
        var once = new DirectionalClips.Clip { loop = false, fps = 10f };
        Assert.AreEqual(1, EnemyAnimator.FrameOf(once, 2, 0.3f, 0.5f), "stretched over the windup");
        Assert.AreEqual(1, EnemyAnimator.FrameOf(once, 2, 5f, 0f), "holds the last frame");
        var anim = new GameObject().AddComponent<EnemyAnimator>();
        made.Add(anim.gameObject);
        Assert.AreEqual("windup", anim.ClipFor(EnemyState.Windup));
        Assert.AreEqual("leap", anim.ClipFor(EnemyState.Lunge));
        Assert.AreEqual("hop", anim.ClipFor(EnemyState.Return));
        Assert.AreEqual("hurt", anim.ClipFor(EnemyState.Dead));
        Assert.AreEqual("idle", anim.ClipFor(EnemyState.Recover));
        Assert.AreEqual("leap", anim.ClipFor(EnemyState.Charge));
        Assert.AreEqual("hurt", anim.ClipFor(EnemyState.Stunned), "only the boar has a stun clip");
        Assert.AreEqual("hop", anim.ClipFor(EnemyState.Retreat));
        Assert.AreEqual("windup", anim.ClipFor(EnemyState.Draw));
        Assert.AreEqual("leap", anim.ClipFor(EnemyState.Shoot));
    }

    // ---- the hero's death (review focus 5) ----

    [Test]
    public void HeroRespawnsCleanAndEnemiesGoHomeFull()
    {
        var start = new GameObject("TestHeroStart");
        made.Add(start);
        start.transform.position = Home + new Vector3(-20f, 0f, 0f);
        var respawn = hero.AddComponent<HeroRespawn>();
        respawn.start = start.transform;

        var chaser = MakeSlime(Home);
        var dead = MakeSlime(Home + new Vector3(5f, 0f, 0f), "B");
        PlaceHero(Home + new Vector3(0f, 0f, 3f));
        chaser.Tick(Dt);
        chaser.TakeHit(new HitInfo { damage = 10, from = hero.transform.position });
        for (float t = 0f; t < 0.5f; t += Dt) chaser.Tick(Dt);
        dead.TakeHit(new HitInfo { damage = 30 });
        for (float t = 0f; t < 1f; t += Dt) dead.Tick(Dt);
        Assert.IsFalse(dead.gameObject.activeSelf);

        combat.Attack();
        combat.SkillCooldown(1).Start(6f);
        combat.Dodge(); // cancels the swing; rolling, collisions with enemies off
        Assert.IsTrue(Physics.GetIgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer));
        HitStop.Request(0.08f);
        Assert.AreEqual(0f, Time.timeScale);

        Call(respawn, "LateUpdate");
        Assert.AreNotEqual(start.transform.position, hero.transform.position, "alive: no respawn");

        combat.Health.Tick(1f); // the roll's invulnerability over
        combat.TakeHit(new HitInfo { damage = 200, from = chaser.transform.position });
        Assert.AreEqual(HeroCombat.CombatState.Dead, combat.State);
        Call(respawn, "LateUpdate");

        Assert.AreEqual(start.transform.position, hero.transform.position);
        Assert.AreEqual(Tuning.HeroMaxHp, combat.Health.Current);
        Assert.IsFalse(combat.Health.Invulnerable);
        Assert.AreEqual(HeroCombat.CombatState.Free, combat.State);
        Assert.AreEqual(0, combat.ComboStep);
        Assert.IsTrue(combat.DodgeCooldown.Ready);
        for (int i = 0; i < 3; i++) Assert.IsTrue(combat.SkillCooldown(i).Ready, $"skill {i}");
        Assert.AreEqual(1f, Time.timeScale);
        Assert.IsFalse(Physics.GetIgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer));

        foreach (var (enemy, home) in new[] { (chaser, Home), (dead, Home + new Vector3(5f, 0f, 0f)) })
        {
            Assert.IsTrue(enemy.gameObject.activeSelf, enemy.name);
            Assert.AreEqual(30, enemy.Health.Current, enemy.name);
            Assert.AreEqual(EnemyState.Idle, enemy.State, enemy.name);
            Assert.Less(Flat(enemy.transform.position, home), 1e-3f, enemy.name);
        }
    }

    // ---- sounds (Task 11) ----

    [Test]
    public void BoarPawsChargesAndCrashesWithItsOwnSoundsAndAShake()
    {
        Object.DestroyImmediate(floor);
        Floor(20f, 20f, (new Vector3(0f, 0f, 3f), new Vector3(8f, 1f, 0.4f)));
        var rig = new GameObject("EnemyTestRig").AddComponent<CameraRig>();
        made.Add(rig.gameObject);
        using var ear = new SfxEar();
        var boar = MakeBoar(Home);
        LureIntoTheWall(boar, Home + new Vector3(0f, 0f, 2.5f));
        RunUntil(boar, EnemyState.Charge);
        CollectionAssert.AreEqual(new[] { SfxId.BoarPaw, SfxId.BoarCharge }, ear.Heard);
        Assert.AreEqual(0f, rig.Shake.Amplitude);
        RunUntil(boar, EnemyState.Stunned, 1f);
        CollectionAssert.AreEqual(new[] { SfxId.BoarPaw, SfxId.BoarCharge, SfxId.BoarCrash }, ear.Heard);
        Assert.AreEqual(Tuning.ShakeCrash, rig.Shake.Amplitude, 1e-5f);
    }

    // Pressed against the wall, the charge ends on the tick it begins: it still squeals before the crash.
    [Test]
    public void ABoarChargingStraightIntoAWallStillSquealsFirst()
    {
        Object.DestroyImmediate(floor);
        Floor(20f, 20f, (new Vector3(0f, 0f, 3f), new Vector3(8f, 1f, 0.4f)));
        using var ear = new SfxEar();
        var boar = MakeBoar(Home + new Vector3(0f, 0f, 2.3f)); // its front 0.05 u from the wall
        LureIntoTheWall(boar, Home + new Vector3(3f, 0f, 2.3f));
        RunUntil(boar, EnemyState.Stunned);
        CollectionAssert.AreEqual(new[] { SfxId.BoarPaw, SfxId.BoarCharge, SfxId.BoarCrash }, ear.Heard);
    }

    [Test]
    public void TheSlimesWindupIsQuiet()
    {
        using var ear = new SfxEar();
        var slime = MakeSlime(Home);
        PlaceHero(Home + new Vector3(2f, 0f, 0f));
        RunUntil(slime, EnemyState.Windup);
        CollectionAssert.IsEmpty(ear.Heard, "only the boar paws");
    }

    [Test]
    public void ArcherDrawsAndLoosesWithItsOwnSounds()
    {
        using var ear = new SfxEar();
        var archer = MakeArcher(Home);
        PlaceHero(Home + new Vector3(6f, 0f, 0f));
        RunUntil(archer, EnemyState.Draw);
        CollectionAssert.AreEqual(new[] { SfxId.BowDraw }, ear.Heard);
        RunUntil(archer, EnemyState.Shoot, 1f);
        CollectionAssert.AreEqual(new[] { SfxId.BowDraw, SfxId.ArrowLoose }, ear.Heard);
    }

    [Test]
    public void ArrowSnapsOnAWallButNotOnTheHeroOrWhenItFalls()
    {
        Object.DestroyImmediate(floor);
        Floor(20f, 20f, (new Vector3(0f, 0f, 8f), new Vector3(8f, 1f, 0.4f)));
        Physics.SyncTransforms(); // the new wall, before the raycasts see it
        using var ear = new SfxEar();
        var arrow = Arrow(Home + Vector3.up * 0.6f, Vector3.forward);
        for (float t = 0f; t < 2f && !arrow.Done; t += Dt) arrow.Tick(Dt);
        CollectionAssert.AreEqual(new[] { SfxId.ArrowBreak }, ear.Heard);

        ear.Heard.Clear();
        PlaceHero(Home + new Vector3(0f, 0f, 2.5f));
        arrow = Arrow(Home + Vector3.up * 0.6f, Vector3.forward);
        for (float t = 0f; t < 2f && !arrow.Done; t += Dt) arrow.Tick(Dt);
        CollectionAssert.AreEqual(new[] { SfxId.HeroHurt }, ear.Heard, "the hero's own hurt sound");

        ear.Heard.Clear();
        arrow = Arrow(Home + Vector3.up * 0.6f, Vector3.left);
        for (float t = 0f; t < 3f && !arrow.Done; t += Dt) arrow.Tick(Dt);
        Assert.IsTrue(arrow.Done);
        CollectionAssert.IsEmpty(ear.Heard, "falls quietly");
    }
}
