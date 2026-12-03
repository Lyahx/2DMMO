using UnityEngine;

// A small shake of the camera that fades out (the boss's roar and ring slam, a boar hitting a wall, the power strike).
// CameraRig owns one and adds Offset to the camera's local position, on top of the follow and the boss framing; the rig
// root and the yaw (0) are untouched. Like HitStop, callers use the static Request. Overlapping requests: the stronger
// one wins (a new one replaces what is left of the current one only if it is at least as strong).
// Real time (the rig ticks it with Time.unscaledDeltaTime): every shake comes with a blow that also freezes the game, and
// on scaled time the camera would hang on one off-centre offset for the whole hit-stop instead of shaking through it.
public class CameraShake
{
    const float RateX = 90f, RateY = 70f; // rad/s (~14 and ~11 Hz): two unrelated rates jitter instead of drawing a circle

    float strength, seconds, left, time;

    /// <summary>The largest swing right now (units per axis); 0 when still.</summary>
    public float Amplitude => left > 0f ? strength * left / seconds : 0f;
    /// <summary>Across the screen plane only (z 0): the camera keeps its distance.</summary>
    public Vector3 Offset { get; private set; }

    public static void Request(float strength, float seconds)
    {
        var rig = Object.FindAnyObjectByType<CameraRig>();
        if (rig != null) rig.Shake.Add(strength, seconds);
    }

    public void Add(float strength, float seconds)
    {
        if (seconds <= 0f || strength < Amplitude) return;
        this.strength = strength;
        this.seconds = left = seconds;
    }

    public void Tick(float realDt)
    {
        left = Mathf.Max(0f, left - realDt);
        time += realDt;
        Offset = Amplitude * new Vector3(Mathf.Sin(time * RateX), Mathf.Sin(time * RateY + 1f), 0f);
    }

    /// <summary>Still at once (the hero's respawn).</summary>
    public void Stop()
    {
        left = 0f;
        Offset = Vector3.zero;
    }
}
