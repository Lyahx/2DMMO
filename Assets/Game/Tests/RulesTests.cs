using System.Numerics;
using Game.Rules;
using NUnit.Framework;

public class RulesTests
{
    // ---- Health ----
    [Test]
    public void HitLowersHealthAndReturnsDamage()
    {
        var h = new Health(100);
        Assert.AreEqual(10, h.TakeDamage(10));
        Assert.AreEqual(90, h.Current);
    }

    [Test]
    public void SecondHitInsideHurtInvulnIsZeroThenLandsAgain()
    {
        var h = new Health(100);
        h.TakeDamage(10);
        Assert.IsTrue(h.Invulnerable);
        h.Tick(0.59f);
        Assert.AreEqual(0, h.TakeDamage(10));
        Assert.AreEqual(90, h.Current);
        h.Tick(0.02f); // 0.61 s since the first hit
        Assert.IsFalse(h.Invulnerable);
        Assert.AreEqual(10, h.TakeDamage(10));
        Assert.AreEqual(80, h.Current);
    }

    [Test]
    public void HealthNeverGoesBelowZeroAndDeadTakesNoMore()
    {
        var h = new Health(30);
        h.TakeDamage(50);
        Assert.AreEqual(0, h.Current);
        Assert.IsTrue(h.Dead);
        h.Tick(1f);
        Assert.AreEqual(0, h.TakeDamage(5));
        Assert.AreEqual(0, h.Current);
    }

    [Test]
    public void RefillRestoresHealthAndClearsInvuln()
    {
        var h = new Health(100);
        h.TakeDamage(100);
        h.SetInvulnerable(5f);
        h.Refill();
        Assert.AreEqual(100, h.Current);
        Assert.IsFalse(h.Dead);
        Assert.IsFalse(h.Invulnerable);
    }

    [Test]
    public void SetInvulnerableBlocksDamageAndNeverShortensTheTimer()
    {
        var h = new Health(100);
        h.SetInvulnerable(1f);
        h.SetInvulnerable(0.1f);
        Assert.AreEqual(0, h.TakeDamage(10));
        h.Tick(0.5f);
        Assert.IsTrue(h.Invulnerable);
        Assert.AreEqual(100, h.Current);
        h.Tick(0.6f);
        Assert.IsFalse(h.Invulnerable);
    }

    [Test]
    public void ZeroHurtInvulnLetsEveryHitLand() // enemies take a combo hit per swing, no 0.6 s window
    {
        var h = new Health(30, 0f);
        Assert.AreEqual(10, h.TakeDamage(10));
        Assert.AreEqual(10, h.TakeDamage(10));
        Assert.AreEqual(10, h.Current);
    }

    [Test]
    public void HealStopsAtMaxAndNeverRaisesTheDead() // an enemy walking home refills slowly
    {
        var h = new Health(30, 0f);
        h.TakeDamage(20);
        h.Heal(6);
        Assert.AreEqual(16, h.Current);
        h.Heal(100);
        Assert.AreEqual(30, h.Current);
        h.TakeDamage(30);
        h.Heal(10);
        Assert.IsTrue(h.Dead);
    }

    // ---- Cooldown ----
    [Test]
    public void CooldownStartsReadyThenCountsDown()
    {
        var c = new Cooldown();
        Assert.IsTrue(c.Ready);
        Assert.AreEqual(0f, c.Fraction01, 1e-5f);
        c.Start(2f);
        Assert.IsFalse(c.Ready);
        Assert.AreEqual(1f, c.Fraction01, 1e-5f);
        c.Tick(1f);
        Assert.AreEqual(0.5f, c.Fraction01, 1e-5f);
        Assert.IsFalse(c.Ready);
        c.Tick(1.5f); // overshoot clamps at 0
        Assert.IsTrue(c.Ready);
        Assert.AreEqual(0f, c.Fraction01, 1e-5f);
    }

