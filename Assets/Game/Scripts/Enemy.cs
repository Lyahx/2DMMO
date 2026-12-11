using Game.Rules;
using UnityEngine;
using UnityEngine.AI;

// One enemy body. EnemyBrain decides; this moves the CharacterController by the brain's state, lands the lunge on the
// hero (once per lunge), takes hits (HeroCombat flashes it; knockback and launch are here) and melts away on death,
// giving its XP, gold and loot once as it dies (Pickup.Reward; the slime hunt counts it).
// Its home is the parent EnemySpawn, which also brings it back. Tick runs on scaled time, so hit-stop freezes it.
// Chase and return walk a NavMesh path (no NavMeshAgent: the CharacterController still moves the body); the windup and
// lunge go straight on purpose. Enemies closer than SeparationRadius push each other apart.
// The boar's charge is a long lunge: a wall, rock or tree ahead stuns it (HitWall); other enemies only block it. The boar
// and the archer start their attack only on a clear line to the hero (LineClear), else they keep chasing.
// The archer backs off along the NavMesh (Cornered when it has no room), draws facing the hero and looses one arrow.
// The alpha wolf is the wolf's body with the whole enemy scaled up (the scene builder does it): reach uses the scaled radius.
[RequireComponent(typeof(CharacterController))]
public class Enemy : MonoBehaviour, IHittable
{
    public enum Species
    {
        Slime, Wolf, Boar, Archer, AlphaWolf,
        Scorpion = (int)Foe.Scorpion, MirageWeaver = (int)Foe.MirageWeaver,
        Frostfang = (int)Foe.Frostfang, Shardkin = (int)Foe.Shardkin,
        Rootbreaker = (int)Foe.Rootbreaker, SporeMother, ThornSpider, GroveSentinel, BlackVulture,
        Glasshorn, Sandmaw, SealKeeper, Ashwing, UrnSpirit,
        Glaciermaw, FrostWraith, RimeWidow, PolarGolem, SnowReaper,
        GreyMane = (int)Foe.GreyMane, RotTusk, BogWitch, Huntmaster, RedBear,
        ScorpionHerder, SaltGiant, SandSerpent, MirageAcrobat, SandPriestess,
        WhiteMammoth, FrozenKnight, IceSeer, BlizzardBird, SnowGiant
    }

    [SerializeField] Species species;
    [SerializeField] EnemyVariant variant;
    [SerializeField] SpriteRenderer body;
    [SerializeField] Sprite arrow; // the archer's
    [SerializeField] EliteAttack eliteAttack;
    public HeroCombat hero;
    public bool summoned; // a mini boss's helper: no reward, XP or quest count when it dies

    EnemyBrain brain;
    EnemyProfile profile;
    Health health;
    Vector3 lungeDir, pushVelocity;
    float pushLeft, pushTotal, launchHeight, deadFor, healCarry;
    bool lungeLanded;

    const float SampleReach = 0.5f;  // a body or target this close to the NavMesh counts as on it
    const float CornerReached = 0.2f; // the wolf (0.45) rubs past corners baked for radius 0.35: close enough is reached
    const float BackOffLook = 0.5f;   // a retreat needs this much NavMesh ahead...
    static readonly float[] BackOffTurns = { 0f, 45f, -45f }; // ...straight away from the hero, else slanting along a wall
    const float BowHeight = 0.6f;
    static readonly Collider[] Near = new Collider[8];
    NavMeshPath path;
    readonly Vector3[] corners = new Vector3[32];
    int cornerCount, corner;
    float repathIn;
    EnemyState pathFor = EnemyState.Dead; // the state the corners were found for; a new state finds new ones
    EnemyState heard;                     // the last state its entry sound was played for

    public EnemyVariant Variant => variant;
    public Foe FoeType => (Foe)(int)species;
    public EnemyProfile Profile => profile ??= BaseProfile(species).WithVariant(variant);

