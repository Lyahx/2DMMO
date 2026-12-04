using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

// The hero's fighting: the 3-hit combo and the roll, and taking hits. Rules (ComboTracker, Cooldown, Health) decide,
// this applies them through HeroMover.Push and HeroAnimator.PlayClip. Every direction here is the hero's world
// facing, never the camera's. The three skills (1 dash, 2 spin, 3 power strike) cut the combo like the roll does.
[DefaultExecutionOrder(-10)] // before HeroMover, so a swing started this frame already stops the walk
public class HeroCombat : MonoBehaviour, IHittable
{
    public enum CombatState { Free, Swing, Dodge, Skill, Dead }

    public const int HeroLayer = 8, EnemyLayer = 9;
    const float HurtNumberHeight = 1.4f; // above the hero's head
    const float HealFxHeight = 0.67f;    // the hero's middle (32 px at 24 PPU): the 32 px glow covers the body
    static readonly Color HurtNumberColor = new Color(1f, 0.3f, 0.3f), HealNumberColor = new Color(0.4f, 1f, 0.4f);
    static readonly float[] SkillCooldowns = { Tuning.DashCooldown, Tuning.SpinCooldown, Tuning.PowerCooldown };
    const int Dash = 0, Spin = 1, Power = 2;

    [SerializeField] InputActionReference attack, dodge, skill1, skill2, skill3, potion;

    readonly ComboTracker combo = new ComboTracker();
    readonly Cooldown[] skillCooldowns = { new Cooldown(), new Cooldown(), new Cooldown() };
    readonly List<System.Numerics.Vector2> aimOffsets = new List<System.Numerics.Vector2>();
    readonly List<Vector3> aimDirections = new List<Vector3>();
    readonly HashSet<IHittable> dashHit = new HashSet<IHittable>(); // each enemy once per dash
    float stateTime, swingDuration;
    bool swingHit, powerStruck;
    int skill;
    Vector3 swingFacing; // the swing's, or the skill's
    GameObject charge;   // the power strike's windup blink, removed on respawn

    public CombatState State { get; private set; }
    public Health Health { get; } = new Health(Tuning.HeroMaxHp);
    public Cooldown DodgeCooldown { get; } = new Cooldown();
    public Cooldown SkillCooldown(int index) => skillCooldowns[index];
    /// <summary>The swing in progress, or the one the next attack starts.</summary>
    public int ComboStep => combo.Step;
    public bool Alive => !Health.Dead;
    /// <summary>Seconds the "Seviye N!" over the head has left (0: none).</summary>
    public float LevelUpLeft { get; private set; }
    /// <summary>Free and not held by a panel or a travel (UiLock): what walking, E and the potion need.</summary>
    public bool CanAct => State == CombatState.Free && !UiLock.Held;

    HeroMover Mover => GetComponent<HeroMover>();
    HeroAnimator Animator => GetComponent<HeroAnimator>();

    IEnumerable<InputActionReference> Actions => new[] { attack, dodge, skill1, skill2, skill3, potion };

    void Awake()
    {
        RefreshStats(); // a scene's hero spawns full with Session's health: from full, the share keeps it full
        if (Session.TakePendingHeroHp() is int hp) Health.Restore(hp); // a continued save's health, once: later scenes start full
    }

    void OnEnable()
    {
        foreach (var a in Actions) if (a != null) a.action?.Enable();
    }

    void OnDisable()
    {
        foreach (var a in Actions) if (a != null) a.action?.Disable();
        Physics.IgnoreLayerCollision(HeroLayer, EnemyLayer, false); // a project setting in the Editor: never leave it on
    }

    void Update()
    {
        if (attack != null && attack.action.WasPressedThisFrame()) Attack();
        if (dodge != null && dodge.action.WasPressedThisFrame()) Dodge();
        if (skill1 != null && skill1.action.WasPressedThisFrame()) UseSkill(Dash);
        if (skill2 != null && skill2.action.WasPressedThisFrame()) UseSkill(Spin);
        if (skill3 != null && skill3.action.WasPressedThisFrame()) UseSkill(Power);
        if (potion != null && potion.action.WasPressedThisFrame()) DrinkPotion();
        Tick(Time.deltaTime);
        SaveGame.Tick(Time.unscaledDeltaTime); // play time is real time: a hit-stop does not stop it
    }

    public void Tick(float dt)
    {
        Health.Tick(dt);
        Session.Potions.Tick(dt); // the bag crosses scenes; the hero of the scene ticks it
        DodgeCooldown.Tick(dt);
        foreach (var c in skillCooldowns) c.Tick(dt);
        combo.Tick(dt);
        stateTime += dt;
        LevelUpLeft = Mathf.Max(0f, LevelUpLeft - dt);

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
        else if (State == CombatState.Skill) TickSkill();
    }

