using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.AI;

// v1.7.1: a mini boss, on its Enemy's GameObject. It ticks the Enemy itself, so it sees each state the brain enters: on Chase
// it loads its next move's profile (a Summon with no free helper, or called less than MiniBossSummonCooldown ago, is skipped),
// on Recover it may chain into the next move at once (enraged chain, or MiniBossChainChance), on a Summon's Lunge/Shoot it
// raises dead or hidden helpers from its pool round itself. Enraged once at half health. Affixes: Swift in the profile,
// Armored and Shielded in Absorb (Enemy.TakeHit), the rest here. Dead, it drops its rewards, rolls its comeback
// (MiniBossRespawn: Session keeps where and with what) and stays hidden until then; its spawn ticks it while it is inactive.
[RequireComponent(typeof(Enemy))]
public class MiniBoss : MonoBehaviour
{
    const float SummonRing = 1.5f;
    const float AgileReach = 8f, AgileEvery = 6f, AgileSide = 1.5f, AgileTime = .3f;
    const float RegenAfter = 4f, RegenPerSecond = .04f;
    const float ShieldEvery = 12f, ShieldTime = 5f;
    const float TrailEvery = .5f, TrailLife = 3f, TrailRadius = .6f, PoisonEvery = .5f;
    const float BurstDelay = 1f, BurstRadius = 3f;
    static readonly Color EnrageTint = new(1f, .55f, .5f), ShieldTint = new(.6f, .8f, 1f), PoisonTint = new(.45f, .9f, .35f), FireTint = new(1f, .45f, .2f), FrostTint = new(.55f, .85f, 1f);

    public Foe id;
    public Enemy[] minions = { }; // its pool (empty without Summons), each under a manual EnemySpawn
    [SerializeField] FxSprites fx; // markLine, markFill: the trail and the burst ring; none (tests): no marks
    public static System.Func<float> Clock = () => Session.PlayTime; // tests swap in their own
    public static System.Random Dice = new();

    sealed class Patch
    {
        public Vector3 at;
        public float left;
        public GroundMarker mark;
    }

    Enemy enemy;
    MiniBossAffix[] affixes = { };
    MiniBossMove move;
    int next;
    bool used, followUp;
    EnemyState seen;
    Color baseColor = Color.white;
    float summonIn, agileIn, leapLeft, quiet, healCarry, shieldIn, shieldLeft, trailIn, poisonIn, burstLeft;
    Vector3 leapVelocity, burstAt;
    GroundMarker burstMark;
    readonly List<Patch> trail = new();

    public MiniBossDesign Design => MiniBossRoster.Find(id);
    public IReadOnlyList<MiniBossAffix> Affixes => affixes;
    public bool Enraged { get; private set; }
    /// <summary>Shielded: what is left of the shield.</summary>
    public float Shield { get; private set; }

    Enemy Enemy => enemy ??= GetComponent<Enemy>();
    bool Has(MiniBossAffix affix) => System.Array.IndexOf(affixes, affix) >= 0;

    void Start()
    {
        if (Enemy.Body != null) baseColor = Enemy.Body.color;
        if (MiniBossRespawn.Waiting(Design, Clock())) gameObject.SetActive(false);
        else Appear();
    }

    void Update() => Tick(Time.deltaTime);

    public void Tick(float dt)
    {
        if (!Enemy.Alive || !gameObject.activeSelf)
        {
            if (gameObject.activeSelf) Enemy.Tick(dt); // melting
            TickBurst(dt);
            TickTrail(dt);
            if (!MiniBossRespawn.Waiting(Design, Clock())) Appear();
            return;
        }
        summonIn -= dt;
        agileIn -= dt;
        quiet += dt;
        if (leapLeft > 0f) Leap(dt); // the brain waits out the leap
        else
        {
            Enemy.Tick(dt);
            while (Enemy.State != seen) Enter(seen = Enemy.State);
        }
        var state = Enemy.State;
        if (Has(MiniBossAffix.Agile) && leapLeft <= 0f && agileIn <= 0f && state == EnemyState.Chase && HeroWithin(AgileReach)) StartLeap();
        if (Has(MiniBossAffix.Regenerating) && quiet >= RegenAfter) Regenerate(dt);
        if (Has(MiniBossAffix.Shielded)) TickShield(dt, state is not (EnemyState.Idle or EnemyState.Return));
        if (Has(MiniBossAffix.Trail) && state == EnemyState.Chase && (trailIn -= dt) <= 0f)
        {
            trailIn = TrailEvery;
            var mark = Mark(transform.position, TrailRadius, Design.Floor == Session.Kat3 ? FrostTint : Design.Floor == Session.Kat2 ? FireTint : PoisonTint);
            if (mark != null) mark.Progress = 1f;
            trail.Add(new Patch { at = transform.position, left = TrailLife, mark = mark });
        }
        TickTrail(dt);
        Tint();
    }

