using UnityEngine;
using UnityEngine.InputSystem;

// E (Interact) uses the nearest usable Interactable within Reach of the hero. Only when HeroCombat.CanAct: a press while
// swinging, rolling, using a skill, dead or held by a panel (UiLock) is dropped. Target (the one E would use, null while
// dead or held) puts the HUD's E hint over it.
[RequireComponent(typeof(HeroCombat))]
public class HeroInteract : MonoBehaviour
{
    public const float Reach = 1.2f;
    static readonly Collider[] Near = new Collider[16];

    [SerializeField] InputActionReference interact;

    public Interactable Target { get; private set; }

    /// <summary>E is down now (HeroGather keeps gathering while it is).</summary>
    public bool Held => interact != null && interact.action.IsPressed();

    HeroCombat Combat => GetComponent<HeroCombat>();

    void OnEnable()
    {
        if (interact != null) interact.action.Enable();
    }

    void OnDisable()
    {
        if (interact != null) interact.action.Disable();
    }

    void Update()
    {
        Target = UiLock.Held ? null : Nearest();
        if (interact != null && interact.action.WasPressedThisFrame()) TryInteract();
    }

    /// <summary>The closest one (flat distance to its position) that can be used now; null when none or the hero is dead.</summary>
    public Interactable Nearest()
    {
        if (!Combat.Alive) return null;
        var at = transform.position;
        int n = Physics.OverlapSphereNonAlloc(at, Reach, Near, ~0, QueryTriggerInteraction.Collide);
        Interactable best = null;
        float bestDistance = Reach;
        for (int i = 0; i < n; i++)
        {
            var it = Near[i].GetComponentInParent<Interactable>();
            if (it == null || !it.CanInteract) continue;
            var offset = it.transform.position - at;
            float d = new Vector2(offset.x, offset.z).magnitude;
            if (d > bestDistance) continue;
            best = it;
            bestDistance = d;
        }
        return best;
    }

    /// <summary>What a press of E does. False when nothing happened.</summary>
    public bool TryInteract()
    {
        if (!Combat.CanAct) return false;
        var target = Nearest();
        if (target == null) return false;
        target.Interact(Combat);
        return true;
    }
}
