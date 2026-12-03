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
}
