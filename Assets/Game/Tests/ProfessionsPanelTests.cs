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

// v1.6 Task 4: K opens the Professions panel: two main-profession slots (name, skill bar, "Bırak" or "Boş yuva"), the gathering bar
// under them, and the known recipes by group with their names in the difficulty colour. "Bırak" asks first, in the panel, and
// only the confirm drops the profession and saves. K and Esc close it, it holds the hero (UiLock), a hit closes it.
// EditMode: UiLock's clock is stepped by hand (frame).
public class ProfessionsPanelTests
{
    const string UxmlPath = "Assets/Game/UI/Hud.uxml", ControlsPath = "Assets/Game/Input/Controls.inputactions";
    static readonly Vector3 Home = new Vector3(-700f, 0f, 700f); // away from anything an open scene has at the origin

    GameObject heroGo, hudGo;
    HeroCombat combat;
    ProfessionsPanel panel;
    VisualElement root;
    int frame;

    static void Call(Object component, string message) =>
        component.GetType().GetMethod(message, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, null);

    static void Set(Object component, string field, Object value)
    {
        var so = new SerializedObject(component);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    [SetUp]
    public void Make()
    {
        Travel.NewRun();
        frame = 1;
        UiLock.Frame = () => frame;
        heroGo = new GameObject("ProfessionsTestHero") { layer = HeroCombat.HeroLayer };
        heroGo.AddComponent<HeroMover>().GetComponent<CharacterController>().radius = 0.25f;
        heroGo.AddComponent<HeroAnimator>();
        heroGo.AddComponent<SpriteFlash>();
        combat = heroGo.AddComponent<HeroCombat>();
        heroGo.transform.position = Home;
        Physics.SyncTransforms();

        hudGo = new GameObject("ProfessionsTestHud");
        hudGo.AddComponent<Hud>();
        panel = hudGo.AddComponent<ProfessionsPanel>();
        Set(panel, "hero", combat);
        root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath).Instantiate();
        panel.Attach(root);
    }

    [TearDown]
    public void Clean()
    {
        foreach (var t in Object.FindObjectsByType<Travel>()) Object.DestroyImmediate(t.gameObject);
        foreach (var go in new[] { heroGo, hudGo }) if (go != null) Object.DestroyImmediate(go);
        UiLock.Frame = () => Time.frameCount;
        Travel.NewRun();
    }

    string Text(string name) => root.Q<Label>(name).text;
    static bool Shown(VisualElement element) => element.style.display.value == DisplayStyle.Flex;
    static float Fill(VisualElement element) => element.style.width.value.value;

