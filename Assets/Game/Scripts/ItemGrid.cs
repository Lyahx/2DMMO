using System;
using System.Linq;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// The bag's 20 slots (icon, a stack's count in the corner) and the hovered item's tooltip, for the inventory and the shop:
// the same bag, the same look. The owner says what a click does (shift: Shift held) and calls Refresh while open.
public sealed class ItemGrid
{
    readonly VisualElement owner, tip;
    readonly Label tipName, tipText;
    readonly FxSprites sprites; // items: the icons by ItemId
    readonly VisualElement[] slots = new VisualElement[Tuning.InventorySlots];
    VisualElement hovered;

    /// <summary>owner: the panel the tooltip is placed in; grid gets slots named prefix0..19.</summary>
    public ItemGrid(VisualElement owner, VisualElement grid, VisualElement tip, FxSprites sprites, string prefix, Action<int, bool> click)
    {
        this.owner = owner;
        this.tip = tip;
        this.sprites = sprites;
        tipName = tip.Q<Label>(className: "inv-tip-name");
        tipText = tip.Q<Label>(className: "inv-tip-text");
        grid.Clear();
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i;
            var el = slots[i] = new VisualElement { name = prefix + i };
            el.AddToClassList("inv-slot");
            el.Add(new VisualElement { pickingMode = PickingMode.Ignore });
            el[0].AddToClassList("inv-icon");
            el.Add(new Label { pickingMode = PickingMode.Ignore });
            el[1].AddToClassList("hud-key");
            grid.Add(el);
            Bind(el, () => Session.Inventory[slot]?.Item, shift => click(slot, shift));
        }
        tip.style.display = DisplayStyle.None;
    }

    /// <summary>Any slot-like element (a worn slot, a shop row): its item's tooltip on hover, click on a click.</summary>
    public void Bind(VisualElement slot, Func<ItemId?> item, Action<bool> click)
    {
        slot.userData = item; // what the tooltip shows
        // Shift as the game's Input System sees it too: the UI event's modifiers come from OS key events only
        slot.RegisterCallback<ClickEvent>(e => click(e.shiftKey || (Keyboard.current?.shiftKey.isPressed ?? false)));
        slot.RegisterCallback<PointerEnterEvent>(_ => Hover(slot));
        slot.RegisterCallback<PointerLeaveEvent>(_ => { if (hovered == slot) Hover(null); });
    }

    /// <summary>The pointer is over this slot (null: none); its item's tooltip shows beside it, none on an empty one.</summary>
    public void Hover(VisualElement slot)
    {
        hovered = slot;
        ShowTip();
    }

    /// <summary>Under the name: the weapon's attack or the armour's health, then the price the shop pays (none if it pays nothing).</summary>
    public static string TipText(ItemId id)
    {
        var item = Items.Get(id);
        var stat = item.Kind == ItemKind.Weapon ? $"+{item.Bonus} saldırı" : item.Kind == ItemKind.Armor ? $"+{item.Bonus} can" : null;
        var price = item.Sell > 0 ? $"Satış: {item.Sell} altın" : null;
        return string.Join("\n", new[] { stat, price }.Where(s => s != null));
    }

    /// <summary>The bag as Session has it now, and the tooltip.</summary>
    public void Refresh()
    {
        var bag = Session.Inventory;
        for (int i = 0; i < slots.Length; i++)
        {
            var stack = bag[i];
            Show(slots[i], stack?.Item);
            ((Label)slots[i][1]).text = stack?.Count > 1 ? stack.Value.Count.ToString() : "";
        }
        ShowTip();
    }

    public void Show(VisualElement slot, ItemId? item) =>
        slot.Q(className: "inv-icon").style.backgroundImage = item is ItemId id ? new StyleBackground(sprites.items[(int)id]) : StyleKeyword.None;

    void ShowTip()
    {
        var item = (hovered?.userData as Func<ItemId?>)?.Invoke();
        tip.style.display = item != null ? DisplayStyle.Flex : DisplayStyle.None;
        if (item is not ItemId id) return;
        tipName.text = Items.Get(id).Name;
        tipText.text = TipText(id);
        if (tip.panel == null) return; // a test's detached tree
        var bound = hovered.worldBound;
        var at = owner.WorldToLocal(new Vector2(bound.xMax + 2f, bound.yMin)); // right of the slot, whole art pixels
        tip.style.left = Mathf.Round(at.x);
        tip.style.top = Mathf.Round(at.y);
    }
}
