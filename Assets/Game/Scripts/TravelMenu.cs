using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// The crystal's menu on the HUD: one button per Session.Places, where you are greyed. Mouse click, or W/S (stick) to move the
// highlight and E/Enter to go; Esc closes. Picking a place closes it and starts the Travel. It holds the hero (UiLock) while
// open; the E that opened it is not read as a pick in the same frame.
public class TravelMenu : MonoBehaviour
{
    [SerializeField] InputActionReference move, interact, close;

    ChoiceList choices;
    VisualElement menu;
    string here;
    readonly List<string> destinations = new();
    int openedFrame = -1;

    public bool IsOpen { get; private set; }
    public string Highlighted => choices.Highlighted >= 0 && choices.Highlighted < destinations.Count
        ? destinations[choices.Highlighted] : null;

    /// <summary>The name shown for a place (scene names stay in Session).</summary>
    public static string Label(string place) => place switch
    {
        Session.Kat1 => "1. Kat",
        Session.Kat2 => "2. Kat · Kızıl Sarnıç",
        Session.Kat3 => "3. Kat · Ayaz Yarığı",
        _ => place
    };

    public static bool DesertAvailable => SceneAvailable(Session.Kat2);

    public static bool SceneAvailable(string scene) => Application.CanStreamedLevelBeLoaded(scene);

    IEnumerable<InputActionReference> Actions => new[] { move, interact, close };

    void OnEnable()
    {
        foreach (var a in Actions) if (a != null) a.action.Enable();
    }

    void Start() => Attach(GetComponent<UIDocument>().rootVisualElement); // after every OnEnable: the UIDocument's tree is built

    void OnDisable()
    {
        foreach (var a in Actions) if (a != null) a.action.Disable();
        Close();
    }

    public void Attach(VisualElement root)
    {
        menu = root.Q("travelMenu");
        choices = new ChoiceList(root.Q("travelList"));
        menu.style.display = DisplayStyle.None;
    }

    /// <summary>here: the scene you are in, greyed in the list. Not while a travel runs.</summary>
    public void Open(string here)
    {
        if (IsOpen || Travel.Busy) return;
        IsOpen = true;
        openedFrame = Time.frameCount;
        choices.HoldSteer(move);
        this.here = here;
        destinations.Clear();
        destinations.AddRange(Session.Places.Where(CanPick));
        var labels = destinations.Select(Label).ToList();
        if (Session.BossDefeated && !DesertAvailable) labels.Add(FloorGate.Upcoming);
        choices.Fill(labels, i =>
        {
            if (i < destinations.Count) Pick(destinations[i]);
        });
        var items = choices.Items;
        for (int i = 0; i < items.Count; i++) items[i].SetEnabled(i < destinations.Count && destinations[i] != here);
        choices.Highlight(items.ToList().FindIndex(b => b.enabledSelf));
        menu.style.display = DisplayStyle.Flex;
        UiLock.Take(this, Close);
        SfxPlayer.Play(SfxId.CrystalMenu);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        if (menu != null) menu.style.display = DisplayStyle.None;
        UiLock.Release(this);
    }

    /// <summary>Moves the highlight to the next place you can go, down (1) or up (-1), round the ends.</summary>
    public void Step(int dir) => choices.Step(dir);

    /// <summary>E / Enter: goes to the highlighted place.</summary>
    public void Choose()
    {
        if (Highlighted != null) Pick(Highlighted);
    }

    public void Pick(string place)
    {
        if (!IsOpen || place == here || !CanPick(place)) return;
        Close();
        Travel.Go(place);
    }

    static bool CanPick(string place) => Session.CanVisit(place) &&
        (place is not (Session.Kat2 or Session.Kat3) || SceneAvailable(place));

    void Update()
    {
        if (!IsOpen || Time.frameCount == openedFrame) return; // the press that opened it
        if (close != null && close.action.WasPressedThisFrame()) Close();
        else if (interact != null && interact.action.WasPressedThisFrame()) Choose();
        else choices.Steer(move);
    }
}
