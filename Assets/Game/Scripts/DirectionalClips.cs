using System;
using UnityEngine;

// Named animation clips, one frame strip per view (down, up, side, and for the hero diagDown, diagUp). Side and
// diagonal frames face right; the left views reuse them with flipX, like DirectionalSpriteSet. Enemies use the
// 4-way ViewFacing and leave the diagonals empty. A one-view creature (the slime) points all three at the same frames.
[CreateAssetMenu(menuName = "HD2D/Directional Clips")]
public class DirectionalClips : ScriptableObject
{
    [Serializable]
    public class Clip
    {
        public string name;
        public Sprite[] down, up, side;
        public Sprite[] diagDown, diagUp;
        public float fps = 10f;
        public bool loop;
    }

    public Clip[] clips;

    public Clip Find(string name)
    {
        foreach (var clip in clips) if (clip.name == name) return clip;
        return null;
    }

    public Sprite[] Get(string name, Facing f)
    {
        var clip = Find(name);
        if (clip == null) return null;
        switch (f)
        {
            case Facing.Down: return clip.down;
            case Facing.Up: return clip.up;
            case Facing.DownRight:
            case Facing.DownLeft: return clip.diagDown;
            case Facing.UpRight:
            case Facing.UpLeft: return clip.diagUp;
            default: return clip.side;
        }
    }
}
