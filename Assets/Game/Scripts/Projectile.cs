using Game.Rules;
using UnityEngine;

// A straight shot (the archer's arrow). It flies flat at its speed and is gone when it hits something solid, lands a
// hit on something hittable, or has flown its range. Enemies and triggers are not in its way. A hit that lands nothing
// (the hero is rolling) lets it fly on through. The sprite lies flat along the flight, its front (+X in the art) ahead.
// Scaled time, so a hit-stop freezes it. shortcut: Instantiate/Destroy, no pooling (as HitFx); pool if volleys get big.
public class Projectile : MonoBehaviour
{
    static readonly RaycastHit[] Hits = new RaycastHit[8];

    Vector3 direction;
    float speed, left;
    HitInfo hit;
    Collider passed; // the rolling hero it already flew through

    public bool Done { get; private set; }

    public static Projectile Spawn(Sprite sprite, Material material, Vector3 at, Vector3 direction, float speed, float range, HitInfo hit)
    {
        direction.y = 0f;
        direction.Normalize();
        var go = new GameObject("Projectile");
        go.transform.SetPositionAndRotation(at, HitFx.SlashRotation(direction));
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        if (material != null) renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; // its shadow on the ground shows how high it flies
        var p = go.AddComponent<Projectile>();
        p.direction = direction;
        p.speed = speed;
        p.left = range;
        p.hit = hit;
        return p;
    }

    void Update()
    {
        Tick(Time.deltaTime);
        if (Done) Destroy(gameObject);
    }

    public void Tick(float dt)
    {
        if (Done) return;
        float step = Mathf.Min(speed * dt, left);
        int n = Physics.RaycastNonAlloc(transform.position, direction, Hits, step, ~(1 << HeroCombat.EnemyLayer), QueryTriggerInteraction.Ignore);
        Collider struck = null;
        float distance = step;
        for (int i = 0; i < n; i++)
            if (Hits[i].collider != passed && Hits[i].distance <= distance)
            {
                struck = Hits[i].collider;
                distance = Hits[i].distance;
            }
        if (struck != null)
        {
            var target = struck.GetComponent<IHittable>();
            if (target == null || target.TakeHit(hit) > 0)
            {
                if (target == null) SfxPlayer.Play(SfxId.ArrowBreak); // a wall; a hit hero makes its own sound
                transform.position += direction * distance;
                Done = true;
                return;
            }
            passed = struck;
        }
        transform.position += direction * step;
        left -= step;
        Done = left <= 0f;
    }
}
