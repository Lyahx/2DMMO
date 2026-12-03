using Game.Rules;
using UnityEngine;

// One enemy body. EnemyBrain decides; this moves the CharacterController by the brain's state, lands the lunge on the
// hero (once per lunge), takes hits (HeroCombat flashes it; knockback and launch are here) and melts away on death.
// Its home is the parent EnemySpawn, which also brings it back. Tick runs on scaled time, so hit-stop freezes it.
// shortcut: chases in a straight line and slides along obstacles (no NavMesh); move to NavMesh if Stage 3's floor snags enemies.
[RequireComponent(typeof(CharacterController))]
public class Enemy : MonoBehaviour, IHittable
{
    public enum Species { Slime, Wolf }

    [SerializeField] Species species;
    [SerializeField] SpriteRenderer body;
    public HeroCombat hero;

    EnemyBrain brain;
    Health health;
    Vector3 lungeDir, pushVelocity;
    float pushLeft, pushTotal, launchHeight, deadFor, healCarry;
    bool lungeLanded;

    public EnemyProfile Profile => species == Species.Wolf ? EnemyProfile.Wolf : EnemyProfile.Slime;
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

    void Update() => Tick(Time.deltaTime);

    public void Tick(float dt)
    {
        if (State == EnemyState.Dead)
        {
            Move(dt, Vector3.zero);
            Melt(dt);
            return;
        }
        Health.Tick(dt);

        var toHero = ToHero();
        var before = State;
        Brain.Tick(dt, toHero.magnitude, Flat(Home - transform.position).magnitude);
        if (before == EnemyState.Idle && State == EnemyState.Chase) AlertGroup();
        if (State == EnemyState.Lunge && before != EnemyState.Lunge)
        {
            lungeDir = toHero.sqrMagnitude > 0f && !float.IsInfinity(toHero.x) ? toHero.normalized : Facing;
            lungeLanded = false;
        }

        var toHome = Flat(Home - transform.position);
        Vector3 velocity = Vector3.zero;
        switch (State)
        {
            case EnemyState.Chase: velocity = Towards(toHero) * Profile.ChaseSpeed; break;
            case EnemyState.Windup: Face(toHero); break;
            case EnemyState.Lunge: velocity = lungeDir * Profile.LungeSpeed; break;
            case EnemyState.Return:
                velocity = Towards(toHome) * Profile.ReturnSpeed;
                Refill(dt);
                break;
        }
        Face(velocity);
        Move(dt, velocity);

        if (State == EnemyState.Lunge && !lungeLanded && hero != null && hero.Alive)
        {
            float reach = Controller.radius + hero.GetComponent<CharacterController>().radius + Tuning.LungeContactSlack;
            if (ToHero().magnitude <= reach)
            {
                lungeLanded = true; // a rolled-through lunge is spent too
                hero.TakeHit(new HitInfo { damage = Profile.Damage, from = transform.position, knockback = Tuning.EnemyHitKnockback });
            }
        }
    }

    public int TakeHit(HitInfo hit)
    {
        int dealt = Health.TakeDamage(hit.damage);
        if (dealt == 0) return 0;
        if (Health.Dead)
        {
            Brain.Die();
            SfxPlayer.Play(SfxId.EnemyDeath);
            Controller.enabled = false; // nothing bumps into or swings at a melting body
            deadFor = 0f;
        }
        else Brain.Hit(); // cuts a windup or lunge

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
            if (Flat(other.enemy.transform.position - transform.position).magnitude <= Tuning.GroupAlertRadius) other.enemy.Alert();
        }
    }
}
