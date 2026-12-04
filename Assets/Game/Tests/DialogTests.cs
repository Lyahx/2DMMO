using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// NPCs and the HUD's dialog box, and panels closing when the hero is hurt. EditMode: Time.frameCount stays 0, so a release
// holds for the rest of the test (the closing frame); measure with UiLock.Taken. Keys (E, Enter, click, Esc) are wired by the
// HUD builder (KasabaSceneTests) and checked in Play.
public class DialogTests
{
    const string UxmlPath = "Assets/Game/UI/Hud.uxml";
    static readonly Vector3 Home = new Vector3(-600f, 0f, 600f); // away from anything an open scene has at the origin
    static readonly string[] Lines = { "Bir", "İki", "Üç" };

    GameObject heroGo, hudGo, npcGo;
    HeroCombat combat;
    HeroInteract interact;
    DialogBox dialog;
    TravelMenu menu;
    Npc npc;
    VisualElement root;

    [SetUp]
    public void Make()
    {
        Travel.NewRun();
        heroGo = new GameObject("DialogTestHero") { layer = HeroCombat.HeroLayer };
        heroGo.AddComponent<HeroMover>().GetComponent<CharacterController>().radius = 0.25f;
        heroGo.AddComponent<HeroAnimator>();
        heroGo.AddComponent<SpriteFlash>();
        combat = heroGo.AddComponent<HeroCombat>();
        interact = heroGo.AddComponent<HeroInteract>();
        heroGo.transform.position = Home;

        hudGo = new GameObject("DialogTestHud");
        dialog = hudGo.AddComponent<DialogBox>();
        menu = hudGo.AddComponent<TravelMenu>();
        root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath).Instantiate();
        dialog.Attach(root);
        menu.Attach(root);

