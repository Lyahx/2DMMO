using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// The NPCs' talk box at the bottom of the HUD: the speaker's name and one whole line at a time, with a blip. E / Enter or a
// click (the Attack action) shows the next line; Esc closes at once. With choices, they show as buttons under the last line
// (like the crystal's menu: a mouse click, or W/S and E/Enter) and a pick closes the box, then tells the caller which one;
// without, the last line's next closes it. It holds the hero (UiLock) while open and closes when the hero is hit (no pick);
// the E that opened it is not read as "next" in the same frame.
public class DialogBox : MonoBehaviour
{
    [SerializeField] InputActionReference move, interact, click, close;

    VisualElement box, choiceList;
    ChoiceList choices;
    Label speaker, text;
    string[] lines, options;
    Action<int> picked;
    int line, openedFrame = -1;

    public bool IsOpen { get; private set; }
    /// <summary>The last line is up and its choices show under it.</summary>
    public bool Choosing { get; private set; }

    // HeroCombat enables and disables the shared Attack action. This panel only reads its presses.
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
        box = root.Q("dialog");
        speaker = root.Q<Label>("dialogName");
        text = root.Q<Label>("dialogText");
        choiceList = root.Q("dialogChoices");
        choices = new ChoiceList(choiceList);
        box.style.display = DisplayStyle.None;
        choiceList.style.display = DisplayStyle.None;
    }

    /// <summary>choices: buttons under the last line; picked gets the chosen one's index after the box closed (not on Esc or a hit).</summary>
    public void Open(string name, string[] says, string[] choices = null, Action<int> picked = null)
    {
        if (IsOpen || says == null || says.Length == 0) return;
        IsOpen = true;
        openedFrame = Time.frameCount;
        lines = says;
        options = choices;
        this.picked = picked;
        line = -1;
        speaker.text = name;
        box.style.display = DisplayStyle.Flex;
        UiLock.Take(this, Close);
        Next();
    }

    /// <summary>The next line; on the last one, closes it or picks the highlighted choice.</summary>
    public void Next()
    {
        if (!IsOpen) return;
        if (Choosing)
        {
            Pick(choices.Highlighted);
            return;
        }
        if (++line >= lines.Length)
        {
            Close();
            return;
        }
        text.text = lines[line];
        SfxPlayer.Play(SfxId.DialogBlip);
        if (line == lines.Length - 1 && options is { Length: > 0 }) ShowChoices();
    }

    void ShowChoices()
    {
        Choosing = true;
        choices.Fill(options, Pick);
        choices.Highlight(0);
        choices.HoldSteer(move);
        choiceList.style.display = DisplayStyle.Flex;
    }

    /// <summary>Closes the box, then tells the caller (a mouse click on a choice, or E on the highlighted one).</summary>
    public void Pick(int i)
    {
        if (!Choosing) return;
        var then = picked;
        Close();
        then?.Invoke(i);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = Choosing = false;
        picked = null;
        if (box != null)
        {
            box.style.display = DisplayStyle.None;
            choiceList.style.display = DisplayStyle.None;
        }
        UiLock.Release(this);
    }

    void Update()
    {
        if (!IsOpen || Time.frameCount == openedFrame) return; // the press that opened it
        if (close != null && close.action.WasPressedThisFrame()) Close();
        else if (interact != null && interact.action.WasPressedThisFrame()) Next();
        else if (Choosing) choices.Steer(move); // the mouse picks through the buttons, not the Attack click
        else if (click != null && click.action.WasPressedThisFrame()) Next();
    }
}
