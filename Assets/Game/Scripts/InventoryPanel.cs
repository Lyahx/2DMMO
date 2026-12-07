using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// The inventory on I: worn gear on the left, the bag and stats on the right. Click a bag item to wear it, Shift-click a ring
// to target the second ring slot, or click a worn item to take it off. Hovering an
// item shows its tooltip. It opens only when the hero can act, holds him (UiLock) while open, I or Esc closes it, a hit closes
// it. It reads Session every frame it is open: Reset makes new objects, and a pickup can land in the bag meanwhile.
public class InventoryPanel : MonoBehaviour
{
    [SerializeField] InputActionReference toggle, close;
    [SerializeField] HeroCombat hero;
    [SerializeField] FxSprites sprites; // fallback icons for existing items

    static readonly (EquipmentSlot slot, string name, string label, string silhouette)[] Equipment =
    {
        (EquipmentSlot.MainHand, "invWeapon", "Ana el", "inv-weapon"),
        (EquipmentSlot.OffHand, "invOffHand", "İkinci el", null),
        (EquipmentSlot.Head, "invHead", "Kafalık", null),
        (EquipmentSlot.Chest, "invArmor", "Göğüslük", "inv-armor"),
        (EquipmentSlot.Hands, "invHands", "Eldiven", null),
        (EquipmentSlot.Feet, "invFeet", "Ayakkabı", null),
        (EquipmentSlot.Legs, "invLegs", "Pantolon", null),
        (EquipmentSlot.Necklace, "invNecklace", "Kolye", null),
        (EquipmentSlot.Ring1, "invRing1", "Yüzük 1", null),
        (EquipmentSlot.Ring2, "invRing2", "Yüzük 2", null),
    };

