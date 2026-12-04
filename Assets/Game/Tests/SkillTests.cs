using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEngine;

// The three skills (1 dash, 2 spin, 3 power strike). EditMode: combat then mover are ticked by hand, 60 frames a second,
// in the Editor's order (HeroCombat runs first).
public class SkillTests
{
    const float Dt = 1f / 60f;

    class Dummy : MonoBehaviour, IHittable
    {
        public int hits;
        [System.NonSerialized] public HitInfo last;
        public bool Alive => true;
        public int TakeHit(HitInfo hit) { hits++; last = hit; return hit.damage; }
    }

    GameObject hero, target, floor;
    HeroCombat combat;
    HeroMover mover;

    [SetUp]
    public void MakeHero()
    {
        Session.Reset();
        Session.Progression.AddXp(1500); // level 6: every skill unlocked (Stage 4b); the hero below keeps 4a's 100 hp
        hero = new GameObject("SkillTestHero") { layer = HeroCombat.HeroLayer };
        hero.transform.position = new Vector3(700f, 0f, 700f); // away from anything an open scene has at the origin
        mover = hero.AddComponent<HeroMover>();
        mover.GetComponent<CharacterController>().radius = 0.25f;
        hero.AddComponent<HeroAnimator>(); // faces world -Z
        hero.AddComponent<SpriteFlash>();
        combat = hero.AddComponent<HeroCombat>();
        floor = GameObject.CreatePrimitive(PrimitiveType.Cube); // without it the hero falls out of reach over a long skill
        floor.transform.position = hero.transform.position + Vector3.down * 1.5f; // top under the controller's feet (-1)
        floor.transform.localScale = new Vector3(40f, 1f, 40f);
        mover.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(mover, null);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void Clean()
    {
        Object.DestroyImmediate(hero);
        if (target != null) Object.DestroyImmediate(target);
        Object.DestroyImmediate(floor);
        foreach (var o in Object.FindObjectsByType<HitStop>()) Object.DestroyImmediate(o.gameObject);
        Time.timeScale = 1f;
        Physics.IgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer, false);
        Session.Reset();
    }

    void Run(float seconds)
    {
        for (float t = 0f; t < seconds; t += Dt)
        {
            combat.Tick(Dt);
            mover.Tick(Dt);
        }
    }

    Dummy PlaceTarget(Vector3 offset)
    {
        target = new GameObject("SkillTestTarget") { layer = HeroCombat.EnemyLayer };
        target.transform.position = hero.transform.position + offset + Vector3.up * 0.5f;
        target.AddComponent<SphereCollider>().radius = 0.3f;
        Physics.SyncTransforms();
        return target.AddComponent<Dummy>();
    }

    static int Attack => Stats.Attack(Session.Progression, Session.Inventory);

    static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

