using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// v1.4 Tasks 2-4: P opens the Skill Path on its style page: seven circles with learned counts, a green dot on the styles worn now,
// Dual Wield locked until its passive. A circle opens the style's tree: nodes at their auto-laid spots, states from the build, a
// detail panel with the requirement ticks and the Learn button, and under it the four shared slots (a learned active node goes to the
// slot clicked, × empties it). Esc backs out of a tree, then closes. Same locks as the inventory.
// EditMode: UiLock's clock is stepped by hand (frame).
public class SkillPathTests
{
    const string UxmlPath = "Assets/Game/UI/Hud.uxml", ControlsPath = "Assets/Game/Input/Controls.inputactions";
    static readonly Vector3 Home = new Vector3(-700f, 0f, 700f); // away from anything an open scene has at the origin

    GameObject heroGo, hudGo;
    HeroCombat combat;
    SkillPathPanel path;
    InventoryPanel inv;
    DialogBox dialog;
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
        Travel.NewRun(); // a fresh Session: level 1, iron sword, cloth armour, an empty bag
        frame = 1;
        UiLock.Frame = () => frame;
        heroGo = new GameObject("SkillPathTestHero") { layer = HeroCombat.HeroLayer };
        heroGo.AddComponent<HeroMover>().GetComponent<CharacterController>().radius = 0.25f;
        heroGo.AddComponent<HeroAnimator>();
        heroGo.AddComponent<SpriteFlash>();
        combat = heroGo.AddComponent<HeroCombat>();
        heroGo.transform.position = Home;
        Physics.SyncTransforms();

