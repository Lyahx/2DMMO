using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Kasaba's title mode (no title scene). With no slot loaded, when a run starts in town or the Esc menu goes back to it
// (Session.ShowTitle), the town opens under the title: the hero hidden and held (UiLock: no Esc menu, E or I), the game HUD
// hidden, the camera sliding slowly to and fro over the square while the fake players walk. Its menu is one ChoiceList
// refilled per screen: the title (Devam, Oyna, Ayarlar, Çıkış), the slot list and the delete question; Esc goes back a
// screen. Every way into the game travels (Continue, or Yeni oyun to the town's start) and the town that loads has no
// title, so nothing here ever closes it.
public class TitleScreen : MonoBehaviour
{
    const int Play = 1, Settings = 2; // the title's items
    // the game HUD it hides: health, XP, level, the skill slots, the quest, "Kaydedildi"
    static readonly string[] GameHud = { "hpFrame", "xpFrame", "levelText", "slots", "questTracker", "saved" };

    [SerializeField] InputActionReference move, interact, close;
    [SerializeField] HeroCombat hero;
    [SerializeField] CameraRig rig;

    VisualElement menu;
    Label heading;
    ChoiceList choices;
    SettingsPanel settings;
    (string label, System.Action pick, bool on)[] items;
    System.Action back; // Esc on this screen
    Vector3 home;
    float swayTime;

    public bool IsOpen { get; private set; }

    IEnumerable<InputActionReference> Actions => new[] { move, interact, close };

    void OnEnable()
    {
        foreach (var a in Actions) if (a != null) a.action.Enable();
    }

    void Start() => Attach(GetComponent<UIDocument>().rootVisualElement); // after every OnEnable: the UIDocument's tree is built

    void OnDisable()
    {
        foreach (var a in Actions) if (a != null) a.action.Disable();
    }

    /// <summary>As the town comes in: opens the title when it should.</summary>
    public void Attach(VisualElement root)
    {
        var title = root.Q("title");
        menu = root.Q("titleMenu");
        heading = root.Q<Label>("titleHeading");
        choices = new ChoiceList(root.Q("titleList"));
        settings = GetComponent<SettingsPanel>();
        title.style.display = DisplayStyle.None;
        if (!Session.ShowTitle || Session.Slot != null) return;
        IsOpen = true;
        UiLock.Take(this); // no close: a hit never comes in town
        // hidden, not switched off: the hero's OnDisable would disable the Move and E this menu shares
        foreach (var r in hero.GetComponentsInChildren<Renderer>()) r.enabled = false;
        foreach (var name in GameHud) root.Q(name).style.display = DisplayStyle.None;
        rig.target = null;
        home = rig.transform.position;
        title.style.display = DisplayStyle.Flex;
        ShowTitle(0);
    }

    /// <summary>The camera over the square: TitleSway either side of where it started and back, once every TitleSwaySeconds.</summary>
    public void Sway(float dt)
    {
        swayTime += dt;
        rig.transform.position = home + Vector3.right * (Tuning.TitleSway * Mathf.Sin(2f * Mathf.PI * swayTime / Tuning.TitleSwaySeconds));
    }

    /// <summary>A full slot's line: "Sv 4 · 1. Kat · 1 sa 12 dk".</summary>
    public static string SlotText(SaveData d)
    {
        int minutes = (int)(d.PlayTime / 60f), h = minutes / 60, m = minutes % 60;
        return $"Sv {d.Level} · {TravelMenu.Label(d.Scene)} · " + (h > 0 ? $"{h} sa {m} dk" : $"{m} dk");
    }

    void ShowTitle(int lit)
    {
        int last = PlayerPrefs.GetInt(SaveGame.LastSlotKey, 0); // a hand-edited value out of range is no slot
        bool saved = last >= 1 && last <= SaveSlots.Count && SaveGame.Slots.Read(last, out _) == SlotState.Ok;
        Show(null, lit, null,
            ("Devam", () => SaveGame.Continue(last), saved),
            ("Oyna", ShowSlots, true),
            ("Ayarlar", OpenSettings, true),
            ("Çıkış", PauseMenu.QuitGame, true)); // no slot loaded: quitting saves nothing
    }

    void ShowSlots()
    {
        var list = new List<(string, System.Action, bool)>();
        for (int n = 1; n <= SaveSlots.Count; n++)
        {
            int slot = n;
            var state = SaveGame.Slots.Read(slot, out var data);
            if (state == SlotState.Empty)
            {
                list.Add(("Yeni oyun", () => NewGame(slot), true));
                continue;
            }
            if (state == SlotState.Ok) list.Add((SlotText(data), () => SaveGame.Continue(slot), true));
            else list.Add(("Okunamadı", null, false)); // never played, only deleted
            list.Add(("Sil", () => AskDelete(slot), true));
        }
        list.Add(("Geri", () => ShowTitle(Play), true));
        Show("Yuva seç", 0, () => ShowTitle(Play), list.ToArray());
    }

    void AskDelete(int slot) => Show("Emin misin?", 1, ShowSlots, ("Evet", () => Delete(slot), true), ("Hayır", ShowSlots, true));

    void Delete(int slot)
    {
        SaveGame.Slots.Delete(slot);
        if (PlayerPrefs.GetInt(SaveGame.LastSlotKey, 0) == slot)
        {
            PlayerPrefs.DeleteKey(SaveGame.LastSlotKey);
            PlayerPrefs.Save();
        }
        ShowSlots();
    }

    void NewGame(int slot)
    {
        Session.Reset();
        Session.Slot = slot;
        Travel.Go(Session.Kasaba); // the town reloads with the hero at its start; the arrival writes the slot's first save
    }

    void OpenSettings()
    {
        menu.style.display = DisplayStyle.None;
        settings.Open(() => ShowTitle(Settings));
    }

    // lit: the item lit as it shows, or the next one that can be picked
    void Show(string head, int lit, System.Action esc, params (string label, System.Action pick, bool on)[] screen)
    {
        items = screen;
        back = esc;
        heading.text = head;
        heading.style.display = head != null ? DisplayStyle.Flex : DisplayStyle.None;
        choices.Fill(items.Select(i => i.label).ToList(), Pick);
        for (int i = 0; i < items.Length; i++) choices.Items[i].SetEnabled(items[i].on);
        choices.Highlight(lit);
        if (!items[lit].on) choices.Step(1);
        choices.HoldSteer(move);
        menu.style.display = DisplayStyle.Flex;
    }

    /// <summary>A click on an item, or E/Enter on the lit one. Nothing while a pick travels.</summary>
    public void Pick(int i)
    {
        if (IsOpen && !Travel.Busy && items[i].on) items[i].pick();
    }

    void Update()
    {
        if (!IsOpen) return;
        Sway(Time.deltaTime);
        if (Travel.Busy) return; // a pick is on its way
        bool esc = close != null && close.action.WasPressedThisFrame();
        if (settings.IsOpen)
        {
            if (esc) settings.Back();
        }
        else if (esc) back?.Invoke();
        else if (interact != null && interact.action.WasPressedThisFrame()) Pick(choices.Highlighted);
        else choices.Steer(move);
    }
}
