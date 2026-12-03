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

    GameObject heroGo, bossGo, hudGo;
    HeroCombat hero;
    Boss boss;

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
        foreach (var go in new[] { heroGo, bossGo, hudGo }) if (go != null) Object.DestroyImmediate(go);
        foreach (var m in Object.FindObjectsByType<GroundMarker>()) Object.DestroyImmediate(m.gameObject);
        foreach (var o in Object.FindObjectsByType<HitStop>()) Object.DestroyImmediate(o.gameObject);
        Time.timeScale = 1f;
        Physics.IgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer, false);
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

    // The hero walks up: the first Tick wakes the boss and the mark appears.
    void Wake(BossPattern pattern, Vector3 heroAt)
    {
        Dice(pattern);
        PlaceHero(heroAt);
        boss.Tick(Dt);
        Assert.AreEqual(BossState.Telegraph, boss.State);
        Assert.AreEqual(pattern, boss.Pattern);
    }

    static int Live => Object.FindObjectsByType<GroundMarker>().Length;
    int HeroHp => hero.Health.Current;

    [Test]
    public void WakesOnlyWhenTheHeroComesNear()
    {
        Ticks(10);
        Assert.AreEqual(BossState.Idle, boss.State);
        Assert.AreEqual(0, Live);
        PlaceHero(Home + new Vector3(0f, 0f, -(Tuning.BossWakeRange + 0.5f)));
        Ticks(10);
        Assert.AreEqual(BossState.Idle, boss.State);
        PlaceHero(Home + new Vector3(0f, 0f, -(Tuning.BossWakeRange - 0.5f)));
        boss.Tick(Dt);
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

    [Test]
    public void RoarsOnceAtHalfHealth()
    {
        int roars = 0;
        boss.Roared += () => roars++;
        Wake(BossPattern.Cone, Away - new Vector3(0f, 0f, 1f)); // awake, out of every area
        Assert.AreEqual(Tuning.BossHp / 2, boss.TakeHit(new HitInfo { damage = Tuning.BossHp / 2 }));
        Ticks(60);
        Assert.AreEqual(1, roars);
        Assert.AreEqual(2, boss.Brain.Phase);
        boss.TakeHit(new HitInfo { damage = 100 });
        Ticks(300);
        Assert.AreEqual(1, roars, "once");
    }

    [Test]
    public void DeathClearsTheMarksAndTheColliders()
    {
        int deaths = 0;
        boss.Died += () => deaths++;
        Wake(BossPattern.Rain, Front);
        Assert.Greater(Live, 0);
        Assert.AreEqual(Tuning.BossHp, boss.TakeHit(new HitInfo { damage = Tuning.BossHp }));
        Assert.AreEqual(BossState.Dead, boss.State);
        Assert.IsFalse(boss.Alive);
        Assert.AreEqual(0, Live);
        Assert.IsTrue(bossGo.GetComponentsInChildren<Collider>(true).All(c => !c.enabled));
        Assert.AreEqual(1, deaths);
        Assert.AreEqual(0, boss.TakeHit(new HitInfo { damage = 10 }));
        Ticks(120);
        Assert.AreEqual(BossState.Dead, boss.State);
        Assert.AreEqual(0, Live);
        Assert.AreEqual(Tuning.HeroMaxHp, HeroHp);
        Assert.AreEqual(1, deaths);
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
    public void ResetFightRefillsClearsAndHidesTheBar()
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
        Assert.AreEqual(Mathf.CeilToInt(BossFillWidth * 500f / 800f), root.Q("bossFill").style.width.value.value);

        boss.ResetFight();
        hud.Refresh(0f);
        Assert.AreEqual(BossState.Idle, boss.State);
        Assert.AreEqual(Tuning.BossHp, boss.Health.Current);
        Assert.AreEqual(1, boss.Brain.Phase);
        Assert.AreEqual(0, Live);
        Assert.IsFalse(bar.visible, "reset hides the bar");

        boss.Tick(Dt); // the hero is still near: a new fight
        Assert.AreEqual(BossState.Telegraph, boss.State);
        boss.TakeHit(new HitInfo { damage = Tuning.BossHp });
        hud.Refresh(0f);
        Assert.IsFalse(bar.visible, "death hides the bar");
        boss.ResetFight();
        Assert.AreEqual(BossState.Dead, boss.State, "a dead boss stays dead (review focus 3)");
    }

    [Test]
    public void HeroDeathResetsTheFight()
    {
        var respawn = heroGo.AddComponent<HeroRespawn>();
        Wake(BossPattern.Rain, Front);
        boss.TakeHit(new HitInfo { damage = 100 });
        hero.TakeHit(new HitInfo { damage = 500 });
        typeof(HeroRespawn).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(respawn, null);
        Assert.AreEqual(BossState.Idle, boss.State);
        Assert.AreEqual(Tuning.BossHp, boss.Health.Current);
        Assert.AreEqual(0, Live);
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
}
