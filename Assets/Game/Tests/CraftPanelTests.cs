using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

// v1.6 Task 5: the hero, the HUD with its craft panel, and an anvil beside him (v1.7: and a cutting bench on his other side); HeroCraftTests works on the same set.
// EditMode: UiLock's clock is stepped by hand (frame), HeroCraft is ticked by hand.
public abstract class CraftFixture
{
    const string UxmlPath = "Assets/Game/UI/Hud.uxml";
    protected static readonly Vector3 Home = new Vector3(-720f, 0f, 720f); // away from anything an open scene has at the origin

    GameObject heroGo, hudGo, anvilGo, benchGo;
    protected HeroCombat combat;
    protected HeroCraft craft;
    protected Hud hud;
    protected CraftPanel panel;
    protected CraftStation anvil, bench;
    protected VisualElement root;
    protected int frame;

    [SetUp]
    public void Make()
    {
        Travel.NewRun();
        frame = 1;
        UiLock.Frame = () => frame;
        heroGo = new GameObject("CraftTestHero") { layer = HeroCombat.HeroLayer };
        heroGo.AddComponent<HeroMover>().GetComponent<CharacterController>().radius = 0.25f;
        heroGo.AddComponent<HeroAnimator>();
        heroGo.AddComponent<SpriteFlash>();
        combat = heroGo.AddComponent<HeroCombat>();
        craft = heroGo.AddComponent<HeroCraft>();
        PlaceHero(Home);

        hudGo = new GameObject("CraftTestHud");
        hud = hudGo.AddComponent<Hud>();
        panel = hudGo.AddComponent<CraftPanel>();
        var so = new SerializedObject(panel);
        so.FindProperty("hero").objectReferenceValue = combat;
        so.ApplyModifiedPropertiesWithoutUndo();
        root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath).Instantiate();
        panel.Attach(root);

        anvilGo = new GameObject("CraftTestAnvil");
        anvilGo.transform.position = Home + new Vector3(0.8f, 0f, 0f);
        anvil = anvilGo.AddComponent<CraftStation>();
        anvil.profession = Profession.Smithing;

        benchGo = new GameObject("CraftTestBench");
        benchGo.transform.position = Home + new Vector3(-0.8f, 0f, 0f);
        bench = benchGo.AddComponent<CraftStation>();
        bench.profession = Profession.Tailoring;
    }

    [TearDown]
    public void Clean()
    {
        foreach (var go in new[] { heroGo, hudGo, anvilGo, benchGo }) if (go != null) Object.DestroyImmediate(go);
        HeroCraft.Dice = new System.Random();
        UiLock.Frame = () => Time.frameCount;
        Travel.NewRun(); // Session and UiLock back to nothing
    }

    protected void PlaceHero(Vector3 at)
    {
        var cc = heroGo.GetComponent<CharacterController>();
        cc.enabled = false;
        heroGo.transform.position = at;
        cc.enabled = true;
        Physics.SyncTransforms();
    }

    protected static void Smith(int skill)
    {
        Assert.AreEqual(LearnResult.Ok, Session.Crafts.Learn(Profession.Smithing));
        Session.Crafts.AddSkill(Profession.Smithing, skill - 1);
    }

    protected static void Tailor(int skill)
    {
        Assert.AreEqual(LearnResult.Ok, Session.Crafts.Learn(Profession.Tailoring));
        Session.Crafts.AddSkill(Profession.Tailoring, skill - 1);
    }

    protected static void Give(ItemId id, int count) => Assert.IsTrue(Session.Inventory.TryAdd(id, count));

    protected static void FillBag(int freeSlots)
    {
        while (Enumerable.Range(0, Tuning.InventorySlots).Count(i => Session.Inventory[i] == null) > freeSlots)
            Give(ItemId.SteelSword, 1);
    }

    protected string Text(string name) => root.Q<TextElement>(name).text;
    protected static bool Shown(VisualElement element) => element.style.display.value == DisplayStyle.Flex;
}

public class CraftPanelTests : CraftFixture
{
    static readonly Color32 Orange = new Color32(0xFF, 0x8C, 0x3C, 255), Yellow = new Color32(0xF0, 0xDC, 0x50, 255),
        Green = new Color32(0x6E, 0xC8, 0x6E, 255), Gray = new Color32(0x96, 0x96, 0x96, 255);