        hudGo = new GameObject("SkillPathTestHud");
        hudGo.AddComponent<Hud>();
        dialog = hudGo.AddComponent<DialogBox>();
        inv = hudGo.AddComponent<InventoryPanel>();
        path = hudGo.AddComponent<SkillPathPanel>();
        var fx = AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset");
        foreach (var panel in new Object[] { inv, path })
        {
            Set(panel, "hero", combat);
            Set(panel, "sprites", fx);
        }
        root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath).Instantiate();
        dialog.Attach(root);
        inv.Attach(root);
        path.Attach(root);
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

    // Button.clicked has no public way to fire it without a real pointer event (same as InventoryTests.ClickButton)
    static void Click(Button button) =>
        ((System.Action)typeof(Clickable).GetField("clicked", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(button.clickable)).Invoke();

    static void Level(int target)
    {
        while (Session.Progression.Level < target) Session.Progression.AddXp(Session.Progression.XpToNext);
    }

    static bool Learn(Skill skill) => SkillTree.Learn(SkillTree.Find(skill), Session.Progression.Build, Session.Inventory, Session.Progression.Level);

    static void Wield(ItemId weapon)
    {
        Assert.IsTrue(Session.Inventory.TryAdd(weapon));
        Assert.IsTrue(Session.Inventory.Equip(0));
    }

    VisualElement Node(Skill skill) => root.Q("spSkill" + skill);
    VisualElement Node(SkillNode node) => root.Q(node.Skill is { } skill ? "spSkill" + skill : "spPassive" + node.Passive);
    static float Left(VisualElement element) => element.style.left.value.value;
    static float Top(VisualElement element) => element.style.top.value.value;
    List<Label> Reqs() => root.Q("spDetailReqs").Children().Cast<Label>().ToList();
    Label Req(string text) => Reqs().Single(label => label.text.Contains(text));
    bool CanLearnNow => root.Q<Button>("spLearn").enabledSelf;
    static bool Shown(VisualElement element) => element.style.display.value == DisplayStyle.Flex;
    bool StylePageShown => Shown(root.Q("spStylePage"));

    // P and Esc bound for real, pressed on a test keyboard; one Press is one frame
    void WithKeys(System.Action<System.Action<UnityEngine.InputSystem.Controls.ButtonControl, int>, Keyboard> body)
    {
        var input = new InputTestFixture();
        input.Setup();
        try
        {
            var kb = InputSystem.AddDevice<Keyboard>();
            var refs = AssetDatabase.LoadAllAssetsAtPath(ControlsPath).OfType<InputActionReference>()
                .Where(r => (r.hideFlags & HideFlags.HideInHierarchy) == 0).ToList();
            Set(path, "toggle", refs.Single(r => r.name == "Player/Skills"));
            Set(path, "close", refs.Single(r => r.name == "Player/Pause"));
            Call(path, "OnEnable");
            body((key, updates) =>
            {
                input.Press(key);
                for (int i = 0; i < updates; i++) Call(path, "Update");
                input.Release(key);
                frame++;
            }, kb);
        }
        finally
        {
            Call(path, "OnDisable");
            input.TearDown();
        }
    }

    [Test]
    public void POpensAndClosesAndEscClosesTheStylePage()
    {
        WithKeys((press, kb) =>
        {
            press(kb.pKey, 1);
            Assert.IsTrue(path.IsOpen, "P opens it");
            Assert.IsTrue(UiLock.Taken, "the hero is held");
            Assert.IsTrue(Shown(root.Q("skillPath")));
            Assert.IsTrue(StylePageShown);
            press(kb.pKey, 2);
            Assert.IsFalse(path.IsOpen, "P closes it, and the closing press does not open it again in the same frame");
            Assert.IsFalse(Shown(root.Q("skillPath")));
            Assert.IsFalse(UiLock.Taken);
            press(kb.pKey, 1);
            Assert.IsTrue(path.IsOpen, "the next press opens it again");
            press(kb.escapeKey, 1);
            Assert.IsFalse(path.IsOpen, "Esc closes the style page");
            Assert.IsFalse(UiLock.Taken);
        });
    }

    [Test]
    public void EscOnATreeGoesBackToStyles()
    {
        WithKeys((press, kb) =>
        {
            press(kb.pKey, 1);
            path.ShowStyle(WeaponStyle.OneHanded);
            Assert.AreEqual(WeaponStyle.OneHanded, path.ShownStyle);
            Assert.IsFalse(StylePageShown);
            Assert.IsTrue(Shown(root.Q("spTreePage")));
            press(kb.escapeKey, 1);
            Assert.IsNull(path.ShownStyle);
            Assert.IsTrue(path.IsOpen, "back on the styles, still open");
            Assert.IsTrue(StylePageShown);
            Assert.IsFalse(Shown(root.Q("spTreePage")));
            press(kb.escapeKey, 1);
            Assert.IsFalse(path.IsOpen);
        });
    }

    [Test]
    public void ItAlwaysOpensOnTheStylePage()
    {
        path.Open();
        path.ShowStyle(WeaponStyle.Katana);
        path.Close();
        Assert.IsNull(path.ShownStyle, "closing leaves the tree");
        frame++;
        path.Open();
        Assert.IsTrue(path.IsOpen);
        Assert.IsNull(path.ShownStyle);
        Assert.IsTrue(StylePageShown);
    }

    [Test]
    public void SevenCirclesInOrderWithCounts()
    {
        path.Open();
        var names = root.Query<Button>(className: "sp-style").ToList().Select(b => b.name).ToArray();
        CollectionAssert.AreEqual(new[]
        {
            "spStyleOneHanded", "spStyleDualWield", "spStyleGreatsword", "spStyleKatana",
            "spStyleRapier", "spStyleDagger", "spStyleShield",
        }, names);
        Assert.AreEqual("0 / 10", Text("spStyleCountOneHanded"));
        Assert.AreEqual("0 / 7", Text("spStyleCountKatana"));
        Assert.AreEqual("Seviye 1 · Beceri puanı 0", Text("spPoints"));

        Session.Progression.AddXp(300);
        Assert.IsTrue(SkillTree.Learn(SkillTree.Find(Skill.Dash), Session.Progression.Build, Session.Inventory, Session.Progression.Level));
        Call(path, "Update");
        Assert.AreEqual("1 / 10", Text("spStyleCountOneHanded"), "read from the build every frame it is open");
        Assert.AreEqual($"Seviye {Session.Progression.Level} · Beceri puanı {Session.Progression.Build.SkillPoints(Session.Progression.Level)}", Text("spPoints"));
    }

    [Test]
    public void DualStyleIsLockedUntilItsPassive()
    {
        path.Open();
        Assert.IsFalse(Shown(root.Q("spHint")), "no hint before a try");
        Assert.IsTrue(root.Q("spStyleDualWield").ClassListContains("sp-style--locked"));
        var mark = root.Q("spStyleDualWield").Q(className: "sp-lock");
        Assert.IsTrue(Shown(mark), "a padlock marks the locked circle");
        Assert.AreSame(root.Q("spStyleDualWield"), mark.parent, "on the button: the dimmed ring would dim it too");
        Assert.IsFalse(Shown(root.Q("spStyleKatana").Q(className: "sp-lock")), "no padlock on open circles");
        path.ShowStyle(WeaponStyle.DualWield);
        Assert.IsNull(path.ShownStyle);
        Assert.IsTrue(Shown(root.Q("spHint")));
        Assert.AreEqual("Tek elli kılıç ağacındaki Çift Kılıç pasifiyle açılır.", Text("spHint"));

        var progress = Session.Progression;
        progress.AddXp(600);
        for (int i = 0; i < CharacterBuild.FamilyPassiveMastery; i++) progress.Build.AwardMastery();
        Assert.IsTrue(progress.Build.Learn(PassiveAbility.DualWield, progress.Level));
        Call(path, "Update");
        Assert.IsFalse(root.Q("spStyleDualWield").ClassListContains("sp-style--locked"));
        Assert.IsFalse(Shown(mark), "the padlock goes with the lock");
        path.ShowStyle(WeaponStyle.DualWield);
        Assert.AreEqual(WeaponStyle.DualWield, path.ShownStyle);
        Assert.IsFalse(Shown(root.Q("spHint")), "the tree shows, the hint goes");
    }

    [Test]
    public void ClickingACircleOpensItsTree()
    {
        path.Open();
        Click(root.Q<Button>("spStyleKatana"));
        Assert.AreEqual(WeaponStyle.Katana, path.ShownStyle);
    }

    [Test]
    public void HeldStylesGetTheDot()
    {
        path.Open();
        static string[] Held(VisualElement root) => root.Query<Button>(className: "sp-style--held").ToList().Select(b => b.name).ToArray();
        CollectionAssert.AreEqual(new[] { "spStyleOneHanded" }, Held(root));

        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.IronSword));
        Assert.IsTrue(Session.Inventory.Equip(0, EquipmentSlot.OffHand, allowDual: true));
        Call(path, "Update");
        CollectionAssert.AreEqual(new[] { "spStyleDualWield" }, Held(root));
    }

    [Test]
    public void ItDoesNotOpenOverAnotherPanelOrWhenDead()
    {
        inv.Open();
        Assert.IsTrue(inv.IsOpen);
        path.Open();
        Assert.IsFalse(path.IsOpen, "not over the inventory");
        inv.Close();
        frame++;

        dialog.Open("Bora", new[] { "Bir" });
        path.Open();
        Assert.IsFalse(path.IsOpen, "not over a dialog");
        dialog.Close();
        frame++;

        combat.TakeHit(new HitInfo { damage = combat.Health.Max, from = Home });
        Assert.AreEqual(HeroCombat.CombatState.Dead, combat.State);
        frame++;
        path.Open();
        Assert.IsFalse(path.IsOpen, "not when dead");
    }

    [Test]
    public void AHitClosesIt()
    {
        path.Open();
        Assert.IsTrue(path.IsOpen);
        combat.TakeHit(new HitInfo { damage = 1, from = Home });
        Assert.IsFalse(path.IsOpen);
        Assert.IsFalse(Shown(root.Q("skillPath")));
        Assert.IsFalse(UiLock.Taken);
    }

    [Test]
    public void TreeDrawsEveryNodeAtItsLayoutSpot()
    {
        path.Open();
        path.ShowStyle(WeaponStyle.Katana);
        Assert.AreEqual(7, root.Query<Button>(className: "sp-node").ToList().Count);
        var spots = new HashSet<(float, float)>();
        foreach (var node in SkillTree.Nodes(WeaponStyle.Katana))
        {
            var element = Node(node);
            Assert.IsNotNull(element, node.Skill?.ToString() ?? node.Passive.ToString());
            Assert.AreEqual(node.Column * SkillTreeView.ColumnWidth, Left(element), 1e-3f);
            Assert.AreEqual(node.Row * SkillTreeView.RowHeight, Top(element), 1e-3f);
            Assert.IsTrue(spots.Add((Left(element), Top(element))), "two nodes never share a spot");
        }
    }

    [Test]
    public void NodeStatesFollowTheBuild()
    {
        Level(5);
        Assert.IsTrue(Learn(Skill.Dash));
        path.Open();
        path.ShowStyle(WeaponStyle.OneHanded);
        Assert.IsTrue(Node(Skill.Dash).ClassListContains("sp-node--learned"));
        Assert.IsTrue(Node(Skill.Spin).ClassListContains("sp-node--available"));
        Assert.IsTrue(Node(Skill.GuardBreak).ClassListContains("sp-node--locked"), "needs mastery 20 and Spin");
        Assert.IsFalse(Node(Skill.Spin).ClassListContains("sp-node--locked"));

        Assert.IsTrue(Learn(Skill.Spin));
        Call(path, "Update");
        Assert.IsTrue(Node(Skill.Spin).ClassListContains("sp-node--learned"), "re-read every frame it is open");
        Assert.IsFalse(Node(Skill.Spin).ClassListContains("sp-node--available"));
    }

    [Test]
    public void PassivesAreDiamondsAndDualWieldUnlocksTheStyle()
    {
        path.Open();
        path.ShowStyle(WeaponStyle.OneHanded);
        Assert.IsFalse(Node(Skill.Dash).ClassListContains("sp-node--passive"));
        Assert.IsTrue(root.Q("spPassiveVanguardDiscipline").ClassListContains("sp-node--passive"));
        Assert.IsTrue(root.Q("spPassiveDualWield").ClassListContains("sp-node--unlocks-style"));
        Assert.IsFalse(root.Q("spPassiveVanguardDiscipline").ClassListContains("sp-node--unlocks-style"));
        Assert.AreEqual(1, root.Query(className: "sp-node--unlocks-style").ToList().Count);
    }

    [Test]
    public void LinesAreGoldFromALearnedParent()
    {
        Level(5);
        Assert.IsTrue(Learn(Skill.Dash));
        var view = new SkillTreeView(new VisualElement(), _ => { });
        var progress = Session.Progression;
        view.Show(WeaponStyle.OneHanded, progress.Build, Session.Inventory, progress.Level);
        view.Refresh(progress.Build, Session.Inventory, progress.Level, null);
        Assert.IsTrue(view.LineLit(SkillTree.Find(Skill.Spin)), "Dash is learned");
        Assert.IsFalse(view.LineLit(SkillTree.Find(Skill.Power)), "Spin is not");
    }

    [Test]
    public void DetailListsRequirementsWithTicks()
    {
        Level(5);
        path.Open();
        path.ShowStyle(WeaponStyle.OneHanded);
        path.Select(SkillTree.Find(Skill.Spin));
        Assert.AreEqual("Dönüş Vuruşu", Text("spDetailName"));
        Assert.AreEqual($"Aktif beceri · bekleme {Tuning.SpinCooldown:0.#} sn", Text("spDetailKind"), "an original skill's cooldown comes from Tuning");
        Assert.IsTrue(Req("Atılma").ClassListContains("sp-req--missing"), "the parent is not learned");
        Assert.IsTrue(Req("Atılma").text.StartsWith("✗"));
        Assert.IsTrue(Req("Seviye 4").ClassListContains("sp-req--met"));
        Assert.IsTrue(Req("Seviye 4").text.StartsWith("✓"));
        Assert.IsTrue(Req("Tek elli kılıç kuşanılmalı").ClassListContains("sp-req--met"));
        Assert.IsFalse(CanLearnNow);

        Assert.IsTrue(Learn(Skill.Dash));
        Call(path, "Update");
        Assert.IsTrue(Req("Atılma").ClassListContains("sp-req--met"), "ticks follow the build every frame");
        Assert.IsFalse(Req("Atılma").ClassListContains("sp-req--missing"));
        Assert.IsTrue(CanLearnNow);
    }

    [Test]
    public void DetailTextsComeFromTheCatalogsAndTheKindSaysActiveOrPassive()
    {
        path.Open();
        path.ShowStyle(WeaponStyle.Katana);
        path.Select(SkillTree.Find(Skill.PetalStep));
        Assert.AreEqual("Yaprak Adımı", Text("spDetailName"));
        Assert.AreEqual($"Aktif beceri · bekleme {WeaponSkillCatalog.Find(Skill.PetalStep).Cooldown:0.#} sn", Text("spDetailKind"));
        Assert.AreEqual(WeaponSkillCatalog.Find(Skill.PetalStep).Detail, Text("spDetailText"));
        Assert.IsTrue(Req("Katana kuşanılmalı").ClassListContains("sp-req--missing"));
        Assert.IsTrue(Req("Çekme Kesimi").ClassListContains("sp-req--missing"), "the parent row carries the parent's name");
        path.Select(SkillTree.Find(PassiveAbility.PaperSilk));
        Assert.AreEqual("Pasif", Text("spDetailKind"));
        Assert.AreEqual(WeaponSkillCatalog.Find(PassiveAbility.PaperSilk).Detail, Text("spDetailText"));
        Assert.IsNotNull(Reqs().SingleOrDefault(label => label.text.Contains("Ustalık 8")));
    }

    [Test]
    public void TheRootIsSelectedWhenATreeOpensAndAClickSelectsANode()
    {
        path.Open();
        path.ShowStyle(WeaponStyle.Katana);
        Assert.AreSame(SkillTree.Find(Skill.KatanaDraw), path.Selected);
        Assert.IsTrue(Node(Skill.KatanaDraw).ClassListContains("sp-node--selected"));
        Click(root.Q<Button>("spSkillPetalStep"));
        Assert.AreSame(SkillTree.Find(Skill.PetalStep), path.Selected);
        Assert.AreEqual("Yaprak Adımı", Text("spDetailName"));
        Assert.IsFalse(Node(Skill.KatanaDraw).ClassListContains("sp-node--selected"));
        Assert.IsTrue(Node(Skill.PetalStep).ClassListContains("sp-node--selected"));

        path.Select(SkillTree.Find(Skill.Dash));
        Assert.AreSame(SkillTree.Find(Skill.PetalStep), path.Selected, "a node from another tree is ignored");
        path.Back();
        Assert.IsNull(path.Selected);
        path.ShowStyle(WeaponStyle.Katana);
        Assert.AreSame(SkillTree.Find(Skill.KatanaDraw), path.Selected, "reopening starts on the root again");
    }

    [Test]
    public void LearnButtonSpendsAPoint()
    {
        Level(2);
        path.Open();
        path.ShowStyle(WeaponStyle.OneHanded);
        path.Select(SkillTree.Find(Skill.Dash));
        var build = Session.Progression.Build;
        Assert.AreEqual(1, build.SkillPoints(2));
        Assert.IsTrue(CanLearnNow);
        Assert.AreEqual("Öğren (1 puan)", root.Q<Button>("spLearn").text);

        Click(root.Q<Button>("spLearn"));
        Assert.IsTrue(build.Knows(Skill.Dash));
        Assert.AreEqual(0, build.SkillPoints(2), "one point spent");
        Assert.IsTrue(Node(Skill.Dash).ClassListContains("sp-node--learned"), "the node follows at once, no waiting for the next frame");
        Assert.IsFalse(CanLearnNow);
        Assert.AreEqual("Öğrenildi", root.Q<Button>("spLearn").text);
    }

    [Test]
    public void ZeroPointsDisablesLearn()
    {
        Level(4);
        for (int i = 0; i < CharacterBuild.FamilyPassiveMastery; i++) Session.Progression.Build.AwardMastery();
        Assert.IsTrue(Learn(Skill.Dash));
        Assert.IsTrue(Learn(Skill.Spin));
        Assert.IsTrue(Learn(Skill.VanguardCut));
        var build = Session.Progression.Build;
        Assert.AreEqual(0, build.SkillPoints(4));
        path.Open();
        path.ShowStyle(WeaponStyle.OneHanded);
        path.Select(SkillTree.Find(PassiveAbility.VanguardDiscipline)); // level 4, mastery 8 and Dash are all in place
        Assert.AreEqual(1, Reqs().Count(label => label.ClassListContains("sp-req--missing")));
        Assert.IsTrue(Req("Beceri puanı").ClassListContains("sp-req--missing"), "only the point is missing");
        Assert.IsFalse(CanLearnNow);
        path.LearnSelected();
        Assert.IsFalse(build.Knows(PassiveAbility.VanguardDiscipline));
        Assert.IsTrue(Node(SkillTree.Find(PassiveAbility.VanguardDiscipline)).ClassListContains("sp-node--locked"), "no point, no 'available'");
    }

    [Test]
    public void UnheldStyleShowsItsTreeButCannotLearn()
    {
        Level(5);
        path.Open();
        path.ShowStyle(WeaponStyle.Katana);
        Assert.AreEqual(WeaponStyle.Katana, path.ShownStyle);
        Assert.AreEqual(7, root.Query<Button>(className: "sp-node").ToList().Count, "the tree shows");
        Assert.IsTrue(Node(Skill.KatanaDraw).ClassListContains("sp-node--locked"));
        Assert.IsTrue(Req("Katana kuşanılmalı").ClassListContains("sp-req--missing"));
        Assert.IsFalse(CanLearnNow);
        path.LearnSelected();
        Assert.IsFalse(Session.Progression.Build.Knows(Skill.KatanaDraw));

        Wield(ItemId.GuardKatana);
        Call(path, "Update");
        Assert.IsTrue(Node(Skill.KatanaDraw).ClassListContains("sp-node--available"));
        Assert.IsTrue(Req("Katana kuşanılmalı").ClassListContains("sp-req--met"));
        Assert.IsTrue(CanLearnNow);
    }

    [Test]
    public void OldSaveWithSkippedParentDrawsFine()
    {
        Wield(ItemId.GuardKatana);
        Level(5);
        Assert.IsTrue(Learn(Skill.KatanaDraw));
        Assert.IsTrue(Session.Progression.Build.Learn(Skill.MoonReturn, 5), "CharacterBuild itself does not ask for the parent");
        path.Open();
        path.ShowStyle(WeaponStyle.Katana);
        Assert.IsTrue(Node(Skill.MoonReturn).ClassListContains("sp-node--learned"));
        Assert.IsTrue(Node(Skill.PetalStep).ClassListContains("sp-node--available"), "the skipped step can still be learned");
        Assert.IsTrue(Node(Skill.EchoBlossom).ClassListContains("sp-node--locked"), "level 7");
    }

    [Test]
    public void OldSaveWithoutTheRootShowsItAsAMissingRowOnAFamilyPassive()
    {
        Wield(ItemId.GuardKatana);
        Level(6);
        for (int i = 0; i < CharacterBuild.FamilyPassiveMastery; i++) Session.Progression.Build.AwardMastery(WeaponStyle.Katana);
        Assert.IsTrue(Session.Progression.Build.Learn(PassiveAbility.PaperSilk, 6), "CharacterBuild does not ask for the root here");
        path.Open();
        path.ShowStyle(WeaponStyle.Katana);
        path.Select(SkillTree.Find(PassiveAbility.KatanaEdge));
        Assert.IsTrue(Req("İpek Duruş").ClassListContains("sp-req--met"));
        Assert.IsTrue(Req("Çekme Kesimi").ClassListContains("sp-req--missing"), "the root is named, not a silent dead end");
        Assert.IsFalse(CanLearnNow);
        Assert.IsTrue(Learn(Skill.KatanaDraw));
        Call(path, "Update");
        Assert.IsTrue(Req("Çekme Kesimi").ClassListContains("sp-req--met"));
        Assert.IsTrue(CanLearnNow);
    }

    [Test]
    public void ALongTreeScrolls()
    {
        Level(5);
        for (int i = 0; i < CharacterBuild.FamilyPassiveMastery; i++) Session.Progression.Build.AwardMastery();
        Assert.IsTrue(Session.Progression.Build.Learn(PassiveAbility.DualWield, 5)); // opens the dual tree
        path.Open();
        Assert.AreEqual(ScrollViewMode.VerticalAndHorizontal, root.Q<ScrollView>("spTreeScroll").mode);
        foreach (var style in SkillTree.Styles)
        {
            path.ShowStyle(style);
            Assert.AreEqual(style, path.ShownStyle);
            var nodes = SkillTree.Nodes(style);
            var canvas = root.Q("spTreeCanvas");
            Assert.GreaterOrEqual(canvas.style.height.value.value, (nodes.Max(n => n.Row) + 1) * SkillTreeView.RowHeight, style.ToString());
            Assert.GreaterOrEqual(canvas.style.width.value.value, (nodes.Max(n => n.Column) + 1) * SkillTreeView.ColumnWidth, style.ToString());
        }
    }

    [Test]
    public void ATreeOpensScrolledToItsTopLeft()
    {
        path.Open();
        path.ShowStyle(WeaponStyle.OneHanded);
        var scroll = root.Q<ScrollView>("spTreeScroll");
        scroll.scrollOffset = new Vector2(40f, 60f);
        Assert.AreEqual(new Vector2(40f, 60f), scroll.scrollOffset, "the offset sticks without a layout pass");
        path.ShowStyle(WeaponStyle.Katana);
        Assert.AreEqual(Vector2.zero, scroll.scrollOffset);
    }

    [Test]
    public void BackButtonLeavesTheTree()
    {
        path.Open();
        path.ShowStyle(WeaponStyle.Katana);
        Assert.AreEqual("Katana", Text("spTreeTitle"));
        Assert.AreEqual("Ustalık 0 · Beceri puanı 0", Text("spTreeInfo"));
        Click(root.Q<Button>("spBack"));
        Assert.IsNull(path.ShownStyle);
        Assert.IsTrue(StylePageShown);
    }

    Button Assign(int number) => root.Q<Button>("spAssign" + number);

    [Test]
    public void SelectThenClickASlotAssigns()
    {
        Level(2);
        Assert.IsTrue(Learn(Skill.Dash)); // lands in the first empty slot
        var build = Session.Progression.Build;
        Assert.AreEqual(Skill.Dash, build.ActiveSkill(0));
        path.Open();
        path.ShowStyle(WeaponStyle.OneHanded);
        path.Select(SkillTree.Find(Skill.Dash));
        Assert.IsTrue(Assign(4).enabledSelf, "a learned active node can go to a slot");
        Assert.AreEqual("4 Boş", Assign(4).text);

        path.ClickSlot(3);
        Assert.AreEqual(Skill.Dash, build.ActiveSkill(3));
        Assert.IsNull(build.ActiveSkill(0), "its old slot is empty");
        Assert.AreEqual("4 Atılma", Assign(4).text);
        Assert.AreEqual("1 Boş", Assign(1).text);
        Assert.IsTrue(root.Q<Button>("spClear4").enabledSelf);
        Assert.IsFalse(root.Q<Button>("spClear1").enabledSelf, "nothing to empty");

        path.ClearSlot(3);
        Assert.IsNull(build.ActiveSkill(3));
        Assert.IsTrue(build.Knows(Skill.Dash), "emptying a slot forgets nothing");
        Assert.AreEqual("4 Boş", Assign(4).text);
        Assert.IsFalse(root.Q<Button>("spClear4").enabledSelf);
    }

    [Test]
    public void SlotButtonsCallClickSlotAndClearSlot()
    {
        Level(2);
        Assert.IsTrue(Learn(Skill.Dash));
        path.Open();
        path.ShowStyle(WeaponStyle.OneHanded);
        path.Select(SkillTree.Find(Skill.Dash));
        var build = Session.Progression.Build;
        Click(Assign(2));
        Assert.AreEqual(Skill.Dash, build.ActiveSkill(1));
        Assert.IsNull(build.ActiveSkill(0));
        Click(root.Q<Button>("spClear2"));
        Assert.IsNull(build.ActiveSkill(1));
        Assert.AreEqual(4, root.Q("spSlots").childCount);
    }

    [Test]
    public void APassiveCannotBeSlotted()
    {
        Level(5);
        for (int i = 0; i < CharacterBuild.FamilyPassiveMastery; i++) Session.Progression.Build.AwardMastery();
        Assert.IsTrue(Learn(Skill.Dash));
        Assert.IsTrue(Session.Progression.Build.Learn(PassiveAbility.DualWield, 5));
        path.Open();
        path.ShowStyle(WeaponStyle.OneHanded);
        path.Select(SkillTree.Find(PassiveAbility.DualWield));
        Assert.IsTrue(SkillTree.Find(PassiveAbility.DualWield).IsLearned(Session.Progression.Build));
        Assert.IsFalse(Assign(1).enabledSelf);
        path.ClickSlot(0);
        Assert.AreEqual(Skill.Dash, Session.Progression.Build.ActiveSkill(0), "the slot is untouched");
        Assert.IsNull(Session.Progression.Build.ActiveSkill(1));
    }

    [Test]
    public void AnUnlearnedSkillCannotBeSlotted()
    {
        Level(2);
        path.Open();
        path.ShowStyle(WeaponStyle.OneHanded);
        Assert.AreSame(SkillTree.Find(Skill.Dash), path.Selected, "the root, not learned yet");
        Assert.IsFalse(Assign(1).enabledSelf);
        path.ClickSlot(0);
        Assert.IsNull(Session.Progression.Build.ActiveSkill(0));
        Assert.IsFalse(Session.Progression.Build.Knows(Skill.Dash));
    }

    [Test]
    public void ShieldTreeAssignsBesideTheSwordTree()
    {
        Session.Progression.AddXp(600);
        Wield(ItemId.GuardShield);
        path.Open();
        path.ShowStyle(WeaponStyle.Shield);
        path.LearnSelected(); // the root, ShieldBash
        var build = Session.Progression.Build;
        Assert.IsTrue(build.Knows(Skill.ShieldBash));
        path.ClickSlot(3);
        Assert.AreEqual(Skill.ShieldBash, build.ActiveSkill(3));
        Assert.IsNull(build.ActiveSkill(0), "it left the slot it was learned into");

        path.ShowStyle(WeaponStyle.OneHanded);
        Assert.AreEqual(Skill.ShieldBash, build.ActiveSkill(3), "the slots belong to no style");
        Assert.AreEqual("4 Kalkan", Assign(4).text);
    }

    [Test]
    public void DualWieldLearnedOnThePathOpensTheInventoryOffHandPicker()
    {
        Level(6);
        for (int i = 0; i < CharacterBuild.FamilyPassiveMastery; i++) Session.Progression.Build.AwardMastery();
        Assert.IsTrue(Learn(Skill.Dash));
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.IronSword));
        inv.Open();
        Assert.IsFalse(Shown(root.Q("invOffHandSword")));
        inv.Close();
        frame++;

        path.Open();
        path.ShowStyle(WeaponStyle.OneHanded);
        foreach (var passive in new[] { PassiveAbility.VanguardDiscipline, PassiveAbility.DualWield })
        {
            path.Select(SkillTree.Find(passive));
            path.LearnSelected();
        }
        Assert.IsTrue(Session.Progression.Build.Knows(PassiveAbility.DualWield));
        path.Close();
        frame++;

        inv.Open();
        Assert.IsTrue(Shown(root.Q("invOffHandSword")));
        Click(root.Q<Button>("invOffHandSword"));
        inv.ClickSlot(0);
        Assert.AreEqual(ItemId.IronSword, Session.Inventory.Equipped(EquipmentSlot.OffHand)?.Id);
        Assert.AreEqual(WeaponStyle.DualWield, Session.Inventory.PrimaryStyle);
    }

    // a learn, a slot click and a slot clear write the slot (the Character tab did), a refused learn writes nothing; the slot is a temp folder, never persistentDataPath
    [Test]
    public void LearnAndSlotChangesSaveAndARefusedLearnDoesNot()
    {
        string dir = Path.Combine(Path.GetTempPath(), "2dmmo-skillpath-tests-" + System.Guid.NewGuid().ToString("N"));
        var realScene = SaveGame.ActiveScene;
        bool hadLast = PlayerPrefs.HasKey(SaveGame.LastSlotKey);
        int last = PlayerPrefs.GetInt(SaveGame.LastSlotKey);
        SaveGame.Slots = new SaveSlots(dir);
        SaveGame.ActiveScene = () => Session.Kat1;
        Session.Slot = 1;
        try
        {
            Level(2);
            path.Open();
            path.ShowStyle(WeaponStyle.OneHanded);
            path.Select(SkillTree.Find(Skill.Spin)); // level 4 and Dash first: refused
            path.LearnSelected();
            Assert.IsFalse(Session.Progression.Build.Knows(Skill.Spin));
            Assert.AreEqual(SlotState.Empty, SaveGame.Slots.Read(1, out _), "a refused learn saves nothing");

            path.Select(SkillTree.Find(Skill.Dash));
            path.LearnSelected();
            Assert.IsTrue(Session.Progression.Build.Knows(Skill.Dash));
            Assert.AreEqual(SlotState.Ok, SaveGame.Slots.Read(1, out var data), "the learn wrote the slot");
            Assert.AreNotEqual(0, data.Build.Learned & (1 << (int)Skill.Dash));
            Assert.AreEqual((int)Skill.Dash, data.Build.Active[0]);

            path.ClickSlot(3); // the file is read back each time: only a fresh write can change what it holds
            Assert.AreEqual(SlotState.Ok, SaveGame.Slots.Read(1, out data));
            Assert.AreEqual(new[] { -1, -1, -1, (int)Skill.Dash }, data.Build.Active, "ClickSlot wrote the slot");
            path.ClearSlot(3);
            Assert.AreEqual(SlotState.Ok, SaveGame.Slots.Read(1, out data));
            Assert.AreEqual(new[] { -1, -1, -1, -1 }, data.Build.Active, "ClearSlot wrote the slot");
        }
        finally
        {
            Session.Slot = null;
            SaveGame.Slots = null;
            SaveGame.ActiveScene = realScene;
            if (hadLast) PlayerPrefs.SetInt(SaveGame.LastSlotKey, last);
            else PlayerPrefs.DeleteKey(SaveGame.LastSlotKey);
            PlayerPrefs.Save();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
