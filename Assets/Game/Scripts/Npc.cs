using Game.Rules;
using UnityEngine;

/// <summary>Talker: says its lines. Shopkeeper: its lines, then "Dükkân" opens the ShopPanel. QuestGiver: Yaşar's quest talk (QuestText).</summary>
public enum NpcRole { Talker, Shopkeeper, QuestGiver }

// A townsperson (the shopkeeper, the guard): idles on two frames, E opens the HUD's dialog box with their name and lines
// (the scene builder fills both, a quest giver's come from QuestText). Needs a solid collider for HeroInteract (a small box at the feet).
[RequireComponent(typeof(SpriteRenderer))]
public class Npc : Interactable
{
    const float Fps = 2f;
    const float HintHeight = 1.9f; // over the 40 px (1.67 u) sprite
    static readonly string[] ShopChoices = { "Dükkân", QuestText.Bye };

    public NpcRole role;
    public string displayName;
    public string[] lines;
    public Sprite[] frames; // *_idle_0..1
    public float phase;     // seconds added to the clock, so two NPCs side by side do not blink together

    public Sprite FrameAt(float time) => frames[HeroAnimator.FrameIndex(time + phase, Fps, frames.Length)];

    public override Vector3 HintPoint => transform.position + Vector3.up * HintHeight;

    void Update()
    {
        if (frames != null && frames.Length > 0) GetComponent<SpriteRenderer>().sprite = FrameAt(Time.time);
    }

    public override void Interact(HeroCombat hero)
    {
        var box = FindAnyObjectByType<DialogBox>();
        if (box == null) return;
        switch (role)
        {
            case NpcRole.Shopkeeper:
                box.Open(displayName, lines, ShopChoices, i =>
                {
                    var shop = FindAnyObjectByType<ShopPanel>();
                    if (i == 0 && shop != null) shop.Open();
                });
                break;
            case NpcRole.QuestGiver:
                var quests = Session.Quests;
                var (says, choices) = QuestText.Talk(quests);
                box.Open(displayName, says, choices, i => { if (choices[i] == QuestText.Take) quests.Accept(); else if (choices[i] == QuestText.HandIn) HandIn(quests, hero); });
                break;
            default:
                box.Open(displayName, lines);
                break;
        }
    }

    // The reward once (Quests.TurnIn refuses a second time): the level-up show if it climbed, "+N XP  +N altın" over the hero, a jingle, a save.
    static void HandIn(Quests quests, HeroCombat hero)
    {
        if (quests.Current is not QuestId q) return;
        var reward = Quests.Reward(q);
        if (!quests.TurnIn(out int levels)) return;
        if (levels > 0) hero.LevelUp();
        var hud = FindAnyObjectByType<Hud>();
        if (hud != null) hud.Reward($"+{reward.Xp} XP  +{reward.Gold} altın");
        SfxPlayer.Play(SfxId.QuestDone);
        SaveGame.Save();
    }
}
