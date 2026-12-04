using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Hit-stop, sword trail, spark, damage numbers. Time.timeScale must never be left off 1 (review focus 1).
public class HitFeelTests
{
    public class Dummy : MonoBehaviour, IHittable // public: also used as the stand-in enemy in Play checks
    {
        public int hits, lastDamage;
        public bool Alive => true;
        public int TakeHit(HitInfo hit) { hits++; lastDamage = hit.damage; return hit.damage; }
    }

    GameObject hero, target, stopOwner;
    HeroCombat combat;
    FxSprites sprites;

    static void Call(Object component, string message, params object[] args) =>
        component.GetType().GetMethod(message, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, args);

    [SetUp]
    public void Setup()
    {
        sprites = AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset");
        Assert.IsNotNull(sprites);
        hero = new GameObject("HitFeelHero");
        hero.transform.position = new Vector3(500f, 0f, 500f); // away from anything an open scene has at the origin
        hero.AddComponent<HeroMover>();
        hero.AddComponent<HeroAnimator>(); // faces world -Z
        var fx = hero.AddComponent<HitFx>();
        var so = new SerializedObject(fx);
        so.FindProperty("sprites").objectReferenceValue = sprites;
        so.ApplyModifiedPropertiesWithoutUndo();
        combat = hero.AddComponent<HeroCombat>();
    }