    // Back on the rolled spot (the stored roll, or a new one), with its affixes, full and calm.
    void Appear()
    {
        var design = Design;
        var roll = MiniBossRespawn.Current(design, Dice);
        affixes = roll.Affixes;
        var layout = MapLayout.ForScene(design.Floor);
        var (row, column) = design.Spots[roll.Spot];
        var home = GetComponentInParent<EnemySpawn>(true).transform;
        home.position = new Vector3(layout.WorldX(column), home.position.y, layout.WorldZ(row));
        Enraged = false;
        Shield = 0f;
        summonIn = agileIn = leapLeft = quiet = healCarry = shieldIn = shieldLeft = trailIn = 0f;
        next = 0;
        used = true;
        LoadNext();
        Enemy.Respawn();
        seen = Enemy.State;
    }

    void Enter(EnemyState state)
    {
        switch (state)
        {
            case EnemyState.Chase:
                if (used) LoadNext();
                break;
            case EnemyState.Windup:
            case EnemyState.Draw:
                used = true;
                break;
            case EnemyState.Lunge:
            case EnemyState.Shoot:
                if (move.Profile.Pattern == ElitePattern.Summon) Summon();
                break;
            case EnemyState.Recover:
                // a follow-up never chains itself again (Fan -> Fan would never end)
                bool enragedChain = Enraged && !followUp && move.Profile.Pattern == Design.EnragedAfter;
                if (!enragedChain && Dice.NextDouble() >= Tuning.MiniBossChainChance) break;
                if (!enragedChain) LoadNext();
                else
                {
                    var moves = Design.Moves;
                    if (moves[next] == Design.EnragedFollowUp) next = (next + 1) % moves.Length; // Rush -> Stomp is the order itself
                    Load(Design.EnragedFollowUp, true);
                }
                Enemy.SkipRecover();
                break;
        }
    }

    void LoadNext()
    {
        var moves = Design.Moves;
        for (int i = 0; i < moves.Length; i++)
        {
            var candidate = moves[next];
            next = (next + 1) % moves.Length;
            if (candidate.Profile.Pattern == ElitePattern.Summon && (summonIn > 0f || Free(out _) == 0)) continue;
            Load(candidate, false);
            return;
        }
    }

    void Load(MiniBossMove m, bool chained)
    {
        move = m;
        followUp = chained;
        used = false;
        Enemy.Use(ProfileOf(m));
    }

    EnemyProfile ProfileOf(MiniBossMove m)
    {
        var profile = MiniBossAffixes.Apply(m.Profile, affixes);
        return Enraged ? MiniBossAffixes.Enrage(profile) : profile;
    }

    // Pool members that are dead or hidden; alive: those standing.
    int Free(out int alive)
    {
        int free = 0;
        alive = 0;
        foreach (var m in minions)
        {
            if (m == null) continue;
            if (m.gameObject.activeSelf && m.Alive) alive++;
            else free++;
        }
        return free;
    }

    void Summon()
    {
        summonIn = Tuning.MiniBossSummonCooldown;
        Free(out int alive);
        int room = move.Profile.AttackCount - alive, raised = 0;
        foreach (var m in minions)
        {
            if (raised >= room) break;
            if (m == null || (m.gameObject.activeSelf && m.Alive)) continue;
            var at = transform.position + Quaternion.Euler(0f, raised * 360f / move.Profile.AttackCount, 0f) * Vector3.forward * SummonRing;
            if (NavMesh.SamplePosition(at, out var hit, SummonRing, NavMesh.AllAreas)) at = new Vector3(hit.position.x, at.y, hit.position.z);
            var spawn = m.GetComponentInParent<EnemySpawn>(true);
            spawn.transform.position = at; // its home: Respawn puts it there
            m.summoned = true;
            spawn.ResetEnemy();
            m.Alert();
            raised++;
        }
    }

    bool HeroWithin(float reach)
    {
        var hero = Enemy.hero;
        return hero != null && hero.Alive && FlatDistance(hero.transform.position, transform.position) < reach;
    }

    static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    // Agile: a leap to a point 1.5 beside the hero (left or right), no damage.
    void StartLeap()
    {
        var target = Enemy.hero.transform.position;
        var toHero = target - transform.position;
        toHero.y = 0f;
        var side = Vector3.Cross(Vector3.up, toHero.normalized) * (Dice.Next(2) == 0 ? AgileSide : -AgileSide);
        var to = target + side;
        if (NavMesh.SamplePosition(to, out var hit, 1f, NavMesh.AllAreas)) to = hit.position;
        to.y = transform.position.y;
        leapVelocity = (to - transform.position) / AgileTime;
        leapLeft = AgileTime;
        agileIn = AgileEvery;
    }

    void Leap(float dt)
    {
        float step = Mathf.Min(dt, leapLeft);
        leapLeft -= step;
        var cc = GetComponent<CharacterController>();
        if (cc.enabled) cc.Move(leapVelocity * step);
    }

