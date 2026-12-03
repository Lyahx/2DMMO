using UnityEngine;
using UnityEngine.SceneManagement;

// The one owner of Time.timeScale: a landed blow freezes the game for a few hundredths of a real second. Overlapping
// requests keep the longest. Disabling this or unloading a scene always puts the scale back to 1, so a freeze can
// never outlive its owner (review focus 1).
public class HitStop : MonoBehaviour
{
    float remaining;

    public float Remaining => remaining;

    // The owner lives in the current scene (not DontDestroyOnLoad): it goes away with the scene, and OnDisable resets the scale.
    public static void Request(float seconds)
    {
        var owner = FindAnyObjectByType<HitStop>();
        if (owner == null) owner = new GameObject("HitStop").AddComponent<HitStop>();
        owner.Add(seconds);
    }

    public void Add(float seconds)
    {
        if (seconds <= 0f) return;
        remaining = Mathf.Max(remaining, seconds);
        Time.timeScale = 0f;
    }

    // Real time, because the scaled clock is stopped.
    public void Tick(float realDt)
    {
        if (remaining <= 0f) return;
        remaining -= realDt;
        if (remaining <= 0f) Release();
    }

    public void Release()
    {
        remaining = 0f;
        Time.timeScale = 1f;
    }

    void Update() => Tick(Time.unscaledDeltaTime);
    void OnEnable() => SceneManager.sceneUnloaded += OnSceneUnloaded;

    void OnDisable()
    {
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        Release();
    }

    void OnSceneUnloaded(Scene _) => Release();
}
