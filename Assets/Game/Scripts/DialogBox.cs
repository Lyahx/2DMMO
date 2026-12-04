using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// The NPCs' talk box at the bottom of the HUD: the speaker's name and one whole line at a time, with a blip. E / Enter or a
// click (the Attack action) shows the next line, the last one closes it; Esc closes at once. It holds the hero (UiLock) while
// open and closes when the hero is hit; the E that opened it is not read as "next" in the same frame.
public class DialogBox : MonoBehaviour
{
    [SerializeField] InputActionReference interact, click, close;

    VisualElement box;
    Label speaker, text;
    string[] lines;
    int line, openedFrame = -1;

    public bool IsOpen { get; private set; }

    IEnumerable<InputActionReference> Actions => new[] { interact, click, close };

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
        box.style.display = DisplayStyle.None;
    }

    public void Open(string name, string[] says)
    {
        if (IsOpen || says == null || says.Length == 0) return;
        IsOpen = true;
        openedFrame = Time.frameCount;
        lines = says;
        line = -1;
        speaker.text = name;
        box.style.display = DisplayStyle.Flex;
        UiLock.Take(this, Close);
        Next();
    }

    /// <summary>The next line, or closes after the last.</summary>
    public void Next()
    {
        if (!IsOpen) return;
        if (++line >= lines.Length)
        {
            Close();
            return;
        }
        text.text = lines[line];
        SfxPlayer.Play(SfxId.DialogBlip);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        if (box != null) box.style.display = DisplayStyle.None;
        UiLock.Release(this);
    }

    void Update()
    {
        if (!IsOpen || Time.frameCount == openedFrame) return; // the press that opened it
        if (close != null && close.action.WasPressedThisFrame()) Close();
        else if ((interact != null && interact.action.WasPressedThisFrame()) || (click != null && click.action.WasPressedThisFrame())) Next();
    }
}