    [Test]
    public void CooldownStartZeroIsReady()
    {
        var c = new Cooldown();
        c.Start(5f);
        c.Start(0f);
        Assert.IsTrue(c.Ready);
    }

    // ---- ComboTracker ----
    static int Swing(ComboTracker c)
    {
        Assert.IsTrue(c.TryAttack(out int step));
        return step;
    }

    [Test]
    public void ThreePressesGiveStepsZeroOneTwoThenWrap()
    {
        var c = new ComboTracker();
        Assert.AreEqual(0, Swing(c)); c.OnSwingEnd();
        Assert.AreEqual(1, Swing(c)); c.OnSwingEnd();
        Assert.AreEqual(2, Swing(c)); c.OnSwingEnd();
        Assert.AreEqual(0, Swing(c));
    }

    [Test]
    public void PressDuringSwingIsQueuedAndStartsNextStepAtSwingEnd()
    {
        var c = new ComboTracker();
        Swing(c);
        Assert.IsTrue(c.Busy);
        Assert.IsFalse(c.TryAttack(out _));
        c.Tick(0.2f);
        c.OnSwingEnd();
        Assert.IsTrue(c.Busy);
        Assert.AreEqual(1, c.Step); // the queued press began step 1
        c.OnSwingEnd();
        Assert.IsFalse(c.Busy); // nothing was queued the second time
        Assert.AreEqual(2, Swing(c));
    }

    [Test]
    public void PressOlderThanBufferIsDropped()
    {
        var c = new ComboTracker();
        Swing(c);
        c.TryAttack(out _);
        c.Tick(0.31f);
        c.OnSwingEnd();
        Assert.IsFalse(c.Busy);
        Assert.AreEqual(1, Swing(c)); // still the next step, just not auto-started
    }

    [Test]
    public void ComboResetsToStepZeroAfterIdleButNotBefore()
    {
        var c = new ComboTracker();
        Swing(c); c.OnSwingEnd();
        c.Tick(0.5f);
        Assert.AreEqual(1, Swing(c)); c.OnSwingEnd();
        c.Tick(0.61f);
        Assert.AreEqual(0, Swing(c));
    }

    [Test]
    public void LongSwingDoesNotCountAsIdle()
    {
        var c = new ComboTracker();
        Swing(c);
        c.Tick(2f); // a slow swing (hit-stop, power strike) must not reset the combo
        c.OnSwingEnd();
        Assert.AreEqual(1, Swing(c));
    }

    [Test]
    public void CancelDropsQueuedPressAndResetsStep()
    {
        var c = new ComboTracker();
        Swing(c); c.OnSwingEnd();
        Swing(c);
        c.TryAttack(out _); // queued
        c.Cancel();
        Assert.IsFalse(c.Busy);
        c.OnSwingEnd(); // a stale swing-end must not resurrect the queued press
        Assert.IsFalse(c.Busy);
        Assert.AreEqual(0, Swing(c));
    }

    // ---- Damage ----
    [TestCase(10, 1.6f, 16)]
    [TestCase(10, 3f, 30)]
    [TestCase(10, 1f, 10)]
    [TestCase(12, 1.2f, 14)]
    [TestCase(1, 0.1f, 1)]
    [TestCase(0, 1f, 1)]
    public void DamageIsRoundedAndAtLeastOne(int attack, float mult, int expected)
    {
        Assert.AreEqual(expected, Damage.Of(attack, mult));
    }

    // ---- AimAssist ----
    static Vector2 Polar(float degrees, float dist)
    {
        float r = degrees * System.MathF.PI / 180f;
        return new Vector2(System.MathF.Cos(r), System.MathF.Sin(r)) * dist;
    }

    [Test]
    public void AimPicksEnemyInsideConeAndRange()
    {
        Assert.AreEqual(0, AimAssist.Pick(Vector2.UnitX, new[] { Polar(30f, 1.6f) }));
        Assert.AreEqual(0, AimAssist.Pick(Vector2.UnitX, new[] { Polar(-30f, 1.6f) }));
    }

