using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(BoxCollider))]
public sealed class FrostGuardian : MonoBehaviour, IHittable
{
    public const string DisplayName = "Kırık Taç";
    public const int MaximumHp = 860;
    public static System.Func<float> Clock = () => Session.PlayTime; // tests swap in their own
    public static System.Random HeartDice = new System.Random();
    const int ChargeDamage = 38, IceDamage = 31, FractureDamage = 41;
    const float ChargeRange = 7f, ChargeSpeed = 13f, ChargeHalfWidth = 1.26f, ChargeReach = .85f;
    const float IceRadius = 1.24f, IceAfterglow = .16f;
    const float FractureWindup = 1.18f, FractureHalfWidth = .98f, FractureSpacing = 3.24f;

    [SerializeField] HeroCombat hero;
    [SerializeField] SpriteRenderer body;
    [SerializeField] DirectionalClips clips;
    [SerializeField] FxSprites fx;
    [SerializeField] Sprite fallingShard;
    [SerializeField] float arenaSide = 14.4f, arenaSouth = 12.6f, arenaNorth = 10.4f;

    enum Phase { Dormant, Ready, ChargeWarning, Charge, Icefall, Fracture, Recovery, Fallen }

    sealed class IceDrop
    {
        public Vector3 Center;
        public float AppearAt, ImpactAt;
        public GroundMarker Marker;
        public bool Landed;
    }

    readonly List<IceDrop> drops = new(4);
    readonly List<SpriteRenderer> fractures = new(3);
    Phase phase;
    Vector3 home, origin, facing = Vector3.back;
    float elapsed, attackTime, windup, travelDistance, moved, hurt, iceStrike;
    bool useIcefall, chargeHit;
    int attacksSinceFracture = 2;
    bool northboundFracture;
    Vector3 fractureDirection;
    float fractureHalfLength;
    Transform marks;
    SpriteRenderer laneFill;
    static Sprite flatPatch;

    public Health Health { get; } = new(MaximumHp, 0f);
    public bool Alive => !Health.Dead;
    public bool Fighting => phase != Phase.Dormant && phase != Phase.Fallen;
    public bool Charging => phase == Phase.Charge;
    public int WarningCount
    {
        get
        {
            int count = fractures.Count + (laneFill != null ? 1 : 0);
            foreach (var drop in drops)
                if (drop.Marker != null && !drop.Landed) count++;
            return count;
        }
    }
    bool Enraged => Health.Current <= Health.Max / 2;
    bool Shattered => Health.Current <= Health.Max / 3;

    void Awake() => home = transform.position;

    void Start()
    {
        if (!BossRespawn.Waiting(FloorBoss.Frost, Clock())) return;
        Health.TakeDamage(Health.Max);
        Fall(false);
        elapsed = float.PositiveInfinity;
    }

    void Update() => Tick(Time.deltaTime);

    public void Tick(float dt)
    {
        if (!Alive && !BossRespawn.Waiting(FloorBoss.Frost, Clock())) Revive();
        if (!Alive || dt <= 0f) return;
        if (hero == null || !hero.Alive || !InsideArena(hero.transform.position))
        {
            if (Fighting) ResetFight();
            return;
        }
        if (phase == Phase.Dormant)
        {
            Enter(Phase.Ready);
            SfxPlayer.Play(SfxId.BossRoar, 1.12f);
            return;
        }

        elapsed += dt;
        hurt = Mathf.Max(0f, hurt - dt);
        iceStrike = Mathf.Max(0f, iceStrike - dt);
        if (drops.Count > 0)
        {
            attackTime += dt;
            UpdateIce();
            if (!hero.Alive) return;
        }

        switch (phase)
        {
            case Phase.Ready when elapsed >= .65f:
                BeginAttack();
                break;
            case Phase.ChargeWarning:
                laneFill.color = new Color(.97f, .41f, .24f, Mathf.Lerp(.18f, .52f, elapsed / windup));
                if (elapsed >= windup)
                {
                    Enter(Phase.Charge);
                    SfxPlayer.Play(SfxId.BoarCharge, .88f);
                }
                break;
            case Phase.Charge:
                MoveCharge(dt);
                break;
            case Phase.Icefall when drops.Count == 0:
                Enter(Phase.Recovery);
                break;
            case Phase.Fracture:
                TickFracture();
                break;
            case Phase.Recovery when drops.Count == 0 && elapsed >= (Shattered ? .57f : Enraged ? .65f : .96f):
                BeginAttack();
                break;
        }
    }

