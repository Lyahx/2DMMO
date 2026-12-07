using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// The Esc menu on the HUD (Pause: Esc, the gamepad's Start): Devam, Ayarlar, Kaydet ve ana menüye dön, Çıkış. A mouse click, or
// W/S (stick) and E/Enter, like the crystal's menu. It opens only when nothing holds the hero (UiLock.Held): the Esc that closes
// another panel (held for the rest of that frame), the death screen and a travel never open it. Open, it holds the hero but the
// world goes on (#99: no timeScale) and a hit closes it. Ayarlar shows the SettingsPanel in its place; Esc goes back from there.
public class PauseMenu : MonoBehaviour
{
    const int Resume = 0, Settings = 1, SaveAndLeave = 2, Quit = 3;
    static readonly string[] Labels = { "Devam", "Ayarlar", "Kaydet ve ana menüye dön", "Çıkış" };

    [SerializeField] InputActionReference move, interact, close;

    ChoiceList choices;
    VisualElement menu;
    SettingsPanel settings;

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
        Close();
    }

    public void Attach(VisualElement root)
    {
        menu = root.Q("pauseMenu");
        settings = GetComponent<SettingsPanel>();
        choices = new ChoiceList(root.Q("pauseList"));
        choices.Fill(Labels, Pick);
        menu.style.display = DisplayStyle.None;
    }

    public void Open()
    {
        if (IsOpen || UiLock.Held) return;
        IsOpen = true;
        ShowMenu(Resume);
        UiLock.Take(this, Close);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        if (settings != null) settings.Close();
        if (menu != null) menu.style.display = DisplayStyle.None;
        UiLock.Release(this);
    }

    void ShowMenu(int lit)
    {
        choices.Highlight(lit);
        choices.HoldSteer(move);
        menu.style.display = DisplayStyle.Flex;
    }

    /// <summary>A click on an item, or E/Enter on the lit one.</summary>
    public void Pick(int i)
    {
        if (!IsOpen) return;
        switch (i)
        {
            case Resume:
                Close();
                break;
            case Settings:
                menu.style.display = DisplayStyle.None;
                settings.Open(() => ShowMenu(Settings)); // back where it was
                break;
            case SaveAndLeave:
                SaveGame.Save();
                Session.Slot = null;
                Close();
                Travel.Go(Session.Kasaba);
                Session.ShowTitle = true; // after Go, which clears it: the town opens on the title
                break;
            case Quit:
                Close(); // Application.quitting saves (SaveGame): one save
                QuitGame();
                break;
        }
    }

    /// <summary>Ends the game; in the Editor, Play stops. The Esc menu's and the title's Çıkış.</summary>
    public static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void Update()
    {
        bool esc = close != null && close.action.WasPressedThisFrame();
        if (!IsOpen)
        {
            if (esc) Open();
        }
        else if (settings != null && settings.IsOpen)
        {
            if (esc) settings.Back();
        }
        else if (esc) Close();
        else if (interact != null && interact.action.WasPressedThisFrame()) Pick(choices.Highlighted);
        else choices.Steer(move);
    }
}
