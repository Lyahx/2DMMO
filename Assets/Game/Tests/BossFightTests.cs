using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

// The tree guardian's body (Boss), its ground marks, its animator and the HUD's boss bar. EditMode: Tick by hand, 60 a second.
public class BossFightTests
{
    const float Dt = 1f / 60f;
    const int BossFillWidth = 156; // ui_boss_fill
    const float FillAlpha = 0.45f; // a mark's fill when the blow lands
    static readonly Vector3 Home = new Vector3(-600f, 0f, 600f);        // away from anything an open scene has at the origin
    static readonly Vector3 Front = Home + new Vector3(0f, 0f, -2.5f);  // in all three areas when the mark appears
    static readonly Vector3 Away = Home + new Vector3(0f, 0f, 6f);      // in none: behind, past the ring, far from every drop

    static readonly Vector3 WallAt = Home + new Vector3(0f, 0f, -9f);  // the root wall: the arena's one way in, south
    static readonly Vector3 Inside = WallAt + new Vector3(0f, 0f, BossArena.EnterDepth + 1f); // 6 u from the trunk: out of every mark

    GameObject heroGo, bossGo, hudGo, wallGo, gateGo, doorGo, rigGo;
    HeroCombat hero;
    Boss boss;
    BossArena arena;
    FloorGate gate;

    [SetUp]
    public void Make()
    {
        heroGo = new GameObject("BossTestHero") { layer = HeroCombat.HeroLayer };
        heroGo.AddComponent<HeroMover>().GetComponent<CharacterController>().radius = 0.25f;
        heroGo.AddComponent<HeroAnimator>();
        heroGo.AddComponent<SpriteFlash>();
        hero = heroGo.AddComponent<HeroCombat>();
        PlaceHero(Away + new Vector3(0f, 0f, 10f)); // out of wake range

        // as the Kat1 builder makes it: the hittable capsule on the Enemy layer, a solid trunk on Default
        bossGo = new GameObject("BossTestBoss") { layer = HeroCombat.EnemyLayer };
        bossGo.transform.position = Home;
        Capsule(bossGo);
        var trunk = new GameObject("Trunk");
        trunk.transform.SetParent(bossGo.transform, false);
        Capsule(trunk);
        var body = new GameObject("Body").AddComponent<SpriteRenderer>();
        body.transform.SetParent(bossGo.transform, false);
        boss = bossGo.AddComponent<Boss>();
        boss.hero = hero;
        var so = new SerializedObject(boss);
        so.FindProperty("body").objectReferenceValue = body;
        so.FindProperty("fx").objectReferenceValue = AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset");
        so.ApplyModifiedPropertiesWithoutUndo();
        var animator = bossGo.AddComponent<BossAnimator>();
        so = new SerializedObject(animator);
        so.FindProperty("clips").objectReferenceValue = AssetDatabase.LoadAssetAtPath<DirectionalClips>("Assets/Game/Data/BossClips.asset");
        so.ApplyModifiedPropertiesWithoutUndo();
        Physics.SyncTransforms();
    }

    static void Capsule(GameObject go)
    {
        var c = go.AddComponent<CapsuleCollider>();
        c.radius = 0.8f;
        c.height = 4f;
        c.center = new Vector3(0f, 2f, 0f);
    }

