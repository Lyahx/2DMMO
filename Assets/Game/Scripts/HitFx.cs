using Game.Rules;
using UnityEngine;

// Spawns the hit effects (sword trail, spark, damage number) from FxSprites. They use the SpriteRenderer's default
// unlit sprite material (as the hero's shadow blob does), so the HD2D light never darkens them, and cast no shadow.
// shortcut: Instantiate/Destroy, no pooling; a few effects a second is nothing, pool if combat gets crowded.
public class HitFx : MonoBehaviour
{
    // Upright effects are moved this far towards the camera: at the target's own depth its sprite would hide them.
    const float TowardCamera = 0.5f;

    [SerializeField] FxSprites sprites;

    public FxSprites Sprites => sprites; // Pickup draws its gold and item icons from here

    /// <summary>Lays the trail art flat (face up) with its front, +X in the art, along the world facing. The camera's yaw plays no part.</summary>
    public static Quaternion SlashRotation(Vector3 facing) =>
        Quaternion.Euler(0f, Mathf.Atan2(-facing.z, facing.x) * Mathf.Rad2Deg, 0f) * Quaternion.Euler(90f, 0f, 0f);

    public GameObject Slash(int step, Vector3 center, Vector3 facing) =>
        SpriteFx.Spawn("Slash", new[] { sprites.slash[step] }, Tuning.SlashSeconds, center, SlashRotation(facing), false);

    public GameObject Spin(Vector3 center) =>
        SpriteFx.Spawn("Spin", new[] { sprites.spin }, Tuning.SpinFxSeconds, center, SlashRotation(Vector3.right), false);

    public GameObject Shock(Vector3 center, Vector3 facing) =>
        SpriteFx.Spawn("Shock", new[] { sprites.shock }, Tuning.SkillSwingTime, center, SlashRotation(facing), false);

    public GameObject Thrust(Vector3 center, Vector3 facing, float length)
    {
        var streak = SpriteFx.Spawn("Thrust", new[] { sprites.shock }, Tuning.SlashSeconds, center, SlashRotation(facing), false);
        streak.transform.localScale = new Vector3(length, 0.33f, 1f);
        return streak;
    }

    // Blinks above the hero's head for the whole windup and moves with it (a knockback during the windup).
    public GameObject Charge(Transform hero, float height, float seconds = Tuning.PowerWindup)
    {
        var go = SpriteFx.Spawn("Charge", sprites.charge, seconds, hero.position + Vector3.up * height, Quaternion.identity, true);
        go.transform.SetParent(hero, true);
        return go;
    }

    public GameObject Spark(Vector3 point) =>
        SpriteFx.Spawn("Spark", sprites.spark, Tuning.SparkSeconds, Forward(point), Quaternion.identity, true);

    // The travel's light column on arrival; drawn up from its bottom edge but pivoted at its centre (fx_), so lifted half its height.
    public GameObject Teleport(Vector3 feet) =>
        SpriteFx.Spawn("Teleport", sprites.teleport, Tuning.TeleportFxSeconds, Forward(feet + Vector3.up * sprites.teleport[0].bounds.extents.y), Quaternion.identity, true);

    // The potion's green crosses over the hero's body, moving with it.
    public GameObject Heal(Transform hero, float height)
    {
        var go = SpriteFx.Spawn("Heal", sprites.heal, Tuning.HealFxSeconds, Forward(hero.position + Vector3.up * height), Quaternion.identity, true);
        go.transform.SetParent(hero, true);
        return go;
    }

    // The level-up's gold column (fx_teleport's shape) standing on the hero's feet and walking with it.
    public GameObject LevelUp(Transform hero)
    {
        var go = SpriteFx.Spawn("LevelUp", sprites.levelup, Tuning.LevelUpSeconds, Forward(hero.position + Vector3.up * sprites.levelup[0].bounds.extents.y), Quaternion.identity, true);
        go.transform.SetParent(hero, true);
        return go;
    }

    // The sparkle where a drop was picked up.
    public GameObject Pickup(Vector3 point) =>
        SpriteFx.Spawn("Pickup", sprites.pickup, Tuning.PickupFxSeconds, Forward(point), Quaternion.identity, true);

    public GameObject Number(int damage, Vector3 point, Color color) =>
        DamageNumber.Spawn(sprites.digits, damage, Forward(point), color);

    static Vector3 Forward(Vector3 point)
    {
        var cam = Camera.main;
        return cam == null ? point : point - cam.transform.forward * TowardCamera;
    }
}

// A short sprite effect: plays its frames once over its life, then removes itself. Scaled time on purpose: a hit-stop
// freezes it together with the hit.
public class SpriteFx : MonoBehaviour
{
    Sprite[] frames;
    float life, age;
    SpriteRenderer body;

    public bool Done => age >= life;

    public static GameObject Spawn(string name, Sprite[] frames, float life, Vector3 position, Quaternion rotation, bool upright)
    {
        var go = new GameObject(name);
        go.transform.SetPositionAndRotation(position, rotation);
        if (upright) go.AddComponent<Billboard>();
        var fx = go.AddComponent<SpriteFx>();
        fx.frames = frames;
        fx.life = life;
        fx.body = go.AddComponent<SpriteRenderer>();
        fx.body.sprite = frames[0];
        fx.body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        fx.body.receiveShadows = false;
        return go;
    }

    public void Tick(float dt)
    {
        age += dt;
        body.sprite = frames[HeroAnimator.ClipFrame(age, life, frames.Length)];
    }

    void Update()
    {
        Tick(Time.deltaTime);
        if (Done) Destroy(gameObject);
    }
}
