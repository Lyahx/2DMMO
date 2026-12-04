using UnityEngine;

// A townsperson (the shopkeeper, the guard): idles on two frames, E opens the HUD's dialog box with their name and lines
// (the scene builder fills both). Needs a solid collider for HeroInteract (a small box at the feet).
[RequireComponent(typeof(SpriteRenderer))]
public class Npc : Interactable
{
    const float Fps = 2f;
    const float HintHeight = 1.9f; // over the 40 px (1.67 u) sprite

    public string displayName;
    public string[] lines;
    public Sprite[] frames; // *_idle_0..1

    public override Vector3 HintPoint => transform.position + Vector3.up * HintHeight;

    void Update()
    {
        if (frames != null && frames.Length > 0) GetComponent<SpriteRenderer>().sprite = frames[HeroAnimator.FrameIndex(Time.time, Fps, frames.Length)];
    }

    public override void Interact(HeroCombat hero)
    {
        var box = FindAnyObjectByType<DialogBox>();
        if (box != null) box.Open(displayName, lines);
    }
}
