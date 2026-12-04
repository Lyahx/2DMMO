using Game.Rules;
using UnityEngine;

// The hero's death (Stage 5a; replaces Karar #37's respawn on the spot). At 0 health, once: the gold penalty comes off
// Session and is saved at once as if the hero already stood in town, full (quitting on the death screen keeps it); open
// panels close and the hero is held (UiLock: no potion, swing, skill, panel or Esc menu); the hero lies down greyed on its
// last frame and the HUD greys the screen with "Yenildin" (it reads Lost). DeathScreenSeconds of real time later one travel
// goes to town, where the scene's hero stands full at its start and the arrival saves again. Enemies may swing on; the body
// stays at 0. Everything the old respawn reset (enemies, the boss fight, arrows, the shake) goes with the scene.
[RequireComponent(typeof(HeroCombat))]
public class HeroRespawn : MonoBehaviour
{
    static readonly Color Greyed = new Color(0.6f, 0.6f, 0.65f);

    /// <summary>The gold the death took; null while alive.</summary>
    public int? Lost { get; private set; }

    float deadFor;
    bool travelling;

    void LateUpdate() => Tick(Time.unscaledDeltaTime); // after this frame's enemy hits; real time: a hit-stop does not hold it

    public void Tick(float realDt)
    {
        if (Lost == null)
        {
            if (GetComponent<HeroCombat>().Alive) return;
            Fall();
        }
        deadFor += realDt;
        if (!travelling && deadFor >= Tuning.DeathScreenSeconds)
            travelling = Travel.Go(Session.Kasaba) != null; // a travel already running: try again next frame
    }

    void Fall()
    {
        Lost = Session.LoseDeathGold();
        SaveGame.Save(Session.Kasaba, Stats.MaxHp(Session.Progression, Session.Inventory)); // where the travel ends: quitting now keeps the penalty
        UiLock.Take(this); // open panels: the fatal hit closed them (HeroCombat.TakeHit)
        var animator = GetComponent<HeroAnimator>();
        var body = animator != null ? animator.Body : null;
        if (body == null) return;
        animator.enabled = false; // the frame it died on stays
        body.GetComponent<Billboard>().enabled = false;
        body.transform.rotation *= Quaternion.Euler(0f, 0f, 90f); // on its side, still facing the camera
        body.color = Greyed;
    }
}
