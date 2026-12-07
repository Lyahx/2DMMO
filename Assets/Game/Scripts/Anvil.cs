using Game.Rules;
using UnityEngine;

// The town's anvil (KasabaSceneBuilder places it): E opens the CraftPanel at it, for a smith only; anyone else is told where to learn.
public class Anvil : Interactable
{
    public override void Interact(HeroCombat hero)
    {
        if (!Session.Crafts.Has(Profession.Smithing))
        {
            var hud = FindAnyObjectByType<Hud>();
            if (hud != null) hud.Warn("Önce Demirci Tunç'tan Demirciliği öğren");
            return;
        }
        var panel = FindAnyObjectByType<CraftPanel>();
        if (panel != null) panel.OpenAnvil(this);
    }
}