    [Test]
    public void DashGoesFiveUnitsThroughAnEnemyAndHitsItOnce()
    {
        var start = hero.transform.position;
        var dummy = PlaceTarget(new Vector3(0f, 0f, -2f)); // in the way
        combat.UseSkill(0);
        Assert.AreEqual(HeroCombat.CombatState.Skill, combat.State);
        Assert.IsTrue(Physics.GetIgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer), "passes through enemies");
        Run(Tuning.DashTime + 0.1f);
        Assert.AreEqual(Tuning.DashDistance, Flat(start, hero.transform.position), 0.05f);
        Assert.Less(hero.transform.position.z, start.z, "went the way the hero faces (-Z)");
        Assert.AreEqual(1, dummy.hits, "one hit per dash, not one per frame");
        Assert.AreEqual(Damage.Of(Attack, Tuning.DashMultiplier), dummy.last.damage);
        Assert.AreEqual(HeroCombat.CombatState.Free, combat.State);
        Assert.IsFalse(Physics.GetIgnoreLayerCollision(HeroCombat.HeroLayer, HeroCombat.EnemyLayer));
    }

    // Stage 2 note: a hit's knockback replaced the dash's push and cut it short. A skill is not cut by a hit (as the power strike).
    [Test]
    public void AHitHalfwayThroughTheDashHurtsButTheDashGoesTheWholeWay()
    {
        var start = hero.transform.position;
        combat.UseSkill(0);
        Run(Tuning.DashTime / 2f);
        combat.TakeHit(new HitInfo { damage = 10, from = hero.transform.position + Vector3.left, knockback = Tuning.EnemyHitKnockback });
        Assert.AreEqual(Tuning.HeroMaxHp - 10, combat.Health.Current, "the hit hurts");
        Run(Tuning.DashTime / 2f + 0.1f);
        Assert.AreEqual(Tuning.DashDistance, Flat(start, hero.transform.position), 0.05f);
        Assert.AreEqual(start.x, hero.transform.position.x, 0.05f, "not pushed off the line");
    }

    // Stage 2 note: a roll or dash that ends inside an enemy lifted the hero onto it once the player walked on (0.28 u after a roll,
    // 0.98 u, on top of the wolf, after a dash). Walking into a wolf off-centre lifted it 0.37 u too: the controller stepped up the body.
    [TestCase(-1, 0f, 0f, TestName = "RollEndingInAWolf")]
    [TestCase(0, 0.3f, 0f, TestName = "DashEndingInAWolf")]
    [TestCase(9, 0f, 0.3f, TestName = "WalkingIntoAWolfOffCentre")]
    public void TheHeroNeverClimbsOntoAnEnemy(int skill, float past, float side)
    {
        var cc = hero.GetComponent<CharacterController>(); // as the scene builds it: feet at the transform
        cc.height = 1.2f;
        cc.center = new Vector3(0f, 0.6f + cc.skinWidth, 0f);
        floor.transform.position = hero.transform.position + Vector3.down * 0.5f;
        float distance = skill == 9 ? 2f : skill < 0 ? Tuning.RollDistance : Tuning.DashDistance;
        target = new GameObject("SkillTestWolf") { layer = HeroCombat.EnemyLayer }; // a wolf's body where the move ends
        target.transform.position = hero.transform.position + Vector3.back * (distance + past) + Vector3.right * side;
        var body = target.AddComponent<CharacterController>();
        body.radius = 0.45f;
        body.height = 0.9f;
        body.center = new Vector3(0f, 0.45f + body.skinWidth, 0f);
        body.stepOffset = 0f;
        Physics.SyncTransforms();
        Run(0.2f); // settle on the floor
        float ground = hero.transform.position.y;

        if (skill < 0) combat.Dodge();
        else if (skill != 9) combat.UseSkill(skill);
        float highest = ground;
        for (float t = 0f; t < 1.5f; t += Dt)
        {
            if (combat.State == HeroCombat.CombatState.Free) mover.Push(Vector3.back * 3f, Dt); // the player walks on (-Z)
            Run(Dt);
            highest = Mathf.Max(highest, hero.transform.position.y);
        }
        Assert.AreEqual(ground, highest, 0.02f, "never lifted");
    }

    [Test]
    public void SpinHitsAnEnemyBehindTheHero()
    {
        var dummy = PlaceTarget(new Vector3(0f, 0f, 1.5f)); // the hero faces -Z
        combat.UseSkill(1);
        Assert.AreEqual(1, dummy.hits);
        Assert.AreEqual(Damage.Of(Attack, Tuning.SpinMultiplier), dummy.last.damage);
    }

    [Test]
    public void PowerStrikeStillComesOutWhenTheHeroIsHitDuringTheWindup()
    {
        var dummy = PlaceTarget(new Vector3(0f, 0f, -1f));
        combat.UseSkill(2);
        Run(0.2f);
        Assert.AreEqual(0, dummy.hits, "still winding up");
        combat.TakeHit(new HitInfo { damage = 10, from = hero.transform.position + Vector3.back });
        Assert.AreEqual(Tuning.HeroMaxHp - 10, combat.Health.Current, "the hit hurts");
        Assert.AreEqual(HeroCombat.CombatState.Skill, combat.State, "but does not cancel");
        Run(Tuning.PowerWindup - 0.2f + 0.05f);
        Assert.AreEqual(1, dummy.hits);
        Assert.AreEqual(Damage.Of(Attack, Tuning.PowerMultiplier), dummy.last.damage);
        Assert.AreEqual(Tuning.PowerKnockback, dummy.last.launch, "launches the target");
    }

    [Test]
    public void ASkillOnCooldownDoesNothing()
    {
        combat.UseSkill(1);
        Run(Tuning.SkillSwingTime + 0.05f);
        Assert.AreEqual(HeroCombat.CombatState.Free, combat.State);
        combat.UseSkill(1);
        Assert.AreEqual(HeroCombat.CombatState.Free, combat.State);
        combat.UseSkill(0); // another skill is ready
        Assert.AreEqual(HeroCombat.CombatState.Skill, combat.State);
        Run(Tuning.SpinCooldown);
        combat.UseSkill(1);
        Assert.AreEqual(HeroCombat.CombatState.Skill, combat.State);
    }

    [Test]
    public void ASkillCutsTheComboAndDropsTheQueuedPress()
    {
        combat.Attack();
        combat.Attack(); // queued
        combat.UseSkill(1);
        Assert.AreEqual(HeroCombat.CombatState.Skill, combat.State);
        Assert.AreEqual(0, combat.ComboStep);
        Run(Tuning.SkillSwingTime + 0.05f);
        Assert.AreEqual(HeroCombat.CombatState.Free, combat.State, "the queued press must not start a swing");
        Assert.AreEqual(0, combat.ComboStep);
    }
}
