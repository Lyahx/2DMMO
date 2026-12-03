using Game.Rules;
using UnityEngine;

// Shows the tree guardian's frame for its brain state; it is drawn from the front only. While a mark fills, the pattern's
// windup frames run over the telegraph; the blow's frame (the clip's last) shows from the strike for StrikeHold. A landed
// hit shows the hurt frame while it waits between patterns. Death plays once and holds its last frame.
[RequireComponent(typeof(Boss))]
public class BossAnimator : MonoBehaviour
{
    const float StrikeHold = 0.3f;
    static readonly string[] PatternClips = { "root", "slam", "rain" }; // by BossPattern

    [SerializeField] DirectionalClips clips;

    void LateUpdate() => Show();

    public void Show()
    {
        var boss = GetComponent<Boss>();
        if (clips == null || boss.Body == null) return;
        var state = boss.State;
        float t = boss.StateTime;
        bool blow = state == BossState.Strike || (state == BossState.Cooldown && t < StrikeHold);
        string name = state switch
        {
            BossState.Telegraph => PatternClips[(int)boss.Pattern],
            BossState.Roar => "roar",
            BossState.Dead => "death",
            _ when blow => PatternClips[(int)boss.Pattern],
            BossState.Cooldown when boss.Hurt => "hurt",
            _ => "idle",
        };
        var clip = clips.Find(name);
        var frames = clip?.down;
        if (frames == null || frames.Length == 0) return;
        int i = state == BossState.Telegraph ? HeroAnimator.ClipFrame(t, Tuning.BossTelegraph, Mathf.Max(1, frames.Length - 1)) // the windup, not the blow
            : blow ? frames.Length - 1
            : EnemyAnimator.FrameOf(clip, frames.Length, clip.loop ? Time.time : t, 0f);
        boss.Body.sprite = frames[i];
    }
}
