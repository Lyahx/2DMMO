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

    // Stage 4b: armour keeps the health share (80% stays 80%), never over Max, never kills, never raises the dead.
    [Test]
    public void SetMaxKeepsTheShareAndNeverRaisesTheDead()
    {
        var h = new Health(100, 0f);
        h.TakeDamage(20);
        h.SetMax(150);
        Assert.AreEqual(150, h.Max);
        Assert.AreEqual(120, h.Current, "80% stays 80%");
        h.SetMax(100);
        Assert.AreEqual(80, h.Current, "and back down");
        h.SetMax(100);
        Assert.AreEqual(80, h.Current, "same max: nothing changes");

        h.TakeDamage(79);
        h.SetMax(10);
        Assert.AreEqual(1, h.Current, "1 of 100 rounds to 0 of 10: still alive");
        Assert.LessOrEqual(h.Current, h.Max);

        h.TakeDamage(5);
        Assert.IsTrue(h.Dead);
        h.SetMax(200);
        Assert.AreEqual(0, h.Current, "the dead stay dead");
        Assert.AreEqual(200, h.Max);
    }

    [TestCase(17, 52)]
    [TestCase(1, 10)]
    public void ResizingHealthBackAndForthDoesNotCreateHealing(int hp, int smallerMax)
    {
        var h = new Health(100);
        h.Restore(hp);
        h.SetMax(smallerMax);
        Assert.GreaterOrEqual(h.Current, 1);
        h.SetMax(100);
        Assert.AreEqual(hp, h.Current);
        h.Heal(1);
        h.SetMax(smallerMax);
        h.SetMax(100);
        Assert.AreEqual(hp + 1, h.Current);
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
    public static EnemyProfile[] Profiles = { EnemyProfile.Slime, EnemyProfile.Wolf, EnemyProfile.AlphaWolf }; // the melee kind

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

    // ---- Floor 1 enemies ----
    [Test]
    public void Floor1ProfilesMatchSpecNumbers()
    {
        Assert.AreEqual(EnemyKind.Melee, EnemyProfile.Slime.Kind);
        Assert.AreEqual(EnemyKind.Melee, EnemyProfile.Wolf.Kind);

        var a = EnemyProfile.AlphaWolf;
        Assert.AreEqual(EnemyKind.Melee, a.Kind);
        Assert.AreEqual(150, a.MaxHp);
        Assert.AreEqual(16, a.Damage);
        Assert.AreEqual(7f, a.Notice);
        Assert.AreEqual(4.5f, a.ChaseSpeed);
        Assert.AreEqual(0.35f, a.Windup);

        var b = EnemyProfile.Boar;
        Assert.AreEqual(EnemyKind.Charger, b.Kind);
        Assert.AreEqual(80, b.MaxHp);
        Assert.AreEqual(14, b.Damage);
        Assert.AreEqual(0.6f, b.Windup);
        Assert.AreEqual(9f, b.LungeSpeed, "charge speed");
        Assert.AreEqual(1.5f, b.StunTime);
        Assert.Greater(b.Notice, b.AttackRange);

        var r = EnemyProfile.Archer;
        Assert.AreEqual(EnemyKind.Ranged, r.Kind);
        Assert.AreEqual(50, r.MaxHp);
        Assert.AreEqual(10, r.Damage);
        Assert.AreEqual(0.6f, r.Windup, "draw time");
        Assert.AreEqual(3f, r.RetreatRange);
        Assert.AreEqual(5f, r.SafeRange);
        Assert.AreEqual(7f, r.AttackRange);
        Assert.Greater(r.Notice, r.AttackRange);
    }

    static EnemyBrain Charging()
    {
        var b = Winding(EnemyProfile.Boar);
        b.Tick(EnemyProfile.Boar.Windup + 0.01f, 3f, 0f);
        Assert.AreEqual(EnemyState.Charge, b.State);
        return b;
    }

    [Test]
    public void BoarWindsUpInsideChargeRangeThenChargesEightUnits()
    {
        var p = EnemyProfile.Boar;
        var b = Chasing(p);
        b.Tick(0.1f, 6.1f, 0f);
        Assert.AreEqual(EnemyState.Chase, b.State);
        b.Tick(0.1f, 5.9f, 0f);
        Assert.AreEqual(EnemyState.Windup, b.State);
        b.Tick(p.Windup - 0.02f, 3f, 0f);
        Assert.AreEqual(EnemyState.Windup, b.State);
        b.Tick(0.03f, 3f, 0f);
        Assert.AreEqual(EnemyState.Charge, b.State);

        const float dt = 0.01f;
        float run = 0f;
        while (b.State == EnemyState.Charge && run < 20f) { b.Tick(dt, 3f, 0f); run += p.LungeSpeed * dt; }
        Assert.AreEqual(EnemyState.Recover, b.State, "a charge that hits nothing ends on its distance");
        Assert.AreEqual(8f, run, p.LungeSpeed * dt + 1e-3f);
        b.Tick(p.Recover + 0.01f, 3f, 0f);
        Assert.AreEqual(EnemyState.Chase, b.State);
    }

    [Test]
    public void BoarHitWallStunsThenChases()
    {
        var b = Charging();
        b.HitWall();
        Assert.AreEqual(EnemyState.Stunned, b.State);
        b.Tick(1.49f, 3f, 0f);
        Assert.AreEqual(EnemyState.Stunned, b.State);
        b.Tick(0.02f, 3f, 0f);
        Assert.AreEqual(EnemyState.Chase, b.State);
    }

    [Test]
    public void BoarHitHeroRecoversWithoutStun()
    {
        var b = Charging();
        b.HitHero();
        Assert.AreEqual(EnemyState.Recover, b.State);
    }

    [Test]
    public void HitWallAndHitHeroOnlyMeanSomethingInACharge()
    {
        var b = Winding(EnemyProfile.Boar);
        b.HitWall();
        b.HitHero();
        Assert.AreEqual(EnemyState.Windup, b.State);
    }

    [Test]
    public void StunnedBoarHitStaysStunnedAndKeepsItsClock()
    {
        var b = Charging();
        b.HitWall();
        b.Tick(1f, 3f, 0f);
        b.Hit();
        Assert.AreEqual(EnemyState.Stunned, b.State, "a hit does not wake a stunned boar");
        Assert.AreEqual(1f, b.StateTime, 1e-4f, "nor re-time the stun");
        b.Tick(0.51f, 3f, 0f);
        Assert.AreEqual(EnemyState.Chase, b.State);
    }

    [Test]
    public void ArcherRetreatsInsideThreeUntilFiveThenDrawsAndShootsOnce()
    {
        var p = EnemyProfile.Archer;
        var b = Chasing(p);
        b.Tick(0.1f, 7.5f, 0f);
        Assert.AreEqual(EnemyState.Chase, b.State, "too far: walks in");
        b.Tick(0.1f, 2.9f, 0f);
        Assert.AreEqual(EnemyState.Retreat, b.State);
        b.Tick(0.1f, 4.5f, 1f);
        Assert.AreEqual(EnemyState.Retreat, b.State, "backs off until 5");
        b.Tick(0.1f, 5f, 2f);
        Assert.AreEqual(EnemyState.Chase, b.State);
        b.Tick(0.1f, 6f, 2f);
        Assert.AreEqual(EnemyState.Draw, b.State);
        b.Tick(p.Windup - 0.02f, 6f, 2f);
        Assert.AreEqual(EnemyState.Draw, b.State);
        b.Tick(0.03f, 6f, 2f);
        Assert.AreEqual(EnemyState.Shoot, b.State, "the arrow leaves on this tick");
        b.Tick(0.01f, 6f, 2f);
        Assert.AreEqual(EnemyState.Recover, b.State, "one tick of Shoot: one arrow");
        b.Tick(p.Recover + 0.01f, 6f, 2f);
        Assert.AreEqual(EnemyState.Chase, b.State);
    }

    [Test]
    public void ArcherDrawsFromThreeToSeven()
    {
        foreach (float d in new[] { 3f, 4f, 7f })
        {
            var b = Chasing(EnemyProfile.Archer);
            b.Tick(0.1f, d, 0f);
            Assert.AreEqual(EnemyState.Draw, b.State, $"at {d}");
        }
    }

    [Test]
    public void ArcherRetreatKeepsTheLeash()
    {
        var b = Chasing(EnemyProfile.Archer);
        b.Tick(0.1f, 2f, 0f);
        Assert.AreEqual(EnemyState.Retreat, b.State);
        b.Tick(0.1f, 2f, Tuning.GiveUpDistance + 0.1f);
        Assert.AreEqual(EnemyState.Return, b.State);
    }

    [Test]
    public void CorneredArcherDrawsInsteadOfBackingOff()
    {
        var b = Chasing(EnemyProfile.Archer);
        b.Cornered();
        Assert.AreEqual(EnemyState.Chase, b.State, "only a retreat can be cornered");
        b.Tick(0.1f, 2f, 0f);
        Assert.AreEqual(EnemyState.Retreat, b.State);
        b.Cornered();
        Assert.AreEqual(EnemyState.Draw, b.State);
        Assert.AreEqual(0f, b.StateTime);
    }

    // The hero hidden close by (a fence corner): backing off would only lose it again (task 12's Chase <-> Retreat). Walk on.
    [Test]
    public void ArcherWithoutALineKeepsChasingInsteadOfBackingOff()
    {
        var b = Chasing(EnemyProfile.Archer);
        b.Tick(0.1f, 2f, 0f, lineClear: false);
        Assert.AreEqual(EnemyState.Chase, b.State);
        b.Tick(0.1f, 2f, 0f, lineClear: true);
        Assert.AreEqual(EnemyState.Retreat, b.State, "in sight: backs off");
    }

    // A tree or wall between them: the boar would crash into it, the archer's arrow would break on it. Keep chasing.
    [Test]
    public void BoarAndArcherAttackOnlyAlongAClearLine()
    {
        foreach (var (p, attack) in new[] { (EnemyProfile.Boar, EnemyState.Windup), (EnemyProfile.Archer, EnemyState.Draw) })
        {
            var b = Chasing(p);
            b.Tick(0.1f, p.AttackRange - 0.5f, 0f, lineClear: false);
            Assert.AreEqual(EnemyState.Chase, b.State, p.Kind.ToString());
            b.Tick(0.1f, p.AttackRange - 0.5f, 0f, lineClear: true);
            Assert.AreEqual(attack, b.State, p.Kind.ToString());
        }
    }

    [Test]
    public void ArcherHitWhileDrawingCancelsTheShot()
    {
        var p = EnemyProfile.Archer;
        var b = Chasing(p);
        b.Tick(0.1f, 6f, 0f);
        b.Tick(p.Windup - 0.1f, 6f, 0f);
        Assert.AreEqual(EnemyState.Draw, b.State);
        b.Hit();
        Assert.AreEqual(EnemyState.Hurt, b.State);
        while (b.State == EnemyState.Hurt) b.Tick(0.01f, 6f, 0f);
        Assert.AreEqual(EnemyState.Chase, b.State, "no Shoot: the draw starts over");
    }

    [TestCaseSource(nameof(Profiles))]
    public void NoPathKeepsTheEnemyFromRenoticingForTwoSeconds(EnemyProfile p)
    {
        var b = Chasing(p);
        b.NoPath();
        b.Tick(0.1f, 1f, Tuning.HomeArrive * 0.5f);
        Assert.AreEqual(EnemyState.Idle, b.State);
        b.Tick(Tuning.RenoticeDelay - 0.2f, 1f, 0f);
        Assert.AreEqual(EnemyState.Idle, b.State, "hero right there, still not noticed");
        b.Alert();
        Assert.AreEqual(EnemyState.Idle, b.State, "nor woken by a mate");
        b.Tick(0.11f, 1f, 0f);
        Assert.AreEqual(EnemyState.Chase, b.State);
    }
}
