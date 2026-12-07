using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// The Skill Path on P. It always opens on the style page: seven circles (one per weapon style) with learned/total counts, a green
// dot on the styles the hero holds now, Dual Wield locked until its passive. A circle opens that style's tree. Esc goes from a
// tree back to the styles, then closes; P closes at any page. A tree shows its nodes (SkillTreeView), the selected one's details
// and a Learn button; node state and the button follow SkillTree.CanLearn. Under the tree the four skill slots, shared by every
// style: with a learned active node selected a slot click assigns it (CharacterBuild.Assign moves it out of its old slot), × empties
// a slot. Opens only when the hero can act, holds him (UiLock)
// while open, a hit closes it. Like InventoryPanel it reads Session every frame it is open.
public class SkillPathPanel : MonoBehaviour
{
    [SerializeField] InputActionReference toggle, close;
    [SerializeField] HeroCombat hero;
    [SerializeField] FxSprites sprites; // fallback icons for existing items

    readonly List<(WeaponStyle style, Button button, Label count, VisualElement lockMark)> circles = new();
    readonly List<Label> reqLabels = new();
    readonly Button[] slots = new Button[CharacterBuild.ActiveSlotCount], clearSlots = new Button[CharacterBuild.ActiveSlotCount];
    readonly VisualElement[] slotGlyphs = new VisualElement[CharacterBuild.ActiveSlotCount];
    VisualElement panel, stylePage, treePage, hint, detailReqs;
    Label points, treeTitle, treeInfo, detailName, detailKind, detailText, slotHint;
    Button learn;
    ScrollView treeScroll;
    SkillTreeView view;