    (string, Color32)[] ListRows() => root.Q("crList").Children().Select(e => e is Label heading
        ? (heading.text, default(Color32))
        : (e.Q<Label>(className: "cr-name").text, (Color32)e.Q<Label>(className: "cr-name").style.color.value)).ToArray();

    VisualElement Row(RecipeId id) => root.Q("crList").Children().Single(e => e.name == "crRow" + id);

    string[] Needs() => root.Q("crNeeds").Children().Select(e => ((Label)e).text).ToArray();

    [Test]
    public void AnvilWithoutProfessionWarns()
    {
        anvil.Interact(combat);
        Assert.AreEqual("Önce Demirci Tunç'tan Demirciliği öğren", hud.Warning);
        Assert.IsFalse(panel.IsOpen);
        Assert.IsFalse(UiLock.Taken);

        Smith(1);
        anvil.Interact(combat);
        Assert.IsTrue(panel.IsOpen);
        Assert.IsTrue(Shown(root.Q("craft")));
        Assert.IsTrue(UiLock.Taken, "the hero is held");
        combat.TakeHit(new HitInfo { damage = 1, from = Home });
        Assert.IsFalse(panel.IsOpen, "a hit closes it");
        Assert.IsFalse(UiLock.Taken);
    }

    [Test]
    public void ListsKnownRecipesGroupedAndColoured()
    {
        Smith(35);
        Session.Crafts.Teach(RecipeId.CopperGloves);
        Session.Crafts.Teach(RecipeId.GroveFang);
        panel.OpenStation(anvil);
        var expected = new (string, Color32)[]
        {
            ("Bakır", default),
            ("Bakır külçesi", Gray),
            ("Bakır hançer", Gray),
            ("Bakır eldiven", Gray),
            ("Bakır kılıç", Green),
            ("Bakır kalkan", Yellow),
            ("Demir", default),
            ("Demir külçesi", Orange), // level 35 = skill 35: known on its own
            ("Usta", default),
            ("Koru Dişi", Orange),
        };
        CollectionAssert.AreEqual(expected, ListRows(), "known recipes only, by group then level");
        Assert.AreEqual(RecipeId.CopperIngot, panel.Selected, "the first one is picked");
        Assert.IsTrue(Row(RecipeId.CopperIngot).ClassListContains("menu-item--on"));
        panel.Select(RecipeId.CopperSword);
        Assert.IsFalse(Row(RecipeId.CopperIngot).ClassListContains("menu-item--on"));
        Assert.IsTrue(Row(RecipeId.CopperSword).ClassListContains("menu-item--on"));
        Assert.AreEqual("Bakır kılıç", Text("crName"));
    }

    [Test]
    public void MakeIsDisabledWithReason()
    {
        Smith(1);
        Session.Crafts.Teach(RecipeId.CopperHelmet); // level 12: known, not makeable yet
        panel.OpenStation(anvil);
        var make = root.Q<Button>("crMake");

        panel.Select(RecipeId.CopperDagger);
        CollectionAssert.AreEqual(new[] { "Bakır külçesi 0/2", "Slime jölesi 0/1" }, Needs());
        Assert.IsTrue(root.Q("crNeeds").Children().All(e => e.ClassListContains("cr-need--missing")), "missing in red");
        Assert.IsFalse(make.enabledSelf);
        Assert.AreEqual("Malzeme eksik", Text("crReason"));
        Assert.AreEqual(CraftResult.MissingMaterials, panel.Make());
        Assert.IsTrue(panel.IsOpen, "a refused make changes nothing");

        Give(ItemId.CopperIngot, 3);
        Give(ItemId.SlimeJelly, 1);
        panel.Select(RecipeId.CopperDagger);
        CollectionAssert.AreEqual(new[] { "Bakır külçesi 3/2", "Slime jölesi 1/1" }, Needs());
        Assert.IsFalse(root.Q("crNeeds").Children().Any(e => e.ClassListContains("cr-need--missing")));
        Assert.IsTrue(make.enabledSelf);
        Assert.AreEqual("", Text("crReason"));

        panel.Select(RecipeId.CopperHelmet);
        Assert.IsFalse(make.enabledSelf);
        Assert.AreEqual("Ustalık yetmiyor", Text("crReason"));

        FillBag(0);
        panel.Select(RecipeId.CopperDagger);
        Assert.IsFalse(make.enabledSelf);
        Assert.AreEqual("Envanter dolu", Text("crReason"));
        Assert.AreEqual(CraftResult.InventoryFull, panel.Make());
        Assert.IsNull(craft.Station, "no work started");
        Assert.AreEqual(3, Session.Inventory.Count(ItemId.CopperIngot));
    }

