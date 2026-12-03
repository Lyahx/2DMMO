using UnityEngine;

// Something the hero uses with E from within HeroInteract.Reach: the chest now, NPCs later (Aşama 4).
// It needs a collider (a trigger is enough) for HeroInteract to find it.
public abstract class Interactable : MonoBehaviour
{
    const float HintHeight = 1f; // the HUD's E hint, just over a chest-sized sprite (0.83 u)

    /// <summary>False hides the hint and drops the press (an opened chest).</summary>
    public virtual bool CanInteract => true;

    /// <summary>World point the HUD's E hint sits on.</summary>
    public virtual Vector3 HintPoint => transform.position + Vector3.up * HintHeight;

    public abstract void Interact(HeroCombat hero);
}
