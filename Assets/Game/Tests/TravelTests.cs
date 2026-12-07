using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// The crystal, its travel menu, the input lock (UiLock) and the travel itself (fade, one load, fade in). EditMode: Time.frameCount
// stays 0 here, so a release holds for the rest of the test (the closing frame); TearDown clears it. Scene loads are faked.
public class TravelTests
{
    const string UxmlPath = "Assets/Game/UI/Hud.uxml";
    static readonly Vector3 Home = new Vector3(-600f, 0f, 600f); // away from anything an open scene has at the origin

    GameObject heroGo, hudGo, crystalGo, owner;
    HeroCombat combat;
    HeroInteract interact;
    TravelMenu menu;
    Hud hud;
    VisualElement root;

    [SetUp]
    public void Make()
    {
        Travel.NewRun();
        heroGo = new GameObject("TravelTestHero") { layer = HeroCombat.HeroLayer };
        heroGo.AddComponent<HeroMover>().GetComponent<CharacterController>().radius = 0.25f;
        heroGo.AddComponent<HeroAnimator>();
        heroGo.AddComponent<SpriteFlash>();
        var fx = heroGo.AddComponent<HitFx>();
        var so = new SerializedObject(fx);
        so.FindProperty("sprites").objectReferenceValue = AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset");
        so.ApplyModifiedPropertiesWithoutUndo();
        combat = heroGo.AddComponent<HeroCombat>();
        interact = heroGo.AddComponent<HeroInteract>();
        heroGo.transform.position = Home;

        hudGo = new GameObject("TravelTestHud");
        hud = hudGo.AddComponent<Hud>();
        menu = hudGo.AddComponent<TravelMenu>();
        root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath).Instantiate();
        hud.Attach(root);
        menu.Attach(root);