    void TickSkill()
    {
        if (skill == Dash)
        {
            if (Strike(Tuning.DashHitRadius, Tuning.DashMultiplier, Tuning.ComboKnockback, 0f, null, dashHit)) HitStop.Request(Tuning.HitStopNormal);
            if (stateTime < Tuning.DashTime) return;
            Physics.IgnoreLayerCollision(HeroLayer, EnemyLayer, false);
        }
        else if (skill == Power && !powerStruck)
        {
            if (stateTime < Tuning.PowerWindup) return;
            powerStruck = true;
            SfxPlayer.Play(SfxId.PowerStrike);
            Animator.PlayClip("swing", Tuning.SkillSwingTime);
            var fx = GetComponent<HitFx>();
            if (fx != null) fx.Shock(transform.position + swingFacing * (Tuning.HitRange / 2f), swingFacing);
            if (Strike(Tuning.HitRange, Tuning.PowerMultiplier, 0f, Tuning.PowerKnockback, (o, r) => InHitArc(swingFacing, o, r)))
            {
                HitStop.Request(Tuning.HitStopHeavy);
                CameraShake.Request(Tuning.ShakePower, Tuning.ShakePowerTime);
            }
            return;
        }
        else if (stateTime < (skill == Power ? Tuning.PowerWindup : 0f) + Tuning.SkillSwingTime) return; // the spin or the blow plays out
        State = CombatState.Free;
    }

    // A press mid-swing is queued by the combo; anywhere else but Free it is dropped, and so is any while UiLock holds the hero.
    public void Attack()
    {
        if (UiLock.Held || (State != CombatState.Free && State != CombatState.Swing)) return;
        if (combo.TryAttack(out int step)) StartSwing(step);
    }

    public void Dodge()
    {
        if (UiLock.Held || (State != CombatState.Free && State != CombatState.Swing) || !DodgeCooldown.Ready) return;
        combo.Cancel(); // the queued press goes with it
        var dir = Heading();
        Animator.Drive(dir, 0f);
        State = CombatState.Dodge;
        stateTime = 0f;
        DodgeCooldown.Start(Tuning.RollCooldown);
        Health.SetInvulnerable(Tuning.RollDuration);
        Physics.IgnoreLayerCollision(HeroLayer, EnemyLayer, true);
        SfxPlayer.Play(SfxId.Dodge);
        Mover.Push(dir * (Tuning.RollDistance / Tuning.RollDuration), Tuning.RollDuration);
        Animator.PlayClip("roll", Tuning.RollDuration);
    }

    /// <summary>0 dash, 1 spin, 2 power strike. Starts from Free or mid-combo (cutting it); on cooldown it does nothing; below its
    /// level (Session.Progression) it gets the dull tick, whichever key or button asked.</summary>
    public void UseSkill(int index)
    {
        if (UiLock.Held) return;
        if (!Session.Progression.IsUnlocked((Skill)index))
        {
            SfxPlayer.Play(SfxId.PotionDeny);
            return;
        }
        if ((State != CombatState.Free && State != CombatState.Swing) || !skillCooldowns[index].Ready) return;
        combo.Cancel(); // the queued press goes with it
        skillCooldowns[index].Start(SkillCooldowns[index]);
        skill = index;
        State = CombatState.Skill;
        stateTime = 0f;
        swingFacing = index == Power ? AimAssisted(Heading()) : Heading();
        Animator.Drive(swingFacing, 0f);
        Mover.Push(Vector3.zero, 0f); // a combo step stops here
        var fx = GetComponent<HitFx>();
        if (index == Dash)
        {
            dashHit.Clear();
            Physics.IgnoreLayerCollision(HeroLayer, EnemyLayer, true);
            Mover.Push(swingFacing * (Tuning.DashDistance / Tuning.DashTime), Tuning.DashTime);
            Animator.PlayClip("swing", Tuning.DashTime);
            SfxPlayer.Play(SfxId.Dash);
            if (fx != null) fx.Slash(Tuning.ComboMultipliers.Length - 1, transform.position + Vector3.up * Tuning.SlashHeight, swingFacing);
        }
        else if (index == Spin)
        {
            Animator.PlayClip("swing", Tuning.SkillSwingTime);
            if (fx != null) fx.Spin(transform.position + Vector3.up * 0.05f);
            SfxPlayer.Play(SfxId.Spin);
            if (Strike(Tuning.SpinRadius, Tuning.SpinMultiplier, Tuning.ComboKnockback, 0f, null)) HitStop.Request(Tuning.HitStopNormal);
        }
        else
        {
            powerStruck = false;
            Animator.PlayClip(null, 0f); // stands still through the windup
            SfxPlayer.Play(SfxId.PowerCharge);
            if (fx != null) charge = fx.Charge(transform, HurtNumberHeight);
        }
    }

    /// <summary>Health's max from Session's level and armour, keeping the share (80% stays 80%). Call it after equipping (Task 6).</summary>
    public void RefreshStats() => Health.SetMax(Stats.MaxHp(Session.Progression, Session.Inventory));

    /// <summary>The one way XP comes in (kills, quests): Session's rule, then the scene's hero shows the level-up once, however many
    /// levels it climbed, and saves. With no hero in the scene only the rule and the save run. Returns the levels climbed.</summary>
    public static int GainXp(int amount)
    {
        int levels = Session.Progression.AddXp(amount);
        var hero = levels > 0 ? FindAnyObjectByType<HeroCombat>() : null;
        if (hero != null) hero.LevelUp();
        if (levels > 0) SaveGame.Save(); // here, not in LevelUp: a hand-in saves once, after its gold too
        return levels;
    }

