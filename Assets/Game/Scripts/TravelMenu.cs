using System.Collections.Generic;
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

    readonly List<Button> items = new();
    VisualElement menu;
    string here;
    int highlight = -1, openedFrame = -1, lastSteer;

    public bool IsOpen { get; private set; }
    public string Highlighted => highlight >= 0 ? Session.Places[highlight] : null;

    /// <summary>The name shown for a place (scene names stay in Session).</summary>
    public static string Label(string place) => place == Session.Kat1 ? "1. Kat" : place;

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
        var list = root.Q("travelList");
        list.Clear();
        items.Clear();
        foreach (var place in Session.Places)
        {
            var item = new Button(() => Pick(place)) { text = Label(place) };
            item.AddToClassList("menu-item");
            list.Add(item);
            items.Add(item);
        }
        menu.style.display = DisplayStyle.None;
    }

    /// <summary>here: the scene you are in, greyed in the list. Not while a travel runs.</summary>
    public void Open(string here)
    {
        if (IsOpen || Travel.Busy) return;
        IsOpen = true;
        openedFrame = Time.frameCount;
        lastSteer = Steer(); // W held while walking up to the crystal is not a push
        this.here = here;
        for (int i = 0; i < items.Count; i++) items[i].SetEnabled(Session.Places[i] != here);
        Highlight(items.FindIndex(b => b.enabledSelf));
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
    public void Step(int dir)
    {
        int n = items.Count;
        for (int k = 1; k <= n; k++)
        {
            int i = ((highlight + dir * k) % n + n) % n;
            if (!items[i].enabledSelf) continue;
            Highlight(i);
            return;
        }
    }

    /// <summary>E / Enter: goes to the highlighted place.</summary>
    public void Choose()
    {
        if (highlight >= 0) Pick(Session.Places[highlight]);
    }

    public void Pick(string place)
    {
        if (!IsOpen || place == here) return;
        Close();
        Travel.Go(place);
    }

    void Highlight(int i)
    {
        highlight = i;
        for (int k = 0; k < items.Count; k++) items[k].EnableInClassList("menu-item--on", k == i);
    }

    void Update()
    {
        if (!IsOpen || Time.frameCount == openedFrame) return; // the press that opened it
        if (close != null && close.action.WasPressedThisFrame()) Close();
        else if (interact != null && interact.action.WasPressedThisFrame()) Choose();
        else
        {
            int steer = Steer();
            if (steer != 0 && steer != lastSteer) Step(steer); // once per push of a stick
            lastSteer = steer;
        }
    }

    int Steer()
    {
        float y = move != null ? move.action.ReadValue<Vector2>().y : 0f;
        return y > 0.5f ? -1 : y < -0.5f ? 1 : 0; // up is the item above
    }
}
