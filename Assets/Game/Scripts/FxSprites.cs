using UnityEngine;

// Combat effect sprites, all pivoted at their centre (see PixelArtImporter). Built by CombatAssetsBuilder.
public class FxSprites : ScriptableObject
{
    public Sprite[] slash;   // 3 sword trails, 80x80, hero at the centre, facing +X
    public Sprite spin;      // 80x80
    public Sprite[] charge;  // 2 frames
    public Sprite shock;
    public Sprite[] spark;   // 4 frames
    public Sprite[] stun;    // 3 frames, the ring of stars over a stunned head turning
    public Sprite[] digits;  // 0..9, 7x9 cells of fx_digits
    public Sprite[] markLine, markFill; // the boss's ground marks by BossPattern: cone, ring, circle (rain); 96x96
    public Sprite[] rain;     // what falls on the rain marks: leaf, leaf, fruit
    public Sprite[] teleport; // 4 frames, 32x64: the travel's light column on arrival
    public Sprite[] heal;     // 4 frames, 32x32: green crosses rising from a potion
    public Sprite[] levelup;  // 5 frames, 32x64: the level-up's gold column and ground ring
    // Drops (Pickup). Not fx_, so pivoted at their feet.
    public Sprite[] pickup;   // 3 frames, 16x16: the sparkle as a drop is picked up (fx_, centred)
    public Sprite[] coin, pile; // 4 frames each, 16x16: gold glinting, one coin (1-9) or a pile
    public Sprite[] items;    // by ItemId: the same 16x16 icons the UI shows
    public Sprite shadow;     // the contact shadow blob under a drop
}
