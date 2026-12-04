using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

public class HeroCombatTests
{
    // A stand-in enemy: counts the hits it takes.
    class Dummy : MonoBehaviour, IHittable
    {
        public int hits, lastDamage;
        public bool Alive => true;
        public int TakeHit(HitInfo hit) { hits++; lastDamage = hit.damage; return hit.damage; }
    }

    GameObject hero, target;
    HeroCombat combat;
    HeroAnimator animator;

    // EditMode never runs Unity's messages for a plain component: call them the way Unity would.
    static void Call(Object component, string message) =>
        component.GetType().GetMethod(message, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, null);

    void Run(float seconds)
    {
        for (float t = 0f; t < seconds; t += 1f / 60f) combat.Tick(1f / 60f);
    }

    [SetUp]
    public void MakeHero()
    {
        hero = new GameObject("CombatTestHero");
        hero.transform.position = new Vector3(500f, 0f, 500f); // away from anything an open scene has at the origin
        hero.AddComponent<HeroMover>();
        animator = hero.AddComponent<HeroAnimator>(); // faces world -Z (towards the camera at yaw 0)
        hero.AddComponent<SpriteFlash>();
        combat = hero.AddComponent<HeroCombat>();
    }

    [TearDown]
    public void Clean()
    {
        Object.DestroyImmediate(hero);
        if (target != null) Object.DestroyImmediate(target);
        Physics.IgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer, false); // project setting: never leave it on
        // a landed swing requests a hit-stop that nothing ticks in EditMode: never leave time frozen (final review)
        foreach (var o in Object.FindObjectsByType<HitStop>()) Object.DestroyImmediate(o.gameObject);
        Time.timeScale = 1f;
        foreach (var o in Object.FindObjectsByType<Pickup>()) Object.DestroyImmediate(o.gameObject); // kills drop loot and XP (Stage 4b)
        Session.Reset();
    }

    Dummy PlaceTarget(Vector3 offset)
    {
        target = new GameObject("CombatTestTarget") { layer = HeroCombat.EnemyLayer };
        target.transform.position = hero.transform.position + offset + Vector3.up * 0.5f;
        target.AddComponent<SphereCollider>().radius = 0.3f;
        Physics.SyncTransforms();
        return target.AddComponent<Dummy>();
    }

    // ---- hit area: HitRange to the target's surface, 120 degree arc, always in world space ----

    const float R = DioramaSceneBuilder.SmallBodyRadius; // the slime's and the archer's body, the smallest a swing meets

    // Stage 2 spec: 1.4 from the hero to the centre of the smallest enemy, measured with its real body as Strike sees it.
    [Test]
    public void SmallestBodyIsInReachAtOnePointFourToItsCentre()
    {
        target = new GameObject("CombatTestTarget");
        var cc = target.AddComponent<CharacterController>();
        cc.radius = DioramaSceneBuilder.SmallBodyRadius;
        Physics.SyncTransforms();
        float r = Mathf.Min(cc.bounds.extents.x, cc.bounds.extents.z);
        Assert.IsTrue(HeroCombat.InHitArc(Vector3.forward, new Vector3(0f, 0f, 1.39f), r), "in reach at 1.4");
        Assert.IsFalse(HeroCombat.InHitArc(Vector3.forward, new Vector3(0f, 0f, 1.45f), r), "not much further");
    }

    [Test]
    public void HitArcTakesTheFrontOnly()
    {
        var forward = Vector3.forward;
        Assert.IsTrue(HeroCombat.InHitArc(forward, new Vector3(Mathf.Sin(59f * Mathf.Deg2Rad), 0f, Mathf.Cos(59f * Mathf.Deg2Rad)) * 1.3f, R));
        Assert.IsTrue(HeroCombat.InHitArc(forward, new Vector3(0f, 0.5f, 1.3f), R), "height does not count");
        Assert.IsFalse(HeroCombat.InHitArc(forward, new Vector3(0f, 0f, -1f), R), "behind");
        Assert.IsFalse(HeroCombat.InHitArc(forward, new Vector3(Mathf.Sin(70f * Mathf.Deg2Rad), 0f, Mathf.Cos(70f * Mathf.Deg2Rad)), R), "outside the arc");
        Assert.IsFalse(HeroCombat.InHitArc(forward, new Vector3(0f, 0f, 2f), R), "too far");
    }

    // W at camera yaw 90 walks (and so faces) world +X: the hit goes there, not to the old screen-up (+Z).
    [Test]
    public void HitArcFollowsTheWorldFacingAfterTheCameraTurns()
    {
        var facing = HeroMover.CameraRelativeMove(Vector2.up, 90f);
        Assert.IsTrue(HeroCombat.InHitArc(facing, new Vector3(1.2f, 0f, 0f), R));
        Assert.IsFalse(HeroCombat.InHitArc(facing, new Vector3(0f, 0f, 1.2f), R));
    }

    [Test]
    public void SwingHitsATargetInFrontOnce()
    {
        var dummy = PlaceTarget(new Vector3(0f, 0f, -1f));
        combat.Attack();
        Run(0.05f);
        Assert.AreEqual(0, dummy.hits, "the hit lands 35% into the swing, not at once");
        Run(0.3f);
        Assert.AreEqual(1, dummy.hits);
        Assert.AreEqual(Damage.Of(Tuning.HeroAttack, Tuning.ComboMultipliers[0]), dummy.lastDamage);
    }

    [Test]
    public void LeftMouseButtonHitsASlimeAfterDialogIsDisabled()
    {
        const string path = "Assets/Game/Input/Controls.inputactions";
        Session.Reset();
        var input = new InputTestFixture();
        input.Setup();
        InputActionAsset controls = null;
        InputActionReference attack = null;
        try
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            controls = Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>(path));
            attack = InputActionReference.Create(controls.FindAction("Player/Attack", throwIfNotFound: true));
            var fields = new SerializedObject(combat);
            fields.FindProperty("attack").objectReferenceValue = attack;
            fields.ApplyModifiedPropertiesWithoutUndo();
            Call(combat, "OnEnable");

            var hud = new GameObject("CombatTestHUD");
            try
            {
                var dialog = hud.AddComponent<DialogBox>();
                var dialogFields = new SerializedObject(dialog);
                dialogFields.FindProperty("click").objectReferenceValue = attack;
                dialogFields.ApplyModifiedPropertiesWithoutUndo();
                Call(dialog, "OnEnable");
                Call(dialog, "OnDisable");
                Assert.IsTrue(attack.action.enabled, "disabling the dialog must leave the hero's Attack enabled");
            }
            finally { Object.DestroyImmediate(hud); }

            target = new GameObject("CombatTestSlime") { layer = HeroCombat.EnemyLayer };
            target.transform.position = hero.transform.position + Vector3.back;
            var slime = target.AddComponent<Enemy>();
            var body = target.GetComponent<CharacterController>();
            body.radius = R;
            body.height = 0.8f;
            body.center = new Vector3(0f, 0.4f, 0f);
            Physics.SyncTransforms();
            int before = slime.Health.Current;

            input.Press(mouse.leftButton);
            Assert.IsTrue(attack.action.WasPressedThisFrame());
            Call(combat, "Update");
            Assert.AreEqual(HeroCombat.CombatState.Swing, combat.State);
            input.Release(mouse.leftButton);
            Run(Tuning.SwingDurations[0]);

            int damage = Damage.Of(Stats.Attack(Session.Progression, Session.Inventory), Tuning.ComboMultipliers[0]);
            Assert.AreEqual(before - damage, slime.Health.Current);
        }
        finally
        {
            if (attack != null) Call(combat, "OnDisable");
            Object.DestroyImmediate(attack);
            Object.DestroyImmediate(controls);
            input.TearDown();
        }
    }

    // Small bodies keep about the old 1.4 centre-to-centre reach; a big one (the boss) is hit from its side.
    [Test]
    public void SwingReachIsMeasuredToTheTargetsSurface()
    {
        var dummy = PlaceTarget(new Vector3(0f, 0f, -(Tuning.HitRange + 0.25f))); // a 0.3 sphere: its side 0.95 away
        combat.Attack();
        Run(0.35f);
        Assert.AreEqual(1, dummy.hits);
    }

    [Test]
    public void SwingMissesATargetWhoseSurfaceIsOutOfReach()
    {
        var dummy = PlaceTarget(new Vector3(0f, 0f, -(Tuning.HitRange + 0.4f))); // its side 1.1 away
        combat.Attack();
        Run(0.35f);
        Assert.AreEqual(0, dummy.hits);
    }

    [Test]
    public void AimAssistTurnsToANearbyEnemy()
    {
        var offset = Quaternion.Euler(0f, 40f, 0f) * Vector3.back * 1.6f; // 40 degrees off the facing, inside AimRange
        PlaceTarget(offset);
        combat.Attack();
        Assert.Less(Vector3.Angle(offset, animator.WorldFacing), 1f);
    }

    // ---- combo and roll ----

    [Test]
    public void QueuedPressesRunTheThreeSwings()
    {
        combat.Attack();
        Assert.AreEqual(HeroCombat.CombatState.Swing, combat.State);
        Assert.AreEqual(0, combat.ComboStep);
        combat.Attack(); // queued
        Run(Tuning.SwingDurations[0]);
        Assert.AreEqual(HeroCombat.CombatState.Swing, combat.State);
        Assert.AreEqual(1, combat.ComboStep);
        combat.Attack();
        Run(Tuning.SwingDurations[1]);
        Assert.AreEqual(2, combat.ComboStep);
        Run(Tuning.SwingDurations[2]);
        Assert.AreEqual(HeroCombat.CombatState.Free, combat.State);
    }

    [Test]
    public void DodgeCutsTheComboAndDropsTheQueuedPress()
    {
        combat.Attack();
        combat.Attack(); // queued
        combat.Dodge();
        Assert.AreEqual(HeroCombat.CombatState.Dodge, combat.State);
        Assert.AreEqual(0, combat.ComboStep);
        Run(Tuning.RollDuration + 0.05f);
        Assert.AreEqual(HeroCombat.CombatState.Free, combat.State, "the queued press must not start a swing");
        Assert.AreEqual(0, combat.ComboStep);
    }

    [Test]
    public void DodgeTakesNoDamageButTheCooldownRuns()
    {
        combat.Dodge();
        Run(0.1f);
        combat.TakeHit(new HitInfo { damage = 10, from = hero.transform.position + Vector3.forward });
        Assert.AreEqual(Tuning.HeroMaxHp, combat.Health.Current);
        Assert.IsFalse(combat.DodgeCooldown.Ready);
    }

    [Test]
    public void DodgeOnCooldownDoesNothing()
    {
        combat.Dodge();
        Run(Tuning.RollDuration + 0.05f);
        combat.Dodge();
        Assert.AreEqual(HeroCombat.CombatState.Free, combat.State);
        Run(Tuning.RollCooldown);
        combat.Dodge();
        Assert.AreEqual(HeroCombat.CombatState.Dodge, combat.State);
    }

    [Test]
    public void DodgeLetsTheHeroPassEnemiesUntilItEndsOrIsDisabled()
    {
        combat.Dodge();
        Assert.IsTrue(Physics.GetIgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer));
        Run(Tuning.RollDuration + 0.05f);
        Assert.IsFalse(Physics.GetIgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer));

        Run(Tuning.RollCooldown);
        combat.Dodge();
        Call(combat, "OnDisable");
        Assert.IsFalse(Physics.GetIgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer));
    }

    [Test]
    public void AHitHurtsWithoutCuttingTheCombo()
    {
        combat.Attack();
        combat.TakeHit(new HitInfo { damage = 10, from = hero.transform.position + Vector3.forward, knockback = 0.5f });
        Assert.AreEqual(Tuning.HeroMaxHp - 10, combat.Health.Current);
        Assert.IsTrue(combat.Health.Invulnerable);
        Assert.AreEqual(HeroCombat.CombatState.Swing, combat.State);
    }

    [Test]
    public void ZeroHealthIsDeadAndStopsActing()
    {
        combat.TakeHit(new HitInfo { damage = Tuning.HeroMaxHp });
        Assert.AreEqual(HeroCombat.CombatState.Dead, combat.State);
        Assert.IsFalse(combat.Alive);
        combat.Attack();
        combat.Dodge();
        Assert.AreEqual(HeroCombat.CombatState.Dead, combat.State);
    }

    // ---- input actions switch off with their component (final review note) ----

    [Test]
    public void ActionsAreDisabledWhenTheComponentIsDisabled()
    {
        var asset = ScriptableObject.CreateInstance<InputActionAsset>();
        var map = asset.AddActionMap("Test");
        InputActionReference Ref(string name) => InputActionReference.Create(map.AddAction(name));
        void Set(Component c, params (string field, InputActionReference value)[] refs)
        {
            var so = new SerializedObject(c);
            foreach (var (field, value) in refs) so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        Set(hero.GetComponent<HeroMover>(), ("move", Ref("Move")), ("run", Ref("Run")));
        Set(combat, ("attack", Ref("Attack")), ("dodge", Ref("Dodge")), ("skill1", Ref("S1")), ("skill2", Ref("S2")), ("skill3", Ref("S3")));
        try
        {
            foreach (var c in new Component[] { hero.GetComponent<HeroMover>(), combat })
            {
                if (c.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic) != null) Call(c, "Awake");
                Call(c, "OnEnable");
            }
            foreach (var a in map.actions) Assert.IsTrue(a.enabled, a.name);
            foreach (var c in new Component[] { hero.GetComponent<HeroMover>(), combat }) Call(c, "OnDisable");
            foreach (var a in map.actions) Assert.IsFalse(a.enabled, a.name);
        }
        finally
        {
            asset.Disable();
            Object.DestroyImmediate(asset);
        }
    }
}
