using Game.Rules;
using UnityEngine;

// A crafting station (KasabaSceneBuilder places the anvil and the cutting bench): E opens the CraftPanel at it, for a hero with
// its profession only; anyone else is told where to learn.
public class CraftStation : Interactable
{
    public Profession profession;

    public override void Interact(HeroCombat hero)
    {
        if (!Session.Crafts.Has(profession))
        {
            var hud = FindAnyObjectByType<Hud>();
            if (hud != null) hud.Warn(profession == Profession.Tailoring ? "Önce Terzi Sırma'dan Terziliği öğren" : "Önce Demirci Tunç'tan Demirciliği öğren");
            return;
        }
        var panel = FindAnyObjectByType<CraftPanel>();
        if (panel != null) panel.OpenStation(this);
    }
}
