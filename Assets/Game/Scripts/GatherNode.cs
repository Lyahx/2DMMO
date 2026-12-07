using System;
using Game.Rules;
using UnityEngine;

// An ore or herb node (GatherSceneBuilder puts twelve on each floor). E starts HeroGather's hold; a used node shows its empty
// sprite and takes no press (no hint) until Gathering says it is back. A rare node the skill has not reached is grey: E only
// warns with the level it needs. Ready state lives in Gathering (by spotId), so it survives a scene reload.
[RequireComponent(typeof(SpriteRenderer))]
public class GatherNode : Interactable
{
    static readonly Color LockedTint = new(0.5f, 0.5f, 0.5f);

    /// <summary>The respawn clock (Time.time). Tests set their own.</summary>
    public static Func<float> Clock = () => Time.time;

    public string spotId;
    public ItemId yield;
    public Sprite full, empty;

    public GatherNodeDef Def => Gathering.Node(yield);
    public bool Ready => Gathering.IsReady(spotId, Clock());
    public bool Unlocked => Gathering.Unlocked(Def, Session.GatherSkill);

    public override bool CanInteract => Ready;

    void Update()
    {
        var body = GetComponent<SpriteRenderer>();
        body.sprite = Ready ? full : empty;
        body.color = Unlocked ? Color.white : LockedTint;
    }

    public override void Interact(HeroCombat hero)
    {
        if (!Unlocked)
        {
            var hud = FindAnyObjectByType<Hud>();
            if (hud != null) hud.Warn($"Toplama {Def.Level} gerekli");
            return;
        }
        if (hero.TryGetComponent(out HeroGather gather)) gather.Begin(this);
    }
}
