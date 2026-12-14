using System.Linq;
using Game.Rules;
using UnityEngine;

/// <summary>Talker: says its lines. Shopkeeper: its lines, then "Dükkân" opens the ShopPanel. QuestGiver: Yaşar's quest talk (QuestText).
/// Trainer (the smith Tunç, the tailor Sırma; `profession` says which): its lines, then "Demirciliği öğren" / "Terziliği öğren" (no profession yet) or "Tarifler" (the CraftPanel's trainer mode).</summary>
public enum NpcRole { Talker, Shopkeeper, QuestGiver, Trainer }

// A townsperson (the shopkeeper, the guard): idles on two frames, E opens the HUD's dialog box with their name and lines
// (the scene builder fills both, a quest giver's come from QuestText). Needs a solid collider for HeroInteract (a small box at the feet).
[RequireComponent(typeof(SpriteRenderer))]
public class Npc : Interactable
{
    const float Fps = 2f;
    const float HintHeight = 1.65f; // over the ~61 px (1.27 u) visible NPC from the phase 3 art
    static readonly string[] ShopChoices = { "Dükkân", QuestText.Bye };
    static readonly string RespecChoice = $"Puanları sıfırla · {Tuning.RespecPrice} altın";

    public NpcRole role;
    public Profession profession; // a Trainer's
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
                if (Session.Progression.Build.HasSpend)
                    choices = choices.Take(choices.Length - 1).Append(RespecChoice).Append(QuestText.Bye).ToArray();
                box.Open(displayName, says, choices, i =>
                {
                    if (choices[i] == QuestText.Take) quests.Accept();
                    else if (choices[i] == QuestText.HandIn) HandIn(quests, hero);
                    else if (choices[i] == RespecChoice) ConfirmRespec(box, hero);
                });
                break;
            case NpcRole.Trainer:
                bool taught = Session.Crafts.Has(profession), tailor = profession == Profession.Tailoring;
                var options = new[] { taught ? "Tarifler" : tailor ? "Terziliği öğren" : "Demirciliği öğren", QuestText.Bye };
                box.Open(displayName, lines, options, i =>
                {
                    if (i != 0) return;
                    if (taught)
                    {
                        var panel = FindAnyObjectByType<CraftPanel>();
                        if (panel != null) panel.OpenTrainer(profession);
                        return;
                    }
                    bool learned = Trainer.Learn(profession) == LearnResult.Ok;
                    if (learned) SaveGame.Save();
                    box.Open(displayName, new[] { learned
                        ? tailor ? "Artık terzisin. Tezgah hemen yanımda; K ile mesleklerine bakabilirsin."
                                 : "Artık demircisin. Örs hemen yanımda; K ile mesleklerine bakabilirsin."
                        : "Önce bir mesleği bırakman gerek." });
                });
                break;
            default:
                box.Open(displayName, lines);
                break;
        }
    }

    void ConfirmRespec(DialogBox box, HeroCombat hero)
    {
        box.Open(displayName, new[] { $"{Tuning.RespecPrice} altın karşılığında stat ve beceri puanlarını geri alırsın. Ustalığın kalır." },
            new[] { "Vazgeç", "Sıfırla" }, index =>
        {
            if (index != 1) return;
            string result;
            switch (Training.Respec())
            {
                case RespecResult.Ok:
                    hero.RefreshStats();
                    SaveGame.Save();
                    result = "Puanların geri verildi.";
                    break;
                case RespecResult.WeaponEquipped:
                    result = "Önce stat şartı olan kılıcını çıkar.";
                    break;
                case RespecResult.NotEnoughGold:
                    result = "Altının yetmiyor.";
                    break;
                default:
                    result = "Geri alınacak puanın yok.";
                    break;
            }
            box.Open(displayName, new[] { result });
        });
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
