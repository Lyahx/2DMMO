using Game.Rules;
using UnityEngine;

// "Üret" (CraftPanel.Make): the hero works at the station for Tuning.CraftSeconds (an ingot batch: SmeltSecondsEach per ingot) with
// the HUD's bar over it, a swing and every BeatSeconds a beat: AnvilHit and a spark at the anvil, Stitch (no spark) at the cutting bench. Stepping MoveLimit away, an attack,
// a roll, a panel, a hit (HeroCombat.TakeHit) or death cancels it with nothing spent. At the end Crafting.Craft decides (it checks
// again, so a bag that filled meanwhile spends nothing), the HUD says what came of it, and a made or failed craft saves.
[RequireComponent(typeof(HeroCombat))]
public class HeroCraft : MonoBehaviour
{
    const float BeatSeconds = 0.5f, MoveLimit = 0.2f, SparkHeight = 0.4f;

    /// <summary>Rolls failure, rarity, the item and the skill gain. Tests swap in fixed dice.</summary>
    public static System.Random Dice = new System.Random();

    public CraftStation Station { get; private set; }
    public float Progress01 { get; private set; }

    RecipeId recipe;
    int count;
    ItemId? guide;
    Vector3 start;
    float elapsed, duration, nextBeat;

    HeroCombat Combat => GetComponent<HeroCombat>();

    void Update() => Tick(Time.deltaTime);

    public void Begin(CraftStation station, RecipeId recipe, int count, ItemId? guide)
    {
        Station = station;
        this.recipe = recipe;
        this.count = count;
        this.guide = guide;
        start = transform.position;
        elapsed = nextBeat = Progress01 = 0f;
        duration = Recipes.Get(recipe).IsSmelt ? count * Tuning.SmeltSecondsEach : Tuning.CraftSeconds;
        Beat();
    }

    public void Tick(float dt)
    {
        if (Station == null) return;
        var moved = transform.position - start;
        moved.y = 0f;
        // UiLock.Taken rather than CanAct: the panel whose "Üret" started the work let go this very frame
        if (Combat.State != HeroCombat.CombatState.Free || UiLock.Taken || moved.magnitude > MoveLimit)
        {
            Cancel();
            return;
        }
        elapsed += dt;
        Progress01 = Mathf.Clamp01(elapsed / duration);
        if (elapsed >= duration) Finish();
        else if (elapsed >= nextBeat) Beat();
    }

    public void Cancel()
    {
        Station = null;
        Progress01 = 0f;
    }

    void Beat()
    {
        nextBeat += BeatSeconds;
        var animator = GetComponent<HeroAnimator>();
        if (animator != null) animator.PlayClip("swing", BeatSeconds);
        if (Station.profession == Profession.Tailoring)
        {
            SfxPlayer.Play(SfxId.Stitch); // scissors and thread: no sparks
            return;
        }
        SfxPlayer.Play(SfxId.AnvilHit);
        if (TryGetComponent(out HitFx fx) && fx.Sprites != null) fx.Spark(Station.transform.position + Vector3.up * SparkHeight);
    }

    void Finish()
    {
        Cancel();
        var outcome = Crafting.Craft(recipe, count, guide, Dice);
        var hud = FindAnyObjectByType<Hud>();
        switch (outcome.Result)
        {
            case CraftResult.Ok:
                if (hud != null) hud.Reward(Done(outcome));
                SfxPlayer.Play(SfxId.ItemPickup);
                break;
            case CraftResult.Failed:
                if (hud != null) hud.Warn("Üretim başarısız — malzemeler gitti");
                SfxPlayer.Play(SfxId.PotionDeny);
                break;
            default: // refused: nothing changed, nothing to save
                if (hud != null && CraftPanel.Reason(outcome.Result) is string text) hud.Warn(text);
                return;
        }
        SaveGame.Save();
    }

    // "Bakır katana (Nadir) +1 Demircilik", "Bakır külçesi ×3 +3 Demircilik"; no gain, no "+0".
    string Done(CraftOutcome outcome)
    {
        var def = Recipes.Get(recipe);
        var made = outcome.Made.Value;
        string what = Items.Get(made.Id).Name + (def.IsSmelt ? $" ×{outcome.Count}" : $" ({Crafting.RarityName(made.Rarity)})");
        return outcome.Gain > 0 ? $"{what} +{outcome.Gain} {Trainer.Name(def.Profession)}" : what;
    }
}
