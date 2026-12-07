using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// The Skill Path on P. It always opens on the style page: seven circles (one per weapon style) with learned/total counts, a green
// dot on the styles the hero holds now, Dual Wield locked until its passive. A circle opens that style's tree. Esc goes from a
// tree back to the styles, then closes; P closes at any page. Opens only when the hero can act, holds him (UiLock) while open,
// a hit closes it. Like InventoryPanel it reads Session every frame it is open.
public class SkillPathPanel : MonoBehaviour
{
    [SerializeField] InputActionReference toggle, close;
    [SerializeField] HeroCombat hero;
    [SerializeField] FxSprites sprites; // fallback icons for existing items

    readonly List<(WeaponStyle style, Button button, Label count, VisualElement lockMark)> circles = new();
    VisualElement panel, stylePage, treePage, hint;
    Label points;

    public bool IsOpen { get; private set; }
    /// <summary>The style whose tree is shown. Null: the style page.</summary>
    public WeaponStyle? ShownStyle { get; private set; }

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
        panel = root.Q("skillPath");
        stylePage = root.Q("spStylePage");
        treePage = root.Q("spTreePage");
        hint = root.Q("spHint");
        points = root.Q<Label>("spPoints");
        var row = root.Q("spStyles");
        row.Clear();
        circles.Clear();
        foreach (var style in SkillTree.Styles)
        {
            var button = new Button { name = "spStyle" + style, focusable = false };
            button.AddToClassList("sp-style");
            button.clicked += () => ShowStyle(style);
            var ring = Child(button, "sp-ring");
            AddIcons(ring, style);
            var nameRow = Child(button, "sp-name-row");
            Child(nameRow, "sp-dot");
            var label = new Label(Name(style)) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("sp-name");
            nameRow.Add(label);
            var count = new Label { name = "spStyleCount" + style, pickingMode = PickingMode.Ignore };
            count.AddToClassList("sp-count");
            button.Add(count);
            var lockMark = Child(button, "sp-lock"); // on the button, not the ring: the locked ring is dimmed, the mark is not
            Child(lockMark, "sp-lock-shackle");
            Child(lockMark, "sp-lock-body");
            row.Add(button);
            circles.Add((style, button, count, lockMark));
        }
        ShowPage(null);
        panel.style.display = DisplayStyle.None;
    }

    static VisualElement Child(VisualElement parent, string className)
    {
        var child = new VisualElement { pickingMode = PickingMode.Ignore };
        child.AddToClassList(className);
        parent.Add(child);
        return child;
    }

    // dual wield: two swords crossed, the left one mirrored
    void AddIcons(VisualElement ring, WeaponStyle style)
    {
        var icon = EquipmentArt.Icon(ItemInstance.Standard(IconItem(style)), sprites);
        for (int i = 0; i < (style == WeaponStyle.DualWield ? 2 : 1); i++)
        {
            var el = Child(ring, "sp-icon");
            el.style.backgroundImage = icon != null ? new StyleBackground(icon) : StyleKeyword.None;
            if (style == WeaponStyle.DualWield) el.AddToClassList(i == 0 ? "sp-icon--left" : "sp-icon--right");
        }
    }

    static ItemId IconItem(WeaponStyle style) => style switch
    {
        WeaponStyle.Greatsword => ItemId.GuardGreatsword,
        WeaponStyle.Katana => ItemId.GuardKatana,
        WeaponStyle.Rapier => ItemId.GuardRapier,
        WeaponStyle.Dagger => ItemId.GuardDagger,
        WeaponStyle.Shield => ItemId.GuardShield,
        _ => ItemId.SteelSword, // one-handed, and the pair for dual wield
    };

    static string Name(WeaponStyle style) => style switch
    {
        WeaponStyle.DualWield => "Çift Kılıç",
        WeaponStyle.Greatsword => "Büyük Kılıç",
        WeaponStyle.Katana => "Katana",
        WeaponStyle.Rapier => "Raşpiyer",
        WeaponStyle.Dagger => "Hançer",
        WeaponStyle.Shield => "Kalkan",
        _ => "Tek Elli Kılıç",
    };

    /// <summary>The Dual Wield passive (in the one-handed tree) opens the dual tree.</summary>
    static bool Locked(WeaponStyle style) => style == WeaponStyle.DualWield && !Session.Progression.Build.Knows(PassiveAbility.DualWield);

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
            panel.style.display = DisplayStyle.None;
            ShowPage(null);
        }
        UiLock.Release(this);
    }

    /// <summary>Opens the style's tree. A locked style stays on the style page and says why.</summary>
    public void ShowStyle(WeaponStyle style)
    {
        if (Locked(style)) hint.style.display = DisplayStyle.Flex;
        else ShowPage(style);
    }

    /// <summary>From a tree to the style page.</summary>
    public void Back() => ShowPage(null);

    void ShowPage(WeaponStyle? style)
    {
        ShownStyle = style;
        stylePage.style.display = style == null ? DisplayStyle.Flex : DisplayStyle.None;
        treePage.style.display = style == null ? DisplayStyle.None : DisplayStyle.Flex;
        hint.style.display = DisplayStyle.None;
    }

    void Update()
    {
        if (toggle != null && toggle.action.WasPressedThisFrame())
        {
            if (IsOpen) Close();
            else Open(); // the P that just closed it is refused: UiLock holds for the rest of that frame
        }
        else if (IsOpen && close != null && close.action.WasPressedThisFrame())
        {
            if (ShownStyle != null) Back();
            else Close();
        }
        if (IsOpen) Refresh();
    }

    void Refresh()
    {
        var progress = Session.Progression;
        foreach (var (style, button, count, lockMark) in circles)
        {
            bool locked = Locked(style);
            count.text = $"{SkillTree.LearnedCount(style, progress.Build)} / {SkillTree.Nodes(style).Count}";
            button.EnableInClassList("sp-style--held", Session.Inventory.SupportsStyle(style));
            button.EnableInClassList("sp-style--locked", locked);
            lockMark.style.display = locked ? DisplayStyle.Flex : DisplayStyle.None;
        }
        points.text = $"Seviye {progress.Level} · Beceri puanı {progress.Build.SkillPoints(progress.Level)}";
    }
}