    [Test]
    public void AimIgnoresOutsideConeOrRange()
    {
        Assert.AreEqual(-1, AimAssist.Pick(Vector2.UnitX, new[] { Polar(60f, 1.5f) }));
        Assert.AreEqual(-1, AimAssist.Pick(Vector2.UnitX, new[] { Polar(0f, 3f) }));
        Assert.AreEqual(-1, AimAssist.Pick(Vector2.UnitX, new[] { Polar(0f, 2f) })); // beyond the swing's reach (1.4 + 0.3 step)
        Assert.AreEqual(0, AimAssist.Pick(Vector2.UnitX, new[] { Polar(30f, 1.7f) }));
        Assert.AreEqual(-1, AimAssist.Pick(Vector2.UnitX, new Vector2[0]));
        Assert.AreEqual(-1, AimAssist.Pick(Vector2.UnitX, new[] { Vector2.Zero })); // standing on the hero: no direction
    }

    [Test]
    public void AimPicksTheNearerOfTwoCandidates()
    {
        var offsets = new[] { Polar(0f, 2.4f), Polar(40f, 1.5f) };
        Assert.AreEqual(1, AimAssist.Pick(Vector2.UnitX, offsets));
    }

    [Test]
    public void AimUsesFacingDirectionNotWorldAxes()
    {
        var offsets = new[] { new Vector2(0f, 1.5f) };
        Assert.AreEqual(0, AimAssist.Pick(new Vector2(0f, 5f), offsets)); // un-normalised facing
        Assert.AreEqual(-1, AimAssist.Pick(new Vector2(0f, -1f), offsets));
    }

    // ---- EnemyBrain ----
    public static EnemyProfile[] Profiles = { EnemyProfile.Slime, EnemyProfile.Wolf };

    static EnemyBrain Chasing(EnemyProfile p)
    {
        var b = new EnemyBrain(p);
        b.Tick(0.1f, p.Notice - 0.1f, 0f);
        Assert.AreEqual(EnemyState.Chase, b.State);
        return b;
    }

    static EnemyBrain Winding(EnemyProfile p)
    {
        var b = Chasing(p);
        b.Tick(0.1f, p.AttackRange - 0.1f, 0f);
        Assert.AreEqual(EnemyState.Windup, b.State);
        return b;
    }

    [Test]
    public void ProfilesMatchSpecNumbers()
    {
        Assert.AreEqual(5f, EnemyProfile.Slime.Notice);
        Assert.AreEqual(0.5f, EnemyProfile.Slime.Windup);
        Assert.AreEqual(7f, EnemyProfile.Wolf.Notice);
        Assert.AreEqual(0.35f, EnemyProfile.Wolf.Windup);
    }

    [Test]
    public void WolfProfileMatchesThePlan()
    {
        var w = EnemyProfile.Wolf;
        Assert.AreEqual(50, w.MaxHp);
        Assert.AreEqual(10, w.Damage);
        Assert.AreEqual(7f, w.Notice);
        Assert.AreEqual(0.35f, w.Windup);
        Assert.AreEqual(4.5f, w.ChaseSpeed, "faster than a walking hero (3), slower than a running one (5)");
        Assert.AreEqual(2.5f, w.LungeSpeed * w.LungeTime, 1e-3f, "the bite lunges 2.5 units");
    }

    [TestCaseSource(nameof(Profiles))]
    public void IdleOutsideNoticeRangeThenChaseInside(EnemyProfile p)
    {
        var b = new EnemyBrain(p);
        b.Tick(0.1f, p.Notice + 0.1f, 0f);
        Assert.AreEqual(EnemyState.Idle, b.State);
        b.Tick(0.1f, p.Notice - 0.1f, 0f);
        Assert.AreEqual(EnemyState.Chase, b.State);
    }

