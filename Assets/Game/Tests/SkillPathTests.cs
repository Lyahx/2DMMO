using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// v1.4 Task 2: P opens the Skill Path on its style page: seven circles with learned counts, a green dot on the styles worn now,
// Dual Wield locked until its passive. Esc backs out of a tree, then closes. Same locks as the inventory. EditMode: UiLock's clock
// is stepped by hand (frame).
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
        var button = root.Q<Button>("spStyleKatana");
        // Button.clicked has no public way to fire it without a real pointer event (same as InventoryTests.ClickButton)
        var clicked = (System.Action)typeof(Clickable).GetField("clicked", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(button.clickable);
        clicked.Invoke();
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
}
