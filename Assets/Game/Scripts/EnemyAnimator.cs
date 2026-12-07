using Game.Rules;
using UnityEngine;

// Shows the clip for the enemy's brain state, turned by its facing and the camera like the hero. The windup and the
// lunge are stretched over their real time (the slime's squash reads as a countdown); loops run on the clock.
// The boar's charge uses the lunge clip; while it is stunned the stars (if it has them) turn over its head.
// The archer's draw is its windup, the shot its lunge; recover shows the release pose for the archer, idle for the rest.
[RequireComponent(typeof(Enemy))]
public class EnemyAnimator : MonoBehaviour
{
    [SerializeField] DirectionalClips clips;
    [SerializeField] string idle = "idle", move = "hop", windup = "windup", lunge = "leap", hurt = "hurt", stun = "hurt", recover = "idle"; // the wolf: run, crouch, bite; the boar: run, paw, charge, stun (only the boar is stunned); the archer: walk, draw, shoot, recover shoot
    [SerializeField] string death;
    [SerializeField] SpriteRenderer stars;
    [SerializeField] Sprite[] starFrames;
    const float StarFps = 8f;

    public string ClipFor(EnemyState state) => state switch
    {
        EnemyState.Chase or EnemyState.Return or EnemyState.Retreat => move,
        EnemyState.Windup or EnemyState.Draw => windup,
        EnemyState.Lunge or EnemyState.Charge or EnemyState.Shoot => lunge,
        EnemyState.Recover => recover,
        EnemyState.Stunned => stun,
        EnemyState.Dead => string.IsNullOrEmpty(death) ? hurt : death,
        EnemyState.Hurt => hurt,
        _ => idle,
    };

    /// <summary>duration > 0 stretches a one-shot over it; otherwise a one-shot runs at its fps and holds the last frame.</summary>
    public static int FrameOf(DirectionalClips.Clip clip, int count, float time, float duration)
    {
        if (clip.loop) return HeroAnimator.FrameIndex(time, clip.fps, count);
        if (duration > 0f) return HeroAnimator.ClipFrame(time, duration, count);
        return Mathf.Min(count - 1, (int)(time * clip.fps));
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam != null) Show(cam.transform.eulerAngles.y);
    }

    /// <summary>Puts the current frame on the body as seen from a camera at this yaw (4 views, Karar #40).</summary>
    public void Show(float cameraYaw)
    {
        var enemy = GetComponent<Enemy>();
        var body = enemy.Body;
        if (clips == null || body == null) return;
        var state = enemy.State;
        if (stars != null)
        {
            stars.enabled = state == EnemyState.Stunned;
            if (stars.enabled && starFrames.Length > 0) stars.sprite = starFrames[HeroAnimator.FrameIndex(Time.time, StarFps, starFrames.Length)];
        }
        var clip = clips.Find(ClipFor(state));
        if (clip == null) return;
        var facing = HeroAnimator.ViewFacing(enemy.Facing, cameraYaw);
        var frames = clips.Get(clip.name, facing);
        if (frames == null || frames.Length == 0) return;
        float duration = state is EnemyState.Windup or EnemyState.Draw ? enemy.Profile.Windup : state == EnemyState.Lunge ? enemy.Profile.LungeTime : 0f;
        body.sprite = frames[FrameOf(clip, frames.Length, clip.loop ? Time.time : enemy.StateTime, duration)];
        body.flipX = facing == Facing.Left;
    }
}