    [TestCaseSource(nameof(Profiles))]
    public void AttackCycleWindupLungeRecoverChase(EnemyProfile p)
    {
        var b = Winding(p);
        b.Tick(p.Windup - 0.02f, 1f, 0f);
        Assert.AreEqual(EnemyState.Windup, b.State);
        b.Tick(0.03f, 1f, 0f);
        Assert.AreEqual(EnemyState.Lunge, b.State);
        b.Tick(p.LungeTime + 0.01f, 1f, 0f);
        Assert.AreEqual(EnemyState.Recover, b.State);
        b.Tick(p.Recover + 0.01f, 1f, 0f);
        Assert.AreEqual(EnemyState.Chase, b.State);
    }

    [TestCaseSource(nameof(Profiles))]
    public void HitCutsWindupAndLungeThenRecoversToChase(EnemyProfile p)
    {
        var b = Winding(p);
        b.Hit();
        Assert.AreEqual(EnemyState.Hurt, b.State);
        b.Tick(p.HurtTime + 0.01f, 1f, 0f);
        Assert.AreEqual(EnemyState.Chase, b.State);

        b.Tick(0.1f, p.AttackRange - 0.1f, 0f); // Windup again
        b.Tick(p.Windup + 0.01f, 1f, 0f);
        Assert.AreEqual(EnemyState.Lunge, b.State);
        b.Hit();
        Assert.AreEqual(EnemyState.Hurt, b.State);
    }

    [Test]
    public void HitWhileIdleWakesTheEnemyUp()
    {
        var b = new EnemyBrain(EnemyProfile.Slime);
        b.Hit();
        Assert.AreEqual(EnemyState.Hurt, b.State);
        b.Tick(EnemyProfile.Slime.HurtTime + 0.01f, 9f, 0f);
        Assert.AreEqual(EnemyState.Chase, b.State);
    }

    [TestCaseSource(nameof(Profiles))]
    public void FartherThanGiveUpFromHomeReturnsThenIdlesAtHome(EnemyProfile p)
    {
        var b = Chasing(p);
        b.Tick(0.1f, p.AttackRange * 0.5f, Tuning.GiveUpDistance + 0.5f); // give-up beats attacking
        Assert.AreEqual(EnemyState.Return, b.State);
        b.Tick(0.1f, 1f, 5f); // hero is ignored on the way home
        Assert.AreEqual(EnemyState.Return, b.State);
        b.Tick(0.1f, 1f, Tuning.HomeArrive * 0.5f);
        Assert.AreEqual(EnemyState.Idle, b.State);
    }

    [TestCaseSource(nameof(Profiles))]
    public void NoPathTurnsChaseIntoReturnOnly(EnemyProfile p)
    {
        var b = Winding(p);
        b.NoPath();
        Assert.AreEqual(EnemyState.Windup, b.State, "the windup and lunge go straight, no path needed");
        b = Chasing(p);
        b.NoPath();
        Assert.AreEqual(EnemyState.Return, b.State);
    }

    [Test]
    public void AlertTurnsIdleIntoChaseOnly()
    {
        var b = new EnemyBrain(EnemyProfile.Wolf);
        b.Alert();
        Assert.AreEqual(EnemyState.Chase, b.State);

        var w = Winding(EnemyProfile.Wolf);
        w.Alert();
        Assert.AreEqual(EnemyState.Windup, w.State);

        var d = new EnemyBrain(EnemyProfile.Wolf);
        d.Die();
        d.Alert();
        Assert.AreEqual(EnemyState.Dead, d.State);
    }

    [Test]
    public void DeadStaysDeadUntilRespawn()
    {
        var b = Chasing(EnemyProfile.Slime);
        b.Die();
        Assert.AreEqual(EnemyState.Dead, b.State);
        b.Tick(5f, 0.1f, 0f);
        b.Hit();
        Assert.AreEqual(EnemyState.Dead, b.State);
        b.Respawn();
        Assert.AreEqual(EnemyState.Idle, b.State);
    }
}
