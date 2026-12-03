using UnityEngine;

// A red mark on the ground before one boss blow: the outline shows at once, the see-through fill grows from the
// centre (a ring's fades in at full size) and covers the shape when the blow lands. A rain mark also has a leaf or
// fruit falling onto it that touches the ground at that moment. The sprites keep the SpriteRenderer's default unlit
// material (as HitFx), so the dim boss area never darkens them. The boss sets Progress and removes the mark: it has no
// clock of its own.
public class GroundMarker : MonoBehaviour
{
    public const float ArtRadius = 47f / 24f; // the fx_mark_* shapes end 47 px from the frame's centre (floor1.py); 24 px a unit
    const float Lift = 0.02f;      // over the ground, so the two never z-fight
    const float FillAlpha = 0.45f;
    const float DropHeight = 5f;

    SpriteRenderer fill;
    Transform drop;
    float size, progress;
    bool grow;

    /// <summary>A mark of this radius at <paramref name="center"/>; the art's +X (the cone's point) along <paramref name="facing"/>.</summary>
    /// <param name="grow">False fades the fill in instead: a growing ring's hole would shrink too and paint the safe middle.</param>
    public static GroundMarker Spawn(Transform parent, Sprite line, Sprite fill, Vector3 center, Vector3 facing, float radius, bool grow = true, Sprite drop = null)
    {
        var go = new GameObject("Marker");
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        var m = go.AddComponent<GroundMarker>();
        m.size = radius / ArtRadius;
        m.grow = grow;
        Flat(go, "Line", line, Color.white, 1, facing).localScale = Vector3.one * m.size;
        m.fill = Flat(go, "Fill", fill, new Color(1f, 1f, 1f, FillAlpha), 0, facing).GetComponent<SpriteRenderer>();
        m.fill.transform.localScale = Vector3.one * m.size;
        if (drop != null)
        {
            var d = new GameObject("Drop");
            d.transform.SetParent(go.transform, false);
            d.AddComponent<SpriteRenderer>().sprite = drop;
            d.AddComponent<Billboard>();
            m.drop = d.transform;
        }
        m.Progress = 0f;
        return m;
    }

    /// <summary>0 when the mark appears, 1 when the blow lands.</summary>
    public float Progress
    {
        get => progress;
        set
        {
            progress = Mathf.Clamp01(value);
            if (grow) fill.transform.localScale = Vector3.one * (size * progress);
            else fill.color = new Color(1f, 1f, 1f, FillAlpha * progress);
            if (drop != null) drop.localPosition = Vector3.up * (DropHeight * (1f - progress));
        }
    }

    static Transform Flat(GameObject owner, string name, Sprite sprite, Color color, int order, Vector3 facing)
    {
        var go = new GameObject(name);
        go.transform.SetParent(owner.transform, false);
        go.transform.SetLocalPositionAndRotation(Vector3.up * Lift, HitFx.SlashRotation(facing));
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.color = color;
        r.sortingOrder = order; // the outline over the fill
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go.transform;
    }
}
