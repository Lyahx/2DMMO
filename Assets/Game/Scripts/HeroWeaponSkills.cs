using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

public partial class HeroCombat
{
    readonly HashSet<IHittable> weaponContactHits = new();
    WeaponSkillDefinition weaponSkill;
    GameObject weaponWindup;
    Vector3 weaponCastOrigin;
    float weaponInterval, weaponRelease;
    int weaponContacts;
    bool counterReady, healedOnGuard;

    bool HasWeaponPassive(PassiveAbility ability) => Session.Progression.Build.Uses(ability, Session.Inventory);

    void StartWeaponSkill(WeaponSkillDefinition definition)
    {
        combo.Cancel();
        DelayRegeneration();
        weaponSkill = definition;
        skill = (int)definition.Id;
        State = CombatState.Skill;
        stateTime = 0f;
        weaponContacts = 0;
        counterReady = healedOnGuard = false;
        weaponRelease = definition.Windup;
        weaponInterval = definition.Interval;
        float cooldown = definition.Cooldown;
        if (definition.Style == WeaponStyle.OneHanded && HasWeaponPassive(PassiveAbility.VanguardDiscipline)) cooldown *= .9f;
        if (definition.Style == WeaponStyle.Katana && definition.Mode == WeaponSkillMode.Retreat &&
            HasWeaponPassive(PassiveAbility.Afterimage)) cooldown *= .85f;
        if (definition.Style == WeaponStyle.DualWield && HasWeaponPassive(PassiveAbility.MatchedTempo)) weaponInterval *= .85f;
        skillCooldowns[skill].Start(cooldown);

        weaponCastOrigin = transform.position;
        bool reactive = definition.Mode is WeaponSkillMode.Counter or WeaponSkillMode.Ward;
        swingFacing = reactive ? Heading() : AimAssisted(Heading(), Mathf.Max(Tuning.AimRange, WeaponReach(definition)));
        Animator.Drive(swingFacing, 0f);
        Animator.PlayClip(null, 0f);
        Mover.Push(Vector3.zero, 0f);
        if (!reactive && definition.Step > 0f)
        {
            var direction = definition.Mode == WeaponSkillMode.Retreat ? -swingFacing : swingFacing;
            Mover.Push(direction * (definition.Step / definition.Windup), definition.Windup);
        }
        if (definition.Mode == WeaponSkillMode.Ward)
            Animator.PlayClip("swing", definition.Windup + definition.Recovery, definition.Style);
        SfxPlayer.Play(reactive || definition.Style == WeaponStyle.Greatsword ? SfxId.PowerCharge : SfxId.Swing);
        weaponWindup = WeaponSkillFx.Windup(transform, swingFacing, definition);
    }

    void TickWeaponSkill()
    {
        var definition = weaponSkill;
        if (!Session.Inventory.SupportsStyle(definition.Style) ||
            definition.Mode == WeaponSkillMode.Counter && !counterReady && stateTime >= definition.Windup)
        {
            EndWeaponSkill();
            return;
        }

        while (weaponContacts < definition.Contacts && stateTime >= weaponRelease + weaponContacts * weaponInterval)
        {
            int contact = weaponContacts++;
            StopWeaponWindup();
            WeaponSkillContact(definition, contact);
        }
        if (stateTime >= weaponRelease + (definition.Contacts - 1) * weaponInterval + definition.Recovery)
            EndWeaponSkill();
    }

    void WeaponSkillContact(WeaponSkillDefinition definition, int contact)
    {
        // Multi-contact skills step through the family's three pose sets as the effects change direction.
        int pose = (definition.Rank - 1 + contact) % 3;
        Animator.PlayClip("swing", Mathf.Max(definition.Recovery, weaponInterval), definition.Style, pose);
        bool heavy = definition.Style is WeaponStyle.Greatsword or WeaponStyle.Shield;
        SfxPlayer.Play(heavy ? SfxId.PowerStrike : SfxId.Swing);
        float reach = WeaponReach(definition);
        var point = transform.position;
        var direction = swingFacing;
        float arc = definition.Arc;
        if (definition.Mode == WeaponSkillMode.Tremor)
        {
            float radius = Mathf.Min(1.35f, reach * .39f);
            float progress = (contact + 1f) / definition.Contacts;
            point = weaponCastOrigin + direction * ((reach - radius * .45f) * progress);
            reach = radius;
            arc = 360f;
        }
        else if (definition.Mode is WeaponSkillMode.Sweep or WeaponSkillMode.Flurry && arc < 300f && arc > 70f && definition.Contacts > 1)
        {
            direction = Quaternion.Euler(0f, (contact & 1) == 0 ? -14f : 14f, 0f) * direction;
        }
        WeaponSkillFx.Impact(point, direction, definition, contact, counterReady);

        float multiplier = StyleSkillDamage(definition.Style, definition.Damage, contact, definition.Contacts);
        float stagger = definition.Stagger;
        if (definition.Style == WeaponStyle.Greatsword && HasWeaponPassive(PassiveAbility.HammerWeight)) stagger *= 1.2f;
        int crit = StyleSkillCrit(definition.Style);
        weaponContactHits.Clear();
        bool landed = Strike(reach, multiplier, 0f, 0f,
            (offset, radius) => definition.Mode == WeaponSkillMode.Volley
                ? InWeaponVolley(definition.Id, direction, offset, radius, reach, arc)
                : InHitArc(direction, offset, radius, reach, arc),
            weaponContactHits, stagger, definition.Style, point, crit, checkWalls: true);
        if (!landed) return;
        HitStop.Request(heavy ? Tuning.HitStopHeavy : Tuning.HitStopNormal);
        if (heavy) CameraShake.Request(Tuning.ShakePower * .65f, Tuning.ShakePowerTime);
    }

