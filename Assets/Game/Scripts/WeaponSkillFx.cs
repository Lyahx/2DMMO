using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>World-aligned, point-filtered weapon effects. Each cast owns its cue. Short impacts are pooled.</summary>
public sealed class WeaponSkillFx : MonoBehaviour
{
    enum Shape { Arc, Orbit, Blade, Fan, Wake, Fault, Crest, Focus, Spark }

    const int TextureSize = 112, SparkCount = 10, PoolLimit = 14;
    const float Extent = 1.12f;
    static readonly Dictionary<(Shape, WeaponStyle, int, int), Sprite> Art = new();
    static readonly Stack<WeaponSkillFx> Pool = new();

    SpriteRenderer main, accent;
    SpriteRenderer[] sparks;
    Transform owner;
    Vector3 origin, forward;
    Color highlight, glow;
    Shape shape;
    float age, life, reach, arc;
    int seed;
    bool charge, pooled, landing;

    public static GameObject Windup(Transform owner, Vector3 facing, WeaponSkillDefinition spec)
    {
        if (owner == null || spec.Windup <= 0f) return null;

        var cue = Create();
        cue.gameObject.name = "Weapon skill windup";
        cue.Begin(owner.position, facing, spec, 0, false, owner, 0f);
        return cue.gameObject;
    }

    public static void Impact(Vector3 at, Vector3 facing, WeaponSkillDefinition spec, int contact, bool counter = false,
        float radius = 0f)
    {
        WeaponSkillFx effect = null;
        while (Pool.Count > 0 && effect == null) effect = Pool.Pop();
        if (effect == null) effect = Create();
        effect.gameObject.name = "Weapon skill impact";
        effect.Begin(at, facing, spec, contact, counter, null, radius);
    }

    void Begin(Vector3 at, Vector3 facing, WeaponSkillDefinition spec, int contact, bool counter, Transform follow,
        float radius)
    {
        forward = new Vector3(facing.x, 0f, facing.z).normalized;
        if (forward == Vector3.zero) forward = Vector3.right;
        charge = follow != null;
        pooled = !charge;
        landing = !charge && spec.Id == Skill.IronDescent;
        owner = follow;
        origin = at;
        age = 0f;
        seed = (int)spec.Id * 17 + contact * 13;
        arc = Mathf.Clamp(spec.Arc, 16f, 360f);
        shape = spec.Mode switch
        {
            WeaponSkillMode.Counter when !counter => Shape.Crest,
            WeaponSkillMode.Counter when spec.Style == WeaponStyle.Rapier => Shape.Blade,
            WeaponSkillMode.Ward => charge ? Shape.Crest : Shape.Orbit,
            WeaponSkillMode.Tremor => Shape.Fault,
            WeaponSkillMode.Volley => spec.Style == WeaponStyle.Dagger ? Shape.Fan : Shape.Blade,
            WeaponSkillMode.Retreat => Shape.Wake,
            WeaponSkillMode.Sweep when arc >= 300f => Shape.Orbit,
            WeaponSkillMode.Advance when spec.Style == WeaponStyle.Rapier => Shape.Blade,
            WeaponSkillMode.Flurry when spec.Style is WeaponStyle.Rapier => Shape.Blade,
            _ => Shape.Arc,
        };

        int variant = contact % 2;
        (highlight, glow) = Palette(spec.Style, variant);
        float angle = charge && shape == Shape.Crest ? 62f : arc;
        main.sprite = SpriteFor(charge && shape != Shape.Crest ? Shape.Focus : shape, spec.Style, angle, variant);
        var accentShape = landing ? Shape.Fault : shape == Shape.Crest ? Shape.Focus :
            shape is Shape.Fault or Shape.Orbit ? Shape.Orbit : Shape.Spark;
        accent.sprite = SpriteFor(accentShape, spec.Style, angle, variant);
        life = charge ? spec.Windup : shape is Shape.Fault or Shape.Crest ? .46f : .32f;
        reach = Mathf.Max(.55f, radius > 0f ? radius : spec.Reach);
        if (!charge && shape == Shape.Fault && radius <= 0f) reach = 1.05f;
        if (shape == Shape.Crest) reach = Mathf.Clamp(reach, .75f, 1.45f);
        if (charge) reach = Mathf.Min(reach, shape == Shape.Crest ? 1.08f : 1.65f);
        if (!charge && spec.Contacts > 1 && shape is (Shape.Blade or Shape.Wake or Shape.Arc))
        {
            float turn = (contact % 3 == 2 ? 0f : variant == 0 ? -1f : 1f) * Mathf.Min(8f, arc / 5f);
            forward = Quaternion.Euler(0f, turn, 0f) * forward;
        }

        Render(0f);
        gameObject.SetActive(true);
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= life || charge && owner == null)
        {
            if (pooled && Pool.Count < PoolLimit)
            {
                gameObject.SetActive(false);
                Pool.Push(this);
            }
            else Destroy(gameObject);
            return;
        }