    public int TakeHit(HitInfo hit)
    {
        if (!Fighting) return 0;
        int applied = Health.TakeDamage(hit.damage);
        if (applied <= 0) return 0;
        hurt = .17f;
        if (!Alive) Fall(true);
        return applied;
    }

    bool InsideArena(Vector3 point)
    {
        var delta = point - home;
        return Mathf.Abs(delta.x) <= arenaSide && delta.z >= -arenaSouth && delta.z <= arenaNorth;
    }

    /// <summary>Back after its wait: full health at home, solid again, dormant until the hero walks in.</summary>
    public void Revive()
    {
        ResetFight();
        GetComponent<BoxCollider>().enabled = true;
    }

    void ResetFight()
    {
        ClearMarks();
        transform.position = home;
        Health.Refill();
        useIcefall = false;
        attacksSinceFracture = 2;
        northboundFracture = false;
        hurt = iceStrike = 0f;
        facing = Vector3.back;
        Enter(Phase.Dormant);
    }

    void BeginAttack()
    {
        var target = hero.transform.position;
        target.y = home.y;
        var direction = target - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > .0025f) facing = direction.normalized;
        attackTime = 0f;
        if (Shattered && attacksSinceFracture >= 2)
        {
            BeginFracture(target);
            return;
        }
        if (Shattered) attacksSinceFracture++;
        if (useIcefall)
        {
            var side = Vector3.Cross(Vector3.up, facing);
            float warning = Enraged ? .8f : 1f;
            ScheduleDrop(target, 0f, warning);
            ScheduleDrop(target - side * 3f, .24f, warning);
            ScheduleDrop(target + side * 3f, .48f, warning);
            if (Enraged) ScheduleDrop(target - facing * 3.1f, .69f, warning);
            Enter(Phase.Icefall);
            UpdateIce();
            SfxPlayer.Play(SfxId.PowerCharge, 1.37f);
        }
        else
        {
            origin = transform.position;
            chargeHit = false;
            moved = 0f;
            windup = Enraged ? .92f : 1.12f;
            travelDistance = ChargeDistance(origin - home, facing);
            MakeLane();
            if (Enraged)
            {
                // The additional drop uses the original aim, with its own warning and a delayed strike.
                float impact = windup + travelDistance / ChargeSpeed + .42f;
                ScheduleDrop(target, impact - .87f, .87f);
            }
            Enter(Phase.ChargeWarning);
            SfxPlayer.Play(SfxId.BoarPaw, 1.19f);
        }
        useIcefall = !useIcefall;
    }

    void BeginFracture(Vector3 target)
    {
        attacksSinceFracture = 0;
        northboundFracture = !northboundFracture;
        fractureDirection = northboundFracture ? Vector3.forward : Vector3.right;
        Vector3 axis = northboundFracture ? Vector3.right : Vector3.forward;
        float min = northboundFracture ? -arenaSide : -arenaSouth;
        float max = northboundFracture ? arenaSide : arenaNorth;
        float inset = FractureSpacing + FractureHalfWidth + .45f;
        float middle = Mathf.Clamp(Vector3.Dot(target - home, axis), min + inset, max - inset);
        fractureHalfLength = northboundFracture ? (arenaSouth + arenaNorth) * .5f : arenaSide;
        Vector3 origin = northboundFracture ? home + Vector3.forward * ((arenaNorth - arenaSouth) * .5f) : home;
        for (int i = -1; i <= 1; i++)
        {
            Vector3 center = origin + axis * (middle + i * FractureSpacing);
            fractures.Add(MakeStrip("Taç Çatlağı", center, fractureDirection, fractureHalfLength,
                FractureHalfWidth, new Color(.71f, .81f, 1f, .92f)));
        }
        Enter(Phase.Fracture);
        SfxPlayer.Play(SfxId.PowerCharge, .82f);
    }

    void TickFracture()
    {
        float progress = Mathf.Clamp01(elapsed / FractureWindup);
        foreach (var fracture in fractures)
            fracture.color = new Color(.49f, .65f, 1f, Mathf.Lerp(.18f, .72f, progress));
        if (progress < 1f) return;

        bool hit = false;
        Vector3 from = home;
        foreach (var fracture in fractures)
        {
            Vector3 center = fracture.transform.position;
            Vector3 delta = hero.transform.position - center;
            delta.y = 0f;
            float along = Vector3.Dot(delta, fractureDirection);
            if (Mathf.Abs(along) <= fractureHalfLength &&
                (delta - fractureDirection * along).sqrMagnitude <= FractureHalfWidth * FractureHalfWidth)
            {
                hit = true;
                from = center + fractureDirection * along;
            }
            Remove(fracture.transform.parent.gameObject);
        }
        fractures.Clear();
        if (hit) hero.TakeHit(new HitInfo { damage = FractureDamage, from = from });
        iceStrike = .24f;
        SfxPlayer.Play(SfxId.Quake, 1.18f);
        CameraShake.Request(.11f, .21f);
        Enter(Phase.Recovery);
    }

    float ChargeDistance(Vector3 local, Vector3 direction)
    {
        const float margin = 1.45f;
        float x = direction.x > 0f ? arenaSide - margin : -arenaSide + margin;
        float z = direction.z > 0f ? arenaNorth - margin : -arenaSouth + margin;
        float xLimit = Mathf.Abs(direction.x) > .001f ? (x - local.x) / direction.x : float.PositiveInfinity;
        float zLimit = Mathf.Abs(direction.z) > .001f ? (z - local.z) / direction.z : float.PositiveInfinity;
        return Mathf.Max(0f, Mathf.Min(ChargeRange, Mathf.Min(xLimit, zLimit)));
    }

    void MoveCharge(float dt)
    {
        float previous = moved;
        moved = Mathf.Min(travelDistance, moved + ChargeSpeed * dt);
        transform.position = origin + facing * moved;
        var delta = hero.transform.position - origin;
        delta.y = 0f;
        float along = Vector3.Dot(delta, facing);
        Vector3 lateral = delta - facing * along;
        if (!chargeHit && along >= previous - ChargeReach && along <= moved + ChargeReach &&
            lateral.sqrMagnitude <= ChargeHalfWidth * ChargeHalfWidth)
        {
            chargeHit = true;
            hero.TakeHit(new HitInfo { damage = ChargeDamage, from = origin + facing * previous, knockback = .7f });
        }
        if (moved < travelDistance) return;
        if (laneFill != null) Remove(laneFill.transform.parent.gameObject);
        laneFill = null;
        SfxPlayer.Play(SfxId.BoarCrash, 1.05f);
        CameraShake.Request(.07f, .16f);
        Enter(Phase.Recovery);
    }

    void ScheduleDrop(Vector3 target, float delay, float warning)
    {
        var local = target - home;
        if (Mathf.Abs(local.x) > arenaSide - IceRadius || local.z < -arenaSouth + IceRadius || local.z > arenaNorth - IceRadius)
        {
            if (delay > 0f && drops.Count > 0) return; // preserve space to dodge at the edges
            local.x = Mathf.Clamp(local.x, -arenaSide + IceRadius, arenaSide - IceRadius);
            local.z = Mathf.Clamp(local.z, -arenaSouth + IceRadius, arenaNorth - IceRadius);
        }
        drops.Add(new IceDrop { Center = home + local, AppearAt = delay, ImpactAt = delay + warning });
    }

    void UpdateIce()
    {
        const int art = (int)BossPattern.Rain;
        for (int i = 0; i < drops.Count;)
        {
            var drop = drops[i];
            if (!drop.Landed && attackTime >= drop.AppearAt)
            {
                if (fx != null)
                {
                    if (drop.Marker == null)
                        drop.Marker = GroundMarker.Spawn(Marks(), fx.markLine[art], fx.markFill[art], drop.Center,
                            Vector3.right, IceRadius, drop: fallingShard);
                    drop.Marker.Progress = Mathf.InverseLerp(drop.AppearAt, drop.ImpactAt, attackTime);
                }
                if (attackTime >= drop.ImpactAt)
                {
                    drop.Landed = true;
                    iceStrike = .24f;
                    var delta = hero.transform.position - drop.Center;
                    delta.y = 0f;
                    if (delta.sqrMagnitude <= IceRadius * IceRadius)
                        hero.TakeHit(new HitInfo { damage = IceDamage, from = drop.Center });
                    SfxPlayer.Play(SfxId.Rain, 1.23f);
                }
            }
            if (drop.Landed && attackTime >= drop.ImpactAt + IceAfterglow)
            {
                if (drop.Marker != null) Remove(drop.Marker.gameObject);
                drops.RemoveAt(i);
            }
            else i++;
        }
    }

    void MakeLane() => laneFill = MakeStrip("Atılma uyarısı", origin + facing * (travelDistance * .5f), facing,
        travelDistance * .5f + ChargeReach, ChargeHalfWidth, new Color(1f, .50f, .30f, .82f));

    SpriteRenderer MakeStrip(string name, Vector3 center, Vector3 direction, float halfLength, float halfWidth, Color line)
    {
        if (flatPatch == null)
        {
            var white = Texture2D.whiteTexture;
            flatPatch = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), Vector2.one * .5f, white.width);
            flatPatch.hideFlags = HideFlags.DontSave;
        }

        var lane = new GameObject(name).transform;
        lane.SetParent(Marks(), false);
        lane.SetPositionAndRotation(center + Vector3.up * .036f, HitFx.SlashRotation(direction));
        const float edge = .065f;
        var fill = Patch(Vector2.zero, new Vector2(halfLength * 2f, halfWidth * 2f), new Color(line.r, line.g, line.b, .18f));
        foreach (int side in new[] { -1, 1 })
        {
            Patch(new Vector2(0f, side * (halfWidth - edge * .5f)), new Vector2(halfLength * 2f, edge), line);
            Patch(new Vector2(side * (halfLength - edge * .5f), 0f), new Vector2(edge, halfWidth * 2f), line);
        }
        return fill;

        SpriteRenderer Patch(Vector2 position, Vector2 size, Color color)
        {
            var sr = new GameObject("Atılma izi").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(lane, false);
            sr.transform.localPosition = position;
            sr.transform.localScale = new Vector3(size.x, size.y, 1f);
            sr.sprite = flatPatch;
            sr.color = color;
            sr.sortingOrder = color.a > .2f ? 1 : 0;
            sr.shadowCastingMode = ShadowCastingMode.Off;
            return sr;
        }
    }

    Transform Marks()
    {
        if (marks != null) return marks;
        var root = new GameObject("Kırık Taç uyarıları");
        SceneManager.MoveGameObjectToScene(root, gameObject.scene);
        marks = root.transform;
        return marks;
    }

    void Fall(bool reward)
    {
        ClearMarks();
        Enter(Phase.Fallen);
        GetComponent<BoxCollider>().enabled = false;
        if (!reward) return;
        bool first = !Session.FrostGuardianDefeated;
        Session.FrostGuardianDefeated = true;
        BossRespawn.Defeat(FloorBoss.Frost, Clock());
        Session.AddGold(260);
        // before GainXp: a level-up saves
        string heart = first || BossRespawn.RepeatHeart(HeartDice) ? Pickup.Heart(ItemId.FrostHeart, transform.position, hero) : "";
        int levels = HeroCombat.GainXp(700);
        SfxPlayer.Play(SfxId.BossDeath, .8f);
        FindAnyObjectByType<Hud>()?.Reward("+700 XP  +260 altın" + heart);
        if (levels == 0) SaveGame.Save(); // GainXp already saves on a level-up.
    }

    void Enter(Phase value)
    {
        phase = value;
        elapsed = 0f;
    }

    void ClearMarks()
    {
        drops.Clear();
        fractures.Clear();
        laneFill = null;
        if (marks == null) return;
        Remove(marks.gameObject);
        marks = null;
    }

    void OnDisable() => ClearMarks();

    static void Remove(GameObject value)
    {
        value.SetActive(false);
        if (Application.isPlaying) Destroy(value);
        else DestroyImmediate(value);
    }

    void LateUpdate()
    {
        var camera = Camera.main;
        if (camera == null || clips == null || body == null) return;
        if (phase == Phase.Fallen) elapsed += Time.deltaTime;
        string name = phase switch
        {
            Phase.ChargeWarning => "windup",
            Phase.Charge => "walk",
            Phase.Icefall => iceStrike > 0f ? "strike" : "windup",
            Phase.Fracture => "windup",
            Phase.Fallen => "dead",
            _ when iceStrike > 0f => "strike",
            _ when hurt > 0f => "hurt",
            _ => "idle"
        };
        var side = HeroAnimator.ViewFacing(facing, camera.transform.eulerAngles.y);
        var frames = clips.Get(name, side);
        if (frames == null || frames.Length == 0) return;
        var clip = clips.Find(name);
        float duration = phase switch
        {
            Phase.ChargeWarning => windup,
            Phase.Fracture => FractureWindup,
            Phase.Icefall when name == "windup" => .85f,
            _ => 0f,
        };
        if (phase == Phase.Fallen && float.IsPositiveInfinity(elapsed))
        {
            body.sprite = frames[^1];
            body.flipX = side == Facing.Left;
            return;
        }
        float time = name switch
        {
            "walk" => elapsed * 1.7f,
            "hurt" => .17f - hurt,
            "strike" => .24f - iceStrike,
            _ => clip.loop ? Time.time : elapsed
        };
        body.sprite = frames[EnemyAnimator.FrameOf(clip, frames.Length, time, duration)];
        body.flipX = side == Facing.Left;
    }
}
