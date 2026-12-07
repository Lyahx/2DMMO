using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(BoxCollider))]
public sealed class DesertGuardian : MonoBehaviour, IHittable
{
    public const string DisplayName = "Sarnıç Nöbetçisi";
    public const int MaximumHp = 640;
    public static System.Func<float> Clock = () => Session.PlayTime; // tests swap in their own
    public static System.Random HeartDice = new System.Random();
    const float ArenaSide = 19f, ArenaSouth = 7.4f, ArenaNorth = 9f;
    const float WellRadius = 1.5f, StrikeDuration = .43f;
    const int ChannelDamage = 27, WellDamage = 32;

    [SerializeField] HeroCombat hero;
    [SerializeField] SpriteRenderer body;
    [SerializeField] DirectionalClips clips;
    [SerializeField] FxSprites fx;

    readonly List<GroundMarker> wells = new();
    readonly List<SpriteRenderer> channels = new();
    readonly List<Vector3> targets = new();
    enum Phase { Idle, Rest, Warning, Strike, Fallen }
    Phase phase;
    int pattern;
    float elapsed, hurt, warningDuration;
    bool echoPending;
    Vector3 facing = Vector3.back;
    static Sprite patch;

    public Health Health { get; } = new(MaximumHp, 0f);
    public bool Alive => !Health.Dead;
    public bool Fighting => phase is Phase.Rest or Phase.Warning or Phase.Strike;
    public int WarningCount => wells.Count + channels.Count;
    bool Enraged => Health.Current <= Health.Max / 2;
    bool Inside(Vector3 point)
    {
        var delta = point - transform.position;
        return Mathf.Abs(delta.x) <= ArenaSide && delta.z >= -ArenaSouth && delta.z <= ArenaNorth;
    }

    void Start()
    {
        if (BossRespawn.Waiting(FloorBoss.Desert, Clock()))
        {
            Health.TakeDamage(Health.Max);
            Fall(false);
        }
    }

    void Update() => Tick(Time.deltaTime);

    public void Tick(float dt)
    {
        if (!Alive && !BossRespawn.Waiting(FloorBoss.Desert, Clock())) Revive();
        if (!Alive) return;
        if (hero == null || !hero.Alive || !Inside(hero.transform.position))
        {
            if (Fighting) ResetFight();
            return;
        }
        if (phase == Phase.Idle)
        {
            Enter(Phase.Rest);
            SfxPlayer.Play(SfxId.BossRoar);
        }
        elapsed += dt;
        hurt = Mathf.Max(0f, hurt - dt);
        if (phase == Phase.Rest && elapsed >= (Enraged ? .55f : .86f)) Warn();
        else if (phase == Phase.Warning)
        {
            float progress = Mathf.Clamp01(elapsed / warningDuration);
            foreach (var mark in wells) mark.Progress = progress;
            foreach (var channel in channels)
                channel.color = new Color(.98f, .34f, .15f, .28f + .40f * progress);
            if (progress >= 1f) Strike();
        }
        else if (phase == Phase.Strike && elapsed >= StrikeDuration)
        {
            ClearMarks();
            if (echoPending) WarnEcho();
            else Enter(Phase.Rest);
        }
    }

    /// <summary>Back after its wait: full health, solid again, idle until the hero walks in.</summary>
    public void Revive()
    {
        ResetFight();
        GetComponent<BoxCollider>().enabled = true;
    }

    void ResetFight()
    {
        ClearMarks();
        Health.Refill();
        Enter(Phase.Idle);
        pattern = 0;
        echoPending = false;
        hurt = 0f;
    }

    public int TakeHit(HitInfo hit)
    {
        if (!Fighting) return 0;
        int applied = Health.TakeDamage(hit.damage);
        if (applied <= 0) return 0;
        hurt = .17f;
        if (Health.Dead) Fall(true);
        return applied;
    }

    void Warn()
    {
        Enter(Phase.Warning);
        warningDuration = Enraged ? .88f : 1.12f;
        var delta = hero.transform.position - transform.position;
        delta.y = 0f;
        if (delta.sqrMagnitude > .01f) facing = delta.normalized;
        switch (pattern % 3)
        {
            case 0:
                VerticalChannel(delta.x, 1.14f);
                VerticalChannel(delta.x >= 0f ? delta.x - 4.1f : delta.x + 4.1f, .92f);
                if (Enraged) HorizontalChannel(delta.z >= 0f ? -3.8f : 3.8f, .87f);
                break;
            case 1:
                WarnWells();
                break;
            case 2:
                VerticalChannel(delta.x, 1.2f);
                HorizontalChannel(delta.z, 1.1f);
                echoPending = Enraged;
                break;
        }
        pattern++;
        SfxPlayer.Play(SfxId.PowerCharge);
    }

    void WarnEcho()
    {
        Enter(Phase.Warning);
        warningDuration = .8f;
        echoPending = false;
        WarnWells();
        SfxPlayer.Play(SfxId.PowerCharge);
    }

