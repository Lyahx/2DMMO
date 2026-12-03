using Game.Rules;
using UnityEngine;

// A damage number built from the fx_digits sprites: digits side by side around the centre, rising and fading out.
// Scaled time on purpose: a hit-stop freezes it with the hit. Tint it through the colour (white for a hit dealt, red for one taken).
public class DamageNumber : MonoBehaviour
{
    Vector3 start;
    float age;
    SpriteRenderer[] digits;

    public bool Done => age >= Tuning.NumberSeconds;

    public static int[] DigitsOf(int value)
    {
        var text = System.Math.Abs(value).ToString();
        var result = new int[text.Length];
        for (int i = 0; i < text.Length; i++) result[i] = text[i] - '0';
        return result;
    }

    public static GameObject Spawn(Sprite[] digitSprites, int value, Vector3 position, Color color)
    {
        var go = new GameObject("DamageNumber");
        go.transform.position = position;
        go.AddComponent<Billboard>();
        var number = go.AddComponent<DamageNumber>();
        number.start = position;
        var shown = DigitsOf(value);
        number.digits = new SpriteRenderer[shown.Length];
        float step = digitSprites[0].bounds.size.x;
        for (int i = 0; i < shown.Length; i++)
        {
            var child = new GameObject("Digit");
            child.transform.SetParent(go.transform, false);
            child.transform.localPosition = new Vector3((i - (shown.Length - 1) / 2f) * step, 0f, 0f);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = digitSprites[shown[i]];
            renderer.color = color;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            number.digits[i] = renderer;
        }
        return go;
    }

    public void Tick(float dt)
    {
        age += dt;
        float t = Mathf.Clamp01(age / Tuning.NumberSeconds);
        transform.position = start + Vector3.up * (Tuning.NumberRise * (1f - (1f - t) * (1f - t))); // eases out
        float alpha = Mathf.Clamp01(2f * (1f - t)); // opaque for the first half, then fades
        foreach (var d in digits)
        {
            var c = d.color;
            c.a = alpha;
            d.color = c;
        }
    }

    void Update()
    {
        Tick(Time.deltaTime);
        if (Done) Destroy(gameObject);
    }
}
