using UnityEngine;

// One landed blow. knockback and launch are in units (how far and how high the target flies).
public struct HitInfo
{
    public int damage;
    public Vector3 from;
    public float knockback;
    public float launch;
    public float stunSeconds;
}