    [Test]
    public void GuideCyclesThroughBagCandidates()
    {
        Smith(1);
        Give(ItemId.SlimeJelly, 2); // an ingredient, not a guide
        Give(ItemId.AlphaMane, 1);
        Give(ItemId.RootCore, 2);
        Give(ItemId.ForestHeart, 1);
        panel.OpenStation(anvil);
        panel.Select(RecipeId.CopperDagger);
        Assert.IsNull(panel.Guide);
        Assert.IsTrue(Shown(root.Q("crGuideRow")));

        panel.NextGuide();
        Assert.AreEqual(ItemId.AlphaMane, panel.Guide);
        Assert.AreEqual("Saldırı garantili", Text("crGuideText"));
        panel.NextGuide();
        Assert.AreEqual(ItemId.RootCore, panel.Guide);
        Assert.AreEqual("Can garantili", Text("crGuideText"));
        panel.NextGuide();
        Assert.AreEqual(ItemId.ForestHeart, panel.Guide);
        Assert.AreEqual("Nadirlik en az Nadir", Text("crGuideText"));
        panel.NextGuide();
        Assert.IsNull(panel.Guide, "after the last one: empty");
        panel.NextGuide();
        Assert.AreEqual(ItemId.AlphaMane, panel.Guide, "and round again");

        panel.Select(RecipeId.CopperIngot);
        Assert.IsNull(panel.Guide, "a new recipe starts without one");
        Assert.IsFalse(Shown(root.Q("crGuideRow")), "no guide for ingots");
        panel.NextGuide();
        Assert.IsNull(panel.Guide);
    }

    // Final review: a heart is never offered for a recipe that already takes one (Koru Dişi); other recipes still get it.
    [Test]
    public void NextGuideSkipsHeartsForAHeartRecipe()
    {
        Smith(30);
        Session.Crafts.Teach(RecipeId.GroveFang);
        Session.Crafts.Teach(RecipeId.CopperKatana);
        Give(ItemId.AlphaMane, 1);
        Give(ItemId.ForestHeart, 2);
        panel.OpenStation(anvil);
        panel.Select(RecipeId.GroveFang);
        panel.NextGuide();
        Assert.AreEqual(ItemId.AlphaMane, panel.Guide);
        panel.NextGuide();
        Assert.IsNull(panel.Guide, "no heart for Koru Dişi");
        panel.Select(RecipeId.CopperKatana);
        panel.NextGuide();
        panel.NextGuide();
        Assert.AreEqual(ItemId.ForestHeart, panel.Guide, "the katana takes one");
    }

    // Final review: a recipe above the skill (a master recipe dropped early) is grey, not orange; the anvil shows no gold.
    [Test]
    public void RecipeAboveSkillIsGrey()
    {
        Smith(5);
        Session.Crafts.Teach(RecipeId.GroveFang);
        panel.OpenStation(anvil);
        Assert.AreEqual(Gray, (Color32)Row(RecipeId.GroveFang).Q<Label>(className: "cr-name").style.color.value);
        Assert.AreEqual(Orange, (Color32)Row(RecipeId.CopperDagger).Q<Label>(className: "cr-name").style.color.value);
        Assert.IsFalse(Shown(root.Q("crGoldRow")), "no gold at the anvil");
    }

