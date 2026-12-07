using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

// The hero's fighting: the 3-hit combo and the roll, and taking hits. Rules (ComboTracker, Cooldown, Health) decide,
// this applies them through HeroMover.Push and HeroAnimator.PlayClip. Every direction here is the hero's world
// facing, never the camera's. A trained skill starts through its assigned hotbar slot and cuts the combo like the roll does.
[DefaultExecutionOrder(-10)] // before HeroMover, so a swing started this frame already stops the walk
public partial class HeroCombat : MonoBehaviour, IHittable
{
    public enum CombatState { Free, Swing, Dodge, Skill, Dead }

    public const int HeroLayer = 8, EnemyLayer = 9;
    const float HurtNumberHeight = 1.4f; // above the hero's head
    const float HealFxHeight = 0.67f;    // the hero's middle (32 px at 24 PPU): the 32 px glow covers the body
    static readonly Color HurtNumberColor = new Color(1f, 0.3f, 0.3f), HealNumberColor = new Color(0.4f, 1f, 0.4f);
    static readonly Color CritNumberColor = new Color(1f, 0.78f, 0.35f);
    internal static readonly float[] LegacySkillCooldowns = { Tuning.DashCooldown, Tuning.SpinCooldown, Tuning.PowerCooldown,
        Tuning.GuardBreakCooldown, Tuning.GreatCleaveCooldown, Tuning.KatanaDrawCooldown, Tuning.RapierThrustCooldown,
        Tuning.DaggerFlurryCooldown, Tuning.ShieldBashCooldown, Tuning.DualCrossCooldown };
    const int Dash = (int)Skill.Dash, Spin = (int)Skill.Spin, Power = (int)Skill.Power, GuardBreak = (int)Skill.GuardBreak;
    const int GreatCleave = (int)Skill.GreatCleave, KatanaDraw = (int)Skill.KatanaDraw;

    [SerializeField] InputActionReference attack, dodge, skill1, skill2, skill3, potion;
    InputAction skill4Action, mapAction;

    readonly ComboTracker combo = new ComboTracker();
    readonly Cooldown[] skillCooldowns = System.Array.ConvertAll((Skill[])System.Enum.GetValues(typeof(Skill)), _ => new Cooldown());
    readonly List<System.Numerics.Vector2> aimOffsets = new List<System.Numerics.Vector2>();
    readonly List<Vector3> aimDirections = new List<Vector3>();
    readonly HashSet<IHittable> dashHit = new HashSet<IHittable>(); // each enemy once per dash
    float stateTime, swingDuration;
    WeaponAttack swing;
    WeaponStyle swingStyle;
    FamilyAttack familyAttack;
    float regenerationDelay, regenerationProgress;
    bool swingHit, daggerPending, powerStruck;
    int skill, familyContacts;
    Vector3 swingFacing; // the swing's, or the skill's