    public bool IsOpen { get; private set; }
    /// <summary>The node whose details show. Set while a tree shows (its root when the tree opens), else null.</summary>
    public SkillNode Selected { get; private set; }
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
        treeTitle = root.Q<Label>("spTreeTitle");
        treeInfo = root.Q<Label>("spTreeInfo");
        detailName = root.Q<Label>("spDetailName");
        detailKind = root.Q<Label>("spDetailKind");
        detailText = root.Q<Label>("spDetailText");
        detailReqs = root.Q("spDetailReqs");
        learn = root.Q<Button>("spLearn");
        learn.clicked += LearnSelected;
        root.Q<Button>("spBack").clicked += Back;
        treeScroll = root.Q<ScrollView>("spTreeScroll");
        view = new SkillTreeView(root.Q("spTreeCanvas"), Select);
        slotHint = root.Q<Label>("spSlotHint");
        var strip = root.Q("spSlots");
        strip.Clear();
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i;
            var area = new VisualElement();
            area.AddToClassList("sp-slot");
            slots[i] = BuildSheet.MakeButton($"spAssign{i + 1}", "sp-key", () => ClickSlot(slot));
            slotGlyphs[i] = Child(slots[i], "sp-key-glyph");
            clearSlots[i] = BuildSheet.MakeButton($"spClear{i + 1}", "sp-clear", () => ClearSlot(slot));
            clearSlots[i].text = "×";
            clearSlots[i].tooltip = $"{i + 1}. yuvayı boşalt";
            area.Add(slots[i]);
            area.Add(clearSlots[i]);
            strip.Add(area);
        }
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
        Selected = null;
        stylePage.style.display = style == null ? DisplayStyle.Flex : DisplayStyle.None;
        treePage.style.display = style == null ? DisplayStyle.None : DisplayStyle.Flex;
        hint.style.display = DisplayStyle.None;
        treeScroll.scrollOffset = Vector2.zero; // a tree opens from its top left, not where the last one was left
        if (style is not { } shown) return;
        var progress = Session.Progression;
        treeTitle.text = Name(shown);
        view.Show(shown, progress.Build, Session.Inventory, progress.Level);
        Select(SkillTree.Nodes(shown)[0]);
    }

    /// <summary>Shows the node's details. Only nodes of the tree on show can be picked.</summary>
    public void Select(SkillNode node)
    {
        if (ShownStyle == null || node == null || node.Style != ShownStyle) return;
        Selected = node;
        detailName.text = SkillTreeView.NodeName(node);
        detailKind.text = node.Skill is { } skill ? $"Aktif beceri · bekleme {Cooldown(skill):0.#} sn" : "Pasif";
        // the original skills have no description in code, so theirs stays empty
        detailText.text = node.Skill is { } active ? WeaponSkillCatalog.Find(active)?.Detail : SkillTreeView.PassiveDetail(node.Passive.Value);
        detailText.style.display = string.IsNullOrEmpty(detailText.text) ? DisplayStyle.None : DisplayStyle.Flex;
        detailReqs.Clear();
        reqLabels.Clear();
        var progress = Session.Progression;
        foreach (var _ in SkillTree.Requirements(node, progress.Build, Session.Inventory, progress.Level)) // one row each, worded by RefreshTree
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList("sp-req");
            detailReqs.Add(label);
            reqLabels.Add(label);
        }
        Refresh();
    }

    /// <summary>Spends a point on the selected node when SkillTree allows it; a learn refreshes the hero's stats and saves, as the Character tab did.</summary>
    public void LearnSelected()
    {
        if (Selected == null) return;
        var progress = Session.Progression;
        if (!SkillTree.Learn(Selected, progress.Build, Session.Inventory, progress.Level)) return;
        hero.RefreshStats();
        SaveGame.Save();
        Refresh();
    }

    /// <summary>Puts the selected node's skill in the slot. A passive, or a skill not learned yet, changes nothing.</summary>
    public void ClickSlot(int slot)
    {
        var build = Session.Progression.Build;
        if (Selected?.Skill is not { } skill || build.ActiveSkill(slot) == skill || !build.Assign(slot, skill)) return;
        SaveGame.Save();
        Refresh();
    }

    public void ClearSlot(int slot)
    {
        var build = Session.Progression.Build;
        if (build.ActiveSkill(slot) == null || !build.Assign(slot, null)) return;
        SaveGame.Save();
        Refresh();
    }

    static float Cooldown(Skill skill) => WeaponSkillCatalog.Find(skill)?.Cooldown ?? HeroCombat.LegacySkillCooldowns[(int)skill];

    static string RequirementText(Requirement requirement) => requirement.Kind switch
    {
        RequirementKind.Style => $"{SentenceName((WeaponStyle)requirement.Value)} kuşanılmalı",
        RequirementKind.Level => $"Seviye {requirement.Value}",
        RequirementKind.Mastery => $"Ustalık {requirement.Value}",
        RequirementKind.Parent => SkillTreeView.NodeName(requirement.Node),
        RequirementKind.DualWield => "Çift Kılıç pasifi",
        _ => "Beceri puanı",
    };

    // "Tek Elli Kılıç" in the middle of a sentence
    static string SentenceName(WeaponStyle style) => Name(style).Substring(0, 1) + Name(style).Substring(1).ToLowerInvariant();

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
        RefreshSlots(progress.Build);
        if (Selected != null) RefreshTree(progress);
    }

    // a slot takes the selected node only when it is a learned active skill
    void RefreshSlots(CharacterBuild build)
    {
        Skill? pick = Selected?.Skill is { } skill && build.Knows(skill) ? skill : null;
        slotHint.text = pick is { } named ? $"{BuildSheet.SkillLabel(named)} için bir yuva seç." : "Öğrenilmiş bir aktif beceriyi seç, sonra yuvasına tıkla.";
        for (int i = 0; i < slots.Length; i++)
        {
            var assigned = build.ActiveSkill(i);
            slots[i].text = $"{i + 1} {(assigned is { } shown ? ShortName(shown) : "Boş")}";
            slots[i].tooltip = $"{i + 1}. yuva · {(assigned is { } full ? BuildSheet.SkillLabel(full) : "Boş")}";
            slots[i].SetEnabled(pick.HasValue);
            clearSlots[i].SetEnabled(assigned.HasValue);
            slotGlyphs[i].style.backgroundImage = assigned is { } icon && BuildSheet.TrySkillIcon(icon, out var texture) ?
                new StyleBackground(texture) : StyleKeyword.None;
        }
    }

    static string ShortName(Skill skill) => WeaponSkillCatalog.Find(skill)?.ShortName ?? skill switch
    {
        Skill.Spin => "Dönüş",
        Skill.Power => "Darbe",
        Skill.GuardBreak => "Kırıcı",
        Skill.GreatCleave => "Süpürüş",
        Skill.KatanaDraw => "Çekiş",
        Skill.RapierThrust => "Dürtüş",
        Skill.DaggerFlurry => "Seri",
        Skill.ShieldBash => "Kalkan",
        Skill.DualCross => "Çapraz",
        _ => BuildSheet.SkillLabel(skill),
    };

    void RefreshTree(Progression progress)
    {
        var build = progress.Build;
        var bag = Session.Inventory;
        view.Refresh(build, bag, progress.Level, Selected);
        treeInfo.text = $"Ustalık {build.MasteryFor(ShownStyle.Value)} · Beceri puanı {build.SkillPoints(progress.Level)}";
        var requirements = SkillTree.Requirements(Selected, build, bag, progress.Level);
        for (int i = 0; i < reqLabels.Count; i++)
        {
            var label = reqLabels[i];
            bool met = requirements[i].Met;
            label.text = (met ? "✓ " : "✗ ") + RequirementText(requirements[i]);
            label.EnableInClassList("sp-req--met", met);
            label.EnableInClassList("sp-req--missing", !met);
        }
        bool learned = Selected.IsLearned(build);
        learn.text = learned ? "Öğrenildi" : "Öğren (1 puan)";
        learn.SetEnabled(SkillTree.CanLearn(Selected, build, bag, progress.Level));
    }
}