    void WarnWells()
    {
        var at = hero.transform.position;
        at.y = transform.position.y;
        var fromCenter = at - transform.position;
        Vector3 side = fromCenter.x > 0f ? Vector3.left : Vector3.right;
        Vector3 depth = fromCenter.z > 0f ? Vector3.back : Vector3.forward;
        Well(at);
        Well(at + side * 3.35f);
        Well(at + depth * 3.35f);
        if (Enraged) Well(at + (depth + side) * 3.35f);
    }

    void VerticalChannel(float x, float half)
    {
        x = Mathf.Clamp(x, -ArenaSide + half, ArenaSide - half);
        Channel(new Vector3(x, 0f, (ArenaNorth - ArenaSouth) * .5f), new Vector2(half * 2f, ArenaNorth + ArenaSouth));
    }

    void HorizontalChannel(float z, float half)
    {
        z = Mathf.Clamp(z, -ArenaSouth + half, ArenaNorth - half);
        Channel(new Vector3(0f, 0f, z), new Vector2(ArenaSide * 2f, half * 2f));
    }

    void Channel(Vector3 center, Vector2 size)
    {
        if (patch == null)
        {
            var white = Texture2D.whiteTexture;
            patch = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), Vector2.one * .5f, white.width);
            patch.hideFlags = HideFlags.DontSave;
        }
        var go = new GameObject("Kum kanalı");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = center + Vector3.up * .026f;
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = patch;
        sr.color = new Color(.98f, .34f, .15f, .28f);
        sr.shadowCastingMode = ShadowCastingMode.Off;
        channels.Add(sr);
    }

    void Well(Vector3 at)
    {
        const int ring = (int)BossPattern.Rain;
        wells.Add(GroundMarker.Spawn(transform, fx.markLine[ring], fx.markFill[ring], at, Vector3.right, WellRadius));
        targets.Add(at);
    }

    void Strike()
    {
        var at = hero.transform.position;
        int damage = 0;
        foreach (var channel in channels)
        {
            channel.color = new Color(1f, .76f, .32f, .8f);
            var offset = at - channel.transform.position;
            var size = channel.transform.localScale;
            if (Mathf.Abs(offset.x) <= size.x * .5f && Mathf.Abs(offset.z) <= size.y * .5f)
                damage = ChannelDamage;
        }
        foreach (var well in targets)
        {
            var delta = at - well;
            delta.y = 0f;
            if (delta.sqrMagnitude <= WellRadius * WellRadius) damage = Mathf.Max(damage, WellDamage);
        }
        if (damage > 0) hero.TakeHit(new HitInfo { damage = damage, from = transform.position });
        SfxPlayer.Play(SfxId.Quake);
        CameraShake.Request(.06f, .18f);
        Enter(Phase.Strike);
    }

    void Fall(bool reward)
    {
        ClearMarks();
        Enter(Phase.Fallen);
        GetComponent<BoxCollider>().enabled = false;
        if (!reward) return;
        bool first = !Session.DesertGuardianDefeated;
        Session.DesertGuardianDefeated = true;
        BossRespawn.Defeat(FloorBoss.Desert, Clock());
        Session.AddGold(180);
        HeroCombat.GainXp(460);
        SfxPlayer.Play(SfxId.BossDeath);
        // not inside the ?. call: no Hud must not skip it
        string heart = first || BossRespawn.RepeatHeart(HeartDice) ? Pickup.Heart(ItemId.DesertHeart, transform.position, hero) : "";
        FindAnyObjectByType<Hud>()?.Reward("+460 XP  +180 altın" + heart);
        SaveGame.Save();
    }

    void Enter(Phase value)
    {
        phase = value;
        elapsed = 0f;
    }

    void ClearMarks()
    {
        foreach (var mark in wells) RemoveMark(mark.gameObject);
        foreach (var mark in channels) RemoveMark(mark.gameObject);
        wells.Clear();
        targets.Clear();
        channels.Clear();
    }

    static void RemoveMark(GameObject mark)
    {
        mark.SetActive(false);
        if (Application.isPlaying) Destroy(mark);
        else DestroyImmediate(mark);
    }

    void LateUpdate()
    {
        var camera = Camera.main;
        if (camera == null || clips == null || body == null) return;
        if (phase == Phase.Fallen) elapsed += Time.deltaTime;
        string name = phase switch
        {
            Phase.Warning => "windup",
            Phase.Strike => "strike",
            Phase.Fallen => "dead",
            _ when hurt > 0f => "hurt",
            _ => "idle"
        };
        var side = HeroAnimator.ViewFacing(facing, camera.transform.eulerAngles.y);
        var frames = clips.Get(name, side);
        if (frames == null || frames.Length == 0) return;
        var clip = clips.Find(name);
        float length = phase == Phase.Warning ? warningDuration : phase == Phase.Strike ? StrikeDuration : 0f;
        float time = clip.loop ? Time.time : name == "hurt" ? .17f - hurt : elapsed;
        body.sprite = frames[EnemyAnimator.FrameOf(clip, frames.Length, time, length)];
        body.flipX = side == Facing.Left;
    }
}