    [TearDown]
    public void Clean()
    {
        foreach (var go in new[] { heroGo, bossGo, hudGo, wallGo, gateGo, doorGo, rigGo }) if (go != null) Object.DestroyImmediate(go);
        foreach (var m in Object.FindObjectsByType<GroundMarker>()) Object.DestroyImmediate(m.gameObject);
        foreach (var p in Object.FindObjectsByType<Projectile>()) Object.DestroyImmediate(p.gameObject);
        foreach (var o in Object.FindObjectsByType<HitStop>()) Object.DestroyImmediate(o.gameObject);
        Time.timeScale = 1f;
        foreach (var o in Object.FindObjectsByType<Pickup>()) Object.DestroyImmediate(o.gameObject); // kills drop loot and XP (Stage 4b)
        Session.Reset();
        Physics.IgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer, false);
        Boss.Clock = () => Session.PlayTime;
        Boss.HeartDice = new System.Random();
    }

    void PlaceHero(Vector3 at)
    {
        var cc = heroGo.GetComponent<CharacterController>();
        cc.enabled = false;
        heroGo.transform.position = at;
        cc.enabled = true;
        Physics.SyncTransforms();
    }

    // Weights are 1/1/1, so the dice's k picks pattern k (and turns the rain by k degrees).
    void Dice(BossPattern pattern) => boss.Brain = new BossBrain(n => (int)pattern);

    void Ticks(int n)
    {
        for (int i = 0; i < n; i++) boss.Tick(Dt);
    }

    // The fight begins (BossArena calls Begin when the hero walks in) and the mark appears.
    void Wake(BossPattern pattern, Vector3 heroAt)
    {
        Dice(pattern);
        PlaceHero(heroAt);
        boss.Begin();
        Assert.AreEqual(BossState.Telegraph, boss.State);
        Assert.AreEqual(pattern, boss.Pattern);
    }

    static int Live => Object.FindObjectsByType<GroundMarker>().Length;
    int HeroHp => hero.Health.Current;

    // The arena's entrance starts the fight, not the distance: a hero right by the trunk leaves it asleep.
    [Test]
    public void WakesOnlyWhenBegun()
    {
        PlaceHero(Front);
        Ticks(60);
        Assert.AreEqual(BossState.Idle, boss.State);
        Assert.AreEqual(0, Live);
        boss.Begin();
        Assert.AreEqual(BossState.Telegraph, boss.State);
        Assert.IsTrue(boss.Fighting);
    }

    [Test]
    public void MarkStrikesAfterPoint8([Values] BossPattern pattern)
    {
        Wake(pattern, Front);
        Assert.AreEqual(pattern == BossPattern.Rain ? Tuning.BossRainPoints : 1, Live);
        Ticks(45); // 0.767 s
        Assert.AreEqual(Tuning.HeroMaxHp, HeroHp, "no damage while the mark fills");
        Assert.Greater(boss.Markers[0].Progress, 0.9f);
        Ticks(4);  // 0.833 s
        Assert.AreEqual(Tuning.HeroMaxHp - BossBrain.Damage(pattern), HeroHp);
        Assert.AreEqual(0, Live, "the marks go when the blow lands");
        Assert.AreEqual(0, boss.Markers.Count);
    }

    [Test]
    public void NoDamageOutsideTheMark([Values] BossPattern pattern)
    {
        Wake(pattern, Front);
        PlaceHero(Away);
        Ticks(60);
        Assert.AreEqual(BossState.Cooldown, boss.State, "it struck");
        Assert.AreEqual(Tuning.HeroMaxHp, HeroHp);
    }

    [Test]
    public void ConeIsAimedWhenTheMarkAppears()
    {
        Wake(BossPattern.Cone, Home + new Vector3(2.5f, 0f, 0f));
        Assert.That(Vector3.Angle(Vector3.right, boss.ConeFacing), Is.LessThan(0.01f));
        PlaceHero(Front); // 2.5 south: a cone that followed would hit here
        Ticks(60);
        Assert.AreEqual(Tuning.HeroMaxHp, HeroHp);
    }

    [Test]
    public void RollingThroughTheBlowTakesNothing()
    {
        Wake(BossPattern.Ring, Front);
        Ticks(40);
        hero.Dodge();
        Ticks(20);
        Assert.AreEqual(BossState.Cooldown, boss.State);
        Assert.AreEqual(Tuning.HeroMaxHp, HeroHp);
    }

    // The line's edge is 47 px from the centre of the 96 px frame: the drawn shape is the rule's area.
    [Test]
    public void MarksAreTheRuleAreasAndTheFillGrows([Values] BossPattern pattern)
    {
        Wake(pattern, Front);
        float radius = pattern == BossPattern.Cone ? Tuning.BossConeRange : pattern == BossPattern.Ring ? Tuning.BossRingOuter : Tuning.BossRainRadius;
        foreach (var m in boss.Markers)
        {
            var line = m.transform.Find("Line").GetComponent<SpriteRenderer>();
            Assert.AreEqual(radius, line.bounds.extents.x * 47f / 48f, 0.02f, "edge radius");
            Assert.AreEqual(Home.y, line.bounds.center.y, 0.05f, "lies on the ground");
            Assert.Greater(Mathf.Abs(Vector3.Dot(line.transform.forward, Vector3.up)), 0.999f, "lies flat");
        }
        Assert.Less(Vector3.Distance(Front, boss.Markers[0].transform.position), 0.05f + (pattern == BossPattern.Rain ? 0f : 2.5f));
        var mark = boss.Markers[0];
        var full = mark.transform.Find("Line").GetComponent<SpriteRenderer>().bounds.extents.x;
        var fill = mark.transform.Find("Fill").GetComponent<SpriteRenderer>();
        Ticks(24); // 0.4 s
        if (pattern == BossPattern.Ring)
        {
            // a growing ring would shrink its hole too and paint the safe ground by the trunk: it fades in at full size
            Assert.AreEqual(1f, fill.bounds.extents.x / full, 0.01f, "full size from the start");
            Assert.AreEqual(0.5f, fill.color.a / FillAlpha, 0.05f, "half faded in half way");
        }
        else
        {
            Assert.AreEqual(0.5f, fill.bounds.extents.x / full, 0.05f, "half grown half way");
            Assert.AreEqual(FillAlpha, fill.color.a, 1e-4f);
        }
        Assert.Less(fill.color.a, 0.6f, "see-through");
    }

    [Test]
    public void RainDropsFallOntoTheMarks()
    {
        Wake(BossPattern.Rain, Front);
        var drops = boss.Markers.Select(m => m.transform.Find("Drop")).ToArray();
        Assert.IsTrue(drops.All(d => d != null && d.GetComponent<SpriteRenderer>().sprite != null));
        float high = drops[0].position.y;
        Assert.Greater(high, Home.y + 2f, "starts up in the air");
        Ticks(46);
        Assert.Less(drops[0].position.y, Home.y + 0.5f, "about to touch the ground as the blow lands");
    }

    void MarkPhaseTwo(BossPattern pattern, Vector3 target)
    {
        Wake(pattern, Away);
        PlaceHero(Away + new Vector3(0f, 0f, 10f));
        boss.TakeHit(new HitInfo { damage = Tuning.BossHp / 2 });
        boss.Tick(Tuning.BossTelegraph);
        boss.Tick(Dt);
        Assert.AreEqual(BossState.Roar, boss.State);

        PlaceHero(target);
        boss.Tick(Tuning.BossRoar);
        Assert.AreEqual(BossState.Telegraph, boss.State);
        Assert.AreEqual(pattern, boss.Pattern);
        Assert.AreEqual(BossPattern.Rain, boss.SecondaryPattern);
        Assert.AreEqual(Tuning.BossRainPoints + 1, boss.Markers.Count);
        Assert.IsNull(boss.Markers[0].transform.Find("Drop"), "the main mark has no falling projectile");
        Assert.IsTrue(boss.Markers.Skip(1).All(mark => mark.transform.Find("Drop") != null));
    }

    [TestCase(BossPattern.Cone)]
    [TestCase(BossPattern.Ring)]
    public void BothPhaseTwoMarksFillAndOverlappingDamageUsesTheStrongerHit(BossPattern pattern)
    {
        MarkPhaseTwo(pattern, Front);
        boss.Tick(Tuning.BossTelegraph * 0.5f);
        Assert.IsTrue(boss.Markers.All(mark => Mathf.Approximately(mark.Progress, 0.5f)));
        Assert.AreEqual(Tuning.HeroMaxHp, HeroHp);
        boss.Tick(Tuning.BossTelegraph * 0.5f);
        Assert.AreEqual(Tuning.HeroMaxHp - BossBrain.Damage(pattern), HeroHp);
        Assert.AreEqual(0, boss.Markers.Count);
    }

    [Test]
    public void TheSecondaryRainCanHitOutsideTheRing()
    {
        MarkPhaseTwo(BossPattern.Ring, Away);
        boss.Tick(Tuning.BossTelegraph);
        Assert.AreEqual(Tuning.HeroMaxHp - Tuning.BossRainDamage, HeroHp);
    }

    [Test]
    public void RoarsOnceAtHalfHealth()
    {
        using var ear = new SfxEar();
        int Roars() => ear.Heard.Count(id => id == SfxId.BossRoar);
        Wake(BossPattern.Cone, Away - new Vector3(0f, 0f, 1f)); // awake, out of every area
        Assert.AreEqual(Tuning.BossHp / 2, boss.TakeHit(new HitInfo { damage = Tuning.BossHp / 2 }));
        int roarTicks = 0;
        for (int i = 0; i < 60; i++)
        {
            boss.Tick(Dt);
            if (boss.State == BossState.Roar) roarTicks++;
        }
        Assert.Greater(roarTicks, 0, "it roared");
        Assert.AreEqual(1, Roars());
        Assert.AreEqual(2, boss.Brain.Phase);
        boss.TakeHit(new HitInfo { damage = 100 });
        Ticks(300);
        Assert.AreEqual(1, Roars(), "once");
    }

    [Test]
    public void DeathClearsTheMarksAndTheColliders()
    {
        using var ear = new SfxEar();
        int Deaths() => ear.Heard.Count(id => id == SfxId.BossDeath);
        Wake(BossPattern.Rain, Front);
        Assert.Greater(Live, 0);
        Assert.AreEqual(Tuning.BossHp, boss.TakeHit(new HitInfo { damage = Tuning.BossHp }));
        Assert.AreEqual(BossState.Dead, boss.State);
        Assert.IsFalse(boss.Alive);
        Assert.AreEqual(0, Live);
        Assert.IsTrue(bossGo.GetComponentsInChildren<Collider>(true).All(c => !c.enabled));
        Assert.AreEqual(1, Deaths());
        Assert.AreEqual(0, boss.TakeHit(new HitInfo { damage = 10 }));
        Ticks(120);
        Assert.AreEqual(BossState.Dead, boss.State);
        Assert.AreEqual(0, Live);
        Assert.AreEqual(hero.Health.Max, HeroHp, "no blow after death (its XP levelled the hero up: a higher max, full)");
        Assert.AreEqual(1, Deaths());
    }

    [Test]
    public void BlowsAndLaunchesDoNotMoveIt()
    {
        Wake(BossPattern.Cone, Away - new Vector3(0f, 0f, 1f));
        var body = boss.Body.transform.localPosition;
        Assert.AreEqual(10, boss.TakeHit(new HitInfo { damage = 10, from = Front, knockback = 2f, launch = 3f }));
        Ticks(60);
        Assert.AreEqual(Home, bossGo.transform.position);
        Assert.AreEqual(body, boss.Body.transform.localPosition);
    }

    [Test]
    public void HeroCannotWalkOrRollThroughIt()
    {
        PlaceHero(Home + new Vector3(0f, 0f, -3f));
        Physics.IgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer, true); // as while rolling
        heroGo.GetComponent<CharacterController>().Move(new Vector3(0f, 0f, 6f));
        Assert.Less(heroGo.transform.position.z, Home.z - 0.8f);
    }

    [Test]
    public void BossBarShowsTheFightAndHidesOnDeath()
    {
        hudGo = new GameObject("BossTestHud");
        var hud = hudGo.AddComponent<Hud>();
        var root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Game/UI/Hud.uxml").Instantiate();
        hud.Attach(root);
        var bar = root.Q("bossBar");
        hud.Bind(hero, boss);
        Assert.IsFalse(bar.visible, "no fight yet");

        Wake(BossPattern.Ring, Away - new Vector3(0f, 0f, 1f));
        hud.Refresh(0f);
        Assert.IsTrue(bar.visible);
        Assert.AreEqual(BossFillWidth, root.Q("bossFill").style.width.value.value);
        Assert.AreEqual("Ağaç Koruyucu", root.Q<Label>("bossName").text);
        boss.TakeHit(new HitInfo { damage = 300 });
        hud.Refresh(0f);
        Assert.AreEqual(Mathf.CeilToInt(BossFillWidth * (Tuning.BossHp - 300f) / Tuning.BossHp), root.Q("bossFill").style.width.value.value);

        boss.TakeHit(new HitInfo { damage = Tuning.BossHp });
        hud.Refresh(0f);
        Assert.IsFalse(bar.visible, "death hides the bar");
    }

    [Test]
    public void AnimatorShowsWindupBlowAndDeath()
    {
        var animator = bossGo.GetComponent<BossAnimator>();
        string Shown()
        {
            animator.Show();
            return boss.Body.sprite.name;
        }
        StringAssert.StartsWith("boss_idle", Shown());
        Wake(BossPattern.Cone, Away - new Vector3(0f, 0f, 1f));
        Assert.AreEqual("boss_root_0", Shown(), "the windup frame while the mark fills");
        Ticks(49);
        Assert.AreEqual("boss_root_2", Shown(), "the blow");
        Ticks(30);
        StringAssert.StartsWith("boss_idle", Shown(), "back to idle in the cooldown");

        boss.TakeHit(new HitInfo { damage = Tuning.BossHp });
        Ticks(120);
        Assert.AreEqual("boss_death_2", Shown(), "holds the last death frame");
    }

    // ---- the sword against the trunk ----

    [Test]
    public void SwordReachesTheTrunkFromItsSide()
    {
        Wake(BossPattern.Ring, Home + new Vector3(0f, 0f, 0.8f + 0.6f + 0.25f)); // the hero's side 0.6 from the trunk's (r 0.8), facing it (-Z)
        hero.Attack();
        for (int i = 0; i < 25; i++) hero.Tick(Dt);
        Assert.Less(boss.Health.Current, Tuning.BossHp);
    }

    // ---- the arena: root wall, the door, the gate to floor 2, the camera ----

    // As the Kat1 builder makes them: the wall's solid box (off while open), the door point south of it, the gate north.
    void MakeArena()
    {
        wallGo = new GameObject("BossTestWall");
        wallGo.transform.position = WallAt;
        var box = wallGo.AddComponent<BoxCollider>();
        box.size = new Vector3(2f, 2f, 1f);
        box.center = Vector3.up;
        box.enabled = false;
        wallGo.AddComponent<SpriteRenderer>();
        arena = wallGo.AddComponent<BossArena>();
        arena.boss = boss;
        arena.hero = hero;
        arena.frames = Enumerable.Range(0, 4).Select(k => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Floor1/spr_root_wall_{k}.png")).ToArray();

        doorGo = new GameObject("BossTestDoor");
        doorGo.transform.position = WallAt + new Vector3(0f, 0f, -2f);

        gateGo = new GameObject("BossTestGate");
        gateGo.transform.position = Home + new Vector3(0f, 0f, 8f);
        gateGo.AddComponent<SpriteRenderer>().sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Floor1/spr_gate_closed.png");
        gate = gateGo.AddComponent<FloorGate>();
        gate.boss = boss;
        gate.open = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Floor1/spr_gate_open.png");
        gate.glow = new GameObject("Glow").AddComponent<Light>();
        gate.glow.transform.SetParent(gateGo.transform, false);
        gate.glow.enabled = false;
        gate.shaft = new GameObject("Shaft");
        gate.shaft.transform.SetParent(gateGo.transform, false);
        gate.shaft.SetActive(false);
        Physics.SyncTransforms();
    }

    void Step(int n)
    {
        for (int i = 0; i < n; i++)
        {
            arena.Tick(Dt);
            boss.Tick(Dt);
            gate.Tick(Dt);
        }
    }

    static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    Sprite WallShown => wallGo.GetComponent<SpriteRenderer>().sprite;

    // review focus 1-2
    [Test]
    public void WallShutsBehindTheHeroWhoWalksInAndHoldsThemIn()
    {
        MakeArena();
        Dice(BossPattern.Ring);
        PlaceHero(doorGo.transform.position);
        Step(5);
        Assert.IsFalse(arena.Closed);
        Assert.AreSame(arena.frames[3], WallShown, "sunk: the way in is open");
        PlaceHero(WallAt + new Vector3(0f, 0f, BossArena.EnterDepth - 0.5f));
        Step(5);
        Assert.IsFalse(arena.Closed, "not in far enough yet");
        Assert.AreEqual(BossState.Idle, boss.State);

        PlaceHero(WallAt + new Vector3(0f, 0f, BossArena.EnterDepth));
        Step(1);
        Assert.IsTrue(arena.Closed);
        Assert.IsTrue(boss.Fighting, "the fight begins");
        var box = wallGo.GetComponent<BoxCollider>().bounds;
        Assert.Greater(heroGo.transform.position.z - 0.25f, box.max.z, "the hero is clear of the wall when it shuts");
        Step(30);
        Assert.AreSame(arena.frames[0], WallShown, "risen");

        var cc = heroGo.GetComponent<CharacterController>();
        cc.Move(new Vector3(0f, 0f, -6f));
        Assert.Greater(heroGo.transform.position.z, box.max.z, "cannot walk out");
        Physics.IgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer, true); // as while rolling
        cc.Move(new Vector3(0f, 0f, -6f));
        Assert.Greater(heroGo.transform.position.z, box.max.z, "nor roll out");
    }

    // review focus 3
    [Test]
    public void BossDeathOpensTheWallAndTheGateForGood()
    {
        MakeArena();
        Dice(BossPattern.Cone);
        PlaceHero(Inside);
        Step(1);
        Assert.IsTrue(arena.Closed);
        Assert.IsFalse(gate.Opened);
        Assert.IsFalse(gate.glow.enabled);
        Assert.IsFalse(gate.shaft.activeSelf);
        Assert.AreEqual("spr_gate_closed", gateGo.GetComponent<SpriteRenderer>().sprite.name);

        boss.TakeHit(new HitInfo { damage = Tuning.BossHp });
        Step(1);
        Assert.IsFalse(arena.Closed);
        Assert.IsTrue(gate.Opened);
        Assert.AreSame(gate.open, gateGo.GetComponent<SpriteRenderer>().sprite);
        Assert.IsTrue(gate.glow.enabled, "the light comes on");
        Assert.IsTrue(gate.shaft.activeSelf);
        float flash = gate.glow.intensity;
        Step(30);
        Assert.AreSame(arena.frames[3], WallShown, "sunk again");
        Step(120);
        Assert.Less(gate.glow.intensity, flash, "a flash that settles");
        Assert.Greater(gate.glow.intensity, 0f, "and stays lit");

        PlaceHero(doorGo.transform.position);
        Step(1);
        PlaceHero(Inside);
        Step(5);
        Assert.IsFalse(arena.Closed, "never shuts again");

        Step(Mathf.CeilToInt((Tuning.RespawnSeconds + 1f) / Dt));
        Assert.AreEqual(BossState.Dead, boss.State, "no respawn after 30 s");
        Assert.IsTrue(gate.Opened);
        Assert.IsFalse(arena.Closed);
    }

    // The fixed camera (yaw 0) leans north between the hero and the tree in the fight, so the 4 u crown is not cut off
    // and stays under the HUD's boss bar (it ends 62 px down a 720 px screen); it comes back to the hero afterwards.
    [Test]
    public void CameraFramesTheTreeAndTheHeroInTheFightThenComesBack()
    {
        rigGo = new GameObject("BossTestRig");
        var camGo = new GameObject("cam", typeof(Camera));
        camGo.transform.SetParent(rigGo.transform, false);
        var cam = camGo.GetComponent<Camera>();
        var rig = rigGo.AddComponent<CameraRig>();
        rig.target = heroGo.transform;
        rig.boss = boss;
        PlaceHero(Front);
        rigGo.transform.position = Front;
        rig.Tick(100f);
        Assert.AreEqual(0f, Vector3.Distance(Front, rigGo.transform.position), 1e-3f);

        Wake(BossPattern.Ring, Front);
        rig.Tick(Dt);
        Assert.Less(Vector3.Distance(Front, rigGo.transform.position), 1f, "glides, does not jump");
        foreach (float south in new[] { 2f, 2.5f, 3f })
        {
            PlaceHero(Home + new Vector3(0f, 0f, -south));
            rig.Tick(100f);
            Assert.AreEqual(0f, camGo.transform.eulerAngles.y, 1e-3f, "yaw 0 (Karar #44)");
            var crown = cam.WorldToViewportPoint(Home + Vector3.up * 4f);
            var feet = cam.WorldToViewportPoint(heroGo.transform.position);
            var head = cam.WorldToViewportPoint(heroGo.transform.position + Vector3.up * 1.4f);
            Assert.Less(crown.y, 1f - 70f / 720f, $"{south} u south: the crown is under the boss bar");
            Assert.Greater(feet.y, 0.12f, $"{south} u south: the hero's feet are above the skill slots");
            Assert.Less(head.y, crown.y, south + " u south");
        }

        boss.TakeHit(new HitInfo { damage = Tuning.BossHp }); // the fight ends
        rig.Tick(100f);
        Assert.AreEqual(0f, Vector3.Distance(heroGo.transform.position, rigGo.transform.position), 1e-3f, "back on the hero");
        Assert.AreEqual(0f, Vector3.Distance(CameraRig.CameraOffset(35f, 0f, 18f), camGo.transform.localPosition), 1e-3f, "at its normal distance");
    }

    // ---- sounds and shakes (Task 11) ----

    CameraRig Rig()
    {
        rigGo = new GameObject("BossTestRig");
        return rigGo.AddComponent<CameraRig>();
    }

    [Test]
    public void EachBlowHasItsOwnSound([Values] BossPattern pattern)
    {
        var rig = Rig();
        using var ear = new SfxEar();
        Wake(pattern, Front);
        PlaceHero(Away); // out of every area (the rain falls where the hero stood): no hurt sound
        Ticks(49);
        var blow = pattern switch { BossPattern.Cone => SfxId.RootStrike, BossPattern.Ring => SfxId.Quake, _ => SfxId.Rain };
        CollectionAssert.AreEqual(new[] { blow }, ear.Heard);
        Assert.AreEqual(pattern == BossPattern.Ring ? Tuning.ShakeQuake : 0f, rig.Shake.Amplitude, 1e-5f, "only the ring strike shakes");
    }

    [Test]
    public void TheRoarShakesTheScreenAndTheTreeFallsWithItsOwnSound()
    {
        var rig = Rig();
        using var ear = new SfxEar();
        Wake(BossPattern.Cone, Away - new Vector3(0f, 0f, 1f));
        boss.TakeHit(new HitInfo { damage = Tuning.BossHp / 2 });
        Ticks(60);
        Assert.AreEqual(1, ear.Heard.Count(id => id == SfxId.BossRoar));
        Assert.AreEqual(Tuning.ShakeRoar, rig.Shake.Amplitude, 1e-5f, "the roar's shake (the rig ticks it in LateUpdate)");
        boss.TakeHit(new HitInfo { damage = Tuning.BossHp });
        Assert.AreEqual(SfxId.BossDeath, ear.Heard.Last(id => id != SfxId.LevelUp), "(its 300 XP levels the hero up after)");
        CollectionAssert.DoesNotContain(ear.Heard, SfxId.EnemyDeath);
        CollectionAssert.DoesNotContain(ear.Heard, SfxId.HeavyHit);
    }

    [Test]
    public void WallAndGateSoundOnceWhenTheyMove()
    {
        MakeArena();
        Dice(BossPattern.Ring);
        PlaceHero(doorGo.transform.position);
        using var ear = new SfxEar();
        Step(5);
        CollectionAssert.IsEmpty(ear.Heard, "an open wall is quiet");
        PlaceHero(Inside);
        Step(1);
        CollectionAssert.AreEqual(new[] { SfxId.WallShut }, ear.Heard);
        Step(30);
        ear.Heard.Clear();
        boss.TakeHit(new HitInfo { damage = Tuning.BossHp });
        Step(150);
        CollectionAssert.AreEquivalent(new[] { SfxId.BossDeath, SfxId.WallOpen, SfxId.GateOpen }, ear.Heard.Where(id => id != SfxId.LevelUp), "each once (and the reward's level-up)");
    }

    // review focus 2: the boss stays dead for the run (Session). Loading Kat1 again (Start) brings it down on its last frame,
    // the wall sunk and the gate open and softly lit, with no sound, flash or fight.
    [Test]
    public void AFallenBossStaysDownWhenTheFloorLoadsAgain()
    {
        Session.Reset();
        var fresh = new[] { Object.Instantiate(bossGo), Object.Instantiate(bossGo) }; // the reloaded floor's bosses, before the kill
        try
        {
            void Start(MonoBehaviour b) => b.GetType().GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(b, null);
            Dice(BossPattern.Cone);
            boss.Begin();
            boss.TakeHit(new HitInfo { damage = Tuning.BossHp });
            Assert.IsTrue(Session.BossDefeated, "remembered");

            Session.Reset();
            var alive = fresh[0].GetComponent<Boss>();
            Start(alive);
            Assert.AreEqual(BossState.Idle, alive.State, "a new run: alive");
            Assert.IsTrue(alive.GetComponentsInChildren<Collider>().All(c => c.enabled));

            Session.BossDefeated = true;
            Session.SetRespawnAt(FloorBoss.Grove, Tuning.BossRespawnSeconds); // v1.5.1: still waiting to come back
            MakeArena();
            using var ear = new SfxEar();
            var again = fresh[1].GetComponent<Boss>();
            arena.boss = gate.boss = again;
            Start(again);
            Start(gate);
            Assert.AreEqual(BossState.Dead, again.State);
            Assert.IsFalse(again.Alive);
            Assert.IsFalse(again.Fighting, "no bar");
            Assert.IsTrue(again.GetComponentsInChildren<Collider>().All(c => !c.enabled), "the hero walks over it");
            again.GetComponent<BossAnimator>().Show();
            var death = AssetDatabase.LoadAssetAtPath<DirectionalClips>("Assets/Game/Data/BossClips.asset").Find("death").down;
            Assert.AreSame(death[^1], again.Body.sprite, "already fallen: the last frame");
            Assert.IsTrue(gate.Opened);
            Assert.AreSame(gate.open, gateGo.GetComponent<SpriteRenderer>().sprite);
            Assert.IsTrue(gate.glow.enabled && gate.shaft.activeSelf);
            float lit = gate.glow.intensity;
            Assert.Greater(lit, 0f);
            PlaceHero(Inside);
            for (int i = 0; i < 60; i++)
            {
                arena.Tick(Dt);
                again.Tick(Dt);
                gate.Tick(Dt);
            }
            Assert.AreEqual(lit, gate.glow.intensity, 1e-4f, "already settled: no flash");
            Assert.IsFalse(arena.Closed, "no fight starts");
            Assert.AreSame(arena.frames[3], WallShown);
            Assert.AreEqual(BossState.Dead, again.State);
            CollectionAssert.IsEmpty(ear.Heard, "no death groan, wall or gate sound");
        }
        finally
        {
            foreach (var go in fresh) Object.DestroyImmediate(go);
            Session.Reset();
        }
    }

    // v1.5.1: the tree comes back after BossRespawnSeconds of play time; a repeat kill pays XP, gold and the equipment
    // roll again, but not the one-time sword, and its heart only on a half chance.
    float now;

    static void CallStart(MonoBehaviour b) => b.GetType().GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(b, null);

    void Kill()
    {
        Boss.Clock = () => now;
        Dice(BossPattern.Cone);
        boss.Begin();
        boss.TakeHit(new HitInfo { damage = Tuning.BossHp });
        Assert.AreEqual(BossState.Dead, boss.State);
    }

    static bool SwordOnTheFloor => Object.FindObjectsByType<Pickup>().Any(p => p.Item == ItemId.ForestSword);

    [Test]
    public void FirstKillUnchanged()
    {
        now = 100f;
        Kill();
        Assert.IsTrue(Session.BossDefeated);
        Assert.IsTrue(SwordOnTheFloor, "the forest sword");
        Assert.AreEqual(1, Session.Inventory.Count(ItemId.ForestHeart), "a sure heart");
        Assert.AreEqual(100f + Tuning.BossRespawnSeconds, Session.RespawnAt(FloorBoss.Grove));
    }

    [Test]
    public void WaitingBossStaysFallen()
    {
        Session.BossDefeated = true;
        Session.SetRespawnAt(FloorBoss.Grove, 1300f);
        now = 500f;
        Boss.Clock = () => now;
        CallStart(boss);
        MakeArena();
        PlaceHero(Inside);
        Step(30);
        Assert.AreEqual(BossState.Dead, boss.State);
        Assert.IsFalse(arena.Closed, "no fight");
        Assert.IsTrue(bossGo.GetComponentsInChildren<Collider>().All(c => !c.enabled));
    }

    [TestCase(0f)]
    [TestCase(1300f)]
    public void ReadyBossIsAlive(float respawnAt)
    {
        Session.BossDefeated = true;
        Session.SetRespawnAt(FloorBoss.Grove, respawnAt);
        now = 1300f;
        Boss.Clock = () => now;
        CallStart(boss);
        Assert.IsTrue(boss.Alive);
        Assert.AreEqual(BossState.Idle, boss.State);
        MakeArena();
        PlaceHero(Inside);
        Step(1);
        Assert.IsTrue(boss.Fighting);
        Assert.IsTrue(arena.Closed);
    }

    [Test]
    public void RevivesInPlace()
    {
        now = 0f;
        Kill();
        Ticks(10);
        Assert.AreEqual(BossState.Dead, boss.State);
        now = Tuning.BossRespawnSeconds;
        Ticks(1);
        Assert.AreEqual(BossState.Idle, boss.State);
        Assert.IsTrue(boss.Alive);
        Assert.AreEqual(Tuning.BossHp, boss.Health.Current);
        Assert.AreEqual(Home, bossGo.transform.position);
        Assert.IsTrue(bossGo.GetComponentsInChildren<Collider>().All(c => c.enabled));
        boss.Begin();
        Assert.IsTrue(boss.Fighting, "it fights again");
    }

    // plan focus 2: a hero already standing in the arena when the tree comes back starts the fight through the arena alone.
    [Test]
    public void RevivalWithTheHeroInsideTheArenaStartsTheFight()
    {
        MakeArena();
        now = 0f;
        Kill();
        PlaceHero(Inside);
        Step(10);
        Assert.IsFalse(arena.Closed, "waiting: open");
        now = Tuning.BossRespawnSeconds;
        Step(2); // the boss revives on its Tick, the arena sees it Idle on the next
        Assert.IsTrue(boss.Fighting);
        Assert.IsTrue(arena.Closed, "the wall shuts behind the hero");
    }

    [TestCase(0.49, 1)]
    [TestCase(0.51, 0)]
    public void RepeatKillGivesNoSwordAndHalfHeart(double roll, int hearts)
    {
        Session.BossDefeated = true;
        now = 5000f;
        Boss.HeartDice = new FixedDice(roll);
        Kill();
        Assert.AreEqual(hearts, Session.Inventory.Count(ItemId.ForestHeart));
        Assert.IsFalse(SwordOnTheFloor);
        Assert.IsTrue(Session.Progression.Level > 1 || Session.Progression.Xp > 0, "XP");
        Assert.IsTrue(Object.FindObjectsByType<Pickup>().Any(p => p.Gold == 150), "gold");
        Assert.AreEqual(5000f + Tuning.BossRespawnSeconds, Session.RespawnAt(FloorBoss.Grove));
        Assert.IsTrue(Session.BossDefeated);
    }

    [Test]
    public void MarkWarnsOnlyWhileWaiting()
    {
        hudGo = new GameObject("BossTestHud");
        var hud = hudGo.AddComponent<Hud>();
        var markGo = new GameObject("BossTestMark");
        try
        {
            markGo.transform.position = Home;
            var ring = new GameObject("Ring").AddComponent<SpriteRenderer>();
            ring.transform.SetParent(markGo.transform, false);
            var mark = markGo.AddComponent<BossRespawnMark>();
            mark.boss = FloorBoss.Grove;
            mark.displayName = Boss.DisplayName;
            mark.hero = hero;

            PlaceHero(Home + new Vector3(1f, 0f, 0f));
            mark.Tick();
            Assert.IsFalse(ring.enabled, "alive: hidden");
            Assert.IsNull(hud.Warning);

            now = 0f;
            Kill();
            PlaceHero(Away + new Vector3(0f, 0f, 10f));
            mark.Tick();
            Assert.IsTrue(ring.enabled, "waiting: shown");
            Assert.IsNull(hud.Warning, "too far");
            PlaceHero(Home + new Vector3(1f, 0f, 0f));
            mark.Tick();
            Assert.AreEqual("Ağaç Koruyucu 20 dakika sonra dönecek", hud.Warning);
            hud.Warn("x");
            mark.Tick();
            Assert.AreEqual("x", hud.Warning, "once while near");
            PlaceHero(Away + new Vector3(0f, 0f, 10f));
            mark.Tick();
            PlaceHero(Home + new Vector3(1f, 0f, 0f));
            now = 1100f;
            mark.Tick();
            Assert.AreEqual("Ağaç Koruyucu 2 dakika sonra dönecek", hud.Warning, "again after stepping away");

            now = Tuning.BossRespawnSeconds;
            boss.Tick(Dt);
            hud.Warn("x");
            PlaceHero(Away + new Vector3(0f, 0f, 10f));
            mark.Tick();
            PlaceHero(Home + new Vector3(1f, 0f, 0f));
            mark.Tick();
            Assert.IsFalse(ring.enabled, "back: hidden");
            Assert.AreEqual("x", hud.Warning, "no warning");
        }
        finally { Object.DestroyImmediate(markGo); }
    }
}

/// <summary>A Random whose NextDouble always returns the given value (the repeat heart's roll).</summary>
sealed class FixedDice : System.Random
{
    readonly double value;
    public FixedDice(double value) => this.value = value;
    public override double NextDouble() => value;
}