        npcGo = new GameObject("DialogTestNpc");
        npcGo.transform.position = Home + new Vector3(0f, 0f, 0.8f);
        npcGo.AddComponent<SpriteRenderer>();
        npcGo.AddComponent<BoxCollider>();
        npc = npcGo.AddComponent<Npc>();
        npc.displayName = "Tüccar Bora";
        npc.lines = Lines;
        Physics.SyncTransforms();
    }

    [TearDown]
    public void Clean()
    {
        foreach (var t in Object.FindObjectsByType<Travel>()) Object.DestroyImmediate(t.gameObject);
        foreach (var go in new[] { heroGo, hudGo, npcGo }) if (go != null) Object.DestroyImmediate(go);
        Travel.NewRun();
    }

    string Shown => root.Q<Label>("dialogText").text;
    DisplayStyle BoxDisplay => root.Q("dialog").style.display.value;

    [Test]
    public void EOnTheNpcOpensTheDialogWithItsNameAndFirstLine()
    {
        using var ear = new SfxEar();
        Assert.AreSame(npc, interact.Nearest());
        Assert.IsTrue(interact.TryInteract());
        Assert.IsTrue(dialog.IsOpen);
        Assert.AreEqual(DisplayStyle.Flex, BoxDisplay);
        Assert.AreEqual("Tüccar Bora", root.Q<Label>("dialogName").text);
        Assert.AreEqual("Bir", Shown, "the whole line at once");
        Assert.IsTrue(UiLock.Taken, "the hero is held (and the E hint hidden) while it is open");
        CollectionAssert.AreEqual(new[] { SfxId.DialogBlip }, ear.Heard);
        Assert.Greater(npc.HintPoint.y, 1.6f, "the E sits over the 40 px (1.67 u) NPC");
    }

    [Test]
    public void LinesGoInOrderAndItClosesAfterTheLast()
    {
        using var ear = new SfxEar();
        interact.TryInteract();
        dialog.Next();
        Assert.AreEqual("İki", Shown);
        dialog.Next();
        Assert.AreEqual("Üç", Shown);
        Assert.IsTrue(dialog.IsOpen);
        Assert.AreEqual(3, ear.Heard.Count(s => s == SfxId.DialogBlip), "a blip per line");
        dialog.Next();
        Assert.IsFalse(dialog.IsOpen, "after the last line");
        Assert.AreEqual(DisplayStyle.None, BoxDisplay);
        Assert.IsFalse(UiLock.Taken);
        Assert.AreEqual(3, ear.Heard.Count(s => s == SfxId.DialogBlip), "no blip on closing");
    }

    [Test]
    public void EscClosesAtOnce()
    {
        interact.TryInteract();
        dialog.Close();
        Assert.IsFalse(dialog.IsOpen);
        Assert.AreEqual(DisplayStyle.None, BoxDisplay);
        Assert.IsFalse(UiLock.Taken);
        dialog.Next();
        Assert.IsFalse(dialog.IsOpen, "a stray press after closing does nothing");
    }

    // review focus 3: a held hero neither walks, swings, rolls, uses a skill nor E
    [Test]
    public void HeroDoesNothingWhileTalking()
    {
        interact.TryInteract();
        Assert.IsFalse(combat.CanAct, "HeroMover walks only when CanAct");
        combat.Attack();
        combat.Dodge();
        combat.UseSkill(0);
        Assert.AreEqual(HeroCombat.CombatState.Free, combat.State);
        Assert.IsTrue(combat.DodgeCooldown.Ready);
        Assert.IsTrue(combat.SkillCooldown(0).Ready);
        Assert.IsFalse(interact.TryInteract(), "E goes to the box, not the world");
        Assert.AreEqual("Bir", Shown);
    }

    // review focus 3: the press that closed it must not open it again
    [Test]
    public void TheClosingPressDoesNotReopenIt()
    {
        interact.TryInteract();
        for (int i = 0; i < Lines.Length; i++) dialog.Next();
        Assert.IsFalse(dialog.IsOpen);
        Assert.IsFalse(interact.TryInteract(), "same frame: the press is dropped");
        Assert.IsFalse(dialog.IsOpen);
    }

    // the world keeps going: a hit (or the killing blow) closes whatever panel is open and lets the hero go
    [Test]
    public void AHitClosesTheDialog()
    {
        Assert.IsTrue(interact.TryInteract());
        combat.TakeHit(new HitInfo { damage = 1, from = Home });
        Assert.IsFalse(dialog.IsOpen);
        Assert.AreEqual(DisplayStyle.None, BoxDisplay);
        Assert.IsFalse(UiLock.Taken);
    }

    [Test]
    public void AHitClosesTheTravelMenu()
    {
        menu.Open(Session.Kasaba);
        combat.TakeHit(new HitInfo { damage = 1, from = Home });
        Assert.IsFalse(menu.IsOpen);
        Assert.AreEqual(DisplayStyle.None, root.Q("travelMenu").style.display.value);
        Assert.IsFalse(UiLock.Taken);
    }

    [Test]
    public void DeathClosesTheDialog()
    {
        Assert.IsTrue(interact.TryInteract());
        combat.TakeHit(new HitInfo { damage = combat.Health.Max, from = Home });
        Assert.AreEqual(HeroCombat.CombatState.Dead, combat.State);
        Assert.IsFalse(dialog.IsOpen);
        Assert.IsFalse(UiLock.Taken);
    }

    [Test]
    public void AHitDoesNotStopATravel()
    {
        Travel.Go(Session.Kat1);
        combat.TakeHit(new HitInfo { damage = 1, from = Home });
        Assert.IsTrue(Travel.Busy);
        Assert.IsTrue(UiLock.Taken, "the travel still holds the hero");
    }

    [Test]
    public void NoLinesNoDialog()
    {
        dialog.Open("Kimse", new string[0]);
        Assert.IsFalse(dialog.IsOpen);
        Assert.IsFalse(UiLock.Taken);
    }

    // ---- choices (Stage 4b Task 7): buttons under the last line, W/S + E/Enter or a mouse click, Esc closes ----

    static readonly string[] Shop = { "Dükkân", "Hoşça kal" };
    VisualElement Choices => root.Q("dialogChoices");
    string[] ChoiceTexts => Choices.Query<Button>().ToList().Select(b => b.text).ToArray();
    bool On(int i) => Choices.Query<Button>().ToList()[i].ClassListContains("menu-item--on");

    [Test]
    public void ChoicesShowUnderTheLastLineOnly()
    {
        int picked = -1;
        dialog.Open("Tüccar Bora", Lines, Shop, i => picked = i);
        Assert.IsFalse(dialog.Choosing);
        Assert.AreEqual(DisplayStyle.None, Choices.style.display.value, "not under the first line");
        dialog.Next();
        Assert.AreEqual(DisplayStyle.None, Choices.style.display.value);
        dialog.Next();
        Assert.AreEqual("Üç", Shown, "the last line stays while choosing");
        Assert.IsTrue(dialog.Choosing);
        Assert.AreEqual(DisplayStyle.Flex, Choices.style.display.value);
        CollectionAssert.AreEqual(Shop, ChoiceTexts);
        Assert.IsTrue(On(0), "the first is highlighted");
        Assert.IsFalse(On(1));
        dialog.Pick(1); // a mouse click on "Hoşça kal" (the button calls Pick; the real mouse is checked in Play)
        Assert.AreEqual(1, picked);
        Assert.IsFalse(dialog.IsOpen, "a choice closes it");
        Assert.AreEqual(DisplayStyle.None, BoxDisplay);
        Assert.IsFalse(UiLock.Taken);
    }

    [Test]
    public void NoChoicesClosesAfterTheLastLineAsBefore()
    {
        dialog.Open("Muhafız Yaşar", Lines);
        dialog.Next();
        dialog.Next();
        Assert.IsFalse(dialog.Choosing);
        dialog.Next();
        Assert.IsFalse(dialog.IsOpen);
    }

    // the real Controls: E / Enter step the lines, then W/S move the highlight once per press and E picks; a click off the
    // buttons (the Attack action) picks nothing; Esc closes without a pick
    [Test]
    public void KeysPickAChoiceAndEscClosesWithoutOne()
    {
        var input = new InputTestFixture();
        input.Setup();
        InputAction attack = null;
        bool attackWasEnabled = false;
        try
        {
            var kb = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var refs = AssetDatabase.LoadAllAssetsAtPath("Assets/Game/Input/Controls.inputactions").OfType<InputActionReference>()
                .Where(r => (r.hideFlags & HideFlags.HideInHierarchy) == 0).ToList();
            var so = new SerializedObject(dialog);
            foreach (var (field, action) in new[] { ("move", "Move"), ("interact", "Interact"), ("click", "Attack"), ("close", "Pause") })
                so.FindProperty(field).objectReferenceValue = refs.Single(r => r.name == "Player/" + action);
            so.ApplyModifiedPropertiesWithoutUndo();
            attack = refs.Single(r => r.name == "Player/Attack").action;
            attackWasEnabled = attack.enabled;
            attack.Enable(); // Normally owned by HeroCombat.
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(DialogBox).GetMethod("OnEnable", flags).Invoke(dialog, null);
            var openedFrame = typeof(DialogBox).GetField("openedFrame", flags);
            var update = typeof(DialogBox).GetMethod("Update", flags);
            void Press(UnityEngine.InputSystem.Controls.ButtonControl key)
            {
                input.Press(key);
                openedFrame.SetValue(dialog, -1); // frameCount stays 0 in EditMode
                update.Invoke(dialog, null);
                input.Release(key);
                update.Invoke(dialog, null);
            }

            int picked = -1;
            dialog.Open("Tüccar Bora", Lines, Shop, i => picked = i);
            Press(kb.eKey);
            Press(kb.enterKey);
            Assert.IsTrue(dialog.Choosing);
            Assert.AreEqual(-1, picked, "the press that shows the last line picks nothing");
            Press(mouse.leftButton);
            Assert.IsTrue(dialog.IsOpen, "a click off the buttons picks nothing");
            Press(kb.sKey);
            Assert.IsTrue(On(1), "S moves down");
            Press(kb.sKey);
            Assert.IsTrue(On(0), "and round");
            Press(kb.wKey);
            Assert.IsTrue(On(1), "W moves up");
            Press(kb.eKey);
            Assert.AreEqual(1, picked);
            Assert.IsFalse(dialog.IsOpen);

            picked = -1;
            dialog.Open("Tüccar Bora", Lines, Shop, i => picked = i);
            Press(kb.eKey);
            Press(mouse.leftButton);
            Assert.IsTrue(dialog.Choosing);
            Press(kb.escapeKey);
            Assert.IsFalse(dialog.IsOpen, "Esc closes");
            Assert.AreEqual(-1, picked, "without a pick");
            Assert.IsFalse(UiLock.Taken);
        }
        finally
        {
            typeof(DialogBox).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(dialog, null);
            if (!attackWasEnabled) attack?.Disable();
            input.TearDown();
        }
    }

    [Test]
    public void AHitClosesItWhileChoosingWithoutAPick()
    {
        int picked = -1;
        dialog.Open("Tüccar Bora", new[] { "Bir" }, Shop, i => picked = i);
        Assert.IsTrue(dialog.Choosing, "one line: the choices show at once");
        combat.TakeHit(new HitInfo { damage = 1, from = Home });
        Assert.IsFalse(dialog.IsOpen);
        Assert.AreEqual(-1, picked);
        Assert.IsFalse(UiLock.Taken);
    }
}