    float WeaponReach(WeaponSkillDefinition definition) => StyleSkillReach(definition.Style, definition.Reach);

    float StyleSkillReach(WeaponStyle style, float reach) =>
        reach * (style == WeaponStyle.Rapier && HasWeaponPassive(PassiveAbility.LongMeasure) ? 1.12f : 1f);

    int StyleSkillCrit(WeaponStyle style) =>
        style == WeaponStyle.Rapier && HasWeaponPassive(PassiveAbility.ExactPoint) ? 8 : 0;

    float StyleSkillDamage(WeaponStyle style, float damage, int contact, int contacts)
    {
        if (style == WeaponStyle.Dagger)
            return DaggerDamage(damage) * (HasWeaponPassive(PassiveAbility.DeepFang) ? 1.1f : 1f);
        if (style == WeaponStyle.DualWield && contacts > 1 && contact == contacts - 1 &&
            HasWeaponPassive(PassiveAbility.ClosingPair)) return damage * 1.2f;
        return damage;
    }

    static bool InWeaponVolley(Skill ability, Vector3 facing, Vector3 offset, float targetRadius, float reach, float angle)
    {
        offset.y = 0f;
        if (ability != Skill.ViperFan) return InWeaponLane(facing, offset, targetRadius, reach, .35f);
        float edge = angle * .5f;
        return InWeaponLane(facing, offset, targetRadius, reach, .25f) ||
            InWeaponLane(Quaternion.Euler(0f, -edge, 0f) * facing, offset, targetRadius, reach, .25f) ||
            InWeaponLane(Quaternion.Euler(0f, edge, 0f) * facing, offset, targetRadius, reach, .25f);
    }

    static bool InWeaponLane(Vector3 facing, Vector3 offset, float targetRadius, float reach, float halfWidth)
    {
        float along = Vector3.Dot(facing, offset);
        if (along < 0f || along - targetRadius > reach) return false;
        return (offset - facing * along).sqrMagnitude <= (targetRadius + halfWidth) * (targetRadius + halfWidth);
    }

    bool ClearWeaponLine(Vector3 target)
    {
        var near = transform.position + Vector3.up * .47f;
        target.y = near.y;
        const int worldMask = ~((1 << HeroLayer) | (1 << EnemyLayer));
        return !Physics.Linecast(near, target, worldMask, QueryTriggerInteraction.Ignore);
    }

    bool TryWeaponGuard(Vector3 toward, int damage, out float damageFraction)
    {
        damageFraction = 1f;
        var definition = weaponSkill;
        if (State != CombatState.Skill || definition == null || damage <= 0 || Health.Dead || Health.Invulnerable ||
            stateTime > definition.Windup || toward.sqrMagnitude <= .001f ||
            Vector3.Angle(swingFacing, toward) > (definition.Mode == WeaponSkillMode.Ward ? 65f : 50f) ||
            !Session.Inventory.SupportsStyle(definition.Style)) return false;
        if (definition.Mode == WeaponSkillMode.Counter && !counterReady)
        {
            counterReady = true;
            weaponRelease = stateTime + .035f;
            damageFraction = 0f;
            SfxPlayer.Play(SfxId.HeavyHit);
            DelayRegeneration();
            if (definition.Style == WeaponStyle.Shield) RewardShieldGuard();
            return true;
        }
        if (definition.Mode != WeaponSkillMode.Ward) return false;
        damageFraction = ShieldDamageFraction(.45f);
        return true;
    }

    float ShieldDamageFraction(float baseFraction) =>
        HasWeaponPassive(PassiveAbility.TowerFooting) ? baseFraction - .1f : baseFraction;

    void RewardShieldGuard()
    {
        if (healedOnGuard || !HasWeaponPassive(PassiveAbility.GuardedResolve)) return;
        healedOnGuard = true;
        Health.Heal(Mathf.Max(1, Mathf.RoundToInt(Health.Max * .04f)));
    }

    float WeaponWindupKnockback() =>
        State == CombatState.Skill && HasWeaponPassive(PassiveAbility.StoneIntent) &&
        (weaponSkill is { Style: WeaponStyle.Greatsword } && stateTime < weaponRelease ||
         skill == GreatCleave && stateTime < HeavyWindup) ? .7f : 1f;

    void EndWeaponSkill()
    {
        ClearWeaponSkill();
        State = CombatState.Free;
    }

    void ClearWeaponSkill()
    {
        weaponSkill = null;
        StopWeaponWindup();
    }

    void StopWeaponWindup()
    {
        if (weaponWindup == null) return;
        if (Application.isPlaying) Destroy(weaponWindup);
        else DestroyImmediate(weaponWindup);
        weaponWindup = null;
    }
}
