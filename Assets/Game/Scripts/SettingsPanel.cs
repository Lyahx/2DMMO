using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// The volume settings on the HUD (the Esc menu's "Ayarlar"; the title screen opens it too): Genel, Efekt and Müzik sliders,
// 0..100, kept in PlayerPrefs apart from the slots and applied as the game starts (Load). Genel is AudioListener.volume, Efekt
// SfxPlayer.Volume, Müzik is only kept (nothing plays music yet). The mouse drags a slider, or W/S (stick) picks one and A/D
// moves it a Step. It reads the sliders every frame it is open (a drag and a key both land there), no events. Its opener
// holds the hero and sends Esc to Back; the Geri button (a mouse click) is Back too, which returns to the opener's menu.
public class SettingsPanel : MonoBehaviour
{
    public const string MasterKey = "vol.master", SfxKey = "vol.sfx", MusicKey = "vol.music";
    static readonly string[] Keys = { MasterKey, SfxKey, MusicKey }; // the sliders' order
    const int Step = 10;

    [SerializeField] InputActionReference move;

    VisualElement panel;
    SliderInt[] sliders;
    int highlighted;
    Vector2Int lastSteer;
    System.Action back;

    public bool IsOpen { get; private set; }

    /// <summary>As the game starts: the kept volumes take effect.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Load()
    {
        foreach (var key in Keys) Apply(key, Get(key));
    }

    /// <summary>The kept volume, 0..100 (a hand-edited value clamped), or its default.</summary>
    public static int Get(string key) =>
        Mathf.Clamp(PlayerPrefs.GetInt(key, key == MasterKey ? Tuning.MasterVolume : key == SfxKey ? Tuning.SfxVolume : Tuning.MusicVolume), 0, 100);

    static void Set(string key, int value)
    {
        PlayerPrefs.SetInt(key, value);
        Apply(key, value);
    }

    static void Apply(string key, int value)
    {
        if (key == MasterKey) AudioListener.volume = value / 100f;
        else if (key == SfxKey) SfxPlayer.Volume = value / 100f;
    }

    void OnEnable()
    {
        if (move != null) move.action.Enable();
    }

    void Start() => Attach(GetComponent<UIDocument>().rootVisualElement); // after every OnEnable: the UIDocument's tree is built

    void OnDisable()
    {
        if (move != null) move.action.Disable();
        Close();
    }

    public void Attach(VisualElement root)
    {
        panel = root.Q("settings");
        sliders = new[] { root.Q<SliderInt>("volMaster"), root.Q<SliderInt>("volSfx"), root.Q<SliderInt>("volMusic") };
        panel.style.display = DisplayStyle.None;
        root.Q<Button>("settingsBack").clicked += Back;
    }

    /// <summary>back: how the opener shows its menu again when the settings go back (Geri, or its Esc through Back).</summary>
    public void Open(System.Action back = null)
    {
        if (IsOpen) return;
        IsOpen = true;
        this.back = back;
        for (int i = 0; i < Keys.Length; i++) sliders[i].SetValueWithoutNotify(Get(Keys[i]));
        Highlight(0);
        lastSteer = Read(); // a key held as it opens is not a push
        panel.style.display = DisplayStyle.Flex;
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        if (panel != null) panel.style.display = DisplayStyle.None;
        PlayerPrefs.Save(); // once, not on every step of a drag
    }

    /// <summary>Geri, or the opener's Esc: closes and returns to the opener's menu.</summary>
    public void Back()
    {
        if (!IsOpen) return;
        Close();
        back?.Invoke();
    }

    void Highlight(int i)
    {
        highlighted = i;
        for (int k = 0; k < sliders.Length; k++) sliders[k].EnableInClassList("menu-item--on", k == i);
    }

    Vector2Int Read()
    {
        var v = move != null ? move.action.ReadValue<Vector2>() : Vector2.zero;
        return new Vector2Int(v.x > 0.5f ? 1 : v.x < -0.5f ? -1 : 0, v.y > 0.5f ? -1 : v.y < -0.5f ? 1 : 0); // up is the slider above
    }

    void Update()
    {
        if (!IsOpen) return;
        var steer = Read();
        if (steer.y != 0 && steer.y != lastSteer.y) Highlight((highlighted + steer.y + sliders.Length) % sliders.Length);
        if (steer.x != 0 && steer.x != lastSteer.x) sliders[highlighted].value += steer.x * Step; // the slider clamps to 0..100
        lastSteer = steer;
        for (int i = 0; i < Keys.Length; i++)
            if (sliders[i].value != Get(Keys[i])) Set(Keys[i], sliders[i].value);
    }
}
