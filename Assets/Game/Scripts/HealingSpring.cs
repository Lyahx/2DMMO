using Game.Rules;
using UnityEngine;

// Fills the living hero's health when it steps within Radius, with a green flash and a rising tone. Once per visit:
// the check is made on stepping in, so standing in it while taking hits heals nothing until the hero steps out and back
// (no healing while fighting on it). Stepping in at full health does nothing and spends the visit. Reusable forever.
// No collider: it reads the hero's distance, which also keeps the NavMesh bake from seeing a block here.
[RequireComponent(typeof(SpriteRenderer))]
public class HealingSpring : MonoBehaviour
{
    public const float Radius = 1f; // the 2 u wide pool
    const float Fps = 4f;
    const float FlashTime = 0.4f, FlashPeak = 0.6f; // a full-strength flash turned the hero into a green blob
    static readonly Color HealColor = new Color(0.3f, 1f, 0.4f);

    [SerializeField] Sprite[] frames;
    public HeroCombat hero;

    bool inside;

    void Update()
    {
        Tick();
        if (frames != null && frames.Length > 0) GetComponent<SpriteRenderer>().sprite = frames[HeroAnimator.FrameIndex(Time.time, Fps, frames.Length)];
    }

    public void Tick()
    {
        bool now = false;
        if (hero != null && hero.Alive)
        {
            var offset = hero.transform.position - transform.position;
            now = new Vector2(offset.x, offset.z).magnitude <= Radius;
        }
        if (now && !inside && hero.Health.Current < hero.Health.Max) Heal();
        inside = now;
    }

    void Heal()
    {
        hero.Health.Heal(hero.Health.Max);
        SfxPlayer.Play(SfxId.PowerCharge);
        var flash = hero.GetComponent<SpriteFlash>();
        if (flash != null) flash.Flash(HealColor, FlashTime, FlashPeak);
    }
}
