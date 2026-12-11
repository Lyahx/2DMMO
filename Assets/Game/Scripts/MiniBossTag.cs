using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

// v1.7.1: a mini boss's tag on the Hud (Hud.MiniBossTags), over its head: the name in orange, its affixes joined by " · ",
// a small health bar. Shown while it is alive and its feet are in the camera's view (held under the screen's top edge when
// the head is above it: a ranged one keeps its distance up there); its body inactive (dead, waiting) hides it.
[RequireComponent(typeof(MiniBoss))]
public class MiniBossTag : MonoBehaviour
{
    const int FillWidth = 32; // .hud-tag-fill

    VisualElement box, fill;
    Label affixes;
    float head; // the first frame's drawn top over the body's pivot (its sprite's physics shape), not the frame's empty top

    void LateUpdate()
    {
        if (box == null)
        {
            var hud = FindAnyObjectByType<Hud>();
            if (hud == null || hud.MiniBossTags == null) return;
            Attach(hud.MiniBossTags);
        }
        Refresh(Camera.main);
    }

    void OnDisable()
    {
        if (box != null) box.visible = false;
    }

    void OnDestroy() => Detach();

    public void Attach(VisualElement tags)
    {
        box = new VisualElement { pickingMode = PickingMode.Ignore };
        box.AddToClassList("hud-tag");
        var name = new Label(GetComponent<MiniBoss>().Design.Name) { pickingMode = PickingMode.Ignore };
        name.AddToClassList("hud-tag-name");
        affixes = new Label { pickingMode = PickingMode.Ignore };
        affixes.AddToClassList("hud-tag-affixes");
        var bar = new VisualElement { pickingMode = PickingMode.Ignore };
        bar.AddToClassList("hud-tag-bar");
        fill = new VisualElement { pickingMode = PickingMode.Ignore };
        fill.AddToClassList("hud-tag-fill");
        bar.Add(fill);
        box.Add(name);
        box.Add(affixes);
        box.Add(bar);
        tags.Add(box);
        var body = GetComponent<Enemy>().Body;
        if (body == null || body.sprite == null) return;
        var sprite = body.sprite;
        head = sprite.bounds.max.y; // no physics shape: the frame's top
        var points = new List<Vector2>();
        for (int i = 0; i < sprite.GetPhysicsShapeCount(); i++)
        {
            sprite.GetPhysicsShape(i, points);
            head = i == 0 ? points.Max(p => p.y) : Mathf.Max(head, points.Max(p => p.y));
        }
    }

    public void Detach()
    {
        box?.RemoveFromHierarchy();
        box = null;
    }

    /// <summary>Text, bar and place from the body; hidden without a panel or camera (a test's detached tree).</summary>
    public void Refresh(Camera cam)
    {
        var enemy = GetComponent<Enemy>();
        var mini = GetComponent<MiniBoss>();
        affixes.text = string.Join(" · ", mini.Affixes.Select(a => MiniBossAffixes.Name(a, mini.Design.Floor)));
        fill.style.width = Mathf.CeilToInt(FillWidth * (float)enemy.Health.Current / enemy.Health.Max);
        var view = cam != null ? cam.WorldToViewportPoint(transform.position) : Vector3.zero;
        box.visible = enemy.Alive && gameObject.activeInHierarchy && box.panel != null && cam != null
            && view.z > 0f && view.x is >= 0f and <= 1f && view.y is >= 0f and <= 1f;
        if (!box.visible) return;
        var top = enemy.Body != null ? enemy.Body.transform.TransformPoint(0f, head, 0f) : transform.position;
        var at = RuntimePanelUtils.CameraTransformWorldToPanel(box.panel, top, cam);
        box.style.left = Mathf.Round(at.x); // whole art pixels
        float height = float.IsNaN(box.layout.height) ? 0f : box.layout.height; // NaN before its first layout
        box.style.top = Mathf.Round(Mathf.Max(at.y, height)); // translate -100%: its bottom edge is at top
    }
}
