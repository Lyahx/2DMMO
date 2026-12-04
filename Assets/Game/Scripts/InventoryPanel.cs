using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// The inventory on I (on the HUD, like TravelMenu): the worn weapon and armour (a silhouette when none), the stats and gold on the
// left, the 20 bag slots on the right with a stack's count in the corner (ItemGrid, shared with the shop). Click a weapon or
// armour in the bag to wear it (the worn one takes its slot), click a worn one to take it off; loot does nothing. Hovering an
// item shows its tooltip. It opens only when the hero can act, holds him (UiLock) while open, I or Esc closes it, a hit closes
// it. It reads Session every frame it is open: Reset makes new objects, and a pickup can land in the bag meanwhile.
public class InventoryPanel : MonoBehaviour
{
    [SerializeField] InputActionReference toggle, close;
    [SerializeField] HeroCombat hero;
    [SerializeField] FxSprites sprites; // items: the icons by ItemId

    VisualElement panel, weapon, armor;
    ItemGrid grid;
    Label level, xp, hp, attack, gold;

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
        grid = new ItemGrid(panel, root.Q("invSlots"), root.Q("invTip"), sprites, "invSlot", (slot, _) => ClickSlot(slot));
        grid.Bind(weapon, () => Session.Inventory.Weapon, _ => ClickWorn(ItemKind.Weapon));
        grid.Bind(armor, () => Session.Inventory.Armor, _ => ClickWorn(ItemKind.Armor));
        panel.style.display = DisplayStyle.None;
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
        if (panel != null)
        {
            grid.Hover(null);
            panel.style.display = DisplayStyle.None;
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
    public void Hover(VisualElement slot) => grid.Hover(slot);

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
        grid.Show(weapon, bag.Weapon);
        grid.Show(armor, bag.Armor);
        weapon.EnableInClassList("inv-empty", bag.Weapon == null);
        armor.EnableInClassList("inv-empty", bag.Armor == null);
        level.text = "Sv " + progress.Level;
        xp.text = progress.AtMaxLevel ? "XP max" : $"XP {progress.Xp}/{progress.XpToNext}";
        hp.text = $"Can {hero.Health.Current}/{hero.Health.Max}";
        attack.text = "Saldırı " + Stats.Attack(progress, bag);
        gold.text = Session.Gold.ToString();
        grid.Refresh(); // last: the tooltip reads the worn slots too
    }
}
