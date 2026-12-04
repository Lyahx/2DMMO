using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// A column of menu buttons (the crystal's places, a dialog's choices): a mouse click picks one, W/S (the stick) moves the
// highlight once per push, round the ends, skipping greyed ones. The owner reads E/Enter and calls its own pick. The buttons
// never take focus: UI Toolkit's own navigation would move a clicked one with W/S and click it again on Enter.
public sealed class ChoiceList
{
    readonly VisualElement list;
    readonly List<Button> items = new();
    int lastSteer;

    public ChoiceList(VisualElement list) => this.list = list;

    public IReadOnlyList<Button> Items => items;
    public int Highlighted { get; private set; } = -1;

    /// <summary>One button per label; a click calls pick with its index.</summary>
    public void Fill(IReadOnlyList<string> labels, Action<int> pick)
    {
        list.Clear();
        items.Clear();
        for (int i = 0; i < labels.Count; i++)
        {
            int index = i;
            var item = new Button(() => pick(index)) { text = labels[i], focusable = false }; // no UI Toolkit W/S or Enter besides ours
            item.AddToClassList("menu-item");
            list.Add(item);
            items.Add(item);
        }
    }

    public void Highlight(int i)
    {
        Highlighted = i;
        for (int k = 0; k < items.Count; k++) items[k].EnableInClassList("menu-item--on", k == i);
    }

    /// <summary>Moves the highlight to the next enabled item, down (1) or up (-1), round the ends.</summary>
    public void Step(int dir)
    {
        int n = items.Count;
        for (int k = 1; k <= n; k++)
        {
            int i = ((Highlighted + dir * k) % n + n) % n;
            if (!items[i].enabledSelf) continue;
            Highlight(i);
            return;
        }
    }

    /// <summary>On opening: a W held while walking up is not a push.</summary>
    public void HoldSteer(InputActionReference move) => lastSteer = Read(move);

    /// <summary>Every frame while open: a new push steps once.</summary>
    public void Steer(InputActionReference move)
    {
        int steer = Read(move);
        if (steer != 0 && steer != lastSteer) Step(steer);
        lastSteer = steer;
    }

    static int Read(InputActionReference move)
    {
        float y = move != null ? move.action.ReadValue<Vector2>().y : 0f;
        return y > 0.5f ? -1 : y < -0.5f ? 1 : 0; // up is the item above
    }
}