    public static EnemyProfile BaseProfile(Species species) => species switch
    {
        Species.Wolf => EnemyProfile.Wolf,
        Species.Boar => EnemyProfile.Boar,
        Species.Archer => EnemyProfile.Archer,
        Species.AlphaWolf => EnemyProfile.AlphaWolf,
        Species.Scorpion => EnemyProfile.Scorpion,
        Species.MirageWeaver => EnemyProfile.MirageWeaver,
        Species.Frostfang => EnemyProfile.Frostfang,
        Species.Shardkin => EnemyProfile.Shardkin,
        _ => EliteRoster.Find((Foe)(int)species)?.Profile ?? MiniBossRoster.Find((Foe)(int)species)?.Moves[0].Profile ?? EnemyProfile.Slime
    };
    EnemyBrain Brain => brain ??= new EnemyBrain(Profile);
    public Health Health => health ??= new Health(Profile.MaxHp, 0f); // no invulnerability: every combo hit lands
    public EnemyState State => Brain.State;
    public float StateTime => Brain.StateTime;
    public SpriteRenderer Body => body;
    /// <summary>Where it looks on the ground plane (the animator flips by this).</summary>
    public Vector3 Facing { get; private set; } = Vector3.back;
    public bool Alive => !Health.Dead;

    EnemySpawn Spawn => GetComponentInParent<EnemySpawn>(true);
    Vector3 Home => Spawn != null ? Spawn.transform.position : transform.position;
    CharacterController Controller => GetComponent<CharacterController>();

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    void Update()
    {
        if (!TryGetComponent(out MiniBoss _)) Tick(Time.deltaTime); // a mini boss ticks its body itself
    }

    /// <summary>A mini boss's move (MiniBoss): the body's numbers and the brain's from the next Tick.</summary>
    internal void Use(EnemyProfile next)
    {
        profile = next;
        Brain.SetProfile(next);
    }

    internal void SkipRecover() => Brain.SkipRecover();

    public void Tick(float dt)
    {
        if (State == EnemyState.Dead)
        {
            Move(dt, Vector3.zero);
            Melt(dt);
            return;
        }
        Health.Tick(dt);
        if (State != EnemyState.Chase && State != EnemyState.Return) pathFor = EnemyState.Dead; // corners from before a lunge are stale

        var toHero = ToHero();
        var before = State;
        bool clear = State != EnemyState.Chase || (Profile.Kind == EnemyKind.Melee && eliteAttack == null) ||
            toHero.magnitude > Profile.AttackRange || LineClear(toHero);
        Brain.Tick(dt, toHero.magnitude, Flat(Home - transform.position).magnitude, clear);
        UpdateEliteWarning(before);
        if (before == EnemyState.Idle && State == EnemyState.Chase) AlertGroup();
        Cue(); // before the switch: a charge into a wall ends on the tick it begins
        if ((State is EnemyState.Lunge or EnemyState.Charge) && before != State)
        {
            lungeDir = eliteAttack != null ? eliteAttack.Direction :
                toHero.sqrMagnitude > 0f && !float.IsInfinity(toHero.x) ? toHero.normalized : Facing;
            lungeLanded = false;
        }

        var toHome = Flat(Home - transform.position);
        Vector3 velocity = Vector3.zero;
        var movingState = State;
        bool stationaryStrike = Profile.Pattern is ElitePattern.Stomp or ElitePattern.Cleave or ElitePattern.Summon;
        switch (State)
        {
            case EnemyState.Chase:
                if (float.IsInfinity(toHero.x)) break; // no hero to chase: wait for the leash
                if (Steer(hero.transform.position, dt, out var way)) velocity = Towards(way) * Profile.ChaseSpeed;
                else Brain.NoPath();
                break;
            case EnemyState.Windup:
            case EnemyState.Draw: Face(eliteAttack != null ? eliteAttack.Direction : toHero); break;
            case EnemyState.Retreat:
                if (BackOff(toHero, out var away)) velocity = away * (Profile.RetreatSpeed > 0f ? Profile.RetreatSpeed : Profile.ChaseSpeed);
                else if (LineClear(toHero)) Brain.Cornered(); // no line: it stands where it is
                break;
            case EnemyState.Shoot:
                if (Profile.Pattern == ElitePattern.GroundBurst) eliteAttack.Strike(Profile, hero);
                else if (Profile.Pattern == ElitePattern.Fan)
                {
                    SfxPlayer.Play(SfxId.ArrowLoose);
                    for (int i = 0; i < Profile.AttackCount; i++) Fire(eliteAttack.ShotDirection(Profile, i));
                }
                else if (Profile.Pattern != ElitePattern.Summon) // MiniBoss calls the helpers up
                {
                    Face(toHero);
                    SfxPlayer.Play(SfxId.ArrowLoose);
                    Fire(Facing);
                    if (Profile.FanAngle > 0f)
                    {
                        Fire(Quaternion.Euler(0f, -Profile.FanAngle, 0f) * Facing);
                        Fire(Quaternion.Euler(0f, Profile.FanAngle, 0f) * Facing);
                    }
                }
                break;
            case EnemyState.Lunge:
                if (!stationaryStrike) velocity = lungeDir * Profile.LungeSpeed;
                else if (before != State) eliteAttack.Strike(Profile, hero);
                break;
            case EnemyState.Charge:
                velocity = lungeDir * Profile.LungeSpeed;
                if (WallAhead(velocity * dt))
                {
                    Brain.HitWall();
                    SfxPlayer.Play(SfxId.BoarCrash);
                    CameraShake.Request(Tuning.ShakeCrash, Tuning.ShakeCrashTime);
                }
                break;
            case EnemyState.Return:
                velocity = Towards(Steer(Home, dt, out var home) ? home : toHome) * Profile.ReturnSpeed; // lost: straight home
                Refill(dt);
                break;
        }
        if (movingState != State) UpdateEliteWarning(movingState);
        Face(velocity);
        bool lockedWindup = eliteAttack != null && (State is EnemyState.Windup or EnemyState.Draw);
        Move(dt, velocity + (lockedWindup ? Vector3.zero : Separation()));
        Cue();

        if (!stationaryStrike && (State is EnemyState.Lunge or EnemyState.Charge) && !lungeLanded && hero != null && hero.Alive)
        {
            float reach = Controller.radius * transform.lossyScale.x + hero.GetComponent<CharacterController>().radius + Tuning.LungeContactSlack;
            if (ToHero().magnitude <= reach)
            {
                lungeLanded = true; // a rolled-through lunge is spent too; a rolled-through charge runs on
                int dealt = hero.TakeHit(new HitInfo { damage = Profile.Damage, from = transform.position, knockback = Tuning.EnemyHitKnockback });
                if (dealt > 0) Brain.HitHero();
            }
        }
    }

