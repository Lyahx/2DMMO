using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// The potion on Q (HeroCombat.DrinkPotion, review focus 4): heals 40% from Session.Potions with a green glow, a green
// number and a gulp; anything the bag refuses gets a dull tick; a panel swallows the press. EditMode: Time.frameCount
// stays 0, so a released UiLock holds for the rest of the test: the lock test takes it last and TearDown clears it.
public class PotionTests
{
    GameObject hero;
    HeroCombat combat;
    SfxEar ear;

    [SetUp]
    public void Make()
    {
        Travel.NewRun(); // a fresh Session (3 potions) and UiLock
        ear = new SfxEar();
        hero = MakeHero();
        combat = hero.GetComponent<HeroCombat>();
    }

    [TearDown]
    public void Clean()
    {
        Object.DestroyImmediate(hero);
        foreach (var o in Object.FindObjectsByType<SpriteFx>()) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<DamageNumber>()) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<HitStop>()) Object.DestroyImmediate(o.gameObject);
        Time.timeScale = 1f;
        ear.Dispose();
        Travel.NewRun();
    }

    static GameObject MakeHero()
    {
        var go = new GameObject("PotionTestHero");
        go.transform.position = new Vector3(500f, 0f, 500f); // away from anything an open scene has at the origin
        go.AddComponent<HeroMover>();
        go.AddComponent<HeroAnimator>();
        go.AddComponent<SpriteFlash>();
        var fx = go.AddComponent<HitFx>();
        var so = new SerializedObject(fx);
        so.FindProperty("sprites").objectReferenceValue = AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset");
        so.ApplyModifiedPropertiesWithoutUndo();
        go.AddComponent<HeroCombat>();
        return go;
    }

    void Run(float seconds)
    {
        for (float t = 0f; t < seconds; t += 1f / 60f) combat.Tick(1f / 60f);
    }

    [Test]
    public void QHealsFortyPercentWithGlowNumberAndGulp()
    {
        combat.Health.TakeDamage(60);
        combat.DrinkPotion();
        Assert.AreEqual(80, combat.Health.Current, "40% of 100");
        Assert.AreEqual(2, Session.Potions.Count);
        CollectionAssert.AreEqual(new[] { SfxId.PotionDrink }, ear.Heard);
        var glow = Object.FindObjectsByType<SpriteFx>().Single(f => f.name == "Heal");
        Assert.AreSame(hero.transform, glow.transform.parent, "the glow moves with the hero");
        var number = Object.FindObjectsByType<DamageNumber>().Single();
        var digits = number.GetComponentsInChildren<SpriteRenderer>();
        Assert.AreEqual(2, digits.Length, "40");
        Assert.Greater(digits[0].color.g, digits[0].color.r, "green");
    }

    [Test]
    public void FullHealthOrNoPotionsRefusesWithATick()
    {
        combat.DrinkPotion();
        Assert.AreEqual(3, Session.Potions.Count, "full health: none spent");
        CollectionAssert.AreEqual(new[] { SfxId.PotionDeny }, ear.Heard);

        for (int i = 0; i < 3; i++)
        {
            combat.Health.TakeDamage(30);
            combat.DrinkPotion();
            Run(Tuning.PotionCooldown + 0.05f); // also past the hurt invulnerability
        }
        Assert.AreEqual(0, Session.Potions.Count);
        combat.Health.TakeDamage(30);
        int hp = combat.Health.Current;
        ear.Heard.Clear();
        int glows = Object.FindObjectsByType<SpriteFx>().Length;
        combat.DrinkPotion();
        Assert.AreEqual(hp, combat.Health.Current, "no potions: no heal");
        Assert.AreEqual(0, Session.Potions.Count);
        CollectionAssert.AreEqual(new[] { SfxId.PotionDeny }, ear.Heard);
        Assert.AreEqual(glows, Object.FindObjectsByType<SpriteFx>().Length, "no glow for a refusal");
    }

    [Test]
    public void OneSecondCooldownTicksWithTheHero()
    {
        combat.Health.TakeDamage(90);
        combat.DrinkPotion();
        combat.DrinkPotion();
        Assert.AreEqual(2, Session.Potions.Count, "the second press is still cooling");
        Assert.AreEqual(SfxId.PotionDeny, ear.Heard.Last());

        Run(Tuning.PotionCooldown - 0.1f);
        combat.DrinkPotion();
        Assert.AreEqual(2, Session.Potions.Count, "0.9 s: still cooling");
        Run(0.15f);
        combat.DrinkPotion();
        Assert.AreEqual(1, Session.Potions.Count, "1 s later it drinks: HeroCombat.Tick ticks the bag");
        Assert.AreEqual(SfxId.PotionDrink, ear.Heard.Last());
    }

    [Test]
    public void NotWhileSwingingRollingOrDead()
    {
        combat.Health.TakeDamage(50);
        combat.Attack();
        Assert.AreEqual(HeroCombat.CombatState.Swing, combat.State);
        combat.DrinkPotion();
        Run(1f);
        combat.Dodge();
        Assert.AreEqual(HeroCombat.CombatState.Dodge, combat.State);
        combat.DrinkPotion();
        Run(1f);
        combat.TakeHit(new HitInfo { damage = 1000 });
        Assert.AreEqual(HeroCombat.CombatState.Dead, combat.State);
        combat.DrinkPotion();
        Assert.AreEqual(3, Session.Potions.Count, "nothing drunk");
        Assert.AreEqual(3, ear.Heard.Count(id => id == SfxId.PotionDeny), "each press refused with the tick");
        Assert.IsFalse(ear.Heard.Contains(SfxId.PotionDrink));
    }

    [Test]
    public void APanelSwallowsThePressSilently()
    {
        var owner = new GameObject("PotionTestPanel");
        try
        {
            combat.Health.TakeDamage(50);
            UiLock.Take(owner);
            combat.DrinkPotion();
            Assert.AreEqual(50, combat.Health.Current);
            Assert.AreEqual(3, Session.Potions.Count);
            CollectionAssert.IsEmpty(ear.Heard, "not even the refusal tick");
        }
        finally { Object.DestroyImmediate(owner); }
        combat.DrinkPotion(); // a destroyed owner holds nothing (and sets no release frame)
        Assert.AreEqual(2, Session.Potions.Count, "panel gone: it drinks");
    }

    // EditMode loads no scene: a new hero in the next scene drinks from the same Session bag.
    [Test]
    public void CountCarriesToTheNextScenesHero()
    {
        combat.Health.TakeDamage(50);
        combat.DrinkPotion();
        Object.DestroyImmediate(hero);

        hero = MakeHero();
        combat = hero.GetComponent<HeroCombat>();
        Assert.AreEqual(2, Session.Potions.Count);
        combat.Health.TakeDamage(50);
        Run(Tuning.PotionCooldown + 0.05f);
        combat.DrinkPotion();
        Assert.AreEqual(1, Session.Potions.Count);
    }
}