    readonly VisualElement[] worn = new VisualElement[Equipment.Length];
    VisualElement panel, bagContent, buildContent;
    Button bagTab, buildTab, offHandSword;
    ItemGrid grid;
    BuildSheet buildSheet;
    bool showingBuild, choosingOffHand;
    Label level, xp, hp, attack, damageReduction, criticalChance, attackSpeed, healthRegen, gold;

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
        bagContent = root.Q("invBag");
        buildContent = root.Q("invBuild");
        bagTab = root.Q<Button>("invBagTab");
        buildTab = root.Q<Button>("invBuildTab");
        offHandSword = root.Q<Button>("invOffHandSword");
        offHandSword.clicked += () =>
        {
            choosingOffHand = !choosingOffHand;
            Refresh();
        };
        bagTab.clicked += () => ShowBuild(false);
        buildTab.clicked += () => ShowBuild(true);
        buildSheet = new BuildSheet(buildContent, () =>
        {
            hero.RefreshStats();
            SaveGame.Save();
            Refresh();
        });
        level = root.Q<Label>("invLevel");
        xp = root.Q<Label>("invXp");
        hp = root.Q<Label>("invHp");
        attack = root.Q<Label>("invAttack");
        damageReduction = root.Q<Label>("invDamageReduction");
        criticalChance = root.Q<Label>("invCriticalChance");
        attackSpeed = root.Q<Label>("invAttackSpeed");
        healthRegen = root.Q<Label>("invHealthRegen");
        gold = root.Q<Label>("invGold");
        grid = new ItemGrid(panel, root.Q("invSlots"), root.Q("invTip"), sprites, "invSlot", ClickSlot);
        BuildEquipment(root.Q("invEquipment"));
        panel.style.display = DisplayStyle.None;
    }

    void ShowBuild(bool visible)
    {
        showingBuild = visible;
        choosingOffHand = false;
        bagContent.style.display = visible ? DisplayStyle.None : DisplayStyle.Flex;
        buildContent.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        bagTab.EnableInClassList("menu-item--on", !visible);
        buildTab.EnableInClassList("menu-item--on", visible);
        if (visible) grid.Hover(null);
        else buildSheet.Deselect();
        Refresh();
    }

    void BuildEquipment(VisualElement container)
    {
        container.Clear();
        for (int i = 0; i < Equipment.Length; i++)
        {
            var (slot, name, label, silhouette) = Equipment[i];
            var cell = new VisualElement { pickingMode = PickingMode.Ignore };
            cell.AddToClassList("inv-equipment-cell");
            var frame = worn[i] = new VisualElement { name = name };
            frame.AddToClassList("inv-slot");
            if (silhouette != null) frame.AddToClassList(silhouette);
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("inv-icon");
            frame.Add(icon);
            cell.Add(frame);
            var caption = new Label(label) { pickingMode = PickingMode.Ignore };
            caption.AddToClassList("inv-equipment-label");
            cell.Add(caption);
            container.Add(cell);
            grid.Bind(frame, () => Session.Inventory.Equipped(slot), _ => ClickWorn(slot));
        }
    }

    public void Open()
    {
        if (IsOpen || hero == null || !hero.CanAct) return; // not mid-swing, rolling, dead, over another panel or travelling
        IsOpen = true;
        panel.style.display = DisplayStyle.Flex;
        UiLock.Take(this, Close);
        ShowBuild(false);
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

    /// <summary>Wears a bag item, preferring an empty ring slot. Shift can target the second ring or hand.</summary>
    public void ClickSlot(int slot) => ClickSlot(slot, false);

    public void ClickSlot(int slot, bool secondary)
    {
        var bag = Session.Inventory;
        if (bag[slot] is not ItemStack stack) return;
        var progress = Session.Progression;
        bool allowDual = progress.Build.Knows(PassiveAbility.DualWield);
        bool dualSword = Items.IsDualSword(stack.Item);
        if (choosingOffHand && !dualSword)
        {
            GetComponent<Hud>().Warn("Çantadan tek elli bir kılıç seç");
            return;
        }
        if (!Stats.MeetsWeaponRequirements(progress, stack.Item))
        {
            int agility = Stats.RequiredAgility(stack.Item);
            GetComponent<Hud>().Warn(agility > 0 ? $"{agility} Çeviklik gerekiyor" : $"{Stats.RequiredStrength(stack.Item)} Güç gerekiyor");
            return;
        }
        var target = choosingOffHand || (secondary && allowDual && dualSword)
            ? EquipmentSlot.OffHand : Items.Get(stack.Item).Slot;
        if (target is EquipmentSlot hand && !bag.CanEquipHands(stack.Item, hand, allowDual: allowDual))
        {
            string warning = hand == EquipmentSlot.MainHand ? "Önce ikinci eli boşalt" :
                dualSword ? "Ana ele tek elli bir kılıç tak" : "Büyük kılıç iki eli kaplıyor";
            GetComponent<Hud>().Warn(warning);
            return;
        }
        bool equipped = target switch
        {
            EquipmentSlot.MainHand or EquipmentSlot.OffHand => bag.Equip(slot, target.Value, allowDual: allowDual),
            EquipmentSlot.Ring1 when secondary => bag.Equip(slot, EquipmentSlot.Ring2),
            _ => bag.Equip(slot),
        };
        if (!equipped) return;
        choosingOffHand = false;
        Changed();
    }

    public void ClickWorn(ItemKind kind)
    {
        if (kind == ItemKind.Weapon) ClickWorn(EquipmentSlot.MainHand);
        else if (kind == ItemKind.Armor) ClickWorn(EquipmentSlot.Chest);
    }

    /// <summary>The worn item goes to the first free bag slot. A full bag keeps it equipped.</summary>
    public void ClickWorn(EquipmentSlot slot)
    {
        var bag = Session.Inventory;
        if (bag.Equipped(slot) == null) return;
        if (slot == EquipmentSlot.MainHand && bag.PrimaryStyle == WeaponStyle.DualWield)
        {
            GetComponent<Hud>().Warn("Önce ikinci eli boşalt");
            return;
        }
        if (bag.Unequip(slot)) Changed();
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
        if (showingBuild)
        {
            buildSheet.Refresh();
            return;
        }
        var bag = Session.Inventory;
        var progress = Session.Progression;
        bool allowDual = progress.Build.Knows(PassiveAbility.DualWield);
        bool canChooseOffHand = allowDual && bag.CanEquipHands(ItemId.IronSword, EquipmentSlot.OffHand, allowDual: true);
        if (!canChooseOffHand) choosingOffHand = false;
        offHandSword.style.display = allowDual ? DisplayStyle.Flex : DisplayStyle.None;
        offHandSword.SetEnabled(canChooseOffHand);
        offHandSword.text = choosingOffHand ? "Çantadan kılıç seç" : "İkinci ele kılıç tak";
        offHandSword.EnableInClassList("menu-item--on", choosingOffHand);
        for (int i = 0; i < Equipment.Length; i++)
        {
            var item = bag.Equipped(Equipment[i].slot);
            grid.Show(worn[i], item);
            worn[i].EnableInClassList("inv-empty", item == null);
        }
        level.text = "Sv " + progress.Level;
        xp.text = progress.AtMaxLevel ? "XP max" : $"XP {progress.Xp}/{progress.XpToNext}";
        hp.text = $"Can {hero.Health.Current}/{hero.Health.Max}";
        attack.text = "Saldırı " + Stats.Attack(progress, bag);
        damageReduction.text = "Hasar azaltma " + Stats.DamageReduction(progress, bag);
        criticalChance.text = $"Kritik %{Stats.CriticalChance(progress, bag)}";
        attackSpeed.text = $"Saldırı hızı +%{Stats.AttackSpeed(progress, bag)}";
        healthRegen.text = $"Can yenileme {Stats.HealthRegen(bag)}/sn";
        gold.text = Session.Gold.ToString();
        grid.Refresh(); // last: the tooltip reads the worn slots too
    }
}
