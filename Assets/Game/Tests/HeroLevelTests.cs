using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

// Stage 4b: the hero's health and attack come from Session (Stats), XP levels it up with a gold column, "Seviye N!" and an
// arpeggio, and the skills stay locked until their level (review focus 2 and 4). EditMode runs no Unity messages: Awake and
// Update are called by hand.
public class HeroLevelTests
{
    class Dummy : MonoBehaviour, IHittable
    {
        public int lastDamage;
        public bool Alive => true;
        public int TakeHit(HitInfo hit) { lastDamage = hit.damage; return hit.damage; }
    }

    const string ControlsPath = "Assets/Game/Input/Controls.inputactions";

    GameObject hero, target;
    HeroCombat combat;
    SfxEar ear;

    static void Call(Object component, string message) =>
        component.GetType().GetMethod(message, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, null);

    [SetUp]
    public void Make()
    {
        Travel.NewRun(); // a fresh Session: level 1, iron sword, cloth armour
        ear = new SfxEar();
        MakeHero();
    }

    [TearDown]
    public void Clean()
    {
        Object.DestroyImmediate(hero);
        if (target != null) Object.DestroyImmediate(target);
        foreach (var o in Object.FindObjectsByType<SpriteFx>()) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<DamageNumber>()) Object.DestroyImmediate(o.gameObject);
        foreach (var o in Object.FindObjectsByType<HitStop>()) Object.DestroyImmediate(o.gameObject);
        Time.timeScale = 1f;
        Physics.IgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer, false);
        ear.Dispose();
        Travel.NewRun(); // no level leaks into the next test
    }

    void MakeHero()
    {
        if (hero != null) Object.DestroyImmediate(hero);
        hero = new GameObject("LevelTestHero") { layer = HeroCombat.HeroLayer };
        hero.transform.position = new Vector3(900f, 0f, 900f); // away from anything an open scene has at the origin
        var mover = hero.AddComponent<HeroMover>();
        hero.AddComponent<HeroAnimator>(); // faces world -Z
        hero.AddComponent<SpriteFlash>();
        var fx = hero.AddComponent<HitFx>();
        var so = new SerializedObject(fx);
        so.FindProperty("sprites").objectReferenceValue = AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset");
        so.ApplyModifiedPropertiesWithoutUndo();
        combat = hero.AddComponent<HeroCombat>();
        Call(mover, "Awake");
        Call(combat, "Awake"); // a scene's hero takes its stats from Session as it spawns
    }

    void Run(float seconds)
    {
        for (float t = 0f; t < seconds; t += 1f / 60f) combat.Tick(1f / 60f);
    }

    static void WearSteelSword()
    {
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.SteelSword));
        Assert.IsTrue(Session.Inventory.Equip(0));
    }

    [Test]
    public void AHeroSpawnsFullWithTheSessionsHealth()
    {
        Assert.AreEqual(100, combat.Health.Max, "level 1, cloth armour: as in 4a");
        Session.Progression.AddXp(300); // level 3
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.ChainArmor));
        Assert.IsTrue(Session.Inventory.Equip(0));
        MakeHero(); // the next scene's hero
        Assert.AreEqual(Stats.MaxHp(Session.Progression, Session.Inventory), combat.Health.Max);
        Assert.AreEqual(124 + Items.Get(ItemId.ChainArmor).Bonus, combat.Health.Max);
        Assert.AreEqual(combat.Health.Max, combat.Health.Current, "spawns full");
    }

    // review focus 2: level 3 and the steel sword: 10 + 2 x 2 + 5 = 19, read on every blow.
    [Test]
    public void ASwingHitsWithTheSessionsAttack()
    {
        Session.Progression.AddXp(300);
        WearSteelSword();
        Assert.AreEqual(19, Stats.Attack(Session.Progression, Session.Inventory));
        target = new GameObject("LevelTestTarget") { layer = HeroCombat.EnemyLayer };
        target.transform.position = hero.transform.position + new Vector3(0f, 0.5f, -1f);
        target.AddComponent<SphereCollider>().radius = 0.3f;
        Physics.SyncTransforms();
        var dummy = target.AddComponent<Dummy>();
        combat.Attack();
        Run(0.4f);
        Assert.AreEqual(Damage.Of(19, Tuning.ComboMultipliers[0]), dummy.lastDamage);
    }

    [Test]
    public void RefreshStatsKeepsTheHealthShare()
    {
        combat.Health.TakeDamage(20); // 80 of 100
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.ChainArmor));
        Assert.IsTrue(Session.Inventory.Equip(0));
        combat.RefreshStats();
        int max = Stats.MaxHp(Session.Progression, Session.Inventory);
        Assert.AreEqual(max, combat.Health.Max);
        Assert.AreEqual(Mathf.RoundToInt(max * 0.8f), combat.Health.Current, "80% stays 80%");
    }

    [Test]
    public void GainXpLevelsUpWithFullHealthAColumnTheTextAndOneSound()
    {
        combat.Health.TakeDamage(60);
        Assert.AreEqual(1, HeroCombat.GainXp(100));
        Assert.AreEqual(2, Session.Progression.Level);
        Assert.AreEqual(112, combat.Health.Max);
        Assert.AreEqual(112, combat.Health.Current, "a level fills the health");
        var column = Object.FindObjectsByType<SpriteFx>().Single(f => f.name == "LevelUp");
        Assert.AreSame(hero.transform, column.transform.parent, "the column follows the hero");
        Assert.Greater(combat.LevelUpLeft, 0f, "Seviye 2! shows (Hud draws it)");
        CollectionAssert.AreEqual(new[] { SfxId.LevelUp }, ear.Heard);

        Run(Tuning.LevelUpSeconds + 0.05f);
        Assert.AreEqual(0f, combat.LevelUpLeft);
        Assert.AreEqual(0, HeroCombat.GainXp(50), "no level, no show");
        CollectionAssert.AreEqual(new[] { SfxId.LevelUp }, ear.Heard);
    }

    [Test]
    public void TwoLevelsAtOnceShowOnce()
    {
        Assert.AreEqual(2, HeroCombat.GainXp(300)); // 100 to level 2, 200 to level 3
        Assert.AreEqual(3, Session.Progression.Level);
        Assert.AreEqual(124, combat.Health.Max);
        Assert.AreEqual(1, Object.FindObjectsByType<SpriteFx>().Count(f => f.name == "LevelUp"));
        CollectionAssert.AreEqual(new[] { SfxId.LevelUp }, ear.Heard);
    }

    [Test]
    public void GainXpWithoutAHeroOnlyRunsTheRule()
    {
        Object.DestroyImmediate(hero);
        Assert.AreEqual(1, HeroCombat.GainXp(100));
        Assert.AreEqual(2, Session.Progression.Level);
        Assert.AreEqual(0, Object.FindObjectsByType<SpriteFx>().Length);
    }

    [Test]
    public void ADeadHeroIsNotRaisedByALevel()
    {
        combat.TakeHit(new HitInfo { damage = 1000 });
        HeroCombat.GainXp(100);
        Assert.IsTrue(combat.Health.Dead);
        Assert.AreEqual(HeroCombat.CombatState.Dead, combat.State);
    }

    // review focus 4: dash at 2, spin at 4, power strike at 6; a locked skill is refused with the dull tick.
    [Test]
    public void SkillsCanBeLearnedAtTwoFourAndSix()
    {
        void Expect(int skill, bool works)
        {
            ear.Heard.Clear();
            combat.SkillCooldown(skill).Start(0f);
            combat.UseSkill(skill);
            Assert.AreEqual(works ? HeroCombat.CombatState.Skill : HeroCombat.CombatState.Free, combat.State, $"skill {skill} at level {Session.Progression.Level}");
            Assert.AreEqual(!works, combat.SkillCooldown(skill).Ready, "a locked skill starts no cooldown");
            if (works) Run(2f);
            else CollectionAssert.AreEqual(new[] { SfxId.PotionDeny }, ear.Heard, "refused with the tick");
        }

        for (int s = 0; s < 3; s++) Expect(s, false);
        HeroCombat.GainXp(100); // 2
        Expect(0, false);
        Assert.IsTrue(Session.Progression.Build.Learn(Skill.Dash, 2));
        Expect(0, true);
        Expect(1, false);
        Expect(2, false);
        HeroCombat.GainXp(200 + 300); // 4
        Assert.IsTrue(Session.Progression.Build.Learn(Skill.Spin, 4));
        Expect(1, true);
        Expect(2, false);
        HeroCombat.GainXp(400 + 500); // 6
        Assert.IsTrue(Session.Progression.Build.Learn(Skill.Power, 6));
        Expect(2, true);
    }

    [Test]
    public void ALockedSkillUnderAPanelIsSilent()
    {
        var owner = new GameObject("LevelTestPanel");
        try
        {
            UiLock.Take(owner);
            combat.UseSkill(0);
            CollectionAssert.IsEmpty(ear.Heard);
        }
        finally { Object.DestroyImmediate(owner); }
    }

    // review focus 4: keys 1-3 and the gamepad's shoulders go through the same lock.
    [Test]
    public void KeysAndGamepadAreLockedToo()
    {
        var input = new InputTestFixture();
        input.Setup();
        try
        {
            var kb = InputSystem.AddDevice<Keyboard>();
            var pad = InputSystem.AddDevice<Gamepad>();
            var refs = AssetDatabase.LoadAllAssetsAtPath(ControlsPath).OfType<InputActionReference>()
                .Where(r => (r.hideFlags & HideFlags.HideInHierarchy) == 0).ToList();
            var so = new SerializedObject(combat);
            for (int i = 1; i <= 3; i++) so.FindProperty("skill" + i).objectReferenceValue = refs.Single(r => r.name == "Player/Skill" + i);
            so.ApplyModifiedPropertiesWithoutUndo();
            Call(combat, "OnEnable");

            void PressAndUpdate(UnityEngine.InputSystem.Controls.ButtonControl button)
            {
                input.Press(button);
                Call(combat, "Update");
                input.Release(button);
            }

            foreach (var button in new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key,
                pad.leftShoulder, pad.rightShoulder, pad.buttonNorth, pad.dpad.right })
            {
                ear.Heard.Clear();
                PressAndUpdate(button);
                Assert.AreEqual(HeroCombat.CombatState.Free, combat.State, button.path);
                CollectionAssert.AreEqual(new[] { SfxId.PotionDeny }, ear.Heard, button.path);
            }

            HeroCombat.GainXp(100);
            Assert.IsTrue(Session.Progression.Build.Learn(Skill.Dash, 2));
            PressAndUpdate(kb.digit1Key);
            Assert.AreEqual(HeroCombat.CombatState.Skill, combat.State, "level 2: 1 dashes");
            Run(2f);
            combat.SkillCooldown(0).Start(0f);
            PressAndUpdate(pad.leftShoulder);
            Assert.AreEqual(HeroCombat.CombatState.Skill, combat.State, "and so does the left shoulder");
            Run(2f);
            Assert.IsTrue(Session.Progression.Build.Assign(3, Skill.Dash));
            PressAndUpdate(kb.digit4Key);
            Assert.AreEqual(HeroCombat.CombatState.Free, combat.State, "moving a skill preserves its cooldown");
            combat.SkillCooldown(Skill.Dash).Start(0f);
            PressAndUpdate(pad.dpad.right);
            Assert.AreEqual(HeroCombat.CombatState.Skill, combat.State, "the fourth slot uses the assigned skill");
            Call(combat, "OnDisable");
        }
        finally { input.TearDown(); }
    }
}
