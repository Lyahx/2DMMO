using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

// The hero's fighting: the 3-hit combo and the roll, and taking hits. Rules (ComboTracker, Cooldown, Health) decide,
// this applies them through HeroMover.Push and HeroAnimator.PlayClip. Every direction here is the hero's world
// facing, never the camera's. Skills come in Task 7 (their inputs and cooldowns are already here for the HUD).
[DefaultExecutionOrder(-10)] // before HeroMover, so a swing started this frame already stops the walk
public class HeroCombat : MonoBehaviour, IHittable
{
    public enum CombatState { Free, Swing, Dodge, Skill, Dead }

    public const int HeroLayer = 8, EnemyLayer = 9;
    const float HurtNumberHeight = 1.4f; // above the hero's head
    static readonly Color HurtNumberColor = new Color(1f, 0.3f, 0.3f);

    [SerializeField] InputActionReference attack, dodge, skill1, skill2, skill3;

    readonly ComboTracker combo = new ComboTracker();
    readonly Cooldown[] skillCooldowns = { new Cooldown(), new Cooldown(), new Cooldown() };
    readonly List<System.Numerics.Vector2> aimOffsets = new List<System.Numerics.Vector2>();
    readonly List<Vector3> aimDirections = new List<Vector3>();
    float stateTime, swingDuration;
    bool swingHit;
    Vector3 swingFacing;

    public CombatState State { get; private set; }
    public Health Health { get; } = new Health(Tuning.HeroMaxHp);
    public Cooldown DodgeCooldown { get; } = new Cooldown();
    public Cooldown SkillCooldown(int index) => skillCooldowns[index];
    /// <summary>The swing in progress, or the one the next attack starts.</summary>
    public int ComboStep => combo.Step;
    public bool Alive => !Health.Dead;

    HeroMover Mover => GetComponent<HeroMover>();
    HeroAnimator Animator => GetComponent<HeroAnimator>();

    IEnumerable<InputActionReference> Actions => new[] { attack, dodge, skill1, skill2, skill3 };

    void OnEnable()
    {
        foreach (var a in Actions) if (a != null) a.action.Enable();
    }

    void OnDisable()
    {
        foreach (var a in Actions) if (a != null) a.action.Disable();
        Physics.IgnoreLayerCollision(HeroLayer, EnemyLayer, false); // a project setting in the Editor: never leave it on
    }

    void Update()
    {
        if (attack != null && attack.action.WasPressedThisFrame()) Attack();
        if (dodge != null && dodge.action.WasPressedThisFrame()) Dodge();
        Tick(Time.deltaTime);
    }

    public void Tick(float dt)
    {
        Health.Tick(dt);
        DodgeCooldown.Tick(dt);
        foreach (var c in skillCooldowns) c.Tick(dt);
        combo.Tick(dt);
        stateTime += dt;

        if (State == CombatState.Swing)
        {
            if (!swingHit && stateTime >= swingDuration * Tuning.SwingHitAt)
            {
                swingHit = true;
                ShowTrail();
                HitInFront();
            }
            if (stateTime >= swingDuration)
            {
                combo.OnSwingEnd(); // a queued press starts the next swing at once
                if (combo.Busy) StartSwing(combo.Step);
                else State = CombatState.Free;
            }
        }
        else if (State == CombatState.Dodge && stateTime >= Tuning.RollDuration)
        {
            Physics.IgnoreLayerCollision(HeroLayer, EnemyLayer, false);
            State = CombatState.Free;
        }
    }

    // A press mid-swing is queued by the combo; anywhere else but Free it is dropped.
    public void Attack()
    {
        if (State != CombatState.Free && State != CombatState.Swing) return;
        if (combo.TryAttack(out int step)) StartSwing(step);
    }

    public void Dodge()
    {
        if ((State != CombatState.Free && State != CombatState.Swing) || !DodgeCooldown.Ready) return;
        combo.Cancel(); // the queued press goes with it
        var dir = Heading();
        Animator.Drive(dir, 0f);
        State = CombatState.Dodge;
        stateTime = 0f;
        DodgeCooldown.Start(Tuning.RollCooldown);
        Health.SetInvulnerable(Tuning.RollDuration);
        Physics.IgnoreLayerCollision(HeroLayer, EnemyLayer, true);
        Mover.Push(dir * (Tuning.RollDistance / Tuning.RollDuration), Tuning.RollDuration);
        Animator.PlayClip("roll", Tuning.RollDuration);
    }

    public int TakeHit(HitInfo hit)
    {
        int dealt = Health.TakeDamage(hit.damage);
        if (dealt == 0) return 0; // rolling, just hit, or dead
        var fx = GetComponent<HitFx>();
        if (fx != null) fx.Number(dealt, transform.position + Vector3.up * HurtNumberHeight, HurtNumberColor);
        var flash = GetComponent<SpriteFlash>();
        if (flash != null)
        {
            flash.Flash(Color.red, Tuning.HurtFlash);
            flash.Blink(Tuning.HurtInvuln);
        }
        var away = transform.position - hit.from;
        away.y = 0f;
        if (hit.knockback > 0f && away != Vector3.zero)
            Mover.Push(away.normalized * (hit.knockback / Tuning.KnockbackTime), Tuning.KnockbackTime);
        if (Health.Dead)
        {
            combo.Cancel();
            State = CombatState.Dead; // HeroRespawn brings the hero back
        }
        return dealt;
    }

