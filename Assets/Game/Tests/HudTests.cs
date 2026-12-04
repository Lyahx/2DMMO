using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

// The HUD's layout (Hud.uxml) and what Hud draws from HeroCombat. The tree is cloned without a panel, so the checks read
// the styles Hud writes (art pixels), not a computed layout.
public class HudTests
{
    const string UxmlPath = "Assets/Game/UI/Hud.uxml";
    const int FillWidth = 60, CoverHeight = 16; // ui_hp_fill width, the slot's 16 x 16 icon area

    GameObject heroGo, hudGo;
    HeroCombat combat;
    Hud hud;
    VisualElement root;

    [SetUp]
    public void Make()
    {
        Session.Reset(); // level 1
        heroGo = new GameObject("HudTestHero");
        combat = heroGo.AddComponent<HeroCombat>();
        hudGo = new GameObject("HudTestHud");
        hud = hudGo.AddComponent<Hud>();
        root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath).Instantiate();
        hud.Attach(root);
    }

    [TearDown]
    public void Clean()
    {
        Object.DestroyImmediate(heroGo);
        Object.DestroyImmediate(hudGo);
        Session.Reset();
    }

    static float Px(StyleLength length)
    {
        Assert.AreEqual(LengthUnit.Pixel, length.value.unit);
        return length.value.value;
    }

    VisualElement Cover(string slot) => root.Q(slot).Q(className: "hud-cover");

    // Real time in frames: Refresh counts at most Travel.MaxStep a frame.
    void Run(float seconds)
    {
        for (float t = 0f; t < seconds - 1e-4f; t += Travel.MaxStep) hud.Refresh(Mathf.Min(Travel.MaxStep, seconds - t));
    }

    [Test]
    public void UxmlHasHealthBarAndFiveSlots()
    {
        Assert.IsNotNull(root.Q("hpFrame"));
        Assert.IsNotNull(root.Q("hpFill"));
        var slots = root.Query(className: "hud-slot").ToList();
        CollectionAssert.AreEqual(new[] { "slotDodge", "slotDash", "slotSpin", "slotPower", "slotPotion" }, slots.Select(s => s.name));
        CollectionAssert.AreEqual(new[] { "Space", "1", "2", "3", "Q" }, slots.Select(s => s.Q<Label>(className: "hud-key").text));
        foreach (var s in slots)
        {
            Assert.IsNotNull(s.Q(className: "hud-icon"), s.name);
            Assert.IsNotNull(s.Q(className: "hud-cover"), s.name);
            Assert.IsNotNull(s.Q(className: "hud-flash"), s.name);
        }
    }

    [Test]
    public void EHintStartsHidden()
    {
        var hint = root.Q<Label>("interactHint");
        Assert.IsNotNull(hint);
        Assert.AreEqual("E", hint.text);
        Assert.IsTrue(hint.ClassListContains("hud-key"), "styled like the slots' key labels");
        hud.Bind(combat);
        Assert.IsFalse(hint.visible, "no HeroInteract target");
    }

    [Test]
    public void BossBarSitsTopCentreAndStartsHidden()
    {
        var bar = root.Q("bossBar");
        Assert.IsNotNull(bar);
        Assert.IsNotNull(bar.Q("bossFrame"));
        Assert.IsNotNull(bar.Q("bossFill"));
        Assert.AreEqual("Ağaç Koruyucu", bar.Q<Label>("bossName").text);
        hud.Bind(combat);
        Assert.IsFalse(bar.visible, "no boss bound");
    }

    [Test]
    public void FillFollowsHealth()
    {
        hud.Bind(combat);
        Assert.AreEqual(FillWidth, Px(root.Q("hpFill").style.width));

        combat.Health.TakeDamage(combat.Health.Max / 2);
        hud.Refresh(0f);
        Assert.AreEqual(FillWidth / 2, Px(root.Q("hpFill").style.width), "50% health = half the bar");
    }

    [Test]
    public void CooldownCoversItsShareOfTheSlot()
    {
        Session.Progression.AddXp(1500); // level 6: no slot locked
        var spin = combat.SkillCooldown(1);
        spin.Start(2f);
        spin.Tick(1f); // Fraction01 0.5
        hud.Bind(combat);
        Assert.AreEqual(CoverHeight / 2, Px(Cover("slotSpin").style.height), "half the wait left = half the slot covered");
        foreach (var ready in new[] { "slotDodge", "slotDash", "slotPower" })
            Assert.AreEqual(0f, Px(Cover(ready).style.height), $"{ready} is ready: no cover");
    }

    [Test]
    public void SlotFlashesBrieflyWhenReady()
    {
        var flash = root.Q("slotDodge").Q(className: "hud-flash");
        combat.DodgeCooldown.Start(1f);
        hud.Bind(combat);
        Assert.IsFalse(flash.ClassListContains("hud-flash--on"), "no flash while cooling");

        combat.DodgeCooldown.Tick(1f);
        hud.Refresh(0.02f);
        Assert.IsTrue(flash.ClassListContains("hud-flash--on"), "flash the frame it becomes ready");
        Run(0.1f);
        Assert.IsTrue(flash.ClassListContains("hud-flash--on"), "still flashing at 0.12 s");
        Run(0.1f);
        Assert.IsFalse(flash.ClassListContains("hud-flash--on"), "flash over after ~0.15 s");
        Run(0.1f);
        Assert.IsFalse(flash.ClassListContains("hud-flash--on"), "staying ready does not flash again");
    }

    [Test]
    public void PotionSlotShowsTheCountFadesAtZeroAndCools()
    {
        Session.Reset();
        var count = root.Q("slotPotion").Q<Label>("potionCount");
        var icon = root.Q("iconPotion");
        hud.Bind(combat);
        Assert.AreEqual("3", count.text);
        Assert.IsFalse(icon.ClassListContains("hud-icon--empty"));
        Assert.IsFalse(Cover("slotPotion").visible);

        combat.Health.TakeDamage(50);
        Session.Potions.TryDrink(combat.Health);
        Session.Potions.Cooldown.Tick(Tuning.PotionCooldown / 2f);
        hud.Refresh(0f);
        Assert.AreEqual("2", count.text, "read from Session every frame");
        Assert.AreEqual(CoverHeight / 2, Px(Cover("slotPotion").style.height), "half the wait left = half the slot covered");

        for (int i = 0; i < 2; i++)
        {
            Session.Potions.Cooldown.Tick(Tuning.PotionCooldown);
            combat.Health.Tick(1f); // past the hurt invulnerability
            combat.Health.TakeDamage(50);
            Session.Potions.TryDrink(combat.Health);
        }
        Session.Potions.Cooldown.Tick(Tuning.PotionCooldown);
        hud.Refresh(0f);
        Assert.AreEqual("0", count.text);
        Assert.IsTrue(icon.ClassListContains("hud-icon--empty"), "faded at 0");
        Session.Reset();
    }

    // Stage 4b: the XP bar under the health bar, "Sv N" beside it; full at the level cap.
    [Test]
    public void XpBarAndLevelFollowTheSession()
    {
        var xp = root.Q("xpFill");
        var level = root.Q<Label>("levelText");
        Assert.IsNotNull(root.Q("xpFrame"));
        hud.Bind(combat);
        Assert.AreEqual(0f, Px(xp.style.width));
        Assert.AreEqual("Sv 1", level.text);

        Session.Progression.AddXp(150); // level 2, 50 of 200
        hud.Refresh(0f);
        Assert.AreEqual(FillWidth / 4, Px(xp.style.width), "a quarter of the way");
        Assert.AreEqual("Sv 2", level.text);

        Session.Progression.AddXp(100000);
        hud.Refresh(0f);
        Assert.AreEqual(FillWidth, Px(xp.style.width), "level 10: full");
        Assert.AreEqual("Sv 10", level.text);
    }

    // review focus 4 on screen: a locked skill's icon is dimmed under a small lock with its level; no cooldown shows; it flashes open.
    [Test]
    public void LockedSlotsDimTheirIconAndShowTheLevelUntilUnlocked()
    {
        var names = new[] { "slotDash", "slotSpin", "slotPower" };
        var levels = new[] { "Sv 2", "Sv 4", "Sv 6" };
        combat.SkillCooldown(0).Start(2f); // cooling: still no cover while locked
        hud.Bind(combat);
        for (int i = 0; i < 3; i++)
        {
            var slot = root.Q(names[i]);
            Assert.IsTrue(slot.Q(className: "hud-icon").ClassListContains("hud-icon--locked"), names[i]);
            Assert.IsTrue(slot.Q(className: "hud-lock").visible, names[i]);
            Assert.AreEqual(levels[i], slot.Q<Label>(className: "hud-lock-level").text);
            Assert.IsTrue(slot.Q<Label>(className: "hud-lock-level").visible, names[i]);
        }
        Assert.IsFalse(Cover("slotDash").visible, "no cooldown on a locked slot");
        Assert.IsNull(root.Q("slotDodge").Q(className: "hud-lock"), "the roll is never locked");

        combat.SkillCooldown(0).Start(0f);
        HeroCombat.GainXp(100); // level 2: the dash opens
        hud.Refresh(0.02f);
        var dash = root.Q("slotDash");
        Assert.IsFalse(dash.Q(className: "hud-icon").ClassListContains("hud-icon--locked"));
        Assert.IsFalse(dash.Q(className: "hud-lock").visible);
        Assert.IsFalse(dash.Q<Label>(className: "hud-lock-level").visible);
        Assert.IsTrue(dash.Q(className: "hud-flash").ClassListContains("hud-flash--on"), "a short flash as it opens");
        Assert.IsTrue(root.Q("slotSpin").Q(className: "hud-lock").visible, "the spin waits for 4");
        Run(0.2f);
        Assert.IsFalse(dash.Q(className: "hud-flash").ClassListContains("hud-flash--on"));
    }

    [Test]
    public void LevelUpTextShowsWhileTheHeroShowsIt()
    {
        var text = root.Q<Label>("levelUp");
        hud.Bind(combat);
        Assert.IsFalse(text.visible);
        HeroCombat.GainXp(300); // two levels: the last one is written
        hud.Refresh(0f);
        Assert.IsTrue(text.visible);
        Assert.AreEqual("Seviye 3!", text.text);
        combat.Tick(Tuning.LevelUpSeconds + 0.05f);
        hud.Refresh(0f);
        Assert.IsFalse(text.visible);
    }

    [TestCase(360, 1)]
    [TestCase(719, 1)]
    [TestCase(720, 2)]
    [TestCase(857, 2)] // the Editor's Free Aspect Game view
    [TestCase(1080, 3)]
    [TestCase(1440, 4)]
    [TestCase(200, 1)]
    public void ScaleIsAWholeNumber(int height, int expected) => Assert.AreEqual(expected, Hud.ScaleFor(height));
}