    [Test]
    public void SmeltCountIsClamped()
    {
        Smith(1);
        Give(ItemId.CopperOre, 7);
        panel.OpenStation(anvil);
        panel.Select(RecipeId.CopperIngot);
        Assert.IsTrue(Shown(root.Q("crCountRow")));
        Assert.AreEqual(1, panel.Count);
        panel.Step(-1);
        Assert.AreEqual(1, panel.Count);
        for (int i = 0; i < 5; i++) panel.Step(1);
        Assert.AreEqual(3, panel.Count, "7 ore smelt 3 ingots");
        Assert.AreEqual("3", Text("crCount"));
        CollectionAssert.AreEqual(new[] { "Bakır cevheri 7/6" }, Needs());
        panel.Step(-1);
        Assert.AreEqual(2, panel.Count);

        panel.Select(RecipeId.CopperDagger);
        Assert.AreEqual(1, panel.Count);
        Assert.IsFalse(Shown(root.Q("crCountRow")), "one item at a time");
        panel.Step(1);
        Assert.AreEqual(1, panel.Count);
    }

    // An iron batch is bounded by the iron ore in the bag, not the copper ore beside it.
    [Test]
    public void IronSmeltCountFollowsIronOre()
    {
        Smith(35);
        Give(ItemId.CopperOre, 10);
        Give(ItemId.IronOre, 4);
        panel.OpenStation(anvil);
        panel.Select(RecipeId.IronIngot);
        for (int i = 0; i < 5; i++) panel.Step(1);
        Assert.AreEqual(2, panel.Count, "4 iron ore smelt 2 ingots");
        CollectionAssert.AreEqual(new[] { "Demir cevheri 4/4" }, Needs());
    }

    // Review focus 5: with every recipe known the headings read Bakır, Demir, Ayaz, Usta, each once, and every row sits under its own.
    [Test]
    public void GroupsAppearOnceInMetalOrder()
    {
        Smith(100);
        foreach (var recipe in Recipes.All) Session.Crafts.Teach(recipe.Id);
        panel.OpenStation(anvil);
        var children = root.Q("crList").Children().ToList();
        CollectionAssert.AreEqual(new[] { "Bakır", "Demir", "Ayaz", "Usta" }, children.OfType<Label>().Select(l => l.text));
        string heading = null;
        int last = 0;
        foreach (var child in children)
        {
            if (child is Label label) { heading = label.text; last = 0; continue; }
            var recipe = Recipes.All.Single(r => "crRow" + r.Id == child.name);
            Assert.AreEqual(heading, recipe.Group, recipe.Id.ToString());
            Assert.GreaterOrEqual(recipe.Level, last, "by level inside the group: " + recipe.Id);
            last = recipe.Level;
        }
        CollectionAssert.AreEqual(new[] { "crRow" + RecipeId.GroveFang, "crRow" + RecipeId.MirageCutter, "crRow" + RecipeId.CrownBreaker }, children.Skip(children.Count - 3).Select(e => e.name));
    }

    // Fix round 1: 39 recipes do not fit the panel, so the list is a ScrollView and every row sits in its content.
    [Test]
    public void ListIsAScrollViewHoldingEveryKnownRecipe()
    {
        Smith(100);
        foreach (var recipe in Recipes.All) Session.Crafts.Teach(recipe.Id);
        var scroll = root.Q<ScrollView>("crList");
        Assert.IsNotNull(scroll, "crList is a ScrollView");
        Assert.AreEqual(ScrollViewMode.Vertical, scroll.mode);
        Assert.AreEqual(ScrollerVisibility.Hidden, scroll.horizontalScrollerVisibility, "no horizontal bar: long names are cut short, never widen the list");

        panel.OpenStation(anvil);
        CollectionAssert.AreEquivalent(Recipes.All.Where(r => r.Profession == Profession.Smithing).Select(r => "crRow" + r.Id), scroll.contentContainer.Query(className: "cr-row").ToList().Select(e => e.name), "the anvil: all 39 known (the tailor's are for the bench)");
        scroll.scrollOffset = new Vector2(0f, 80f); // the sticks-without-layout trick of the skill tree test
        panel.Close();
        frame++;

        panel.OpenTrainer(Profession.Smithing);
        var sold = Recipes.All.Where(r => r.Profession == Profession.Smithing && r.Price != null).Select(r => "crRow" + r.Id);
        CollectionAssert.AreEquivalent(sold, scroll.contentContainer.Query(className: "cr-row").ToList().Select(e => e.name), "the trainer: everything he sells");
        Assert.AreEqual(Vector2.zero, scroll.scrollOffset, "opened from the top");
    }