        if (charge) origin = owner.position;
        Render(age / life);
    }

    void Render(float time)
    {
        transform.position = origin;
        float ease = 1f - (1f - time) * (1f - time);
        float opacity = charge ? Mathf.Lerp(.32f, .85f, ease) : 1f - time * time;
        float size = reach * (charge ? Mathf.Lerp(.65f, 1f, ease) : Mathf.Lerp(.78f, 1.04f, ease));
        var rotation = HitFx.SlashRotation(forward);
        float elevation = charge || shape is Shape.Fault or Shape.Crest or Shape.Orbit ? .095f : .64f;

        if (shape == Shape.Crest)
        {
            var upright = Quaternion.LookRotation(forward, Vector3.up);
            Place(main, origin + forward * .63f + Vector3.up * .83f, upright, size, opacity);
        }
        else Place(main, origin + Vector3.up * elevation, rotation, size, opacity);

        bool trailingBand = shape is Shape.Fault or Shape.Crest or Shape.Orbit;
        var accentAt = trailingBand ? origin + Vector3.up * .105f :
            origin + forward * (reach * .64f) + Vector3.up * (landing ? .105f : elevation + .033f);
        float accentSize = size * (trailingBand ? .75f : landing ? .52f : .26f);
        Place(accent, accentAt, rotation, accentSize, opacity * (charge ? .3f : .63f));
        if (charge && !trailingBand) accent.enabled = false;

        int count = charge ? 4 : shape is Shape.Fault or Shape.Orbit or Shape.Crest ? SparkCount : 7;
        bool allAround = shape is Shape.Crest or Shape.Fault or Shape.Orbit;
        for (int i = 0; i < sparks.Length; i++)
        {
            if (i >= count)
            {
                sparks[i].enabled = false;
                continue;
            }
            int noise = (seed + i * 19) % 31;
            float spread = allAround ? 365f : Mathf.Min(arc, shape == Shape.Blade ? 34f : 164f);
            float angle = (i / (float)count - .5f) * spread + noise * .43f;
            var heading = Quaternion.Euler(0f, angle, 0f) * forward;
            if (shape == Shape.Wake && i % 4 == 0) heading = -heading;
            float distance = reach * (charge ? Mathf.Lerp(.71f, .24f, ease) :
                Mathf.Lerp(.39f + noise * .011f, .9f + noise * .015f, ease));
            float height = charge ? .13f + ease * .5f :
                .24f + Mathf.Sin(time * Mathf.PI) * (.29f + noise * .015f);
            float radius = (i % 3 == 0 ? .12f : .085f) * (1f - time * .5f);
            var spark = sparks[i];
            Place(spark, origin + heading * distance + Vector3.up * height, HitFx.SlashRotation(heading), radius, opacity);
            var color = i % 3 == 0 ? highlight : glow;
            color.a = opacity * (charge ? .7f : .95f);
            spark.color = color;
        }
    }

    static void Place(SpriteRenderer renderer, Vector3 position, Quaternion rotation, float size, float opacity)
    {
        renderer.transform.SetPositionAndRotation(position, rotation);
        renderer.transform.localScale = new Vector3(size, size, 1f);
        renderer.color = new Color(1f, 1f, 1f, opacity);
        renderer.enabled = true;
    }

    static WeaponSkillFx Create()
    {
        var root = new GameObject("Weapon skill effect");
        root.SetActive(false);
        var fx = root.AddComponent<WeaponSkillFx>();
        fx.main = Layer(root.transform, "Stroke", 3);
        fx.accent = Layer(root.transform, "Echo", 2);
        fx.sparks = new SpriteRenderer[SparkCount];
        var spark = SpriteFor(Shape.Spark, WeaponStyle.OneHanded, 360f, 1);
        for (int i = 0; i < fx.sparks.Length; i++)
        {
            fx.sparks[i] = Layer(root.transform, "Mote", 4);
            fx.sparks[i].sprite = spark;
        }
        return fx;
    }

    static SpriteRenderer Layer(Transform root, string name, int order)
    {
        var part = new GameObject(name);
        part.transform.SetParent(root, false);
        var body = part.AddComponent<SpriteRenderer>();
        body.sortingOrder = order;
        body.receiveShadows = false;
        body.shadowCastingMode = ShadowCastingMode.Off;
        return body;
    }

    static (Color highlight, Color glow) Palette(WeaponStyle style, int variant) => style switch
    {
        WeaponStyle.Greatsword => (new Color32(255, 240, 192, 255), new Color32(224, 96, 42, 255)),
        WeaponStyle.Katana => (new Color32(223, 255, 248, 255), new Color32(52, 194, 173, 255)),
        WeaponStyle.Rapier => (new Color32(248, 238, 255, 255), new Color32(137, 109, 246, 255)),
        WeaponStyle.Dagger => (new Color32(239, 255, 196, 255), new Color32(96, 183, 79, 255)),
        WeaponStyle.Shield => (new Color32(255, 242, 174, 255), new Color32(68, 190, 232, 255)),
        WeaponStyle.DualWield when variant == 0 => (new Color32(255, 215, 195, 255), new Color32(239, 92, 111, 255)),
        WeaponStyle.DualWield => (new Color32(238, 211, 255, 255), new Color32(147, 91, 226, 255)),
        _ => (new Color32(239, 249, 255, 255), new Color32(95, 168, 244, 255)),
    };

    static Sprite SpriteFor(Shape shape, WeaponStyle style, float arc, int variant)
    {
        int degrees = shape is Shape.Arc or Shape.Focus or Shape.Fan or Shape.Wake ?
            Mathf.RoundToInt(arc * .2f) * 5 : 360;
        var key = (shape, style, degrees, variant);
        if (Art.TryGetValue(key, out var existing) && existing != null) return existing;

        var (core, rim) = Palette(style, variant);
        var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
        {
            name = $"Weapon skill {style} {shape}",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave,
        };
        var pixels = new Color32[TextureSize * TextureSize];
        float halfArc = Mathf.Max(8f, degrees * .5f);
        for (int row = 0; row < TextureSize; row++)
        for (int column = 0; column < TextureSize; column++)
        {
            float x = ((column + .5f) / TextureSize * 2f - 1f) * Extent;
            float y = ((row + .5f) / TextureSize * 2f - 1f) * Extent;
            float radius = Mathf.Sqrt(x * x + y * y);
            float theta = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
            float distance = Stroke(shape, x, y, radius, theta, halfArc, variant);
            if (distance > .101f) continue;
            var color = Color.Lerp(core, rim, Mathf.Clamp01((distance + .014f) / .091f));
            color.a = distance <= -.007f ? .96f : distance <= .028f ? .75f : distance <= .063f ? .34f : .14f;
            if ((row * 13 + column * 17) % 29 == 0 && distance > .015f) color.a *= .5f;
            if (shape == Shape.Spark) color = new Color(1f, 1f, 1f, color.a);
            pixels[row * TextureSize + column] = color;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, TextureSize, TextureSize), new Vector2(.5f, .5f),
            TextureSize / (2f * Extent), 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.DontSave;
        Art[key] = sprite;
        return sprite;
    }

    // Signed distances create a crisp bright core, a palette-colored rim, and two sparse outer bands.
    static float Stroke(Shape shape, float x, float y, float radius, float theta, float halfArc, int variant)
    {
        float angle = Mathf.Abs(theta);
        float ray = (variant == 0 ? theta : -theta) / halfArc;
        float taper = Mathf.Max(0f, 1f - Mathf.Abs(ray));
        switch (shape)
        {
            case Shape.Arc:
                float blade = Mathf.Abs(radius - (.77f + .13f * ray)) - (.017f + .068f * taper);
                float edge = Mathf.Abs(radius - (.9f + .05f * ray)) - .013f;
                return Mathf.Max(.009f * (angle - halfArc), Mathf.Min(blade, edge));
            case Shape.Orbit:
                float width = .035f + .027f * Mathf.Cos((theta + variant * 55f) * Mathf.Deg2Rad * 3f);
                return Mathf.Min(Mathf.Abs(radius - .83f) - width,
                    Mathf.Max(Mathf.Abs(radius - .63f) - .018f, .09f - Mathf.Abs(Mathf.Sin(theta * .06f))));
            case Shape.Blade:
                return Mathf.Max(Mathf.Abs(y) - (.066f - x * .052f), Mathf.Max(-x - .14f, x - 1f));
            case Shape.Fan:
                float line = Mathf.Min(angle, Mathf.Abs(angle - halfArc)) * Mathf.Deg2Rad * radius;
                return Mathf.Max(line - .018f, Mathf.Max(.2f - radius, radius - .96f));
            case Shape.Wake:
                float tail = Mathf.Abs(Mathf.Abs(y) - (.1f - x * .23f)) - .019f;
                float crescent = Mathf.Max(Mathf.Abs(radius - .79f) - (.018f + .059f * taper),
                    .009f * (angle - halfArc));
                return Mathf.Min(crescent, Mathf.Max(tail, Mathf.Max(x - .09f, -x - .9f)));
            case Shape.Fault:
                float spoke = Mathf.Abs(Mathf.Sin(theta * Mathf.Deg2Rad * 3f + Mathf.Floor(radius * 10f) * .18f));
                float cracks = Mathf.Max(spoke * Mathf.Max(.25f, radius) - .038f, Mathf.Max(.25f - radius, radius - .99f));
                return Mathf.Min(cracks, Mathf.Abs(radius - .65f) - .022f);
            case Shape.Crest:
                float shell = Mathf.Abs(x) * .92f + Mathf.Max(y * .57f, -y * 1.03f);
                float frame = Mathf.Abs(shell - .6f) - .034f;
                float inset = Mathf.Abs(shell - .45f) - .015f;
                return Mathf.Min(frame, Mathf.Max(inset, .04f - Mathf.Abs(x)));
            case Shape.Focus:
                float orbit = Mathf.Abs(radius - .83f) - .012f;
                float segment = .018f - Mathf.Abs(Mathf.Sin(theta * .046f));
                return Mathf.Max(Mathf.Max(orbit, segment), .0061f * (angle - halfArc));
            default:
                return Mathf.Min(Mathf.Abs(x) + Mathf.Abs(y) - .36f,
                    Mathf.Min(Mathf.Max(Mathf.Abs(x) - .075f, Mathf.Abs(y) - .92f),
                        Mathf.Max(Mathf.Abs(y) - .075f, Mathf.Abs(x) - .92f)));
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearSession()
    {
        Pool.Clear();
        foreach (var sprite in Art.Values)
        {
            if (sprite == null) continue;
            Destroy(sprite.texture);
            Destroy(sprite);
        }
        Art.Clear();
    }
}
