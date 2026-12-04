using Game.Rules;
using UnityEngine;

// Opens once with E: the open sprite, a spark and a thud, and Loot.Chest (30 gold, the steel sword) hops out; then it takes
// no more presses (the hint goes), and saves. Opened lasts the run (Session): Kat1 loads it open again, quietly and empty.
[RequireComponent(typeof(SpriteRenderer))]
public class Chest : Interactable
{
    const float SparkHeight = 0.6f; // over the lid

    [SerializeField] Sprite open;

    public bool Opened { get; private set; }

    public override bool CanInteract => !Opened;

    void Start()
    {
        if (Session.ChestOpened) Show();
    }

    public override void Interact(HeroCombat hero)
    {
        if (Opened) return;
        Show();
        Session.ChestOpened = true;
        SfxPlayer.Play(SfxId.ChestOpen);
        Pickup.Reward(Loot.Chest, transform.position, hero);
        var fx = hero.GetComponent<HitFx>();
        if (fx != null) fx.Spark(transform.position + Vector3.up * SparkHeight);
        SaveGame.Save();
    }

    void Show()
    {
        Opened = true;
        GetComponent<SpriteRenderer>().sprite = open;
    }
}
