using System;
using System.Collections.Generic;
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
    readonly FxSprites sprites; // fallback icons for the existing items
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
            Bind(el, () => Session.Inventory[slot]?.Instance, shift => click(slot, shift));
        }
        tip.style.display = DisplayStyle.None;
    }

    /// <summary>Any slot-like element (a worn slot, a shop row): its item's tooltip on hover, click on a click.</summary>
    public void Bind(VisualElement slot, Func<ItemInstance?> item, Action<bool> click)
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

    public static string TipText(ItemId id) => TipText(ItemInstance.Standard(id));

    /// <summary>Shows the values on this copy of the item and its sell price.</summary>
    public static string TipText(ItemInstance item)
    {
        var definition = Items.Get(item.Id);
        var lines = new List<string>();
        if (item.Attack > 0 || definition.Slot == EquipmentSlot.MainHand) lines.Add($"+{item.Attack} saldırı");
        if (item.MaxHp > 0 || item.Id == ItemId.ClothArmor) lines.Add($"+{item.MaxHp} can");
        if (item.DamageReduction > 0) lines.Add($"{item.DamageReduction} hasar azaltma");
        if (item.CriticalChance > 0) lines.Add($"+%{item.CriticalChance} kritik şansı");
        if (item.AttackSpeed > 0) lines.Add($"+%{item.AttackSpeed} saldırı hızı");
        if (item.HealthRegen > 0) lines.Add($"+{item.HealthRegen} can/sn");
        if (item.Sockets > 0) lines.Add($"Taş yuvası: {item.Sockets}");
        if (definition.Sell > 0) lines.Add($"Satış: {definition.Sell} altın");
        int strength = Stats.RequiredStrength(item.Id);
        if (strength > 0) lines.Add($"Gerekli Güç: {strength}");
        int agility = Stats.RequiredAgility(item.Id);
        if (agility > 0) lines.Add($"Gerekli Çeviklik: {agility}");
        if (definition.TwoHanded) lines.Add("İki eli kaplar");
        return string.Join("\n", lines);
    }

    /// <summary>The bag as Session has it now, and the tooltip.</summary>
    public void Refresh()
    {
        var bag = Session.Inventory;
        for (int i = 0; i < slots.Length; i++)
        {
            var stack = bag[i];
            Show(slots[i], stack?.Instance);
            ((Label)slots[i][1]).text = stack?.Count > 1 ? stack.Value.Count.ToString() : "";
        }
        ShowTip();
    }

    public void Show(VisualElement slot, ItemInstance? item)
    {
        var icon = item is ItemInstance instance ? EquipmentArt.Icon(instance, sprites) : null;
        slot.Q(className: "inv-icon").style.backgroundImage = icon != null ? new StyleBackground(icon) : StyleKeyword.None;

        bool equipment = item is ItemInstance gear && Items.Get(gear.Id).Slot.HasValue;
        var border = equipment ? new StyleColor(EquipmentArt.RarityColor(item.Value.Rarity)) : StyleKeyword.Null;
        slot.EnableInClassList("inv-rarity-frame", equipment);
        slot.style.borderTopColor = border;
        slot.style.borderRightColor = border;
        slot.style.borderBottomColor = border;
        slot.style.borderLeftColor = border;
    }

    void ShowTip()
    {
        var item = (hovered?.userData as Func<ItemInstance?>)?.Invoke();
        tip.style.display = item != null ? DisplayStyle.Flex : DisplayStyle.None;
        if (item is not ItemInstance instance) return;
        var definition = Items.Get(instance.Id);
        tipName.text = definition.Name;
        tipName.style.color = definition.Slot.HasValue ? new StyleColor(EquipmentArt.RarityColor(instance.Rarity)) : StyleKeyword.Null;
        tipText.text = TipText(instance);
        if (tip.panel == null) return; // a test's detached tree
        var bound = hovered.worldBound;
        var at = owner.WorldToLocal(new Vector2(bound.xMax + 2f, bound.yMin)); // right of the slot, whole art pixels
        tip.style.left = Mathf.Round(at.x);
        tip.style.top = Mathf.Round(at.y);
    }
}