    void UpdateEliteWarning(EnemyState before)
    {
        if (eliteAttack == null) return;
        if (State is EnemyState.Windup or EnemyState.Draw)
        {
            if (before != State && hero != null)
            {
                float reach = Controller.radius * transform.lossyScale.x +
                    hero.GetComponent<CharacterController>().radius + Tuning.LungeContactSlack;
                eliteAttack.Begin(Profile, hero.transform.position, Facing, reach);
            }
            eliteAttack.Progress(StateTime / Profile.Windup);
        }
        else if (before is EnemyState.Windup or EnemyState.Draw) eliteAttack.Clear();
    }

    void Fire(Vector3 direction) =>
        Projectile.Spawn(arrow, body != null ? body.sharedMaterial : null, transform.position + Vector3.up * BowHeight, direction,
            Tuning.ArrowSpeed, Tuning.ArrowRange, new HitInfo { damage = Profile.Damage, from = transform.position });

    // The boar's paw and charge and the archer's draw sound once as each starts. Called after the brain ticks and again at the
    // end of Tick (a cornered archer's draw starts in the switch).
    void Cue()
    {
        if (State == heard) return;
        heard = State;
        if (eliteAttack != null && (State is EnemyState.Windup or EnemyState.Draw)) SfxPlayer.Play(SfxId.PowerCharge, .92f);
        else if (State == EnemyState.Windup && Profile.Kind == EnemyKind.Charger) SfxPlayer.Play(SfxId.BoarPaw);
        else if (State == EnemyState.Charge) SfxPlayer.Play(SfxId.BoarCharge);
        else if (State == EnemyState.Draw) SfxPlayer.Play(SfxId.BowDraw);
    }

