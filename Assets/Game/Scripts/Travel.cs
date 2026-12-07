using Game.Rules;
using UnityEngine;
using UnityEngine.SceneManagement;

// The crystal's jump to another place. The hero is held (UiLock) throughout; the screen goes black over TravelFade of real
// time (the HUD's fade shows Black), the scene loads once, and when it is in the new one fades in with the teleport light
// and sound on the new hero, then lets go. One at a time: a pick while one runs is dropped, so there is never a second load.
// It lifts a running hit-stop (timeScale 1) and stops the shake as it starts; the old scene's sounds end with its SfxPlayer.
// Lives across the load (DontDestroyOnLoad) and removes itself.
public class Travel : MonoBehaviour
{
    /// <summary>The longest real step a frame counts: the first frame after a load carries the whole load time, and a fade (or
    /// the HUD's timers) must still play.</summary>
    public const float MaxStep = 1f / 30f;

    static Travel current;

    /// <summary>0 clear .. 1 black.</summary>
    public static float Black { get; private set; }
    public static bool Busy => current != null;

    public string Destination { get; private set; }
    public bool Arrived { get; private set; }
    /// <summary>What loads the scene (tests swap it).</summary>
    public System.Action<string> load = SceneManager.LoadScene;
    bool loading;
    string arrivalMessage;

    // Domain reload is off, so statics outlive a Play run: every run starts here, in the town state the spec asks for.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void NewRun()
    {
        Session.Reset();
        Session.ShowTitle = true; // a run that starts in town opens on the title (TitleScreen)
        UiLock.Clear();
        current = null;
        Black = 0f;
        SceneManager.sceneLoaded -= Loaded; // once, however many runs
        SceneManager.sceneLoaded += Loaded;
    }

    /// <summary>Starts a travel to the scene; null (and nothing happens) while one runs.</summary>
    public static Travel Go(string scene, string message = null)
    {
        if (Busy) return null;
        Session.ShowTitle = false; // past the title: Continue and Yeni oyun travel, and a run started in Kat1 never sees it
        current = new GameObject("Travel").AddComponent<Travel>();
        current.Destination = scene;
        current.arrivalMessage = message;
        if (Application.isPlaying) DontDestroyOnLoad(current.gameObject);
        UiLock.Take(current);
        var stop = FindAnyObjectByType<HitStop>();
        if (stop != null) stop.Release();
        var rig = FindAnyObjectByType<CameraRig>();
        if (rig != null) rig.Shake.Stop();
        return current;
    }

    static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (current != null && current.loading) current.Arrive();
    }

    /// <summary>The new scene is in: light and sound on its hero, a save, and the fade-in starts.</summary>
    public void Arrive()
    {
        if (Arrived) return;
        Arrived = true;
        SfxPlayer.Play(SfxId.Teleport);
        var hero = FindAnyObjectByType<HeroCombat>();
        var fx = hero != null ? hero.GetComponent<HitFx>() : null;
        if (fx != null) fx.Teleport(hero.transform.position);
        SaveGame.Save(); // the new scene's hero is set up (Awake ran before sceneLoaded)
    }

    void Update() => Tick(Time.unscaledDeltaTime);

    public void Tick(float realDt)
    {
        float step = Mathf.Min(realDt, MaxStep) / Tuning.TravelFade;
        if (!Arrived)
        {
            Black = Mathf.MoveTowards(Black, 1f, step);
            if (Black < 1f || loading) return;
            loading = true;
            load(Destination);
            return;
        }
        Black = Mathf.MoveTowards(Black, 0f, step);
        if (Black > 0f) return;
        if (arrivalMessage != null && FindAnyObjectByType<Hud>() is Hud hud) hud.Warn(arrivalMessage);
        UiLock.Release(this);
        current = null;
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
    }
}