    [Test]
    public void TrainerSellsIronBySkill()
    {
        Smith(40);
        Session.AddGold(200); // enough for the helmet (75) after the dagger (60): only the skill stands in the way
        panel.OpenTrainer(Profession.Smithing);
        panel.Select(RecipeId.IronDagger); // level 36
        Assert.AreEqual("Öğren (60 altın)", Text("crMake"));
        Assert.AreEqual(LearnResult.Ok, panel.Learn());
        Assert.AreEqual(140, Session.Gold);
        Assert.IsTrue(Session.Crafts.Knows(RecipeId.IronDagger));
        panel.Select(RecipeId.IronHelmet); // level 47
        Assert.AreEqual(LearnResult.SkillTooLow, panel.Learn());
        Assert.AreEqual("Ustalık yetmiyor", hud.Warning);
        Assert.IsFalse(Session.Crafts.Knows(RecipeId.IronHelmet));
        Assert.AreEqual(140, Session.Gold, "a refused buy costs nothing");
    }

    [Test]
    public void TrainerSellsAndWarns()
    {
        Smith(10);
        Session.AddGold(15);
        panel.OpenTrainer(Profession.Smithing);
        Assert.IsTrue(panel.IsOpen);
        Assert.IsTrue(Shown(root.Q("crGoldRow")), "the trainer shows the gold");
        Assert.AreEqual("15", Text("crGold"));
        var sold = Recipes.All.Where(r => r.Profession == Profession.Smithing && r.Price != null).OrderBy(r => r.Level).ToArray();
        CollectionAssert.AreEqual(sold.Select(r => "crRow" + r.Id), root.Q("crList").Children().Select(e => e.name));
        string Note(RecipeId id) => Row(id).Q<Label>(className: "cr-note").text;
        Assert.AreEqual("Ustalık 12", Note(RecipeId.CopperHelmet));
        Assert.AreEqual(Gray, (Color32)Row(RecipeId.CopperHelmet).Q<Label>(className: "cr-name").style.color.value);
        Assert.AreEqual("", Note(RecipeId.CopperGloves));
        Assert.IsFalse(Shown(root.Q("crGuideRow")));
        Assert.IsFalse(Shown(root.Q("crCountRow")));

        panel.Select(RecipeId.CopperHelmet);
        Assert.AreEqual(LearnResult.SkillTooLow, panel.Learn());
        Assert.AreEqual("Ustalık yetmiyor", hud.Warning);

        panel.Select(RecipeId.CopperGloves);
        Assert.AreEqual("Öğren (20 altın)", Text("crMake"));
        Assert.AreEqual(LearnResult.NotEnoughGold, panel.Learn());
        Assert.AreEqual("Altın yetmiyor", hud.Warning);
        Assert.IsFalse(Session.Crafts.Knows(RecipeId.CopperGloves));

        Session.AddGold(10);
        Assert.AreEqual(LearnResult.Ok, panel.Learn());
        Assert.AreEqual(5, Session.Gold);
        Assert.AreEqual("5", Text("crGold"), "refreshed after the buy");
        Assert.IsTrue(Session.Crafts.Knows(RecipeId.CopperGloves));
        Assert.AreEqual("Biliniyor", Note(RecipeId.CopperGloves));
        Assert.AreEqual(LearnResult.AlreadyKnown, panel.Learn());
        Assert.AreEqual("Bu tarifi biliyorsun", hud.Warning);
    }

