using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// A crafting station's panel (CraftStation, E: "Örs" at the anvil, "Tezgah" at the cutting bench) and a trainer's (Tunç's or Sırma's
// "Tarifler"). Both list only their own profession's recipes. Left, the recipes: at a station the known ones by
// group in their difficulty colour (ProfessionsPanel.Tint); at the trainer every one he sells, grey with "Ustalık L" below the
// skill, "Biliniyor" once known. Right, the picked one: its item (icon, tooltip), what it takes ("Bakır külçesi 3/4", red when
// short), at the anvil the guiding-material slot (a click takes the bag's next one, then none) and an ingot batch's −/+, then the
// button: "Üret" (greyed with the reason while Crafting.Check refuses; it closes the panel and the hero works, HeroCraft) or
// "Öğren (N altın)" (Trainer.Buy; a refusal warns) with the hero's gold under it. A recipe above the skill is grey in both modes. Lifecycle as ProfessionsPanel: holds the hero (UiLock), Esc or a hit closes it.
public class CraftPanel : MonoBehaviour
{
    [SerializeField] InputActionReference close;
    [SerializeField] HeroCombat hero;
    [SerializeField] FxSprites sprites; // item icons by ItemId

    VisualElement panel, output, needs, guideRow, guideSlot, countRow, goldRow;
    ScrollView list; // the recipes scroll: all 39 do not fit; rows live in its content container
    Label title, recipeName, guideText, count, reason, gold;
    Button make;
    ItemGrid grid;
    CraftStation station; // the one the panel was opened at; null at the trainer
    Profession profession; // whose recipes it lists: the station's or the trainer's
    bool scrollToSelected; // set by Select: the next Refresh brings the picked row into view (a −/+ or a buy leaves the scrolling alone)

    public bool IsOpen { get; private set; }
    public RecipeId? Selected { get; private set; }
    public int Count { get; private set; } = 1;
    public ItemId? Guide { get; private set; }

    bool AtTrainer => station == null;

    void OnEnable()
    {
        if (close != null) close.action.Enable();
    }

    void Start() => Attach(GetComponent<UIDocument>().rootVisualElement); // after every OnEnable: the UIDocument's tree is built

    void OnDisable()
    {
        if (close != null) close.action.Disable();
        Close();
    }

    public void Attach(VisualElement root)
    {
        panel = root.Q("craft");
        title = root.Q<Label>("crTitle");
        list = root.Q<ScrollView>("crList");
        output = root.Q("crOut");
        recipeName = root.Q<Label>("crName");
        needs = root.Q("crNeeds");
        guideRow = root.Q("crGuideRow");
        guideSlot = root.Q("crGuide");
        guideText = root.Q<Label>("crGuideText");
        countRow = root.Q("crCountRow");
        count = root.Q<Label>("crCount");
        reason = root.Q<Label>("crReason");
        goldRow = root.Q("crGoldRow");
        gold = root.Q<Label>("crGold");
        make = root.Q<Button>("crMake");
        make.clicked += () => { if (AtTrainer) Learn(); else Make(); };
        root.Q<Button>("crLess").clicked += () => Step(-1);
        root.Q<Button>("crMore").clicked += () => Step(1);
        // the bag grid it builds is never shown: the panel only wants its icons and tooltip
        grid = new ItemGrid(panel, new VisualElement(), root.Q("crTip"), sprites, "crBag", (_, _) => { });
        grid.Bind(output, () => Selected is RecipeId id ? ItemInstance.Standard(Recipes.Get(id).Output) : (ItemInstance?)null, _ => { });
        grid.Bind(guideSlot, () => Guide is ItemId g ? ItemInstance.Standard(g) : (ItemInstance?)null, _ => NextGuide());
        panel.style.display = DisplayStyle.None;
    }

    /// <summary>E on the anvil or the bench: refused unless the hero can act.</summary>
    public void OpenStation(CraftStation at)
    {
        if (IsOpen || hero == null || !hero.CanAct) return;
        station = at;
        profession = at.profession;
        Open(at.profession == Profession.Tailoring ? "Tezgah" : "Örs");
    }

