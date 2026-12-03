// Anything a swing, skill or enemy attack can hit. Found through the collider on the Hero or Enemy layer.
// TakeHit returns the damage actually applied (0: dodged, invulnerable or dead), which is what the hit effects show.
public interface IHittable
{
    int TakeHit(HitInfo hit);
    bool Alive { get; }
}