    static void Click(Button button) =>
        ((System.Action)typeof(Clickable).GetField("clicked", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(button.clickable)).Invoke();

    static void Smith(int skill)
    {
        Assert.AreEqual(LearnResult.Ok, Session.Crafts.Learn(Profession.Smithing));
        Session.Crafts.AddSkill(Profession.Smithing, skill - 1);
    }

    [Test]
    public void ShowsSlotsSkillAndGathering()
    {
        panel.Open();
        Assert.IsTrue(Shown(root.Q("professions")));
        Assert.AreEqual("Boş yuva", Text("pfName0"));
        Assert.AreEqual("Boş yuva", Text("pfName1"));
        Assert.IsFalse(Shown(root.Q("pfDrop0")), "nothing to drop in an empty slot");
        Assert.IsFalse(Shown(root.Q("pfBar0")));
        Assert.AreEqual("Toplama", Text("pfNameGather"));
        Assert.AreEqual("1/100", Text("pfValueGather"));
        Assert.IsFalse(Shown(root.Q("pfConfirm")));
        panel.Close();
        frame++;

        Smith(23);
        Session.GatherSkill = 40;
        panel.Open();
        Assert.AreEqual("Demircilik", Text("pfName0"));
        Assert.AreEqual("23/100", Text("pfValue0"));
        Assert.AreEqual(23f, Fill(root.Q("pfFill0")), 1e-3f);
        Assert.IsTrue(Shown(root.Q("pfDrop0")));
        Assert.AreEqual("Boş yuva", Text("pfName1"), "the second slot is still free");
        Assert.AreEqual("40/100", Text("pfValueGather"));
        Assert.AreEqual(40f, Fill(root.Q("pfFillGather")), 1e-3f);
    }

    // Final review 2: like the anvil list, the K list opens from its top.
    [Test]
    public void RecipeListOpensFromItsTop()
    {
        Smith(35);
        panel.Open();
        var scroll = root.Q<ScrollView>("pfRecipes");
        scroll.scrollOffset = new Vector2(0f, 80f); // the sticks-without-layout trick of the anvil list test
        panel.Close();
        frame++;
        panel.Open();
        Assert.AreEqual(Vector2.zero, scroll.scrollOffset, "opened from the top");
    }

    [Test]
    public void ListsKnownRecipesWithColours()
    {
        panel.Open();
        Assert.AreEqual(0, root.Query<Label>(className: "pf-recipe").ToList().Count, "no profession, no recipes");
        panel.Close();
        frame++;

        Smith(35);
        Session.Crafts.Teach(RecipeId.CopperGloves);
        Session.Crafts.Teach(RecipeId.GroveFang);
        panel.Open();
        var orange = new Color32(0xFF, 0x8C, 0x3C, 255);
        var yellow = new Color32(0xF0, 0xDC, 0x50, 255);
        var green = new Color32(0x6E, 0xC8, 0x6E, 255);
        var gray = new Color32(0x96, 0x96, 0x96, 255);
        Assert.AreEqual(ScrollerVisibility.Hidden, root.Q<ScrollView>("pfRecipes").horizontalScrollerVisibility, "the recipe list scrolls vertically only");
        var rows = root.Q("pfRecipes").Children().Select(e => (Label)e).Select(l => (l.text, l.ClassListContains("pf-recipe") ? (Color32)l.style.color.value : default)).ToArray();
        var expected = new (string, Color32)[]
        {
            ("Demircilik", default),
            ("Bakır", default),
            (Recipes.Get(RecipeId.CopperIngot).Name, gray),    // level 1, skill 35: 34 over
            (Recipes.Get(RecipeId.CopperDagger).Name, gray),
            (Recipes.Get(RecipeId.CopperGloves).Name, gray),   // level 5 (taught)
            (Recipes.Get(RecipeId.CopperSword).Name, green),   // level 15
            (Recipes.Get(RecipeId.CopperShield).Name, yellow), // level 25
            ("Demir", default),
            (Recipes.Get(RecipeId.IronIngot).Name, orange),    // level 35 = skill 35: known on its own
            ("Usta", default),
            (Recipes.Get(RecipeId.GroveFang).Name, orange),    // level 30 (a drop)
        };
        CollectionAssert.AreEqual(expected, rows, "the profession's name, then groups Bakır, Demir, Usta, by level, known recipes only (no boots, no helmet)");
        Assert.AreEqual("Koru Dişi", Recipes.Get(RecipeId.GroveFang).Name);
        Assert.AreEqual("Bakır külçesi", Recipes.Get(RecipeId.CopperIngot).Name);
    }

    // v1.7 Task 4: with both professions each one's groups sit under a heading with its name.
    [Test]
    public void KPanelHeadsEachProfession()
    {
        Smith(1);
        Assert.AreEqual(LearnResult.Ok, Session.Crafts.Learn(Profession.Tailoring));
        Session.Crafts.Teach(RecipeId.HideBoots);
        panel.Open();
        var labels = root.Q("pfRecipes").Children().Select(e => (Label)e).ToArray();
        CollectionAssert.AreEqual(new[] { "Demircilik", "Bakır", "Bakır külçesi", "Bakır hançer", "Terzilik", "Deri", "Tabaklanmış deri", "Deri eldiven", "Deri ayakkabı" },
            labels.Select(l => l.text), "smith first, the tailor after, each by group then level");
        CollectionAssert.AreEqual(new[] { "Demircilik", "Terzilik" }, labels.Where(l => l.ClassListContains("pf-profession")).Select(l => l.text), "only the professions' names are headings of the top kind");
    }

    [Test]
    public void DropAsksThenClears()
    {
        Smith(23);
        Session.Crafts.Teach(RecipeId.CopperGloves);
        panel.Open();
        Click(root.Q<Button>("pfDrop0"));
        Assert.IsTrue(Shown(root.Q("pfConfirm")), "the drop button asks first");
        Assert.AreEqual("Demircilik ustalığın (23) silinecek", Text("pfConfirmText"));
        Assert.IsTrue(Session.Crafts.Has(Profession.Smithing));

        panel.CancelDrop();
        Assert.IsFalse(Shown(root.Q("pfConfirm")));
        Assert.IsTrue(Session.Crafts.Has(Profession.Smithing), "Vazgeç changes nothing");
        Assert.AreEqual(23, Session.Crafts.Skill(Profession.Smithing));
        panel.ConfirmDrop();
        Assert.IsTrue(Session.Crafts.Has(Profession.Smithing), "no question asked, nothing dropped");

        panel.AskDrop(Profession.Smithing);
        Assert.AreEqual("Demircilik ustalığın (23) silinecek", Text("pfConfirmText"));
        panel.ConfirmDrop();
        Assert.IsFalse(Session.Crafts.Has(Profession.Smithing));
        Assert.AreEqual(0, Session.Crafts.Skill(Profession.Smithing));
        CollectionAssert.Contains(Session.Crafts.Taught, RecipeId.CopperGloves, "taught recipes outlive the profession");
        Assert.IsFalse(Shown(root.Q("pfConfirm")));
        Assert.AreEqual("Boş yuva", Text("pfName0"), "the slot shows free again");
        Assert.AreEqual(0, root.Query<Label>(className: "pf-recipe").ToList().Count);

        panel.AskDrop(Profession.Smithing);
        Assert.IsFalse(Shown(root.Q("pfConfirm")), "nothing to drop, nothing to ask");
    }

    [Test]
    public void AHitClosesItAndForgetsAPendingDrop()
    {
        Smith(23);
        panel.Open();
        panel.AskDrop(Profession.Smithing);
        combat.TakeHit(new HitInfo { damage = 1, from = Home });
        Assert.IsFalse(panel.IsOpen);
        Assert.IsFalse(Shown(root.Q("professions")));
        Assert.IsFalse(UiLock.Taken);
        frame++;

        panel.Open();
        Assert.IsFalse(Shown(root.Q("pfConfirm")));
        panel.ConfirmDrop();
        Assert.IsTrue(Session.Crafts.Has(Profession.Smithing), "the old question is gone");
    }

    [Test]
    public void KTogglesAndHoldsTheHero()
    {
        var input = new InputTestFixture();
        input.Setup();
        try
        {
            var kb = InputSystem.AddDevice<Keyboard>();
            var refs = AssetDatabase.LoadAllAssetsAtPath(ControlsPath).OfType<InputActionReference>()
                .Where(r => (r.hideFlags & HideFlags.HideInHierarchy) == 0).ToList();
            Set(panel, "toggle", refs.Single(r => r.name == "Player/Professions"));
            Set(panel, "close", refs.Single(r => r.name == "Player/Pause"));
            Call(panel, "OnEnable");
            void Press(UnityEngine.InputSystem.Controls.ButtonControl key, int updates)
            {
                input.Press(key);
                for (int i = 0; i < updates; i++) Call(panel, "Update");
                input.Release(key);
                frame++;
            }

            Press(kb.kKey, 1);
            Assert.IsTrue(panel.IsOpen, "K opens it");
            Assert.IsTrue(UiLock.Taken, "the hero is held");
            Assert.IsTrue(Shown(root.Q("professions")));
            Press(kb.kKey, 2);
            Assert.IsFalse(panel.IsOpen, "K closes it, and the closing press does not open it again in the same frame");
            Assert.IsFalse(UiLock.Taken);
            Press(kb.kKey, 1);
            Assert.IsTrue(panel.IsOpen);
            Press(kb.escapeKey, 1);
            Assert.IsFalse(panel.IsOpen, "Esc closes it");
            Assert.IsFalse(UiLock.Taken);
            Assert.IsFalse(Shown(root.Q("professions")));
        }
        finally
        {
            Call(panel, "OnDisable");
            input.TearDown();
        }
    }

    // The five scenes are built by the scene builders through DioramaSceneBuilder.BuildHud; each carries the K panel wired like the P one.
    [Test]
    public void BuildHudAddsTheKPanel()
    {
        foreach (var path in new[] { KasabaSceneBuilder.ScenePath, Kat1SceneBuilder.ScenePath, DioramaSceneBuilder.ScenePath, Kat2SceneBuilder.ScenePath, Kat3SceneBuilder.ScenePath })
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(path), $"{path} is missing: run its builder");
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var hud = scene.GetRootGameObjects().Single(r => r.name == "Hud");
                var k = hud.GetComponent<ProfessionsPanel>();
                Assert.IsNotNull(k, $"{path}: the Professions panel on K");
                var so = new SerializedObject(k);
                foreach (var (field, action) in new[] { ("toggle", "Professions"), ("close", "Pause") })
                    Assert.AreEqual(action, ((InputActionReference)so.FindProperty(field).objectReferenceValue).action.name, $"{path} {field}");
                Assert.AreSame(scene.GetRootGameObjects().Single(r => r.name == "Hero").GetComponent<HeroCombat>(), so.FindProperty("hero").objectReferenceValue, path);
            }
            finally
            {
                if (opened && scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