    /// <summary>A trainer's "Tarifler": no CanAct check, the dialog it comes from let go of the hero this very frame (as ShopPanel).</summary>
    public void OpenTrainer(Profession of)
    {
        if (IsOpen) return;
        station = null;
        profession = of;
        Open("Tarifler");
    }

    void Open(string heading)
    {
        IsOpen = true;
        title.text = heading;
        panel.style.display = DisplayStyle.Flex;
        UiLock.Take(this, Close);
        Selected = null;
        list.scrollOffset = Vector2.zero; // a list opens from its top, not where the last one was left
        if (Listed().FirstOrDefault() is RecipeDef first) Select(first.Id);
        else Refresh();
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

    /// <summary>Picks a recipe: one item, no guide.</summary>
    public void Select(RecipeId id)
    {
        Selected = id;
        scrollToSelected = true;
        Count = 1;
        Guide = null;
        Refresh();
    }

    /// <summary>The guide slot's click: the bag's next guiding material after the current one, after the last one none.</summary>
    public void NextGuide()
    {
        if (AtTrainer || Selected is not RecipeId id || Recipes.Get(id).IsSmelt) return;
        var bag = Session.Inventory;
        var recipe = Recipes.Get(id);
        var candidates = Enumerable.Range(0, Tuning.InventorySlots).Select(i => bag[i]?.Instance.Id).OfType<ItemId>()
            .Where(g => Crafting.Guides(recipe, g)).Distinct().ToList();
        int at = Guide is ItemId g ? candidates.IndexOf(g) : -1;
        Guide = at + 1 < candidates.Count ? candidates[at + 1] : null;
        Refresh();
    }

    /// <summary>An ingot batch's −/+: 1..Crafting.MaxSmelt(recipe).</summary>
    public void Step(int dir)
    {
        if (AtTrainer || Selected is not RecipeId id || !Recipes.Get(id).IsSmelt) return;
        Count = Mathf.Clamp(Count + dir, 1, Mathf.Max(1, Crafting.MaxSmelt(id)));
        Refresh();
    }

    /// <summary>"Üret": when Crafting.Check allows it, the panel closes and the hero starts working; otherwise nothing changes.</summary>
    public CraftResult Make()
    {
        if (!IsOpen || AtTrainer || Selected is not RecipeId id) return CraftResult.UnknownRecipe;
        var check = Crafting.Check(id, Count, Guide);
        if (check != CraftResult.Ok) return check;
        var at = station;
        Close();
        if (hero.TryGetComponent(out HeroCraft craft)) craft.Begin(at, id, Count, Guide);
        return CraftResult.Ok;
    }

    /// <summary>"Öğren": Trainer.Buy the picked recipe; a refusal warns and changes nothing.</summary>
    public LearnResult Learn()
    {
        if (!IsOpen || !AtTrainer || Selected is not RecipeId id) return LearnResult.NotForSale;
        var result = Trainer.Buy(id);
        if (result == LearnResult.Ok)
        {
            SfxPlayer.Play(SfxId.GoldPickup);
            SaveGame.Save();
        }
        else if (LearnWarning(result) is string text) GetComponent<Hud>().Warn(text);
        Refresh();
        return result;
    }

    /// <summary>Why a craft cannot be made, under "Üret" and over the hotbar; null when there is nothing to say.</summary>
    public static string Reason(CraftResult result) => result switch
    {
        CraftResult.MissingMaterials => "Malzeme eksik",
        CraftResult.InventoryFull => "Envanter dolu",
        CraftResult.SkillTooLow => "Ustalık yetmiyor",
        _ => null,
    };

    static string LearnWarning(LearnResult result) => result switch
    {
        LearnResult.NotEnoughGold => "Altın yetmiyor",
        LearnResult.SkillTooLow => "Ustalık yetmiyor",
        LearnResult.AlreadyKnown => "Bu tarifi biliyorsun",
        _ => null,
    };

    static string GuideText(ItemId? guide) => guide switch
    {
        null => "Yönlendiren malzeme yok",
        ItemId g when Crafting.IsHeart(g) => "Nadirlik en az Nadir",
        ItemId g => Crafting.Guide(g).Value.Stat switch
        {
            ItemStat.Attack => "Saldırı garantili",
            ItemStat.MaxHp => "Can garantili",
            ItemStat.DamageReduction => "Hasar azaltma garantili",
            ItemStat.CriticalChance => "Kritik şansı garantili",
            ItemStat.AttackSpeed => "Saldırı hızı garantili",
            _ => "Can yenilenmesi garantili",
        },
    };

    IEnumerable<RecipeDef> Listed() => AtTrainer
        ? Recipes.All.Where(r => r.Profession == profession && r.Price != null).OrderBy(r => r.Level)
        : Recipes.All.Where(r => r.Profession == profession && Session.Crafts.Knows(r.Id)).OrderBy(r => r.GroupOrder).ThenBy(r => r.Level);

    void Update()
    {
        if (IsOpen && close != null && close.action.WasPressedThisFrame()) Close();
    }

    static Label Child(VisualElement parent, string className, string text)
    {
        var child = new Label(text) { pickingMode = PickingMode.Ignore };
        child.AddToClassList(className);
        parent.Add(child);
        return child;
    }

    static void Show(VisualElement element, bool shown) => element.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

    void Refresh()
    {
        var crafts = Session.Crafts;
        goldRow.style.display = AtTrainer ? DisplayStyle.Flex : DisplayStyle.None;
        gold.text = Session.Gold.ToString();
        list.Clear();
        string group = null;
        VisualElement selectedRow = null;
        foreach (var recipe in Listed())
        {
            if (!AtTrainer && recipe.Group != group)
            {
                group = recipe.Group;
                Child(list, "build-heading", group).AddToClassList("pf-group");
            }
            var id = recipe.Id;
            int skill = crafts.Skill(recipe.Profession);
            bool known = crafts.Knows(id), below = skill < recipe.Level;
            var row = new VisualElement { name = "crRow" + id };
            row.AddToClassList("cr-row");
            row.EnableInClassList("menu-item--on", id == Selected);
            if (id == Selected) selectedRow = row;
            row.RegisterCallback<ClickEvent>(_ => Select(id));
            Child(row, "cr-name", recipe.Name).style.color = (Color)ProfessionsPanel.Tint(recipe.Level, skill);
            Child(row, "cr-note", !AtTrainer ? "" : known ? "Biliniyor" : below ? $"Ustalık {recipe.Level}" : "");
            list.Add(row);
        }
        if (scrollToSelected && selectedRow != null)
            // later, not now: ScrollTo needs the new rows laid out, and the scroll bar sized to them
            list.schedule.Execute(() => { if (list.contentContainer.Contains(selectedRow)) list.ScrollTo(selectedRow); }).ExecuteLater(50);
        scrollToSelected = false;

        needs.Clear();
        if (Selected is not RecipeId picked)
        {
            recipeName.text = reason.text = "";
            grid.Show(output, null);
            Show(guideRow, false);
            Show(countRow, false);
            make.SetEnabled(false);
            return;
        }
        var def = Recipes.Get(picked);
        grid.Show(output, ItemInstance.Standard(def.Output));
        recipeName.text = def.Name;
        foreach (var (item, n) in def.Needs)
        {
            int need = n * (def.IsSmelt ? Count : 1), have = Session.Inventory.Count(item);
            var name = Items.Get(item).Name;
            Child(needs, "cr-need", AtTrainer ? $"{name} ×{need}" : $"{name} {have}/{need}")
                .EnableInClassList("cr-need--missing", !AtTrainer && have < need);
        }
        Show(guideRow, !AtTrainer && !def.IsSmelt);
        grid.Show(guideSlot, Guide is ItemId g ? ItemInstance.Standard(g) : null);
        guideText.text = GuideText(Guide);
        Show(countRow, !AtTrainer && def.IsSmelt);
        count.text = Count.ToString();
        if (AtTrainer)
        {
            make.text = $"Öğren ({def.Price} altın)";
            make.SetEnabled(true);
            reason.text = "";
            return;
        }
        var check = Crafting.Check(picked, Count, Guide);
        make.text = "Üret";
        make.SetEnabled(check == CraftResult.Ok);
        reason.text = Reason(check) ?? "";
    }
}