    /// <summary>After Session.Progression climbed (GainXp, or Quests.TurnIn's levelsGained > 0): new max, full health (the dead stay
    /// dead), the gold column, "Seviye N!" (Hud draws it while LevelUpLeft > 0) and the arpeggio.</summary>
    public void LevelUp()
    {
        RefreshStats();
        Health.Heal(Health.Max);
        LevelUpLeft = Tuning.LevelUpSeconds;
        SfxPlayer.Play(SfxId.LevelUp);
        var fx = GetComponent<HitFx>();
        if (fx != null) fx.LevelUp(transform);
    }

    /// <summary>Q: heals from Session.Potions when Free. A panel or travel swallows the press; anything else refused gets a dull tick.</summary>
    public void DrinkPotion()
    {
        if (UiLock.Held) return;
        int before = Health.Current;
        if (State != CombatState.Free || !Session.Potions.TryDrink(Health))
        {
            SfxPlayer.Play(SfxId.PotionDeny);
            return;
        }
        SfxPlayer.Play(SfxId.PotionDrink);
        var fx = GetComponent<HitFx>();
        if (fx == null) return;
        fx.Heal(transform, HealFxHeight);
        fx.Number(Health.Current - before, transform.position + Vector3.up * HurtNumberHeight, HealNumberColor);
    }

    public int TakeHit(HitInfo hit)
    {
        int dealt = Health.TakeDamage(hit.damage);
        if (dealt == 0) return 0; // rolling, just hit, or dead
        UiLock.Interrupt(); // a dialog or the travel menu closes: the world does not wait
        SfxPlayer.Play(SfxId.HeroHurt);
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
        if (hit.knockback > 0f && away != Vector3.zero && !(State == CombatState.Skill && skill == Dash)) // hurts but does not cut the dash (nor the power strike)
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
        if (charge != null) Destroy(charge); // dying mid-windup must not blink over the start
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
        SfxPlayer.Play(SfxId.Swing, Sfx.SwingPitches[step]);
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

    void HitInFront()
    {
        // the last combo step hits harder, so it freezes longer
        if (Strike(Tuning.HitRange, Tuning.ComboMultipliers[combo.Step], Tuning.ComboKnockback, 0f, (o, r) => InHitArc(swingFacing, o, r)))
            HitStop.Request(combo.Step == Tuning.ComboMultipliers.Length - 1 ? Tuning.HitStopHeavy : Tuning.HitStopNormal);
    }

    // Hits every live enemy within radius whose offset (collider centre minus hero) and flat radius pass inArea (null: all), each one
    // at most once if `once` is given, with the combo's flash, spark and number. True if any blow landed.
    // shortcut: an enemy with two colliders in range is hit twice (without `once`); fine while every enemy has one.
    bool Strike(float radius, float multiplier, float knockback, float launch, System.Func<Vector3, float, bool> inArea, HashSet<IHittable> once = null)
    {
        int damage = Damage.Of(Stats.Attack(Session.Progression, Session.Inventory), multiplier); // read per blow: a new sword counts at once
        var fx = GetComponent<HitFx>();
        bool landed = false;
        var at = transform.position; // a band from the feet 1 u up: reach is flat, a body's height does not shorten it
        foreach (var c in Physics.OverlapCapsule(at, at + Vector3.up, radius, 1 << EnemyLayer))
        {
            var target = c.GetComponentInParent<IHittable>();
            var bounds = c.bounds;
            if (target == null || !target.Alive || (inArea != null && !inArea(bounds.center - transform.position, Mathf.Min(bounds.extents.x, bounds.extents.z)))) continue;
            if (once != null && !once.Add(target)) continue;
            int dealt = target.TakeHit(new HitInfo { damage = damage, from = transform.position, knockback = knockback, launch = launch });
            if (dealt <= 0) continue;
            landed = true;
            var flash = c.GetComponentInParent<SpriteFlash>();
            if (flash != null) flash.Flash(Color.white, Tuning.EnemyFlash, Tuning.EnemyFlashPeak);
            if (fx == null) continue;
            fx.Spark(bounds.center);
            fx.Number(dealt, new Vector3(bounds.center.x, bounds.max.y, bounds.center.z), Color.white);
        }
        if (landed) SfxPlayer.Play(launch > 0f ? SfxId.HeavyHit : SfxId.Hit); // once per blow, not per enemy; the power strike thuds
        return landed;
    }

    /// <summary>Offset is the target's centre minus hero, radius its flat size; height is ignored. In front: its side within
    /// HitRange (the boss's wide trunk is hit from its bark, not its middle) and its centre within half of HitArcDegrees either side.</summary>
    public static bool InHitArc(Vector3 facing, Vector3 offset, float radius)
    {
        offset.y = 0f;
        facing.y = 0f;
        return offset.magnitude - radius <= Tuning.HitRange && Vector3.Angle(facing, offset) <= Tuning.HitArcDegrees / 2f;
    }
}
