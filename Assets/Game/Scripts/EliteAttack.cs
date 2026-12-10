using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.Rendering;

// The marks and the hit use the aim sampled at the start of the windup.
[DisallowMultipleComponent]
public sealed class EliteAttack : MonoBehaviour
{
    [SerializeField] FxSprites fx;
    readonly List<GroundMarker> marks = new(3);
    readonly List<Vector3> targets = new(3);
    readonly List<SpriteRenderer> lanes = new(5);
    GameObject warning;
    Vector3 origin;
    public Vector3 Direction { get; private set; }
    static Sprite laneSprite;

    public void Begin(EnemyProfile profile, Vector3 target, Vector3 facing, float bodyReach)
    {
        Clear();
        targets.Clear();
        origin = transform.position;
        var offset = target - origin;
        offset.y = 0f;
        Direction = offset.sqrMagnitude > .001f ? offset.normalized : facing;
        warning = new GameObject("Elit saldırı uyarısı");
        warning.transform.SetParent(transform.parent);
        switch (profile.Pattern)
        {
            case ElitePattern.Stomp:
                Mark(origin, profile.ImpactRadius, BossPattern.Rain);
                break;
            case ElitePattern.Cleave:
                Mark(origin, profile.ImpactRadius, BossPattern.Cone);
                break;
            case ElitePattern.GroundBurst:
                target.y = origin.y;
                var side = Vector3.Cross(Vector3.up, Direction);
                for (int i = 0; i < profile.AttackCount; i++)
                {
                    var point = target + side * ((i - profile.AttackCount / 2) * profile.ImpactRadius * 2.15f);
                    targets.Add(point);
                    Mark(point, profile.ImpactRadius, BossPattern.Rain);
                }
                break;
            case ElitePattern.Summon: // a small ring round itself: the helpers come up there
                Mark(origin, 1.5f, BossPattern.Ring, false);
                break;
            case ElitePattern.Fan:
                for (int i = 0; i < profile.AttackCount; i++)
                    Lane(ShotDirection(profile, i), Tuning.ArrowRange, .30f);
                break;
            default:
                Lane(Direction, profile.ImpactRadius + bodyReach, bodyReach);
                break;
        }
    }

    public Vector3 ShotDirection(EnemyProfile profile, int index)
    {
        float angle = Mathf.Lerp(-profile.FanAngle, profile.FanAngle, index / (float)(profile.AttackCount - 1));
        return Quaternion.Euler(0f, angle, 0f) * Direction;
    }

    public void Progress(float amount)
    {
        foreach (var mark in marks) mark.Progress = amount;
        foreach (var lane in lanes)
            lane.color = new Color(1f, .33f, .15f, Mathf.Lerp(.28f, .73f, amount));
    }

    public void Strike(EnemyProfile profile, HeroCombat hero)
    {
        if (hero == null || !hero.Alive) return;
        var aim = hero.transform.position;
        bool hit = profile.Pattern switch
        {
            ElitePattern.Stomp => Contains(origin, aim, profile.ImpactRadius),
            ElitePattern.Cleave => Contains(origin, aim, profile.ImpactRadius) &&
                Vector3.Dot(Direction, Flat(aim - origin).normalized) >= .7071068f,
            ElitePattern.GroundBurst => targets.Exists(target => Contains(target, aim, profile.ImpactRadius)),
            _ => false,
        };
        if (!hit) return;
        hero.TakeHit(new HitInfo { damage = profile.Damage, from = origin, knockback = Tuning.EnemyHitKnockback });
    }

    public void Clear()
    {
        marks.Clear();
        lanes.Clear();
        if (warning == null) return;
        warning.SetActive(false);
        if (Application.isPlaying) Destroy(warning);
        else DestroyImmediate(warning);
        warning = null;
    }

    void OnDisable() => Clear();

    static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    static bool Contains(Vector3 center, Vector3 player, float radius) => Flat(player - center).sqrMagnitude <= radius * radius;

    void Mark(Vector3 center, float radius, BossPattern shape, bool grow = true)
    {
        if (fx == null) return;
        int index = (int)shape;
        marks.Add(GroundMarker.Spawn(warning.transform, fx.markLine[index], fx.markFill[index], center, Direction, radius, grow));
    }

    void Lane(Vector3 direction, float length, float halfWidth)
    {
        if (laneSprite == null)
        {
            var white = Texture2D.whiteTexture;
            laneSprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), Vector2.one * .5f, white.width);
            laneSprite.hideFlags = HideFlags.DontSave;
        }
        var lane = new GameObject("Uyarı Çizgisi").transform;
        lane.SetParent(warning.transform);
        lane.SetPositionAndRotation(origin + direction * (length * .5f) + Vector3.up * .035f, HitFx.SlashRotation(direction));
        lane.localScale = new Vector3(length, halfWidth * 2f, 1f);
        var renderer = lane.gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = laneSprite;
        renderer.color = new Color(1f, .33f, .15f, .28f);
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        lanes.Add(renderer);
    }
}
