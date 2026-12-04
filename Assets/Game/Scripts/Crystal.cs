using UnityEngine;

// The travel crystal (town square, Kat1's start): shimmers through its frames, E opens the HUD's travel menu with this
// scene greyed as "here". Needs a collider for HeroInteract (its solid base).
[RequireComponent(typeof(SpriteRenderer))]
public class Crystal : Interactable
{
    const float Fps = 6f;
    const float HintHeight = 2.2f; // over the 48 px (2 u) crystal

    public Sprite[] frames; // spr_crystal_0..3

    public override Vector3 HintPoint => transform.position + Vector3.up * HintHeight;

    void Update()
    {
        if (frames != null && frames.Length > 0) GetComponent<SpriteRenderer>().sprite = frames[HeroAnimator.FrameIndex(Time.time, Fps, frames.Length)];
    }

    public override void Interact(HeroCombat hero)
    {
        var menu = FindAnyObjectByType<TravelMenu>();
        if (menu != null) menu.Open(gameObject.scene.name);
    }
}
