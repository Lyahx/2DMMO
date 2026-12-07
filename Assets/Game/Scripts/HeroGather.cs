using Game.Rules;
using UnityEngine;

// Holding E on a GatherNode: the HUD's bar fills over Gathering.Duration, the hero swings at it every BeatSeconds (a spark on
// ore, the pickup sparkle on herbs). Letting go, stepping MoveLimit away, an attack, a roll, a panel, a hit (HeroCombat.TakeHit) or death cancels it with
// nothing given. When it fills: the yield goes into the bag (what does not fit is lost), the skill may rise, the node is
// used up (a bag that filled during the hold takes nothing, so the node and skill stay as they were), and the HUD says what came in. No save: like loot picked off the floor, the next save writes it.
[RequireComponent(typeof(HeroCombat))]
public class HeroGather : MonoBehaviour
{
    const float BeatSeconds = 0.5f, MoveLimit = 0.2f, SparkHeight = 0.4f;

    /// <summary>Rolls the yield. Tests swap in fixed dice.</summary>
    public static System.Random Dice = new System.Random();

    public GatherNode Node { get; private set; }
    public float Progress01 { get; private set; }

    Vector3 start;
    float elapsed, duration, nextBeat;

    HeroCombat Combat => GetComponent<HeroCombat>();

    void Update()
    {
        var interact = GetComponent<HeroInteract>();
        Tick(Time.deltaTime, interact != null && interact.Held);
    }

    public void Begin(GatherNode node)
    {
        if (Session.Inventory.Room(node.yield) == 0)
        {
            var hud = FindAnyObjectByType<Hud>();
            if (hud != null) hud.Warn("Envanter dolu");
            return;
        }
        Node = node;
        start = transform.position;
        elapsed = nextBeat = 0f;
        duration = Gathering.Duration(Session.GatherSkill);
        Beat();
    }

    public void Tick(float dt, bool held)
    {
        if (Node == null) return;
        var moved = transform.position - start;
        moved.y = 0f;
        if (!held || !Combat.CanAct || moved.magnitude > MoveLimit || !Node.Ready)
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
        Node = null;
        Progress01 = 0f;
    }

    void Beat()
    {
        nextBeat += BeatSeconds;
        var animator = GetComponent<HeroAnimator>();
        if (animator != null) animator.PlayClip("swing", BeatSeconds);
        bool ore = Node.Def.Kind == GatherKind.Ore;
        SfxPlayer.Play(ore ? SfxId.GatherOre : SfxId.GatherHerb);
        if (!TryGetComponent(out HitFx fx) || fx.Sprites == null) return;
        var at = Node.transform.position + Vector3.up * SparkHeight;
        if (ore) fx.Spark(at);
        else fx.Pickup(at); // a herb: the pickup's small sparkle, no new art
    }

    void Finish()
    {
        var node = Node;
        Cancel();
        int skill = Session.GatherSkill;
        int got = Mathf.Min(Gathering.Yield(skill, Dice), Session.Inventory.Room(node.yield));
        var hud = FindAnyObjectByType<Hud>();
        if (got == 0) // the bag filled up during the hold: nothing is paid, so the node and the skill stay as they were
        {
            if (hud != null) hud.Warn("Envanter dolu");
            return;
        }
        Session.Inventory.TryAdd(node.yield, got);
        int gain = Gathering.Gain(node.Def, skill);
        Session.GatherSkill += gain;
        Gathering.Deplete(node.spotId, GatherNode.Clock());
        if (hud != null) hud.Reward($"{Items.Get(node.yield).Name} ×{got}" + (gain > 0 ? $"  +{gain} Toplama" : ""));
        SfxPlayer.Play(SfxId.ItemPickup);
    }
}
