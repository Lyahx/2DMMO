using UnityEngine;

// Hit flash and invulnerability blink for one sprite. The flash goes to HD2D/Sprite through a MaterialPropertyBlock
// (_FlashColor, _FlashAmount) and fades from its peak (1 unless given) to 0. The blink drops the SpriteRenderer's alpha under the shader's
// cutoff every other 0.08 s.
// shortcut: the shader is cutout, so the low phase hides the sprite (flicker, not see-through); true translucency
// needs a dither in the shader.
public class SpriteFlash : MonoBehaviour
{
    const float BlinkInterval = 0.08f;
    const float BlinkLowAlpha = 0.3f;
    static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
    static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");

    [SerializeField] SpriteRenderer body; // left empty: the first SpriteRenderer under this object

    MaterialPropertyBlock block;
    Color flashColor;
    float flashLeft, flashTotal, flashPeak = 1f;
    float blinkLeft, blinkTime;

    SpriteRenderer Body
    {
        get
        {
            if (body == null) body = GetComponentInChildren<SpriteRenderer>();
            return body;
        }
    }

    public void Flash(Color color, float seconds, float peak = 1f)
    {
        if (seconds <= 0f) return;
        flashColor = color;
        flashPeak = peak;
        flashLeft = flashTotal = seconds;
        SetFlash(peak);
    }

    public void Blink(float seconds)
    {
        if (seconds <= 0f) return;
        blinkLeft = seconds;
        blinkTime = 0f;
        SetAlpha(BlinkLowAlpha);
    }

    // Scaled time on purpose: hit-stop freezes the flash at full white, then it fades.
    void Update() => Tick(Time.deltaTime);

    public void Tick(float dt)
    {
        if (flashLeft > 0f)
        {
            flashLeft = Mathf.Max(0f, flashLeft - dt);
            SetFlash(flashPeak * flashLeft / flashTotal);
        }
        if (blinkLeft > 0f)
        {
            blinkLeft -= dt;
            blinkTime += dt;
            bool low = blinkLeft > 0f && (int)(blinkTime / BlinkInterval) % 2 == 0;
            SetAlpha(low ? BlinkLowAlpha : 1f);
        }
    }

    // A pooled or respawned object must not come back mid-flash.
    void OnDisable() => Stop();

    public void Stop()
    {
        if (flashLeft > 0f) { flashLeft = 0f; SetFlash(0f); }
        if (blinkLeft > 0f) { blinkLeft = 0f; SetAlpha(1f); }
    }

    void SetFlash(float amount)
    {
        var renderer = Body;
        if (renderer == null) return;
        block ??= new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        block.SetColor(FlashColorId, flashColor);
        block.SetFloat(FlashAmountId, amount);
        renderer.SetPropertyBlock(block);
    }

    void SetAlpha(float alpha)
    {
        var renderer = Body;
        if (renderer == null) return;
        var color = renderer.color;
        color.a = alpha;
        renderer.color = color;
    }
}