    // The five scenes come from the builders (DioramaSceneBuilder.BuildHud and BuildHero): each Hud carries the panel, each hero HeroCraft.
    [Test]
    public void BuildersAddThePanelAndTheWork()
    {
        foreach (var path in new[] { KasabaSceneBuilder.ScenePath, Kat1SceneBuilder.ScenePath, DioramaSceneBuilder.ScenePath, Kat2SceneBuilder.ScenePath, Kat3SceneBuilder.ScenePath })
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var heroInScene = scene.GetRootGameObjects().Single(r => r.name == "Hero");
                Assert.IsNotNull(heroInScene.GetComponent<HeroCraft>(), path);
                var so = new SerializedObject(scene.GetRootGameObjects().Single(r => r.name == "Hud").GetComponent<CraftPanel>());
                Assert.AreEqual("Pause", ((InputActionReference)so.FindProperty("close").objectReferenceValue).action.name, path);
                Assert.AreSame(heroInScene.GetComponent<HeroCombat>(), so.FindProperty("hero").objectReferenceValue, path);
                Assert.IsNotNull(so.FindProperty("sprites").objectReferenceValue, path);
            }
            finally
            {
                if (opened && scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
    // ---- v1.7 Task 4: the tailor's bench and Sırma (a hero with both professions sees each station's and each trainer's own recipes) ----

    string[] RowIds() => root.Q("crList").Children().Where(e => e is not Label).Select(e => e.name).ToArray();

    [Test]
    public void StationListsOnlyItsProfession()
    {
        Smith(1);
        Tailor(1);
        panel.OpenStation(anvil);
        Assert.AreEqual("Örs", Text("crTitle"));
        CollectionAssert.Contains(RowIds(), "crRow" + RecipeId.CopperIngot);
        CollectionAssert.DoesNotContain(RowIds(), "crRow" + RecipeId.TannedLeather, "no leather at the anvil");
        CollectionAssert.AreEqual(new[] { "Bakır", "Bakır külçesi", "Bakır hançer" }, ListRows().Select(r => r.Item1), "only the smith's known ones");
        panel.Close();
        frame++;

        panel.OpenStation(bench);
        Assert.AreEqual("Tezgah", Text("crTitle"));
        CollectionAssert.Contains(RowIds(), "crRow" + RecipeId.TannedLeather);
        CollectionAssert.DoesNotContain(RowIds(), "crRow" + RecipeId.CopperIngot, "no copper at the bench");
        CollectionAssert.AreEqual(new[] { "Deri", "Tabaklanmış deri", "Deri eldiven" }, ListRows().Select(r => r.Item1), "only the tailor's known ones");
        Assert.AreEqual(RecipeId.TannedLeather, panel.Selected);
        Assert.IsTrue(Shown(root.Q("crCountRow")), "leather is a batch like an ingot");
    }

    [Test]
    public void TrainerSellsOnlyItsProfession()
    {
        Smith(100);
        Tailor(100);
        Session.AddGold(1000);
        panel.OpenTrainer(Profession.Smithing);
        Assert.AreEqual("Tarifler", Text("crTitle"));
        CollectionAssert.AreEquivalent(Recipes.All.Where(r => r.Profession == Profession.Smithing && r.Price != null).Select(r => "crRow" + r.Id), RowIds(), "Tunç sells the smith's");
        panel.Close();
        frame++;

        panel.OpenTrainer(Profession.Tailoring);
        Assert.AreEqual("Tarifler", Text("crTitle"));
        CollectionAssert.AreEquivalent(Recipes.All.Where(r => r.Profession == Profession.Tailoring && r.Price != null).Select(r => "crRow" + r.Id), RowIds(), "Sırma sells the tailor's");
        panel.Select(RecipeId.HideBoots);
        Assert.AreEqual("Öğren (20 altın)", Text("crMake"));
        Assert.AreEqual(LearnResult.Ok, panel.Learn());
        Assert.AreEqual(980, Session.Gold);
        Assert.IsTrue(Session.Crafts.Knows(RecipeId.HideBoots));
        Assert.AreEqual(LearnResult.AlreadyKnown, panel.Learn());
    }

    [Test]
    public void StationRefusesWithoutProfession()
    {
        bench.Interact(combat);
        Assert.AreEqual("Önce Terzi Sırma'dan Terziliği öğren", hud.Warning);
        Assert.IsFalse(panel.IsOpen);
        Assert.IsFalse(UiLock.Taken);

        Smith(1); // the smith's profession does not open the bench, and Tailoring does not open the anvil
        bench.Interact(combat);
        Assert.IsFalse(panel.IsOpen);
        Tailor(1);
        bench.Interact(combat);
        Assert.IsTrue(panel.IsOpen);
        Assert.AreEqual("Tezgah", Text("crTitle"));
        panel.Close();
        frame++;

        // Review focus 4: a dropped profession closes the bench again, its taught recipes stay, learning again starts from 1
        Session.Crafts.Teach(RecipeId.HideBoots);
        Session.Crafts.Drop(Profession.Tailoring);
        hud.Warn("-"); // so the next text is the bench's own
        bench.Interact(combat);
        Assert.AreEqual("Önce Terzi Sırma'dan Terziliği öğren", hud.Warning);
        Assert.IsFalse(panel.IsOpen);
        CollectionAssert.Contains(Session.Crafts.Taught, RecipeId.HideBoots);
        Assert.AreEqual(LearnResult.Ok, Session.Crafts.Learn(Profession.Tailoring));
        Assert.AreEqual(1, Session.Crafts.Skill(Profession.Tailoring));
    }

    [Test]
    public void SirmaTeachesTailoringThenOpensHerTrainer()
    {
        var box = Talk(out var sirma, Profession.Tailoring);
        try
        {
            CollectionAssert.AreEqual(new[] { "Terziliği öğren", "Hoşça kal" }, Choices());
            box.Pick(0);
            Assert.IsTrue(Session.Crafts.Has(Profession.Tailoring));
            Assert.IsFalse(Session.Crafts.Has(Profession.Smithing), "only hers");
            Assert.AreEqual(1, Session.Crafts.Skill(Profession.Tailoring));
            Assert.AreEqual("Artık terzisin. Tezgah hemen yanımda; K ile mesleklerine bakabilirsin.", root.Q<Label>("dialogText").text);
            box.Next(); // closes it

            sirma.Interact(combat);
            box.Next();
            CollectionAssert.AreEqual(new[] { "Tarifler", "Hoşça kal" }, Choices());
            box.Pick(0);
            Assert.IsTrue(panel.IsOpen);
            Assert.IsTrue(RowIds().All(id => Recipes.All.Single(r => "crRow" + r.Id == id).Profession == Profession.Tailoring), "her recipes only");
        }
        finally { Object.DestroyImmediate(sirma.gameObject); }
    }

    // ---- v1.6 Task 6: Demirci Tunç (the builder gives him his lines; DialogTests covers the box itself) ----

    DialogBox Talk(out Npc smith, Profession profession = Profession.Smithing)
    {
        var box = hud.gameObject.AddComponent<DialogBox>();
        box.Attach(root);
        smith = new GameObject("CraftTestSmith").AddComponent<Npc>();
        smith.role = NpcRole.Trainer;
        smith.profession = profession;
        smith.displayName = profession == Profession.Tailoring ? "Terzi Sırma" : "Demirci Tunç";
        smith.lines = new[] { "Bir", "İki" };
        smith.Interact(combat);
        box.Next();
        Assert.IsTrue(box.Choosing);
        return box;
    }

    string[] Choices() => root.Q("dialogChoices").Query<Button>().ToList().Select(b => b.text).ToArray();

    [Test]
    public void SmithTeachesSmithing()
    {
        var box = Talk(out var smith);
        try
        {
            CollectionAssert.AreEqual(new[] { "Demirciliği öğren", "Hoşça kal" }, Choices());
            box.Pick(0);
            Assert.IsTrue(Session.Crafts.Has(Profession.Smithing));
            Assert.AreEqual(1, Session.Crafts.Skill(Profession.Smithing));
            Assert.AreEqual("Artık demircisin. Örs hemen yanımda; K ile mesleklerine bakabilirsin.", root.Q<Label>("dialogText").text);
            Assert.IsFalse(panel.IsOpen);
        }
        finally { Object.DestroyImmediate(smith.gameObject); }
    }

    [Test]
    public void SmithOpensTheTrainer()
    {
        Smith(1);
        var box = Talk(out var smith);
        try
        {
            CollectionAssert.AreEqual(new[] { "Tarifler", "Hoşça kal" }, Choices());
            box.Pick(1);
            Assert.IsFalse(panel.IsOpen, "Hoşça kal");
            smith.Interact(combat);
            box.Next();
            box.Pick(0);
            Assert.IsTrue(panel.IsOpen);
            Assert.AreEqual("Tarifler", Text("crTitle"));
        }
        finally { Object.DestroyImmediate(smith.gameObject); }
    }
}
