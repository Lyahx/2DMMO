using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using N = System.Numerics;

// The tree guardian's body. BossBrain decides; this puts the red GroundMarkers down when a telegraph starts (the root
// strike's cone is aimed at the hero then and stays put, the rain falls round where the hero stood), hits the hero on the
// Strike tick if they stand in the area, and clears the marks. It never moves: blows, knockback and launches only hurt it.
// The fight begins when the hero walks into the arena (BossArena calls Begin); a hero who dies leaves the floor, and Kat1
// loads a living boss fresh. A dead boss stays down for BossRespawnSeconds of play time (Session keeps when it is back, so
// Kat1 loads it fallen until then), then stands up where it fell; a repeat kill pays without the one-time sword.
// Scaled time, so a hit-stop freezes it.
public class Boss : MonoBehaviour, IHittable
{
    const float HurtShow = 0.2f; // the hurt frame after a landed blow, while it waits between patterns
    const float DropAhead = 1.5f; // its reward falls this far in front of the trunk (towards the camera), not behind the tree

    [SerializeField] SpriteRenderer body;
    [SerializeField] FxSprites fx; // markLine, markFill, rain
    public HeroCombat hero;
    public const string DisplayName = "Ağaç Koruyucu";
    public static System.Func<float> Clock = () => Session.PlayTime; // tests swap in their own
    public static System.Random HeartDice = new System.Random();

    readonly List<GroundMarker> markers = new();
    N.Vector2[] rain = { };
    BossState seen;
    float hurtLeft;

    public BossBrain Brain { get; set; } = new BossBrain(); // tests swap in fixed dice
    public BossState State => Brain.State;
    public BossPattern Pattern => Brain.Pattern;
    public BossPattern? SecondaryPattern => Brain.SecondaryPattern;
    public float StateTime => Brain.StateTime;
    public Health Health => Brain.Health;
    public bool Alive => !Health.Dead;
    /// <summary>Begun and not dead: the HUD shows the bar.</summary>
    public bool Fighting => State != BossState.Idle && State != BossState.Dead;
    public bool Hurt => hurtLeft > 0f;
    public SpriteRenderer Body => body;
    /// <summary>Where the current (or last) root strike points, fixed when its mark appeared.</summary>
    public Vector3 ConeFacing { get; private set; } = Vector3.back;
    public IReadOnlyList<GroundMarker> Markers => markers;

    static N.Vector2 Flat(Vector3 v) => new(v.x, v.z);

    void Start()
    {
        if (!Session.BossDefeated) return;
        if (BossRespawn.Waiting(FloorBoss.Grove, Clock())) StayDead();
        Pickup.RestoreReward(FloorReward.BossSword, RewardPosition, hero);
    }

    Vector3 RewardPosition => transform.position + Vector3.back * DropAhead;

    void Update() => Tick(Time.deltaTime);

    /// <summary>Fallen before this floor loaded: dead on its last frame, no colliders, no sound.</summary>
    public void StayDead()
    {
        Brain.Defeat();
        seen = BossState.Dead;
        DropColliders();
    }

    /// <summary>Back after its wait: full health, a fresh brain, solid again, Idle until the hero walks in.</summary>
    public void Revive()
    {
        Brain = new BossBrain();
        seen = BossState.Idle;
        hurtLeft = 0f;
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = true;
    }

    public void Tick(float dt)
    {
        if (State == BossState.Dead && !BossRespawn.Waiting(FloorBoss.Grove, Clock())) Revive();
        hurtLeft = Mathf.Max(0f, hurtLeft - dt);
        Brain.Tick(dt);
        React();
    }

    /// <summary>The fight starts: the first mark goes down. Only from Idle.</summary>
    public void Begin()
    {
        Brain.Start();
        React();
    }

    // No knockback or launch: a tree stays rooted. HeroCombat flashes it, shows the number and freezes the game.
    public int TakeHit(HitInfo hit)
    {
        int dealt = Brain.TakeDamage(hit.damage);
        if (dealt > 0) hurtLeft = HurtShow;
        React();
        return dealt;
    }

    // Acts once on every state the brain enters; the telegraph also fills its marks each frame.
    void React()
    {
        var state = State;
        if (state != seen)
        {
            seen = state;
            switch (state)
            {
                case BossState.Telegraph: Mark(); break;
                case BossState.Strike: Strike(); break;
                case BossState.Roar: Roar(); break;
                case BossState.Dead: Fall(); break;
            }
        }
        if (state == BossState.Telegraph)
            foreach (var m in markers) m.Progress = StateTime / Tuning.BossTelegraph;
    }