    void Regenerate(float dt)
    {
        healCarry += Enemy.Health.Max * RegenPerSecond * dt;
        int whole = (int)healCarry;
        Enemy.Health.Heal(whole);
        healCarry -= whole;
    }

    // In a fight: a shield of 15% of its health for ShieldTime, every ShieldEvery (the first as the fight starts).
    void TickShield(float dt, bool fighting)
    {
        if (!fighting)
        {
            Shield = shieldIn = shieldLeft = 0f;
            return;
        }
        if ((shieldLeft -= dt) <= 0f) Shield = 0f;
        if ((shieldIn -= dt) > 0f) return;
        Shield = Enemy.Health.Max * 15 / 100;
        shieldLeft = ShieldTime;
        shieldIn = ShieldEvery;
    }

    /// <summary>A hit's damage after Armored (x0.7, at least 1) and then the shield; soaked: what the shield took.</summary>
    internal int Absorb(int damage, out int soaked)
    {
        soaked = 0;
        if (damage <= 0 || !Enemy.Alive) return damage; // Armored would make a 0 hit 1
        damage = MiniBossAffixes.DamageTaken(damage, affixes);
        soaked = Mathf.Min(damage, (int)Shield);
        Shield -= soaked;
        return damage - soaked;
    }

    /// <summary>It lost health: regeneration waits again; at half health, the first time, it enrages.</summary>
    internal void Damaged()
    {
        quiet = 0f;
        var health = Enemy.Health;
        if (Enraged || health.Dead || health.Current * 2 > health.Max) return;
        Enraged = true;
        Enemy.Use(ProfileOf(move));
        SfxPlayer.Play(SfxId.BossRoar);
    }

    /// <summary>After Pickup.Reward (XP and gold): two rare materials and a piece of gear; it rolls its comeback.</summary>
    internal void OnDeath()
    {
        var at = transform.position;
        var hero = Enemy.hero;
        foreach (var material in Loot.MiniBossMaterials(id, Pickup.EquipmentDice)) Pickup.Spawn(at, 0, material, hero);
        Pickup.SpawnInstance(at, 0, Loot.MiniBossGear(id, Pickup.EquipmentDice), hero);
        MiniBossRespawn.Defeat(Design, Clock(), Dice);
        Shield = leapLeft = 0f;
        if (Has(MiniBossAffix.DeathBurst))
        {
            burstAt = at;
            burstLeft = BurstDelay;
            burstMark = Mark(at, BurstRadius, Color.white);
        }
        SaveGame.Save();
    }

    void TickBurst(float dt)
    {
        if (burstLeft <= 0f) return;
        burstLeft -= dt;
        if (burstMark != null) burstMark.Progress = 1f - burstLeft / BurstDelay;
        if (burstLeft > 0f) return;
        Remove(burstMark);
        burstMark = null;
        var hero = Enemy.hero;
        if (hero != null && hero.Alive && FlatDistance(hero.transform.position, burstAt) <= BurstRadius)
            hero.TakeHit(new HitInfo { damage = (Enemy.Profile.Damage * 3 + 1) / 2, from = burstAt, knockback = Tuning.EnemyHitKnockback });
    }

    // Patches age out; a hero standing in any takes Damage x 0.25 (rounded up) every PoisonEvery.
    void TickTrail(float dt)
    {
        poisonIn -= dt;
        var hero = Enemy.hero;
        Patch hurting = null;
        for (int i = trail.Count - 1; i >= 0; i--)
        {
            var patch = trail[i];
            if ((patch.left -= dt) <= 0f)
            {
                Remove(patch.mark);
                trail.RemoveAt(i);
            }
            else if (hero != null && hero.Alive && FlatDistance(hero.transform.position, patch.at) <= TrailRadius) hurting = patch;
        }
        if (hurting == null || poisonIn > 0f) return;
        poisonIn = PoisonEvery;
        hero.TakeHit(new HitInfo { damage = (Enemy.Profile.Damage + 3) / 4, from = hurting.at });
    }

    // On the spawn, not on the body: the trail stays where it was left, and both outlive a body that melts away.
    GroundMarker Mark(Vector3 at, float radius, Color tint)
    {
        if (fx == null) return null;
        int k = (int)BossPattern.Rain;
        var mark = GroundMarker.Spawn(transform.parent, fx.markLine[k], fx.markFill[k], at, Vector3.right, radius);
        foreach (var r in mark.GetComponentsInChildren<SpriteRenderer>()) r.color *= tint;
        return mark;
    }

    static void Remove(GroundMarker mark)
    {
        if (mark == null) return;
        if (Application.isPlaying) Destroy(mark.gameObject);
        else DestroyImmediate(mark.gameObject); // EditMode tests
    }

    void Tint()
    {
        var body = Enemy.Body;
        if (body == null) return;
        var color = baseColor * (Shield > 0f ? ShieldTint : Enraged ? EnrageTint : Color.white);
        color.a = body.color.a; // SpriteFlash's blink owns the alpha
        body.color = color;
    }
}
