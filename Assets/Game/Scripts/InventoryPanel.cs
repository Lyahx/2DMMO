using System;
using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// The inventory on I (on the HUD, like TravelMenu): the worn weapon and armour (a silhouette when none), the stats and gold on the
// left, the 20 bag slots on the right with a stack's count in the corner. Click a weapon or armour in the bag to wear it (the worn
// one takes its slot), click a worn one to take it off; loot does nothing. Hovering an item shows its tooltip. It opens only when
// the hero can act, holds him (UiLock) while open, I or Esc closes it, a hit closes it. It reads Session every frame it is open:
// Reset makes new objects, and a pickup can land in the bag meanwhile.
public class InventoryPanel : MonoBehaviour
{
    [SerializeField] InputActionReference toggle, close;
    [SerializeField] HeroCombat hero;
    [SerializeField] FxSprites sprites; // items: the icons by ItemId

    VisualElement panel, weapon, armor, tip, hovered;
    readonly VisualElement[] slots = new VisualElement[Tuning.InventorySlots];
    Label level, xp, hp, attack, gold, tipName, tipText;

    public bool IsOpen { get; private set; }

    IEnumerable<InputActionReference> Actions => new[] { toggle, close };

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
        panel = root.Q("inventory");
        weapon = root.Q("invWeapon");
        armor = root.Q("invArmor");
        level = root.Q<Label>("invLevel");
        xp = root.Q<Label>("invXp");
        hp = root.Q<Label>("invHp");
        attack = root.Q<Label>("invAttack");
        gold = root.Q<Label>("invGold");
        tip = root.Q("invTip");
        tipName = root.Q<Label>("invTipName");
        tipText = root.Q<Label>("invTipText");
        Bind(weapon, () => Session.Inventory.Weapon, () => ClickWorn(ItemKind.Weapon));
        Bind(armor, () => Session.Inventory.Armor, () => ClickWorn(ItemKind.Armor));
        var grid = root.Q("invSlots");
        grid.Clear();
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i;
            var el = slots[i] = new VisualElement { name = "invSlot" + i };
            el.AddToClassList("inv-slot");
            el.Add(new VisualElement { pickingMode = PickingMode.Ignore });
            el[0].AddToClassList("inv-icon");
            el.Add(new Label { pickingMode = PickingMode.Ignore });
            el[1].AddToClassList("hud-key");
            grid.Add(el);
            Bind(el, () => Session.Inventory[slot]?.Item, () => ClickSlot(slot));
        }
        panel.style.display = DisplayStyle.None;
        tip.style.display = DisplayStyle.None;
    }

    void Bind(VisualElement slot, Func<ItemId?> item, Action click)
    {
        slot.userData = item; // what the tooltip shows
        slot.RegisterCallback<ClickEvent>(_ => click());
        slot.RegisterCallback<PointerEnterEvent>(_ => Hover(slot));
        slot.RegisterCallback<PointerLeaveEvent>(_ => { if (hovered == slot) Hover(null); });
    }

    public void Open()
    {
        if (IsOpen || hero == null || !hero.CanAct) return; // not mid-swing, rolling, dead, over another panel or travelling
        IsOpen = true;
        panel.style.display = DisplayStyle.Flex;
        UiLock.Take(this, Close);
        Refresh();
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        hovered = null;
        if (panel != null)
        {
            panel.style.display = DisplayStyle.None;
            tip.style.display = DisplayStyle.None;
        }
        UiLock.Release(this);
    }

    /// <summary>A weapon or armour in this bag slot goes on, the worn one takes the slot. Loot or an empty slot: nothing.</summary>
    public void ClickSlot(int slot)
    {
        if (Session.Inventory.Equip(slot)) Changed();
    }

    /// <summary>The worn one goes to the first free slot; a full bag keeps it on and warns.</summary>
    public void ClickWorn(ItemKind kind)
    {
        var bag = Session.Inventory;
        if ((kind == ItemKind.Weapon ? bag.Weapon : bag.Armor) == null) return; // an empty hand
        if (bag.Unequip(kind)) Changed();
        else GetComponent<Hud>().Warn("Envanter dolu");
    }

    void Changed()
    {
        hero.RefreshStats();
        SfxPlayer.Play(SfxId.Equip);
        Refresh();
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

    void Update()
    {
        if (toggle != null && toggle.action.WasPressedThisFrame())
        {
            if (IsOpen) Close();
            else Open(); // the I that just closed it is refused: UiLock holds for the rest of that frame
        }
        else if (IsOpen && close != null && close.action.WasPressedThisFrame()) Close();
        if (IsOpen) Refresh();
    }

    void Refresh()
    {
        var bag = Session.Inventory;
        var progress = Session.Progression;
        Show(weapon, bag.Weapon);
        Show(armor, bag.Armor);
        weapon.EnableInClassList("inv-empty", bag.Weapon == null);
        armor.EnableInClassList("inv-empty", bag.Armor == null);
        for (int i = 0; i < slots.Length; i++)
        {
            var stack = bag[i];
            Show(slots[i], stack?.Item);
            ((Label)slots[i][1]).text = stack?.Count > 1 ? stack.Value.Count.ToString() : "";
        }
        level.text = "Sv " + progress.Level;
        xp.text = progress.AtMaxLevel ? "XP max" : $"XP {progress.Xp}/{progress.XpToNext}";
        hp.text = $"Can {hero.Health.Current}/{hero.Health.Max}";
        attack.text = "Saldırı " + Stats.Attack(progress, bag);
        gold.text = Session.Gold.ToString();
        ShowTip();
    }

    void Show(VisualElement slot, ItemId? item) =>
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
        var at = panel.WorldToLocal(new Vector2(bound.xMax + 2f, bound.yMin)); // right of the slot, whole art pixels
        tip.style.left = Mathf.Round(at.x);
        tip.style.top = Mathf.Round(at.y);
    }
}