    void Mark()
    {
        var at = transform.position;
        var target = hero != null ? hero.transform.position : at + ConeFacing;
        MarkPattern(Pattern, at, target);
        if (SecondaryPattern is BossPattern secondary)
            MarkPattern(secondary, at, target);
    }

    void MarkPattern(BossPattern pattern, Vector3 at, Vector3 target)
    {
        switch (pattern)
        {
            case BossPattern.Cone:
                var aim = target - at;
                aim.y = 0f;
                if (aim.sqrMagnitude > 1e-6f) ConeFacing = aim.normalized;
                Add(at, ConeFacing, Tuning.BossConeRange, true, null);
                break;
            case BossPattern.Ring:
                Add(at, Vector3.right, Tuning.BossRingOuter, false, null);
                break;
            default:
                rain = Brain.RainPoints(Flat(target));
                for (int i = 0; i < rain.Length; i++)
                    Add(new Vector3(rain[i].X, at.y, rain[i].Y), Vector3.right, Tuning.BossRainRadius, true, fx.rain[i % fx.rain.Length]);
                break;
        }

        void Add(Vector3 center, Vector3 facing, float radius, bool grow, Sprite drop)
        {
            int k = (int)pattern;
            markers.Add(GroundMarker.Spawn(transform, fx.markLine[k], fx.markFill[k], center, facing, radius, grow, drop));
        }
    }

    void Strike()
    {
        ClearMarkers();
        StrikeCue(Pattern);
        if (SecondaryPattern is BossPattern secondary) StrikeCue(secondary);
        if (hero == null || !hero.Alive) return;

        var point = Flat(hero.transform.position);
        int damage = InArea(Pattern, point) ? BossBrain.Damage(Pattern) : 0;
        // Simultaneous overlapping areas take the strongest hit, preserving the old damage per blow.
        if (SecondaryPattern is BossPattern other && InArea(other, point))
            damage = Mathf.Max(damage, BossBrain.Damage(other));
        if (damage > 0) hero.TakeHit(new HitInfo { damage = damage, from = transform.position });
    }

    static void StrikeCue(BossPattern pattern)
    {
        SfxPlayer.Play(pattern switch { BossPattern.Cone => SfxId.RootStrike, BossPattern.Ring => SfxId.Quake, _ => SfxId.Rain });
        if (pattern == BossPattern.Ring) CameraShake.Request(Tuning.ShakeQuake, Tuning.ShakeQuakeTime);
    }

    void Roar()
    {
        SfxPlayer.Play(SfxId.BossRoar);
        CameraShake.Request(Tuning.ShakeRoar, Tuning.ShakeRoarTime); // spec: the screen shakes briefly
    }

    bool InArea(BossPattern pattern, N.Vector2 p)
    {
        var origin = Flat(transform.position);
        switch (pattern)
        {
            case BossPattern.Cone: return BossBrain.InCone(origin, Flat(ConeFacing), p);
            case BossPattern.Ring: return BossBrain.InRing(origin, p);
            default:
                foreach (var c in rain) if (N.Vector2.Distance(c, p) <= Tuning.BossRainRadius) return true;
                return false;
        }
    }

    void Fall()
    {
        ClearMarkers();
        DropColliders();
        bool first = !Session.BossDefeated;
        Session.BossDefeated = true;
        BossRespawn.Defeat(FloorBoss.Grove, Clock());
        SfxPlayer.Play(SfxId.BossDeath);
        var drop = Loot.Roll(Foe.Boss, Pickup.Dice);
        if (!first) drop = new Drop(drop.Xp, drop.Gold, null); // the forest sword is the first kill's only
        Pickup.Reward(drop, RewardPosition, hero, Foe.Boss, oneTime: FloorReward.BossSword);
        string heart = first || BossRespawn.RepeatHeart(HeartDice) ? Pickup.Heart(ItemId.ForestHeart, RewardPosition, hero) : "";
        FindAnyObjectByType<Hud>()?.Reward($"+{drop.Xp} XP  +{drop.Gold} altın{heart}");
        SaveGame.Save();
    }

    void DropColliders()
    {
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false; // the hero walks over the fallen tree
    }

    void ClearMarkers()
    {
        foreach (var m in markers)
        {
            if (m == null) continue;
            if (Application.isPlaying) Destroy(m.gameObject);
            else DestroyImmediate(m.gameObject); // EditMode tests
        }
        markers.Clear();
    }
}