    [TearDown]
    public void Clean()
    {
        Object.DestroyImmediate(hero);
        if (target != null) Object.DestroyImmediate(target);
        if (stopOwner != null) Object.DestroyImmediate(stopOwner);
        foreach (var o in Object.FindObjectsByType<HitStop>()) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<SpriteFx>()) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<DamageNumber>()) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<Pickup>()) Object.DestroyImmediate(o.gameObject); // kills drop loot and XP (Stage 4b)
        Session.Reset();
        Time.timeScale = 1f;
        Physics.IgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer, false);
    }

    HitStop NewStop()
    {
        stopOwner = new GameObject("TestHitStop");
        return stopOwner.AddComponent<HitStop>();
    }

    Dummy PlaceTarget(bool withFlash = false)
    {
        target = new GameObject("HitFeelTarget") { layer = HeroCombat.EnemyLayer };
        target.transform.position = hero.transform.position + new Vector3(0f, 0.5f, -1f);
        target.AddComponent<SphereCollider>().radius = 0.3f;
        if (withFlash)
        {
            var body = new GameObject("Body");
            body.transform.SetParent(target.transform, false);
            body.AddComponent<SpriteRenderer>();
            target.AddComponent<SpriteFlash>();
        }
        Physics.SyncTransforms();
        return target.AddComponent<Dummy>();
    }

    // Ticks the hero until the dummy has taken one more hit.
    void RunToNextHit(Dummy dummy)
    {
        int before = dummy.hits;
        for (int i = 0; i < 120 && dummy.hits == before; i++) combat.Tick(1f / 60f);
        Assert.AreEqual(before + 1, dummy.hits);
    }

    // ---- HitStop: the scale always comes back (review focus 1) ----

    [Test]
    public void HitStopFreezesThenReturnsTheScale()
    {
        var stop = NewStop();
        stop.Add(0.05f);
        Assert.AreEqual(0f, Time.timeScale);
        stop.Tick(0.04f);
        Assert.AreEqual(0f, Time.timeScale);
        stop.Tick(0.02f);
        Assert.AreEqual(1f, Time.timeScale);
        Assert.AreEqual(0f, stop.Remaining);
    }

    [Test]
    public void HitStopReturnsTheScaleWhenDisabledMidFreeze()
    {
        var stop = NewStop();
        stop.Add(0.08f);
        Call(stop, "OnDisable");
        Assert.AreEqual(1f, Time.timeScale);
        Assert.AreEqual(0f, stop.Remaining);
    }

    [Test]
    public void HitStopReturnsTheScaleWhenASceneUnloads()
    {
        var stop = NewStop();
        stop.Add(0.08f);
        Call(stop, "OnSceneUnloaded", default(Scene));
        Assert.AreEqual(1f, Time.timeScale);
    }

    [Test]
    public void OverlappingRequestsKeepTheLongest()
    {
        var stop = NewStop();
        stop.Add(0.05f);
        stop.Add(0.08f);
        stop.Tick(0.06f);
        Assert.AreEqual(0f, Time.timeScale, "the longer request still runs");
        stop.Tick(0.03f);
        Assert.AreEqual(1f, Time.timeScale);

        stop.Add(0.08f);
        stop.Add(0.05f); // a shorter one must not cut the running freeze short
        stop.Tick(0.06f);
        Assert.AreEqual(0f, Time.timeScale);
        stop.Tick(0.03f);
        Assert.AreEqual(1f, Time.timeScale);
    }

    [Test]
    public void HitStopIgnoresNothingRequests()
    {
        var stop = NewStop();
        stop.Add(0f);
        stop.Add(-1f);
        Assert.AreEqual(1f, Time.timeScale);
    }

    [Test]
    public void StaticRequestFindsOrCreatesOneOwner()
    {
        HitStop.Request(0.05f);
        HitStop.Request(0.08f);
        Assert.AreEqual(1, Object.FindObjectsByType<HitStop>().Length);
        Assert.AreEqual(0f, Time.timeScale);
        Assert.AreEqual(0.08f, Object.FindAnyObjectByType<HitStop>().Remaining, 1e-5f);
    }

    // ---- hit-stop from the swing ----

    [Test]
    public void ALandedHitFreezesBrieflyAndTheThirdHitLonger()
    {
        var dummy = PlaceTarget();
        combat.Attack();
        RunToNextHit(dummy);
        Assert.AreEqual(0, combat.ComboStep);
        Assert.AreEqual(0f, Time.timeScale);
        Assert.AreEqual(Tuning.HitStopNormal, Object.FindAnyObjectByType<HitStop>().Remaining, 1e-5f);
        Object.FindAnyObjectByType<HitStop>().Tick(1f);

        combat.Attack(); // queued mid-swing: the second swing's blow lands
        RunToNextHit(dummy);
        Assert.AreEqual(1, combat.ComboStep);
        Assert.AreEqual(Tuning.HitStopNormal, Object.FindAnyObjectByType<HitStop>().Remaining, 1e-5f);
        Object.FindAnyObjectByType<HitStop>().Tick(1f);

        combat.Attack();
        RunToNextHit(dummy);
        Assert.AreEqual(2, combat.ComboStep);
        Assert.AreEqual(Tuning.HitStopHeavy, Object.FindAnyObjectByType<HitStop>().Remaining, 1e-5f);
    }

    [Test]
    public void AMissedSwingDoesNotFreeze()
    {
        combat.Attack();
        for (int i = 0; i < 40; i++) combat.Tick(1f / 60f);
        Assert.AreEqual(1f, Time.timeScale);
        Assert.AreEqual(0, Object.FindObjectsByType<HitStop>().Length);
    }

    // ---- sword trail: flat, along the world facing ----

    [TestCase(1f, 0f, 0f), TestCase(-1f, 0f, 0f), TestCase(0f, 0f, 1f), TestCase(0f, 0f, -1f), TestCase(1f, 0f, 1f), TestCase(-1f, 0f, 1f)]
    public void SlashLiesFlatAndPointsAlongTheFacing(float x, float y, float z)
    {
        var facing = new Vector3(x, y, z).normalized;
        var rotation = HitFx.SlashRotation(facing);
        Assert.Less(Vector3.Distance(rotation * Vector3.right, facing), 1e-4f, "front of the art goes along the facing");
        Assert.Less(Vector3.Distance(rotation * Vector3.back, Vector3.up), 1e-4f, "the art's face looks up");
    }

    // The trail shows when the blow lands (swing frame 1), not at the start while the sword is still raised.
    [Test]
    public void TheBlowShowsTheTrailOfItsStepAtTheHeroFacing()
    {
        combat.Attack();
        for (int i = 0; i < 3; i++) combat.Tick(1f / 60f);
        Assert.AreEqual(0, Object.FindObjectsByType<SpriteFx>().Length, "nothing while the sword is raised");
        for (int i = 0; i < 5; i++) combat.Tick(1f / 60f);
        var slash = Object.FindObjectsByType<SpriteFx>().Single();
        Assert.AreSame(sprites.slash[0], slash.GetComponent<SpriteRenderer>().sprite);
        Assert.Less(Vector3.Distance(slash.transform.rotation * Vector3.right, Vector3.back), 1e-4f);
        Assert.AreEqual(hero.transform.position.x, slash.transform.position.x, 1e-4f);
        Assert.AreEqual(Tuning.SlashHeight, slash.transform.position.y - hero.transform.position.y, 1e-4f);
        Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, slash.GetComponent<SpriteRenderer>().shadowCastingMode);
        slash.Tick(Tuning.SlashSeconds - 0.01f);
        Assert.IsFalse(slash.Done);
        slash.Tick(0.02f);
        Assert.IsTrue(slash.Done);
    }

    [Test]
    public void SparkPlaysItsFourFramesOnce()
    {
        var spark = hero.GetComponent<HitFx>().Spark(Vector3.zero).GetComponent<SpriteFx>();
        var renderer = spark.GetComponent<SpriteRenderer>();
        Assert.AreSame(sprites.spark[0], renderer.sprite);
        float quarter = Tuning.SparkSeconds / 4f;
        for (int i = 1; i < 4; i++)
        {
            spark.Tick(quarter);
            Assert.AreSame(sprites.spark[i], renderer.sprite, $"frame {i}");
        }
        Assert.IsFalse(spark.Done);
        spark.Tick(quarter);
        Assert.IsTrue(spark.Done);
        Assert.AreSame(sprites.spark[3], renderer.sprite, "holds the last frame");
    }

    // ---- damage numbers ----

    [Test]
    public void DigitsComeOutInReadingOrder()
    {
        CollectionAssert.AreEqual(new[] { 7 }, DamageNumber.DigitsOf(7));
        CollectionAssert.AreEqual(new[] { 1, 2, 0 }, DamageNumber.DigitsOf(120));
        CollectionAssert.AreEqual(new[] { 0 }, DamageNumber.DigitsOf(0));
        CollectionAssert.AreEqual(new[] { 5 }, DamageNumber.DigitsOf(-5));
    }

    [Test]
    public void ANumberLaysItsDigitsLeftToRightAroundItsCentre()
    {
        var go = hero.GetComponent<HitFx>().Number(1604, new Vector3(2f, 3f, 4f), Color.red);
        var digits = go.GetComponentsInChildren<SpriteRenderer>().OrderBy(r => r.transform.localPosition.x).ToArray();
        CollectionAssert.AreEqual(new[] { 1, 6, 0, 4 }, digits.Select(r => System.Array.IndexOf(sprites.digits, r.sprite)).ToArray());
        Assert.AreEqual(0f, digits.Average(r => r.transform.localPosition.x), 1e-4f);
        foreach (var r in digits) Assert.AreEqual(Color.red, r.color);
    }

    [Test]
    public void ANumberRisesAndFadesThenIsDone()
    {
        var go = hero.GetComponent<HitFx>().Number(12, new Vector3(2f, 3f, 4f), Color.white);
        var number = go.GetComponent<DamageNumber>();
        var renderer = go.GetComponentInChildren<SpriteRenderer>();
        number.Tick(Tuning.NumberSeconds / 2f);
        Assert.Greater(go.transform.position.y, 3f);
        Assert.Less(go.transform.position.y, 3f + Tuning.NumberRise);
        Assert.AreEqual(1f, renderer.color.a, 1e-4f, "still opaque at half time");
        Assert.IsFalse(number.Done);
        number.Tick(Tuning.NumberSeconds / 2f);
        Assert.AreEqual(3f + Tuning.NumberRise, go.transform.position.y, 1e-4f);
        Assert.AreEqual(0f, renderer.color.a, 1e-4f);
        Assert.IsTrue(number.Done);
    }

    // ---- wiring: what a landed blow and a hurt hero show ----

    [Test]
    public void ALandedBlowShowsASparkAndTheDamageAndFlashesTheTargetWhite()
    {
        var dummy = PlaceTarget(withFlash: true);
        combat.Attack();
        for (int i = 0; i < 20; i++) combat.Tick(1f / 60f);
        Assert.AreEqual(1, dummy.hits);

        Assert.AreEqual(1, Object.FindObjectsByType<SpriteFx>().Count(s => s.GetComponent<SpriteRenderer>().sprite == sprites.spark[0]));
        var number = Object.FindObjectsByType<DamageNumber>().Single();
        var shown = number.GetComponentsInChildren<SpriteRenderer>().OrderBy(r => r.transform.localPosition.x)
            .Select(r => System.Array.IndexOf(sprites.digits, r.sprite)).ToArray();
        CollectionAssert.AreEqual(DamageNumber.DigitsOf(dummy.lastDamage), shown);
        Assert.AreEqual(Color.white, number.GetComponentInChildren<SpriteRenderer>().color);

        var block = new MaterialPropertyBlock();
        target.GetComponentInChildren<SpriteRenderer>().GetPropertyBlock(block);
        Assert.AreEqual(Tuning.EnemyFlashPeak, block.GetFloat("_FlashAmount"), 1e-4f);
        Assert.AreEqual(Color.white, block.GetColor("_FlashColor"));
    }

    [Test]
    public void AHurtHeroReturnsTheAppliedDamageAndShowsItInRed()
    {
        int dealt = combat.TakeHit(new HitInfo { damage = 8, from = hero.transform.position + Vector3.forward });
        Assert.AreEqual(8, dealt);
        var color = Object.FindObjectsByType<DamageNumber>().Single().GetComponentInChildren<SpriteRenderer>().color;
        Assert.Greater(color.r, color.g + 0.3f);
        Assert.Greater(color.r, color.b + 0.3f);

        // just hurt: the invulnerability window takes nothing and shows nothing
        Assert.AreEqual(0, combat.TakeHit(new HitInfo { damage = 8, from = hero.transform.position + Vector3.forward }));
        Assert.AreEqual(1, Object.FindObjectsByType<DamageNumber>().Length);
    }
}