    public int TakeHit(HitInfo hit)
    {
        TryGetComponent(out MiniBoss mini);
        int soaked = 0;
        int dealt = Health.TakeDamage(mini != null ? mini.Absorb(hit.damage, out soaked) : hit.damage);
        if (dealt == 0) return soaked; // all on a mini boss's shield: the hit lands for the hero, no stagger or knockback
        if (mini != null) mini.Damaged();
        // Basic attacks still deal damage during an elite's tell. Skills with an explicit stun can interrupt it.
        bool poised = eliteAttack != null && (State is EnemyState.Windup or EnemyState.Draw) && hit.stunSeconds <= 0f;
        if (Health.Dead)
        {
            Brain.Die();
            eliteAttack?.Clear();
            SfxPlayer.Play(SfxId.EnemyDeath);
            Controller.enabled = false; // nothing bumps into or swings at a melting body
            deadFor = 0f;
            var foe = FoeType; // the dead take no hits (dealt is 0), so this runs once per death
            if (!summoned)
            {
                Session.Quests.OnKill(foe);
                Pickup.Reward(Loot.Roll(foe, Pickup.Dice), transform.position, hero, foe);
            }
            if (mini != null) mini.OnDeath();
        }
        else if (poised) return dealt;
        else
        {
            if (hit.stunSeconds > 0f) Brain.StunFor(hit.stunSeconds);
            else Brain.Hit(); // cuts a normal enemy's windup or lunge
            eliteAttack?.Clear();
        }

        var away = Flat(transform.position - hit.from);
        away = away != Vector3.zero ? away.normalized : -Facing;
        bool launched = hit.launch > 0f;
        float time = launched ? Tuning.LaunchTime : Tuning.EnemyKnockbackTime;
        pushVelocity = away * ((launched ? hit.launch : hit.knockback) / time);
        pushLeft = pushTotal = time;
        launchHeight = launched ? Tuning.LaunchHeight : 0f;
        return dealt;
    }

    /// <summary>Back home, full and idle (EnemySpawn's timer, or the hero's respawn).</summary>
    public void Respawn()
    {
        gameObject.SetActive(true);
        eliteAttack?.Clear();
        Health.Refill();
        Brain.Respawn();
        pushLeft = deadFor = healCarry = 0f;
        Facing = Vector3.back;
        var controller = Controller;
        controller.enabled = false;
        transform.position = Home;
        controller.enabled = true;
        if (body != null) body.transform.localScale = Vector3.one;
        if (body != null) body.transform.localPosition = Vector3.zero;
        var flash = GetComponent<SpriteFlash>();
        if (flash != null) flash.Stop();
    }

    public void Alert() => Brain.Alert();

    Vector3 ToHero() => hero != null && hero.Alive ? Flat(hero.transform.position - transform.position) : Vector3.positiveInfinity;

    static Vector3 Towards(Vector3 offset) => offset.sqrMagnitude > 1e-6f && !float.IsInfinity(offset.x) ? offset.normalized : Vector3.zero;