        crystalGo = new GameObject("TravelTestCrystal");
        crystalGo.transform.position = Home + new Vector3(0f, 0f, 1f);
        crystalGo.AddComponent<SpriteRenderer>();
        crystalGo.AddComponent<BoxCollider>();
        crystalGo.AddComponent<Crystal>().frames = Enumerable.Range(0, 4).Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Town/spr_crystal_{i}.png")).ToArray();
        owner = new GameObject("TravelTestOwner");
        Physics.SyncTransforms();
    }

    [TearDown]
    public void Clean()
    {
        foreach (var t in Object.FindObjectsByType<Travel>()) Object.DestroyImmediate(t.gameObject);
        foreach (var f in Object.FindObjectsByType<SpriteFx>()) Object.DestroyImmediate(f.gameObject);
        foreach (var s in Object.FindObjectsByType<HitStop>()) Object.DestroyImmediate(s.gameObject);
        foreach (var go in new[] { heroGo, hudGo, crystalGo, owner }) if (go != null) Object.DestroyImmediate(go);
        Travel.NewRun();
        Time.timeScale = 1f;
    }

    Button Item(string place) => root.Q("travelList").Query<Button>().ToList()[Session.Places.ToList().IndexOf(place)];

    // ---- UiLock ----

    [Test]
    public void LockHoldsWhileAnyOwnerHoldsIt()
    {
        Assert.IsFalse(UiLock.Held);
        var other = new GameObject("TravelTestOther");
        UiLock.Take(owner);
        UiLock.Take(other);
        UiLock.Take(owner); // twice: still one hold
        Assert.IsTrue(UiLock.Taken);
        UiLock.Release(owner);
        Assert.IsTrue(UiLock.Taken, "the other still holds it");
        Object.DestroyImmediate(other);
        Assert.IsFalse(UiLock.Taken, "a destroyed owner (its scene unloaded) holds nothing");
    }

    // review focus 3: the press that closed a panel must not reach the hero in the same frame
    [Test]
    public void LockStillHoldsForTheFrameItWasLetGo()
    {
        UiLock.Take(owner);
        UiLock.Release(owner);
        Assert.IsFalse(UiLock.Taken);
        Assert.IsTrue(UiLock.Held, "the rest of this frame");
    }

    // final review finding 1: the frame after the release the hero is free again (EditMode's frameCount never moves: step a fake one)
    [Test]
    public void LockLetsGoTheFrameAfter()
    {
        var real = UiLock.Frame;
        int frame = 10;
        UiLock.Frame = () => frame;
        try
        {
            UiLock.Take(owner);
            UiLock.Release(owner);
            Assert.IsTrue(UiLock.Held, "the frame it was let go in");
            frame++;
            Assert.IsFalse(UiLock.Held, "the next frame");
        }
        finally
        {
            UiLock.Frame = real;
        }
    }

    [Test]
    public void NewRunClearsTheSessionAndTheLock()
    {
        Session.BossDefeated = Session.ChestOpened = true;
        Session.Potions.Add(2);
        UiLock.Take(owner);
        Travel.NewRun();
        Assert.IsFalse(Session.BossDefeated);
        Assert.IsFalse(Session.ChestOpened);
        Assert.AreEqual(Tuning.StartPotions, Session.Potions.Count);
        Assert.IsFalse(UiLock.Held);
        Assert.IsFalse(Travel.Busy);
        Assert.AreEqual(0f, Travel.Black);
        var at = typeof(Travel).GetMethod(nameof(Travel.NewRun)).GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
        Assert.IsNotNull(at, "runs when Play starts (domain reload is off: statics survive between runs)");
        Assert.AreEqual(RuntimeInitializeLoadType.SubsystemRegistration, at.loadType);
    }

    // review focus 3: a held hero neither walks, swings, rolls, uses a skill nor E
    [Test]
    public void HeldHeroDoesNothing()
    {
        Assert.IsTrue(combat.CanAct);
        UiLock.Take(owner);
        Assert.IsFalse(combat.CanAct, "HeroMover walks only when CanAct");
        combat.Attack();
        combat.Dodge();
        combat.UseSkill(0);
        Assert.AreEqual(HeroCombat.CombatState.Free, combat.State);
        Assert.IsTrue(combat.DodgeCooldown.Ready);
        Assert.IsTrue(combat.SkillCooldown(0).Ready);
        Assert.IsFalse(interact.TryInteract());
        Assert.IsFalse(menu.IsOpen);
    }

    // ---- crystal and menu ----

    [Test]
    public void EOnTheCrystalOpensTheMenuWithAChime()
    {
        using var ear = new SfxEar();
        Assert.AreSame(crystalGo.GetComponent<Crystal>(), interact.Nearest());
        Assert.IsTrue(interact.TryInteract());
        Assert.IsTrue(menu.IsOpen);
        Assert.AreEqual(DisplayStyle.Flex, root.Q("travelMenu").style.display.value);
        Assert.IsTrue(UiLock.Held, "the hero is held while it is open");
        CollectionAssert.AreEqual(new[] { SfxId.CrystalMenu }, ear.Heard);
        Assert.Greater(crystalGo.GetComponent<Crystal>().HintPoint.y, 1.9f, "the E sits over the 2 u crystal");
    }

    // review focus 3: closing with E must not open it again with the same press
    [Test]
    public void TheClosingPressDoesNotReopenIt()
    {
        interact.TryInteract();
        menu.Close();
        Assert.IsFalse(menu.IsOpen);
        Assert.AreEqual(DisplayStyle.None, root.Q("travelMenu").style.display.value);
        Assert.IsFalse(UiLock.Taken);
        Assert.IsFalse(interact.TryInteract(), "same frame: the press is dropped");
        Assert.IsFalse(menu.IsOpen);
    }

    [Test]
    public void MenuListsThePlacesWithHereGreyed()
    {
        Assert.AreEqual("Kasaba", TravelMenu.Label(Session.Kasaba));
        Assert.AreEqual("1. Kat", TravelMenu.Label(Session.Kat1));
        menu.Open(Session.Kasaba);
        CollectionAssert.AreEqual(new[] { "Kasaba", "1. Kat" }, root.Q("travelList").Query<Button>().ToList().Select(b => b.text));
        Assert.IsFalse(Item(Session.Kasaba).enabledSelf, "you are here");
        Assert.IsTrue(Item(Session.Kat1).enabledSelf);
        Assert.AreEqual(Session.Kat1, menu.Highlighted, "starts on the first place you can go");
        menu.Step(1);
        Assert.AreEqual(Session.Kat1, menu.Highlighted, "skips the greyed one");
        menu.Close();

        menu.Open("Diorama"); // nowhere on the list: every place is open
        Assert.AreEqual(Session.Kasaba, menu.Highlighted);
        menu.Step(1);
        Assert.AreEqual(Session.Kat1, menu.Highlighted);
        menu.Step(1);
        Assert.AreEqual(Session.Kasaba, menu.Highlighted, "wraps round");
        menu.Step(-1);
        Assert.AreEqual(Session.Kat1, menu.Highlighted);
        Assert.IsTrue(Item(Session.Kat1).ClassListContains("menu-item--on"));
        Assert.IsFalse(Item(Session.Kasaba).ClassListContains("menu-item--on"));
    }

    [Test]
    public void DefeatedGuardianUnlocksTheDesertWhenItsSceneShips()
    {
        Session.BossDefeated = true;
        menu.Open(Session.Kat1);
        var upcoming = root.Q("travelList").Query<Button>().ToList().Last();
        Assert.AreEqual(TravelMenu.DesertAvailable ? TravelMenu.Label(Session.Kat2) : FloorGate.Upcoming, upcoming.text);
        Assert.AreEqual(TravelMenu.DesertAvailable, upcoming.enabledSelf);
        menu.Step(1);
        Assert.AreEqual(TravelMenu.DesertAvailable ? Session.Kat2 : Session.Kasaba, menu.Highlighted);
        menu.Pick(FloorGate.Upcoming);
        Assert.IsTrue(menu.IsOpen);
        Assert.IsFalse(Travel.Busy);
    }

    [Test]
    public void SavedOpenGateTurnsItsStoneColliderIntoATravelTrigger()
    {
        var gateObject = new GameObject("Test gate", typeof(SpriteRenderer), typeof(BoxCollider));
        try
        {
            var gate = gateObject.AddComponent<FloorGate>();
            var glowObject = new GameObject("Glow", typeof(Light));
            glowObject.transform.SetParent(gateObject.transform);
            gate.glow = glowObject.GetComponent<Light>();
            gate.shaft = new GameObject("Shaft");
            gate.shaft.transform.SetParent(gateObject.transform);
            Session.BossDefeated = true;
            typeof(FloorGate).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(gate, null);
            Assert.IsTrue(gate.Opened);
            Assert.IsTrue(gateObject.GetComponent<BoxCollider>().isTrigger);
            Assert.IsTrue(gateObject.GetComponent<Rigidbody>().isKinematic);
        }
        finally { Object.DestroyImmediate(gateObject); }
    }

    // final review finding 2: W held while walking up to the crystal is not a push once the menu opens; a new push still steps
    [Test]
    public void AKeyHeldWhenTheMenuOpensDoesNotMoveTheHighlight()
    {
        var input = new InputTestFixture();
        input.Setup();
        var asset = ScriptableObject.CreateInstance<InputActionAsset>(); // a reference needs its action in an asset
        try
        {
            var kb = InputSystem.AddDevice<Keyboard>();
            var map = asset.AddActionMap("TravelTestInput");
            var move = map.AddAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s");
            map.Enable();
            var so = new SerializedObject(menu);
            so.FindProperty("move").objectReferenceValue = InputActionReference.Create(move);
            so.ApplyModifiedPropertiesWithoutUndo();
            var openedFrame = typeof(TravelMenu).GetField("openedFrame", BindingFlags.Instance | BindingFlags.NonPublic);
            var update = typeof(TravelMenu).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            void NextFrame() { openedFrame.SetValue(menu, -1); update.Invoke(menu, null); } // frameCount stays 0 in EditMode

            input.Press(kb.wKey);
            menu.Open("Diorama"); // every place open, so a step would show
            Assert.AreEqual(Session.Kasaba, menu.Highlighted);
            NextFrame();
            Assert.AreEqual(Session.Kasaba, menu.Highlighted, "the held W is not a push");
            input.Release(kb.wKey);
            NextFrame();
            input.Press(kb.sKey);
            NextFrame();
            Assert.AreEqual(Session.Kat1, menu.Highlighted, "a new push steps");
        }
        finally
        {
            Object.DestroyImmediate(asset);
            input.TearDown();
        }
    }

    [Test]
    public void PickingAPlaceClosesTheMenuAndTravels()
    {
        menu.Open(Session.Kasaba);
        menu.Pick(Session.Kasaba);
        Assert.IsTrue(menu.IsOpen, "here: nothing happens");
        Assert.IsFalse(Travel.Busy);
        menu.Choose(); // the highlighted one (E / Enter)
        Assert.IsFalse(menu.IsOpen);
        Assert.IsTrue(Travel.Busy);
        Assert.AreEqual(Session.Kat1, Object.FindAnyObjectByType<Travel>().Destination);
        Assert.IsTrue(UiLock.Taken, "the travel holds the hero now");
        menu.Open(Session.Kasaba);
        Assert.IsFalse(menu.IsOpen, "no menu while travelling");
    }

    // ---- travel ----

    // review focus 1: fade out on real time, one load, wait for the scene, fade in, let go
    [Test]
    public void TravelFadesLoadsOnceAndFadesIn()
    {
        using var ear = new SfxEar();
        var travel = Travel.Go(Session.Kat1);
        Assert.IsNotNull(travel);
        var loads = new System.Collections.Generic.List<string>();
        travel.load = loads.Add;
        Assert.IsNull(Travel.Go(Session.Kasaba), "a second pick while one runs is dropped");
        Assert.IsTrue(UiLock.Held);

        for (int i = 0; i < 5; i++) travel.Tick(Tuning.TravelFade / 10f); // 0.03 s frames: half way
        Assert.AreEqual(0.5f, Travel.Black, 1e-4f);
        hud.Refresh(0f);
        Assert.AreEqual(0.5f, root.Q("fade").style.opacity.value, 1e-4f, "the HUD's black cover shows it");
        CollectionAssert.IsEmpty(loads);
        for (int i = 0; i < 20; i++) travel.Tick(1f / 30f);
        CollectionAssert.AreEqual(new[] { Session.Kat1 }, loads, "loads once, when black");
        Assert.AreEqual(1f, Travel.Black);
        Assert.IsTrue(UiLock.Taken);

        travel.Arrive(); // the new scene is in
        Assert.AreEqual(SfxId.Teleport, ear.Heard.Last());
        var light = Object.FindObjectsByType<SpriteFx>().Single(f => f.name == "Teleport");
        Assert.AreEqual(Home.x, light.transform.position.x, 1e-4f);
        Assert.Greater(light.transform.position.y, 1.2f, "the column's centre: it stands on the hero's feet");
        travel.Tick(2f); // the frame after a load carries the load's time
        Assert.Greater(Travel.Black, 0.5f, "the fade-in still plays");
        for (int i = 0; i < 20 && Travel.Busy; i++) travel.Tick(1f / 30f); // it removes itself when clear
        Assert.AreEqual(0f, Travel.Black);
        Assert.IsFalse(Travel.Busy);
        Assert.IsFalse(UiLock.Taken, "let go");
        Assert.AreEqual(1, loads.Count);
    }

    // review focus 1: a hit-stop or a shake running when the travel starts ends there
    [Test]
    public void TravelLiftsHitStopAndShake()
    {
        var rigGo = new GameObject("TravelTestRig");
        try
        {
            var rig = rigGo.AddComponent<CameraRig>();
            rig.Shake.Add(1f, 5f);
            rig.Shake.Tick(0.01f);
            HitStop.Request(1f);
            Assert.AreEqual(0f, Time.timeScale);
            Travel.Go(Session.Kat1);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(0f, rig.Shake.Amplitude);
            Assert.AreEqual(Vector3.zero, rig.Shake.Offset);
        }
        finally
        {
            Object.DestroyImmediate(rigGo);
        }
    }
}
