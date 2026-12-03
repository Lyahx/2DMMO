using UnityEngine;

public enum Facing { Down, Up, Left, Right, DownRight, DownLeft, UpRight, UpLeft }
public enum MoveAnim { Idle, Walk, Run }

// One sprite strip per view and animation. Side and diagonal frames face right; the left views reuse them with flipX.
[CreateAssetMenu(menuName = "HD2D/Directional Sprite Set")]
public class DirectionalSpriteSet : ScriptableObject
{
    public Sprite[] downIdle, downWalk, downRun;
    public Sprite[] upIdle, upWalk, upRun;
    public Sprite[] sideIdle, sideWalk, sideRun;
    public Sprite[] diagDownIdle, diagDownWalk, diagDownRun; // 3/4 front, facing screen down-right
    public Sprite[] diagUpIdle, diagUpWalk, diagUpRun;       // 3/4 back, facing screen up-right

    public Sprite[] Get(Facing f, MoveAnim a)
    {
        switch (f)
        {
            case Facing.Down: return a == MoveAnim.Idle ? downIdle : a == MoveAnim.Walk ? downWalk : downRun;
            case Facing.Up: return a == MoveAnim.Idle ? upIdle : a == MoveAnim.Walk ? upWalk : upRun;
            case Facing.DownRight:
            case Facing.DownLeft: return a == MoveAnim.Idle ? diagDownIdle : a == MoveAnim.Walk ? diagDownWalk : diagDownRun;
            case Facing.UpRight:
            case Facing.UpLeft: return a == MoveAnim.Idle ? diagUpIdle : a == MoveAnim.Walk ? diagUpWalk : diagUpRun;
            default: return a == MoveAnim.Idle ? sideIdle : a == MoveAnim.Walk ? sideWalk : sideRun;
        }
    }
}
