using System.Linq;
using Game.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// The Professions panel on K: one row per main-profession slot (name, skill bar, "Bırak", or "Boş yuva"), the gathering bar under
// them, then for each profession the hero holds a heading with its name over the recipes he knows by group ("Bakır", "Demir", "Ayaz", "Usta" / "Deri", "İpek", "Kürk", "Usta") with each name in its difficulty colour (Crafting.Color).
// "Bırak" asks first in the panel; only the confirm drops the profession and saves (taught recipes stay, ProfessionBook.Drop).
// Opens only when the hero can act, holds him (UiLock) while open, a hit closes it. Nothing changes while it is open except
// through it, so it reads Session on Open and after a drop, not every frame.
public class ProfessionsPanel : MonoBehaviour
{
    [SerializeField] InputActionReference toggle, close;
    [SerializeField] HeroCombat hero;

    sealed class Meter
    {
        public Label Name, Value;
        public VisualElement Bar, Fill;
        public Button Drop; // slots only

        public void Set(int skill, int max, bool shown)
        {
            var display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            Bar.style.display = Value.style.display = display;
            if (Drop != null) Drop.style.display = display;
            Value.text = $"{skill}/{max}";
            Fill.style.width = Length.Percent(100f * skill / max);
        }
    }

    readonly Meter[] slots = new Meter[Tuning.MainProfessionSlots];
    Meter gather;
    VisualElement panel, confirm;
    ScrollView recipes;
    Label confirmText;
    Profession? pending;

    public bool IsOpen { get; private set; }

    void OnEnable()
    {
        if (toggle != null) toggle.action.Enable();
        if (close != null) close.action.Enable();
    }

    void Start() => Attach(GetComponent<UIDocument>().rootVisualElement); // after every OnEnable: the UIDocument's tree is built

    void OnDisable()
    {
        if (toggle != null) toggle.action.Disable();
        if (close != null) close.action.Disable();
        Close();
    }

    public void Attach(VisualElement root)
    {
        panel = root.Q("professions");
        recipes = root.Q<ScrollView>("pfRecipes");
        confirm = root.Q("pfConfirm");
        confirmText = root.Q<Label>("pfConfirmText");
        root.Q<Button>("pfCancel").clicked += CancelDrop;
        root.Q<Button>("pfConfirmDrop").clicked += ConfirmDrop;
        var strip = root.Q("pfSlots");
        strip.Clear();
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i;
            var row = Child(strip, null, "pf-row");
            slots[i] = AddMeter(row, i.ToString(), "pf-fill");
            slots[i].Drop = BuildSheet.MakeButton($"pfDrop{i}", "pf-drop", () => { if (slot < Session.Crafts.Main.Count) AskDrop(Session.Crafts.Main[slot]); });
            slots[i].Drop.text = "Bırak";
            row.Add(slots[i].Drop);
        }
        var gatherRow = root.Q("pfGather");
        gatherRow.Clear();
        gather = AddMeter(gatherRow, "Gather", "pf-fill pf-fill--gather");
        gather.Name.text = "Toplama";
        confirm.style.display = DisplayStyle.None;
        panel.style.display = DisplayStyle.None;
    }

    static VisualElement Child(VisualElement parent, string name, string classes, string text = null)
    {
        var child = text != null ? new Label(text) : new VisualElement();
        child.name = name;
        child.pickingMode = PickingMode.Ignore;
        foreach (var c in classes.Split(' ')) child.AddToClassList(c);
        parent.Add(child);
        return child;
    }

    static Meter AddMeter(VisualElement row, string key, string fillClasses)
    {
        var meter = new Meter { Name = (Label)Child(row, $"pfName{key}", "pf-name", "") };
        meter.Bar = Child(row, $"pfBar{key}", "pf-bar");
        meter.Fill = Child(meter.Bar, $"pfFill{key}", fillClasses);
        meter.Value = (Label)Child(row, $"pfValue{key}", "pf-value", "");
        return meter;
    }

    public void Open()
    {
        if (IsOpen || hero == null || !hero.CanAct) return; // not mid-swing, rolling, dead, over another panel or travelling
        IsOpen = true;
        panel.style.display = DisplayStyle.Flex;
        UiLock.Take(this, Close);
        recipes.scrollOffset = Vector2.zero; // the list opens from its top, not where it was left
        Refresh();
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        if (panel != null)
        {
            CancelDrop();
            panel.style.display = DisplayStyle.None;
        }
        UiLock.Release(this);
    }

    /// <summary>Shows the confirm for a held profession; one not held asks nothing.</summary>
    public void AskDrop(Profession profession)
    {
        if (!Session.Crafts.Has(profession)) return;
        pending = profession;
        confirmText.text = $"{Trainer.Name(profession)} ustalığın ({Session.Crafts.Skill(profession)}) silinecek";
        confirm.style.display = DisplayStyle.Flex;
    }

    public void CancelDrop()
    {
        pending = null;
        confirm.style.display = DisplayStyle.None;
    }

    /// <summary>Drops the profession the confirm asked about and saves; with no question open, nothing.</summary>
    public void ConfirmDrop()
    {
        if (pending is not { } profession) return;
        Session.Crafts.Drop(profession);
        SaveGame.Save();
        CancelDrop();
        Refresh();
    }

    void Update()
    {
        if (toggle != null && toggle.action.WasPressedThisFrame())
        {
            if (IsOpen) Close();
            else Open(); // the K that just closed it is refused: UiLock holds for the rest of that frame
        }
        else if (IsOpen && close != null && close.action.WasPressedThisFrame()) Close();
    }

    void Refresh()
    {
        var crafts = Session.Crafts;
        for (int i = 0; i < slots.Length; i++)
        {
            bool held = i < crafts.Main.Count;
            slots[i].Name.text = held ? Trainer.Name(crafts.Main[i]) : "Boş yuva";
            slots[i].Name.EnableInClassList("pf-name--empty", !held);
            slots[i].Set(held ? crafts.Skill(crafts.Main[i]) : 0, Tuning.ProfessionSkillMax, held);
        }
        gather.Set(Session.GatherSkill, Tuning.GatherSkillMax, true);

        recipes.Clear();
        foreach (var profession in crafts.Main)
        {
            int skill = crafts.Skill(profession);
            Child(recipes, null, "build-heading pf-group pf-profession", Trainer.Name(profession));
            var known = Recipes.All.Where(r => r.Profession == profession && crafts.Knows(r.Id)).OrderBy(r => r.GroupOrder).ThenBy(r => r.Level);
            foreach (var group in known.GroupBy(r => r.Group))
            {
                Child(recipes, null, "build-heading pf-group", group.Key);
                foreach (var recipe in group)
                    Child(recipes, null, "pf-recipe", recipe.Name).style.color = (Color)Tint(recipe.Level, skill);
            }
        }
    }

    /// <summary>A recipe's colour in both lists: grey while the skill is below its level (it cannot be made yet).</summary>
    internal static Color32 Tint(int level, int skill) => Tint(skill < level ? CraftColor.Gray : Crafting.Color(level, skill));

    internal static Color32 Tint(CraftColor color) => color switch
    {
        CraftColor.Orange => new Color32(0xFF, 0x8C, 0x3C, 255),
        CraftColor.Yellow => new Color32(0xF0, 0xDC, 0x50, 255),
        CraftColor.Green => new Color32(0x6E, 0xC8, 0x6E, 255),
        _ => new Color32(0x96, 0x96, 0x96, 255),
    };
}