    public CombatState State { get; private set; }
    public Health Health { get; } = new Health(Tuning.HeroMaxHp);
    public Cooldown DodgeCooldown { get; } = new Cooldown();
    public Cooldown SkillCooldown(int index) => skillCooldowns[index];
    public Cooldown SkillCooldown(Skill ability) => SkillCooldown((int)ability);
    /// <summary>The swing in progress, or the one the next attack starts.</summary>
    public int ComboStep => combo.Step;
    public bool Alive => !Health.Dead;
    /// <summary>Seconds the "Seviye N!" over the head has left (0: none).</summary>
    public float LevelUpLeft { get; private set; }
    /// <summary>Free and not held by a panel or a travel (UiLock): what walking, E and the potion need.</summary>
    public bool CanAct => State == CombatState.Free && !UiLock.Held;
    internal bool MapPressed => mapAction?.WasPressedThisFrame() == true;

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
        skill4Action = skill1?.action?.actionMap?.FindAction("Skill4");
        skill4Action?.Enable();
        mapAction = attack?.action?.actionMap?.FindAction("Map");
        mapAction?.Enable();
    }

    void OnDisable()
    {
        ClearWeaponSkill();
        foreach (var a in Actions) if (a != null) a.action?.Disable();
        skill4Action?.Disable();
        mapAction?.Disable();
        Physics.IgnoreLayerCollision(HeroLayer, EnemyLayer, false); // a project setting in the Editor: never leave it on
    }

    void Update()
    {
        if (attack != null && attack.action.WasPressedThisFrame()) Attack();
        if (dodge != null && dodge.action.WasPressedThisFrame()) Dodge();
        if (skill1 != null && skill1.action.WasPressedThisFrame()) UseAssignedSkill(0);
        if (skill2 != null && skill2.action.WasPressedThisFrame()) UseAssignedSkill(1);
        if (skill3 != null && skill3.action.WasPressedThisFrame()) UseAssignedSkill(2);
        if (skill4Action?.WasPressedThisFrame() == true) UseAssignedSkill(3);
        if (potion != null && potion.action.WasPressedThisFrame()) DrinkPotion();
        Tick(Time.deltaTime);
        SaveGame.Tick(Time.unscaledDeltaTime); // play time is real time: a hit-stop does not stop it
    }

    public void Tick(float dt)
    {
        Health.Tick(dt);
        TickRegeneration(dt);
        Session.Potions.Tick(dt); // the bag crosses scenes; the hero of the scene ticks it
        DodgeCooldown.Tick(dt);
        foreach (var c in skillCooldowns) c.Tick(dt);
        combo.Tick(dt);
        stateTime += dt;
        LevelUpLeft = Mathf.Max(0f, LevelUpLeft - dt);

        if (State == CombatState.Swing)
        {
            if (!swingHit && stateTime >= swingDuration * swing.HitAt)
            {
                swingHit = true;
                ShowTrail();
                HitInFront();
            }
            if (daggerPending && stateTime >= swingDuration * .76f)
            {
                daggerPending = false;
                StrikeDaggerFollowUp();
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

    void TickRegeneration(float dt)
    {
        float activeTime = Mathf.Max(0f, dt - regenerationDelay);
        regenerationDelay = Mathf.Max(0f, regenerationDelay - dt);
        int rate = Alive && Health.Current < Health.Max ? Stats.HealthRegen(Session.Inventory) : 0;
        if (rate == 0)
        {
            regenerationProgress = 0f;
            return;
        }
        regenerationProgress += rate * activeTime;
        int heal = Mathf.FloorToInt(regenerationProgress);
        regenerationProgress -= heal;
        Health.Heal(heal);
    }

    void DelayRegeneration()
    {
        regenerationDelay = Tuning.GearRegenDelay;
        regenerationProgress = 0f;
    }

    void TickSkill()
    {
        if (weaponSkill != null)
        {
            TickWeaponSkill();
            return;
        }
        if (familyAttack.Contacts > 0)
        {
            TickFamilyAttack();
            return;
        }
        if (skill == Dash)
        {
            if (Strike(Tuning.DashHitRadius, Tuning.DashMultiplier, Tuning.ComboKnockback, 0f, null, dashHit)) HitStop.Request(Tuning.HitStopNormal);
            if (stateTime < Tuning.DashTime) return;
            Physics.IgnoreLayerCollision(HeroLayer, EnemyLayer, false);
        }
        else if (skill is Power or GuardBreak or GreatCleave or KatanaDraw && !powerStruck)
        {
            if (stateTime < HeavyWindup) return;
            powerStruck = true;
            SfxPlayer.Play(skill == KatanaDraw ? SfxId.Swing : SfxId.PowerStrike);
            Animator.PlayClip("swing", Tuning.SkillSwingTime);
            var fx = GetComponent<HitFx>();
            var (reach, arc, multiplier, launch, stagger) = HeavyHit();
            if (fx != null)
            {
                if (skill == KatanaDraw) fx.Slash(1, transform.position + Vector3.up * Tuning.SlashHeight, swingFacing);
                else if (skill == GreatCleave) fx.Spin(transform.position + Vector3.up * 0.12f).transform.localScale *= 1.35f;
                else fx.Shock(transform.position + swingFacing * (Tuning.HitRange / 2f), swingFacing);
            }
            if (Strike(reach, multiplier, 0f, launch, (o, r) => InHitArc(swingFacing, o, r, reach, arc), stagger: stagger))
            {
                HitStop.Request(Tuning.HitStopHeavy);
                CameraShake.Request(Tuning.ShakePower, Tuning.ShakePowerTime);
            }
            return;
        }
        else if (stateTime < HeavyWindup + Tuning.SkillSwingTime) return;
        State = CombatState.Free;
    }

    void TickFamilyAttack()
    {
        var style = CharacterBuild.SkillStyle((Skill)skill);
        float interval = familyAttack.Interval *
            (style == WeaponStyle.DualWield && HasWeaponPassive(PassiveAbility.MatchedTempo) ? .85f : 1f);
        float animationTime = (familyAttack.Contacts - 1) * interval + familyAttack.Recovery;
        while (familyContacts < familyAttack.Contacts &&
            stateTime >= familyAttack.Windup + familyContacts * interval)
        {
            int contact = familyContacts++;
            if (contact == 0 && style != WeaponStyle.Shield)
                Animator.PlayClip("swing", animationTime, style, style == WeaponStyle.DualWield ? 2 : 0);
            var fx = GetComponent<HitFx>();
            var at = transform.position + Vector3.up * Tuning.SlashHeight;
            SfxPlayer.Play(style == WeaponStyle.Shield ? SfxId.PowerStrike : SfxId.Swing);
            if (fx != null)
            {
                if (style == WeaponStyle.Rapier) fx.Thrust(at + swingFacing * .55f, swingFacing, 1.3f);
                else if (style == WeaponStyle.Shield) fx.Shock(at + swingFacing * .42f, swingFacing);
                else fx.Slash(contact, at, swingFacing).transform.localScale *= style == WeaponStyle.Dagger ? .65f : 1.1f;
            }
            float damage = StyleSkillDamage(style, familyAttack.Damage, contact, familyAttack.Contacts);
            float reach = StyleSkillReach(style, familyAttack.Reach);
            if (Strike(reach, damage, 0f, 0f,
                (offset, radius) => InHitArc(swingFacing, offset, radius, reach, familyAttack.Arc),
                stagger: familyAttack.Stagger, mastery: style, critBonus: StyleSkillCrit(style)))
                HitStop.Request(style == WeaponStyle.Shield ? Tuning.HitStopHeavy : Tuning.HitStopNormal);
        }
        if (stateTime >= familyAttack.Windup + animationTime) State = CombatState.Free;
    }

    float HeavyWindup => skill switch
    {
        Power => Tuning.PowerWindup,
        GuardBreak => Tuning.GuardBreakWindup,
        GreatCleave => Tuning.GreatCleaveWindup,
        KatanaDraw => Tuning.KatanaDrawWindup,
        _ => 0f,
    };

    (float reach, float arc, float multiplier, float launch, float stagger) HeavyHit() => skill switch
    {
        GreatCleave => (Tuning.GreatCleaveReach, Tuning.GreatCleaveArc, Tuning.GreatCleaveMultiplier, 0f, Tuning.GreatCleaveStun),
        KatanaDraw => (Tuning.KatanaDrawReach, Tuning.KatanaDrawArc, Tuning.KatanaDrawMultiplier, 0f, 0f),
        GuardBreak => (Tuning.GuardBreakReach, Tuning.HitArcDegrees, Tuning.GuardBreakMultiplier, Tuning.GuardBreakLaunch, 0f),
        _ => (Tuning.HitRange, Tuning.HitArcDegrees, Tuning.PowerMultiplier, Tuning.PowerKnockback, 0f),
    };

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
        float rollCooldown = Tuning.RollCooldown * (Session.Progression.Build.Knows(PassiveAbility.Footwork) ?
            Tuning.FootworkCooldownMultiplier : 1f);
        DodgeCooldown.Start(rollCooldown * (HasWeaponPassive(PassiveAbility.PaperSilk) ? .88f : 1f));
        Health.SetInvulnerable(Tuning.RollDuration);
        Physics.IgnoreLayerCollision(HeroLayer, EnemyLayer, true);
        SfxPlayer.Play(SfxId.Dodge);
        float rollDistance = Tuning.RollDistance * (HasWeaponPassive(PassiveAbility.SoftLanding) ? 1.15f : 1f);
        Mover.Push(dir * (rollDistance / Tuning.RollDuration), Tuning.RollDuration);
        Animator.PlayClip("roll", Tuning.RollDuration);
    }

    public void UseAssignedSkill(int slot)
    {
        if (UiLock.Held) return;
        if (Session.Progression.Build.ActiveSkill(slot) is Skill ability) UseSkill((int)ability);
        else SfxPlayer.Play(SfxId.PotionDeny);
    }

    /// <summary>Executes a learned ability by identity. Cooldown belongs to the ability across hotbar moves.</summary>
    public void UseSkill(int index)
    {
        if (UiLock.Held || index < 0 || index >= skillCooldowns.Length) return;
        if (!Session.Progression.Build.Knows((Skill)index) ||
            !Session.Inventory.SupportsStyle(CharacterBuild.SkillStyle((Skill)index)))
        {
            SfxPlayer.Play(SfxId.PotionDeny);
            return;
        }
        if ((State != CombatState.Free && State != CombatState.Swing) || !skillCooldowns[index].Ready) return;
        if (WeaponSkillCatalog.Find((Skill)index) is { } definition)
        {
            StartWeaponSkill(definition);
            return;
        }
        combo.Cancel(); // the queued press goes with it
        skillCooldowns[index].Start(LegacySkillCooldowns[index]);
        healedOnGuard = false;
        DelayRegeneration();
        skill = index;
        familyAttack = FamilyAttack.For((Skill)index);
        familyContacts = 0;
        State = CombatState.Skill;
        stateTime = 0f;
        var facing = Heading();
        if (familyAttack.Contacts > 0)
            facing = AimAssisted(facing, Tuning.AimRange + familyAttack.Reach - Tuning.HitRange);
        else if (index is Power or GuardBreak or GreatCleave or KatanaDraw)
            facing = AimAssisted(facing);
        swingFacing = facing;
        Animator.Drive(swingFacing, 0f);
        Mover.Push(Vector3.zero, 0f); // a combo step stops here
        var fx = GetComponent<HitFx>();
        if (familyAttack.Contacts > 0)
        {
            if ((Skill)index == Skill.ShieldBash)
                Animator.PlayClip("swing", familyAttack.Windup + familyAttack.AnimationTime, WeaponStyle.Shield);
            else Animator.PlayClip(null, 0f);
            Mover.Push(swingFacing * (familyAttack.Step / familyAttack.Windup), familyAttack.Windup);
        }
        else if (index == Dash)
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
            if (index == KatanaDraw)
                Mover.Push(swingFacing * (Tuning.KatanaDrawStep / HeavyWindup), HeavyWindup);
            else
            {
                SfxPlayer.Play(SfxId.PowerCharge);
                if (fx != null) fx.Charge(transform, HurtNumberHeight, HeavyWindup);
            }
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
        var toward = hit.from - transform.position;
        toward.y = 0f;
        bool blocked = State == CombatState.Skill && (Skill)skill == Skill.ShieldBash &&
            Session.Inventory.SecondaryStyle == WeaponStyle.Shield && toward.sqrMagnitude > .001f &&
            Vector3.Angle(swingFacing, toward) <= Tuning.ShieldBlockArc * .5f;
        bool guarding = TryWeaponGuard(toward, hit.damage, out float guardDamage);
        if (guarding && guardDamage == 0f) return 0;
        float damageFraction = guarding ? guardDamage : blocked ? ShieldDamageFraction(Tuning.ShieldBlockDamage) : 1f;
        blocked |= guarding;
        int incoming = Stats.IncomingDamage(hit.damage, Session.Progression, Session.Inventory);
        int dealt = Health.TakeDamage(blocked ? Mathf.CeilToInt(incoming * damageFraction) : incoming);
        if (dealt == 0) return 0; // rolling, just hit, or dead
        DelayRegeneration();
        if (TryGetComponent(out HeroGather gather)) gather.Cancel();
        if (TryGetComponent(out HeroCraft craft)) craft.Cancel();
        UiLock.Interrupt(); // a dialog or the travel menu closes: the world does not wait
        SfxPlayer.Play(blocked ? SfxId.HeavyHit : SfxId.HeroHurt);
        var fx = GetComponent<HitFx>();
        if (fx != null)
        {
            fx.Number(dealt, transform.position + Vector3.up * HurtNumberHeight, blocked ? CritNumberColor : HurtNumberColor);
            if (blocked) fx.Spark(transform.position + Vector3.up * HealFxHeight + toward.normalized * .4f);
        }
        var flash = GetComponent<SpriteFlash>();
        if (flash != null)
        {
            flash.Flash(Color.red, Tuning.HurtFlash);
            flash.Blink(Tuning.HurtInvuln);
        }
        var away = transform.position - hit.from;
        away.y = 0f;
        if (blocked && Alive && (guarding ? weaponSkill?.Style == WeaponStyle.Shield : true)) RewardShieldGuard();
        if (!blocked && hit.knockback > 0f && away != Vector3.zero && !(State == CombatState.Skill && skill == Dash))
        {
            float knockback = hit.knockback * WeaponWindupKnockback();
            Mover.Push(away.normalized * (knockback / Tuning.KnockbackTime), Tuning.KnockbackTime);
        }
        if (Health.Dead)
        {
            ClearWeaponSkill();
            combo.Cancel();
            State = CombatState.Dead; // HeroRespawn takes it from here
        }
        return dealt;
    }

    // Swings and rolls go where the player pushes now (a turn between swings), else where the hero already looks.
    Vector3 Heading()
    {
        var dir = Mover.InputDirection;
        return dir != Vector3.zero ? dir.normalized : Animator.WorldFacing;
    }

    void StartSwing(int step)
    {
        var inventory = Session.Inventory;
        swingStyle = inventory.PrimaryStyle;
        swing = WeaponAttack.For(swingStyle);
        swingFacing = AimAssisted(Heading(), Tuning.AimRange + swing.Reach - Tuning.HitRange);
        Animator.Drive(swingFacing, 0f);
        State = CombatState.Swing;
        stateTime = 0f;
        swingHit = false;
        daggerPending = inventory.Weapon != null && inventory.SecondaryStyle == WeaponStyle.Dagger;
        swingDuration = Stats.SwingTime(swing.Duration(step), Session.Progression, Session.Inventory);
        DelayRegeneration();
        float stepTime = swingDuration * swing.HitAt; // the step forward lasts until the blow lands
        Mover.Push(swingFacing * (Tuning.ComboStepForward / stepTime), stepTime);
        Animator.PlayClip("swing", swingDuration, swingStyle, step);
        SfxPlayer.Play(SfxId.Swing, Sfx.SwingPitches[step]);
    }

    Vector3 AimAssisted(Vector3 facing, float range = Tuning.AimRange)
    {
        aimOffsets.Clear();
        aimDirections.Clear();
        foreach (var c in Physics.OverlapSphere(transform.position, range, 1 << EnemyLayer))
        {
            var target = c.GetComponentInParent<IHittable>();
            if (target == null || !target.Alive) continue;
            var offset = c.bounds.center - transform.position;
            offset.y = 0f;
            aimOffsets.Add(new System.Numerics.Vector2(offset.x, offset.z));
            aimDirections.Add(offset.normalized);
        }
        int pick = AimAssist.Pick(new System.Numerics.Vector2(facing.x, facing.z), aimOffsets, range);
        return pick >= 0 ? aimDirections[pick] : facing;
    }

    // The trail shows when the blow lands (swing frame 1): at the start the sword is still raised.
    void ShowTrail()
    {
        var fx = GetComponent<HitFx>();
        if (fx == null) return;
        var at = transform.position + Vector3.up * Tuning.SlashHeight;
        if (swingStyle == WeaponStyle.Rapier)
            fx.Thrust(at + swingFacing * .45f, swingFacing, swing.TrailScale);
        else
            fx.Slash(combo.Step, at, swingFacing).transform.localScale *= swing.TrailScale;
    }

    void HitInFront()
    {
        // the last combo step hits harder, so it freezes longer
        float multiplier = swing.Damage(combo.Step);
        if (combo.Step == Tuning.ComboMultipliers.Length - 1 && swingStyle == WeaponStyle.OneHanded &&
            HasWeaponPassive(PassiveAbility.MeasuredBreath)) multiplier *= 1.12f;
        if (Strike(swing.Reach, multiplier, swing.Knockback, 0f,
            (o, r) => InHitArc(swingFacing, o, r, swing.Reach, swing.Arc), stagger: swing.Stagger, mastery: swingStyle))
            HitStop.Request(combo.Step == Tuning.ComboMultipliers.Length - 1 ? Tuning.HitStopHeavy : Tuning.HitStopNormal);
    }

    void StrikeDaggerFollowUp()
    {
        if (Session.Inventory.SecondaryStyle != WeaponStyle.Dagger) return;
        var fx = GetComponent<HitFx>();
        if (fx != null)
            fx.Slash(0, transform.position + Vector3.up * Tuning.SlashHeight, swingFacing).transform.localScale *= .55f;
        Animator.PlayClip("swing", swingDuration * .24f, WeaponStyle.Dagger);
        Strike(Tuning.DaggerFollowReach, DaggerDamage(Tuning.DaggerFollowDamage), 0f, 0f,
            (o, r) => InHitArc(swingFacing, o, r, Tuning.DaggerFollowReach, Tuning.DaggerFollowArc), mastery: WeaponStyle.Dagger);
    }

    static float DaggerDamage(float multiplier) => Session.Progression.Build.Knows(PassiveAbility.DaggerEdge)
        ? multiplier * Tuning.DaggerPassiveMultiplier : multiplier;

    // Hits every live enemy within radius whose offset (collider centre minus hero) and flat radius pass inArea (null: all), each one
    // at most once if `once` is given, with the combo's flash, spark and number. True if any blow landed.
    // shortcut: an enemy with two colliders in range is hit twice (without `once`); fine while every enemy has one.
    bool Strike(float radius, float multiplier, float knockback, float launch, System.Func<Vector3, float, bool> inArea,
        HashSet<IHittable> once = null, float stagger = 0f, WeaponStyle? mastery = null,
        Vector3? origin = null, int critBonus = 0, bool checkWalls = false)
    {
        int damage = Damage.Of(Stats.Attack(Session.Progression, Session.Inventory), multiplier); // read per blow: a new sword counts at once
        int critChance = Mathf.Min(Tuning.MaxGearPercent, Stats.CriticalChance(Session.Progression, Session.Inventory) + critBonus);
        var fx = GetComponent<HitFx>();
        bool landed = false;
        var at = origin ?? transform.position; // a band from the feet 1 u up: reach is flat, a body's height does not shorten it
        foreach (var c in Physics.OverlapCapsule(at, at + Vector3.up, radius, 1 << EnemyLayer))
        {
            var target = c.GetComponentInParent<IHittable>();
            var bounds = c.bounds;
            if (target == null || !target.Alive || (inArea != null && !inArea(bounds.center - at, Mathf.Min(bounds.extents.x, bounds.extents.z)))) continue;
            if (checkWalls && !ClearWeaponLine(bounds.center)) continue;
            if (once != null && !once.Add(target)) continue;
            bool critical = critChance > 0 && Random.Range(0, 100) < critChance;
            int dealt = target.TakeHit(new HitInfo
            {
                damage = critical ? Damage.Of(damage, Tuning.GearCritMultiplier) : damage,
                from = at, knockback = knockback, launch = launch, stunSeconds = stagger,
            });
            if (dealt <= 0) continue;
            landed = true;
            var flash = c.GetComponentInParent<SpriteFlash>();
            if (flash != null) flash.Flash(Color.white, Tuning.EnemyFlash, Tuning.EnemyFlashPeak);
            if (fx == null) continue;
            fx.Spark(bounds.center);
            fx.Number(dealt, new Vector3(bounds.center.x, bounds.max.y, bounds.center.z), critical ? CritNumberColor : Color.white);
        }
        if (landed)
        {
            if (Session.Inventory.Weapon != null || mastery is WeaponStyle.Dagger or WeaponStyle.Shield)
            {
                var build = Session.Progression.Build;
                var style = mastery ?? Session.Inventory.PrimaryStyle;
                build.AwardMastery(style);
                int masteryLevel = build.MasteryFor(style);
                if (masteryLevel == CharacterBuild.FamilyPassiveMastery ||
                    style == WeaponStyle.OneHanded && masteryLevel == CharacterBuild.GuardBreakMastery)
                    SaveGame.Save();
            }
            SfxPlayer.Play(launch > 0f ? SfxId.HeavyHit : SfxId.Hit);
        }
        return landed;
    }

    /// <summary>Offset is the target's centre minus hero, radius its flat size; height is ignored. In front: its side within
    /// HitRange (the boss's wide trunk is hit from its bark, not its middle) and its centre within half of HitArcDegrees either side.</summary>
    public static bool InHitArc(Vector3 facing, Vector3 offset, float radius) =>
        InHitArc(facing, offset, radius, Tuning.HitRange, Tuning.HitArcDegrees);

    static bool InHitArc(Vector3 facing, Vector3 offset, float radius, float reach, float arc)
    {
        offset.y = 0f;
        facing.y = 0f;
        return offset.magnitude - radius <= reach && Vector3.Angle(facing, offset) <= arc / 2f;
    }
}
