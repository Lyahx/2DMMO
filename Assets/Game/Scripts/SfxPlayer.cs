using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

// Plays the game's made-in-code sounds. Like HitStop, callers use the static Play and the one owner sits in the scene;
// with no owner (EditMode tests, a scene without one) Play does nothing. Each clip is rendered once, on first use.
// One 2D AudioSource plays them all with PlayOneShot; it runs on real time, so hit-stop never cuts a sound.
[RequireComponent(typeof(AudioSource))]
public class SfxPlayer : MonoBehaviour
{
    const int SampleRate = 44100;

    /// <summary>The sounds' level, 0..1: the settings' "Efekt" (SettingsPanel).</summary>
    public static float Volume = Tuning.SfxVolume / 100f;

    static SfxPlayer current;
    readonly Dictionary<(SfxId, float), AudioClip> clips = new Dictionary<(SfxId, float), AudioClip>();
    AudioSource source;

#if UNITY_EDITOR
    /// <summary>Every sound asked for while an owner was there (Editor only: lets a Play check see what played).</summary>
    public static readonly List<SfxId> Played = new List<SfxId>();
#endif

    /// <summary>pitch scales the voice's frequency (the combo's three swings); each pitch is its own cached clip.</summary>
    public static void Play(SfxId id, float pitch = 1f)
    {
        if (current == null) return;
#if UNITY_EDITOR
        Played.Add(id);
#endif
        current.source.PlayOneShot(current.Clip(id, pitch), Volume);
    }

    void OnEnable()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        current = this;
#if UNITY_EDITOR
        Played.Clear(); // domain reload is off: a new Play must not see the last one's sounds
#endif
    }

    void OnDisable()
    {
        if (current == this) current = null;
    }

    void OnDestroy()
    {
        foreach (var clip in clips.Values) Destroy(clip);
    }

    AudioClip Clip(SfxId id, float pitch)
    {
        if (clips.TryGetValue((id, pitch), out var clip)) return clip;
        var p = Sfx.Of(id);
        p.Frequency *= pitch;
        var samples = Sfx.Render(p, SampleRate);
        clip = AudioClip.Create(id.ToString(), samples.Length, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clips[(id, pitch)] = clip;
    }
}