    // Flat offset to walk along towards target: straight when it is near and nothing blocks the line, else to the next
    // corner of a path found every PathRefresh seconds. False when the NavMesh has no complete path there.
    bool Steer(Vector3 target, float dt, out Vector3 offset)
    {
        var from = transform.position;
        offset = Flat(target - from);
        if (State != pathFor) repathIn = 0f;
        pathFor = State;
        bool onMesh = NavMesh.SamplePosition(from, out var start, SampleReach, NavMesh.AllAreas);
        if (offset.magnitude < Tuning.DirectChaseRange && onMesh && !NavMesh.Raycast(start.position, target, out _, NavMesh.AllAreas)) return true;

        repathIn -= dt;
        if (repathIn <= 0f)
        {
            repathIn = Tuning.PathRefresh;
            path ??= new NavMeshPath();
            cornerCount = 0;
            if (onMesh && NavMesh.SamplePosition(target, out var end, SampleReach, NavMesh.AllAreas)
                && NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                cornerCount = path.GetCornersNonAlloc(corners);
            corner = 1; // corners[0] is where it stands
        }
        if (cornerCount == 0) return false;
        while (corner < cornerCount - 1 && Flat(corners[corner] - from).magnitude < CornerReached) corner++;
        offset = Flat(corners[Mathf.Min(corner, cornerCount - 1)] - from);
        return true;
    }

    // Away from the hero with BackOffLook of NavMesh ahead: straight back, else 45 degrees to either side. False when cornered.
    bool BackOff(Vector3 toHero, out Vector3 way)
    {
        way = Vector3.zero;
        if (!NavMesh.SamplePosition(transform.position, out var start, SampleReach, NavMesh.AllAreas)) return false;
        var back = toHero.sqrMagnitude > 1e-6f ? -toHero.normalized : -Facing;
        foreach (float turn in BackOffTurns)
        {
            way = Quaternion.Euler(0f, turn, 0f) * back;
            if (!NavMesh.Raycast(start.position, start.position + way * BackOffLook, out _, NavMesh.AllAreas)) return true;
        }
        return false;
    }

    // Something solid (not the hero, not an enemy) within this step of the body's capsule.
    bool WallAhead(Vector3 step)
    {
        var cc = Controller;
        return Physics.SphereCast(transform.position + cc.center, cc.radius, step.normalized, out _, step.magnitude + cc.skinWidth,
            Solid, QueryTriggerInteraction.Ignore);
    }

    // Before the attack starts: the archer's arrow flies from bow height to the hero; the boar's whole body must pass up to
    // where it meets the hero (WallAhead's cast), else the charge ends in the tree. Once drawn, a lost line still looses the arrow.
    bool LineClear(Vector3 toHero)
    {
        float d = toHero.magnitude;
        var dir = toHero / d;
        if (Profile.Kind == EnemyKind.Ranged)
            return !Physics.Raycast(transform.position + Vector3.up * BowHeight, dir, d, Solid, QueryTriggerInteraction.Ignore);
        float meet = d - Controller.radius * transform.lossyScale.x - hero.GetComponent<CharacterController>().radius;
        return meet <= 0f || !WallAhead(dir * meet);
    }

    static readonly int Solid = ~((1 << HeroCombat.HeroLayer) | (1 << HeroCombat.EnemyLayer));

    // A soft push away from every living enemy inside SeparationRadius, stronger the closer it is. A lunge or charge is not pushed.
    Vector3 Separation()
    {
        if (State is EnemyState.Lunge or EnemyState.Charge) return Vector3.zero;
        var push = Vector3.zero;
        int n = Physics.OverlapSphereNonAlloc(transform.position, Tuning.SeparationRadius, Near, 1 << HeroCombat.EnemyLayer, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var other = Near[i].GetComponent<Enemy>();
            if (other == null || other == this || !other.Alive) continue;
            var away = Flat(transform.position - other.transform.position);
            float d = away.magnitude;
            if (d < 1e-4f || d >= Tuning.SeparationRadius) continue; // exactly on top: no side to push to (spawns never are)
            push += away / d * (1f - d / Tuning.SeparationRadius);
        }
        return push * Tuning.SeparationSpeed;
    }

    void Face(Vector3 direction)
    {
        var d = Towards(direction);
        if (d != Vector3.zero) Facing = d;
    }

    // A knockback or launch replaces walking until it ends; a launch also lifts the body along an arc.
    void Move(float dt, Vector3 velocity)
    {
        var step = velocity * dt;
        if (pushLeft > 0f)
        {
            step = pushVelocity * Mathf.Min(pushLeft, dt); // the last frame covers only what is left: exact distance
            pushLeft = Mathf.Max(0f, pushLeft - dt);
            float p = 1f - pushLeft / pushTotal;
            if (body != null && launchHeight > 0f) body.transform.localPosition = Vector3.up * (4f * launchHeight * p * (1f - p));
        }
        // shortcut: no gravity, enemies keep their home's height (flat floors); this also pulls one down that rode up on
        // another body. Add gravity if a floor gets slopes or steps.
        step.y = Home.y - transform.position.y;
        if (step == Vector3.zero) return;
        if (Controller.enabled) Controller.Move(step);
        else transform.position += step; // dead: a killing blow still carries the body
    }

    void Refill(float dt)
    {
        healCarry += Profile.MaxHp * Tuning.ReturnHealPerSecond * dt;
        int whole = (int)healCarry;
        Health.Heal(whole);
        healCarry -= whole;
    }

    // Squashes flat into the ground, then hides; EnemySpawn counts the respawn time.
    void Melt(float dt)
    {
        deadFor += dt;
        float p = Mathf.Clamp01(deadFor / Tuning.DeathFade);
        if (body != null) body.transform.localScale = new Vector3(1f + 0.5f * p, 1f - p, 1f);
        if (p >= 1f && pushLeft <= 0f) gameObject.SetActive(false);
    }

    void AlertGroup()
    {
        var mine = Spawn;
        if (mine == null || string.IsNullOrEmpty(mine.group)) return;
        foreach (var other in FindObjectsByType<EnemySpawn>())
        {
            if (other == mine || other.group != mine.group || other.enemy == null || !other.enemy.gameObject.activeInHierarchy) continue;
            if (Flat(other.enemy.transform.position - transform.position).magnitude <= mine.alertRadius) other.enemy.Alert();
        }
    }
}