    /// <summary>Back at <paramref name="at"/> as new: full health, nothing cooling down, no combo, no freeze (review focus 5).</summary>
    public void Respawn(Vector3 at)
    {
        Health.Refill();
        DodgeCooldown.Start(0f);
        foreach (var c in skillCooldowns) c.Start(0f);
        combo.Cancel();
        State = CombatState.Free;
        stateTime = 0f;
        Physics.IgnoreLayerCollision(HeroLayer, EnemyLayer, false);
        var stop = FindAnyObjectByType<HitStop>();
        if (stop != null) stop.Release();
        var flash = GetComponent<SpriteFlash>();
        if (flash != null) flash.Stop();
        Mover.Push(Vector3.zero, 0f);
        Animator.PlayClip(null, 0f); // back to the move animation
        var controller = GetComponent<CharacterController>();
        controller.enabled = false; // a CharacterController overrides a plain position change
        transform.position = at;
        controller.enabled = true;
    }

    // Swings and rolls go where the player pushes now (a turn between swings), else where the hero already looks.
    Vector3 Heading()
    {
        var dir = Mover.InputDirection;
        return dir != Vector3.zero ? dir.normalized : Animator.WorldFacing;
    }

    void StartSwing(int step)
    {
        swingFacing = AimAssisted(Heading());
        Animator.Drive(swingFacing, 0f);
        State = CombatState.Swing;
        stateTime = 0f;
        swingHit = false;
        swingDuration = Tuning.SwingDurations[step];
        float stepTime = swingDuration * Tuning.SwingHitAt; // the step forward lasts until the blow lands
        Mover.Push(swingFacing * (Tuning.ComboStepForward / stepTime), stepTime);
        Animator.PlayClip("swing", swingDuration);
    }

    Vector3 AimAssisted(Vector3 facing)
    {
        aimOffsets.Clear();
        aimDirections.Clear();
        foreach (var c in Physics.OverlapSphere(transform.position, Tuning.AimRange, 1 << EnemyLayer))
        {
            var target = c.GetComponentInParent<IHittable>();
            if (target == null || !target.Alive) continue;
            var offset = c.bounds.center - transform.position;
            offset.y = 0f;
            aimOffsets.Add(new System.Numerics.Vector2(offset.x, offset.z));
            aimDirections.Add(offset.normalized);
        }
        int pick = AimAssist.Pick(new System.Numerics.Vector2(facing.x, facing.z), aimOffsets);
        return pick >= 0 ? aimDirections[pick] : facing;
    }

    // The trail shows when the blow lands (swing frame 1): at the start the sword is still raised.
    void ShowTrail()
    {
        var fx = GetComponent<HitFx>();
        if (fx != null) fx.Slash(combo.Step, transform.position + Vector3.up * Tuning.SlashHeight, swingFacing);
    }

    // shortcut: an enemy with two colliders in the arc is hit twice; fine while every enemy has one, dedupe if that changes.
    void HitInFront()
    {
        int damage = Damage.Of(Tuning.HeroAttack, Tuning.ComboMultipliers[combo.Step]);
        var fx = GetComponent<HitFx>();
        bool landed = false;
        foreach (var c in Physics.OverlapSphere(transform.position, Tuning.HitRange, 1 << EnemyLayer))
        {
            var target = c.GetComponentInParent<IHittable>();
            if (target == null || !target.Alive || !InHitArc(swingFacing, c.bounds.center - transform.position)) continue;
            int dealt = target.TakeHit(new HitInfo { damage = damage, from = transform.position, knockback = Tuning.ComboKnockback });
            if (dealt <= 0) continue;
            landed = true;
            var flash = c.GetComponentInParent<SpriteFlash>();
            if (flash != null) flash.Flash(Color.white, Tuning.EnemyFlash);
            if (fx == null) continue;
            var b = c.bounds;
            fx.Spark(b.center);
            fx.Number(dealt, new Vector3(b.center.x, b.max.y, b.center.z), Color.white);
        }
        // the last combo step hits harder, so it freezes longer
        if (landed) HitStop.Request(combo.Step == Tuning.ComboMultipliers.Length - 1 ? Tuning.HitStopHeavy : Tuning.HitStopNormal);
    }

    /// <summary>Offset is target minus hero; height is ignored. In front within HitRange and half of HitArcDegrees either side.</summary>
    public static bool InHitArc(Vector3 facing, Vector3 offset)
    {
        offset.y = 0f;
        facing.y = 0f;
        return offset.magnitude <= Tuning.HitRange && Vector3.Angle(facing, offset) <= Tuning.HitArcDegrees / 2f;
    }
}
