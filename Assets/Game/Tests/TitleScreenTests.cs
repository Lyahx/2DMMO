using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UIElements;

// Stage 5a Task 5: Kasaba's title mode and the slot list (review focus 4). The title opens in town only with no slot loaded,
// when a run starts there or the Esc menu goes back to it; the hero is hidden and held, the HUD hidden, the camera sways.
// Devam loads lastSlot, Oyna lists the slots: a full one continues, an empty one starts a new game, an unreadable one only
// deletes, and every delete asks first. Saves go to a temp folder; the real lastSlot and volumes are put back.
// EditMode: Time.frameCount stays 0, so UiLock's clock is stepped by hand (frame).
public class TitleScreenTests
{
    const string UxmlPath = "Assets/Game/UI/Hud.uxml", ControlsPath = "Assets/Game/Input/Controls.inputactions";
    static readonly Vector3 Home = new Vector3(900f, 0f, -900f); // away from anything an open scene has at the origin
    static readonly string[] PrefKeys = { SettingsPanel.MasterKey, SettingsPanel.SfxKey, SettingsPanel.MusicKey, SaveGame.LastSlotKey };
    static readonly string[] GameHud = { "hpFrame", "xpFrame", "levelText", "slots", "questTracker", "saved" };
    static readonly string[] Main = { "Devam", "Oyna", "Ayarlar", "Çıkış" };

    string dir;
    System.Func<string> realScene;
    (bool has, int value)[] prefs;
    float listener, sfx;
    readonly List<GameObject> made = new();
    int frame;

    // One Kasaba as it loads: a hero, the camera rig, the HUD with its Esc menu, settings and title screen.
    sealed class Town
    {
        public HeroCombat hero;
        public CameraRig rig;
        public PauseMenu pause;
        public SettingsPanel settings;
        public TitleScreen title;
        public VisualElement root;
        public GameObject[] objects;
    }

    static void Call(Object component, string message) =>
        component.GetType().GetMethod(message, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, null);

    static void Set(Object component, string field, Object value)
    {
        var so = new SerializedObject(component);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static InputActionReference Action(string name) => AssetDatabase.LoadAllAssetsAtPath(ControlsPath).OfType<InputActionReference>()
        .Single(r => (r.hideFlags & HideFlags.HideInHierarchy) == 0 && r.name == "Player/" + name);

    [SetUp]
    public void Make()
    {
        Travel.NewRun(); // a run starting in town
        frame = 1;
        UiLock.Frame = () => frame;
        dir = Path.Combine(Path.GetTempPath(), "2dmmo-title-tests-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        SaveGame.Slots = new SaveSlots(dir);
        realScene = SaveGame.ActiveScene;
        SaveGame.ActiveScene = () => Session.Kasaba;
        prefs = PrefKeys.Select(k => (PlayerPrefs.HasKey(k), PlayerPrefs.GetInt(k))).ToArray();
        PlayerPrefs.DeleteKey(SaveGame.LastSlotKey);
        listener = AudioListener.volume;
        sfx = SfxPlayer.Volume;
    }

    [TearDown]
    public void Clean()
    {
        DropTravels();
        foreach (var go in made) if (go != null) Object.DestroyImmediate(go);
        made.Clear();
        SaveGame.Slots = null;
        SaveGame.ActiveScene = realScene;
        for (int i = 0; i < PrefKeys.Length; i++)
            if (prefs[i].has) PlayerPrefs.SetInt(PrefKeys[i], prefs[i].value);
            else PlayerPrefs.DeleteKey(PrefKeys[i]);
        PlayerPrefs.Save();
        AudioListener.volume = listener;
        SfxPlayer.Volume = sfx;
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        UiLock.Frame = () => Time.frameCount;
        Travel.NewRun();
    }

    static void DropTravels()
    {
        foreach (var t in Object.FindObjectsByType<Travel>()) Object.DestroyImmediate(t.gameObject);
    }

    GameObject Made(GameObject go)
    {
        made.Add(go);
        return go;
    }

    Town MakeTown()
    {
        var t = new Town();
        var heroGo = Made(new GameObject("TitleTestHero"));
        heroGo.transform.position = Home;
        var animator = heroGo.AddComponent<HeroAnimator>();
        var bodyGo = new GameObject("Body", typeof(SpriteRenderer), typeof(Billboard));
        bodyGo.transform.SetParent(heroGo.transform, false);
        Set(animator, "body", bodyGo.GetComponent<SpriteRenderer>());
        t.hero = heroGo.AddComponent<HeroCombat>();
        var rigGo = Made(new GameObject("TitleTestRig"));
        rigGo.transform.position = Home;
        t.rig = rigGo.AddComponent<CameraRig>();
        t.rig.target = heroGo.transform;
        var hudGo = Made(new GameObject("TitleTestHud"));
        t.settings = hudGo.AddComponent<SettingsPanel>();
        t.pause = hudGo.AddComponent<PauseMenu>();
        t.title = hudGo.AddComponent<TitleScreen>();
        Set(t.title, "hero", t.hero);
        Set(t.title, "rig", t.rig);
        t.objects = new[] { heroGo, rigGo, hudGo };
        t.root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath).Instantiate();
        t.settings.Attach(t.root);
        t.pause.Attach(t.root);
        t.title.Attach(t.root); // Start: the scene is in
        return t;
    }

    // The scene unloads: its objects go, and what they held with them.
    static void Leave(Town t)
    {
        foreach (var go in t.objects) Object.DestroyImmediate(go);
    }

    static List<Button> Buttons(Town t) => t.root.Q("titleList").Query<Button>().ToList();
    static string[] Labels(Town t) => Buttons(t).Select(b => b.text).ToArray();
    static bool[] Enabled(Town t) => Buttons(t).Select(b => b.enabledSelf).ToArray();
    static int Lit(Town t) => Buttons(t).FindIndex(b => b.ClassListContains("menu-item--on"));
    static string Heading(Town t) => t.root.Q<Label>("titleHeading").text;
    static bool Shown(Town t, string name) => t.root.Q(name).style.display.value == DisplayStyle.Flex;

    static SaveData Save(int level, string scene, float seconds, int gold = 0)
    {
        var d = Session.ToSave(50);
        d.Level = level;
        d.Scene = scene;
        d.PlayTime = seconds;
        d.Gold = gold;
        return d;
    }

    void Unreadable(int slot) => File.WriteAllText(Path.Combine(dir, $"slot{slot}.json"), "{ broken");

    static void Click(Button b) =>
        ((System.Action)typeof(Clickable).GetField("clicked", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(b.clickable))?.Invoke();

    void Press(InputTestFixture input, ButtonControl key, params MonoBehaviour[] order)
    {
        input.Press(key);
        foreach (var c in order) Call(c, "Update");
        input.Release(key);
        foreach (var c in order) Call(c, "Update"); // the frame the key comes up: nothing happens on a release
        frame++;
    }

    InputTestFixture Input(out Keyboard kb, Town t)
    {
        var input = new InputTestFixture();
        input.Setup();
        kb = InputSystem.AddDevice<Keyboard>();
        foreach (var c in new MonoBehaviour[] { t.title, t.pause })
        {
            Set(c, "move", Action("Move"));
            Set(c, "interact", Action("Interact"));
            Set(c, "close", Action("Pause"));
        }
        Set(t.settings, "move", Action("Move"));
        foreach (var c in new MonoBehaviour[] { t.title, t.pause, t.settings }) Call(c, "OnEnable");
        return input;
    }

    static void Done(InputTestFixture input, Town t)
    {
        foreach (var c in new MonoBehaviour[] { t.title, t.pause, t.settings }) Call(c, "OnDisable");
        input.TearDown();
    }

    // review focus 4: a run that starts in town opens on the title: hero hidden and held, HUD hidden, the camera sways, no Esc menu
    [Test]
    public void ARunStartingInTownOpensOnTheTitle()
    {
        var town = MakeTown();
        Assert.IsTrue(town.title.IsOpen);
        Assert.IsTrue(Shown(town, "title"));
        Assert.AreEqual("2DMMO", town.root.Q<Label>("titleName").text);
        CollectionAssert.AreEqual(Main, Labels(town));
        Assert.IsFalse(Buttons(town).Any(b => b.focusable), "no button takes focus");
        Assert.IsTrue(UiLock.Taken, "the hero is held");
        Assert.IsFalse(town.hero.CanAct);
        Assert.IsTrue(town.hero.GetComponentsInChildren<Renderer>().All(r => !r.enabled), "and hidden");
        Assert.IsTrue(town.hero.gameObject.activeSelf, "not switched off: its OnDisable would disable the shared Move and E");
        foreach (var name in GameHud) Assert.AreEqual(DisplayStyle.None, town.root.Q(name).style.display.value, name + " hidden");

        Assert.IsNull(town.rig.target, "the camera does not follow the hero");
        var start = town.rig.transform.position;
        town.title.Sway(Tuning.TitleSwaySeconds / 4f);
        var side = town.rig.transform.position;
        Assert.AreEqual(Tuning.TitleSway, Vector3.Distance(start, side), 1e-3f, "it slides over the square");
        Assert.AreEqual(start.y, side.y, 1e-4f);
        town.title.Sway(Tuning.TitleSwaySeconds * 3f / 4f);
        Assert.AreEqual(0f, Vector3.Distance(start, town.rig.transform.position), 1e-3f, "and comes back");

        var input = Input(out var kb, town);
        try
        {
            Assert.AreEqual(1, Lit(town), "no lastSlot: Devam grey, Oyna lit");
            Press(input, kb.escapeKey, town.pause, town.title);
            Press(input, kb.escapeKey, town.title, town.pause);
            Assert.IsFalse(town.pause.IsOpen, "no Esc menu on the title");
            Assert.IsTrue(town.title.IsOpen);
            Press(input, kb.sKey, town.title, town.pause);
            Assert.AreEqual(2, Lit(town));
            Press(input, kb.wKey, town.title, town.pause);
            Press(input, kb.wKey, town.title, town.pause);
            Assert.AreEqual(3, Lit(town), "W skips the grey Devam, round the top");
            Press(input, kb.sKey, town.title, town.pause);
            Assert.AreEqual(1, Lit(town), "S round the bottom, past Devam, to Oyna");
            Press(input, kb.eKey, town.title, town.pause);
            Assert.AreEqual("Yuva seç", Heading(town), "E on Oyna: the slot list");
        }
        finally
        {
            Done(input, town);
        }
    }

    // a slot loaded, or a run that started in Kat1 (the Editor's quick Play) and crossed to town: no title
    [Test]
    public void NoTitleWithASlotOrAfterATravelFromKat1()
    {
        Session.Slot = 1;
        var loaded = MakeTown();
        Assert.IsFalse(loaded.title.IsOpen, "a slot is loaded");
        Assert.IsFalse(Shown(loaded, "title"));
        Assert.IsFalse(UiLock.Taken);
        Assert.IsTrue(loaded.hero.GetComponentsInChildren<Renderer>().All(r => r.enabled));
        Assert.AreSame(loaded.hero.transform, loaded.rig.target);
        foreach (var name in GameHud) Assert.AreNotEqual(DisplayStyle.None, loaded.root.Q(name).style.display.value, name);
        Leave(loaded);

        Session.Slot = null;
        Travel.Go(Session.Kasaba); // Play started in Kat1, the crystal took the hero to town
        DropTravels();
        var crossed = MakeTown();
        Assert.IsFalse(crossed.title.IsOpen, "an unsaved run from Kat1 plays on");
        Assert.IsFalse(UiLock.Taken);
    }

    // review focus 4: "Kaydet ve ana menüye dön" saves, lets the slot go and the town it reaches opens on the title
    [Test]
    public void BackToTheTitleFromTheEscMenuOpensIt()
    {
        Travel.Go(Session.Kat1); // the run went on past the title
        DropTravels();
        Session.Slot = 2;
        Session.AddGold(30);
        var kat1 = MakeTown();
        Assert.IsFalse(kat1.title.IsOpen);
        kat1.pause.Open();
        kat1.pause.Pick(2);
        Assert.AreEqual(SlotState.Ok, SaveGame.Slots.Read(2, out var data));
        Assert.AreEqual(30, data.Gold);
        Assert.IsNull(Session.Slot);
        Assert.AreEqual(Session.Kasaba, Object.FindObjectsByType<Travel>().Single().Destination);
        Leave(kat1);
        DropTravels();

        var town = MakeTown();
        Assert.IsTrue(town.title.IsOpen, "back on the title");
        Assert.IsTrue(UiLock.Taken);
        Assert.AreEqual(0, Lit(town), "Devam (slot 2) lit");
    }

    // Devam: lastSlot's save, to its scene
    [Test]
    public void DevamLoadsTheLastSlotAndGoesToItsScene()
    {
        SaveGame.Slots.Write(2, Save(4, Session.Kat1, 100f, gold: 77));
        PlayerPrefs.SetInt(SaveGame.LastSlotKey, 2);
        var town = MakeTown();
        CollectionAssert.AreEqual(new[] { true, true, true, true }, Enabled(town));
        Assert.AreEqual(0, Lit(town), "Devam lit");
        town.title.Pick(0);
        Assert.AreEqual(2, Session.Slot);
        Assert.AreEqual(77, Session.Gold);
        Assert.AreEqual(4, Session.Progression.Level);
        Assert.AreEqual(Session.Kat1, Object.FindObjectsByType<Travel>().Single().Destination);
        town.title.Pick(0);
        town.title.Pick(1);
        Assert.AreEqual(1, Object.FindObjectsByType<Travel>().Length, "nothing more while it travels");
        Assert.AreNotEqual("Yuva seç", Heading(town));

        Leave(town);
        var arrived = MakeTown(); // where it arrives (a Kasaba save reloads the town too: Continue always travels): no title
        Assert.IsFalse(arrived.title.IsOpen);
    }

    // Devam is grey and cannot be picked with no lastSlot, an empty one or one that cannot be read
    [Test]
    public void DevamIsGreyWithoutAReadableLastSlot()
    {
        Unreadable(3);
        foreach (int? last in new int?[] { null, 1, 3 })
        {
            if (last is int n) PlayerPrefs.SetInt(SaveGame.LastSlotKey, n);
            var town = MakeTown();
            Assert.IsFalse(Enabled(town)[0], $"lastSlot {last}");
            Assert.AreEqual(1, Lit(town), "Oyna lit");
            town.title.Pick(0);
            Assert.IsNull(Session.Slot);
            Assert.AreEqual(0, Object.FindObjectsByType<Travel>().Length);
            Leave(town);
        }
    }

    // the slot list: a full slot's line, "Yeni oyun", "Okunamadı" (only Sil), and Geri; a full one continues
    [Test]
    public void TheSlotListShowsEachSlot()
    {
        SaveGame.Slots.Write(1, Save(4, Session.Kat1, 4320f));
        Unreadable(3);
        var town = MakeTown();
        town.title.Pick(1);
        Assert.AreEqual("Yuva seç", Heading(town));
        CollectionAssert.AreEqual(new[] { "Sv 4 · 1. Kat · 1 sa 12 dk", "Sil", "Yeni oyun", "Okunamadı", "Sil", "Geri" }, Labels(town));
        CollectionAssert.AreEqual(new[] { true, true, true, false, true, true }, Enabled(town), "Okunamadı only deletes");
        Assert.AreEqual(0, Lit(town));

        town.title.Pick(3);
        Assert.IsNull(Session.Slot, "an unreadable slot does not play");
        Assert.AreEqual(0, Object.FindObjectsByType<Travel>().Length);
        Assert.AreEqual("Yuva seç", Heading(town));

        town.title.Pick(0);
        Assert.AreEqual(1, Session.Slot);
        Assert.AreEqual(Session.Kat1, Object.FindObjectsByType<Travel>().Single().Destination);

        Assert.AreEqual("Sv 1 · Kasaba · 0 dk", TitleScreen.SlotText(Save(1, Session.Kasaba, 59f)));
        Assert.AreEqual("Sv 12 · Kasaba · 2 sa 0 dk", TitleScreen.SlotText(Save(12, Session.Kasaba, 7200f)));
    }

    // Yeni oyun: a clean Session, the slot's first save, and the hero free in town
    [Test]
    public void NewGameStartsCleanWritesTheSlotAndFreesTheHero()
    {
        Session.AddGold(50); // left over from a run the Esc menu left
        Session.ChestOpened = true;
        Session.PlayTime = 99f;
        var town = MakeTown();
        town.title.Pick(1);
        CollectionAssert.AreEqual(new[] { "Yeni oyun", "Yeni oyun", "Yeni oyun", "Geri" }, Labels(town));
        town.title.Pick(1);
        Assert.AreEqual(2, Session.Slot);
        Assert.AreEqual(0, Session.Gold, "a clean Session");
        Assert.IsFalse(Session.ChestOpened);
        Assert.AreEqual(0f, Session.PlayTime);
        Assert.AreEqual(1, Session.Progression.Level);
        var travel = Object.FindObjectsByType<Travel>().Single();
        Assert.AreEqual(Session.Kasaba, travel.Destination, "to the town's start");

        Leave(town); // the town reloads
        var fresh = MakeTown();
        travel.Arrive();
        Assert.AreEqual(SlotState.Ok, SaveGame.Slots.Read(2, out var data), "the first save");
        Assert.AreEqual(Session.Kasaba, data.Scene);
        Assert.AreEqual(1, data.Level);
        Assert.AreEqual(0, data.Gold);
        Assert.AreEqual(2, PlayerPrefs.GetInt(SaveGame.LastSlotKey));
        Assert.IsFalse(File.Exists(Path.Combine(dir, "slot1.json")), "only its own slot");
        Assert.IsFalse(fresh.title.IsOpen, "no title in the town it starts in");
        Assert.IsTrue(fresh.hero.GetComponentsInChildren<Renderer>().All(r => r.enabled));
        for (int i = 0; i < 10 && Travel.Busy; i++) travel.Tick(1f);
        frame++;
        Assert.IsTrue(fresh.hero.CanAct, "the hero is free");
    }

    // Sil asks first: Hayır and Esc keep the slot, Evet deletes it (and lastSlot when it pointed there)
    [Test]
    public void DeletingAsksFirst()
    {
        SaveGame.Slots.Write(1, Save(4, Session.Kat1, 4320f));
        Unreadable(3);
        PlayerPrefs.SetInt(SaveGame.LastSlotKey, 1);
        var town = MakeTown();
        var input = Input(out var kb, town);
        try
        {
            town.title.Pick(1);
            town.title.Pick(1);
            Assert.AreEqual("Emin misin?", Heading(town));
            CollectionAssert.AreEqual(new[] { "Evet", "Hayır" }, Labels(town));
            Assert.AreEqual(1, Lit(town), "Hayır lit");
            town.title.Pick(1);
            Assert.AreEqual("Yuva seç", Heading(town), "Hayır: back to the list");
            Assert.AreEqual(SlotState.Ok, SaveGame.Slots.Read(1, out _), "not deleted");

            town.title.Pick(1);
            Press(input, kb.escapeKey, town.title, town.pause);
            Assert.AreEqual("Yuva seç", Heading(town), "Esc: back to the list");
            Assert.AreEqual(SlotState.Ok, SaveGame.Slots.Read(1, out _), "not deleted");
            Press(input, kb.sKey, town.title, town.pause);
            Press(input, kb.eKey, town.title, town.pause);
            Assert.AreEqual("Emin misin?", Heading(town), "S and E on Sil");
            Press(input, kb.eKey, town.title, town.pause);
            Assert.AreEqual(SlotState.Ok, SaveGame.Slots.Read(1, out _), "E on the lit Hayır keeps it");

            town.title.Pick(1);
            town.title.Pick(0);
            Assert.AreEqual(SlotState.Empty, SaveGame.Slots.Read(1, out _), "Evet deletes it");
            Assert.IsFalse(PlayerPrefs.HasKey(SaveGame.LastSlotKey), "Devam no longer points there");
            CollectionAssert.AreEqual(new[] { "Yeni oyun", "Yeni oyun", "Okunamadı", "Sil", "Geri" }, Labels(town));

            PlayerPrefs.SetInt(SaveGame.LastSlotKey, 2);
            town.title.Pick(3);
            town.title.Pick(0);
            Assert.AreEqual(SlotState.Empty, SaveGame.Slots.Read(3, out _), "an unreadable slot deletes");
            Assert.AreEqual(2, PlayerPrefs.GetInt(SaveGame.LastSlotKey), "another slot's lastSlot stays");
        }
        finally
        {
            Done(input, town);
        }
    }

    // Esc and Geri go back a screen; the settings' Geri returns to whichever opened them (title or Esc menu)
    [Test]
    public void EscAndGeriGoBack()
    {
        var town = MakeTown();
        var input = Input(out var kb, town);
        try
        {
            town.title.Pick(1);
            Press(input, kb.escapeKey, town.title, town.pause);
            CollectionAssert.AreEqual(Main, Labels(town), "Esc: from the list to the title");
            Assert.AreEqual(1, Lit(town), "Oyna lit");
            Press(input, kb.escapeKey, town.title, town.pause);
            Assert.IsTrue(town.title.IsOpen, "Esc on the title does nothing");
            CollectionAssert.AreEqual(Main, Labels(town));
            town.title.Pick(1);
            town.title.Pick(3); // Geri
            CollectionAssert.AreEqual(Main, Labels(town), "Geri: back to the title");

            town.title.Pick(2);
            Assert.IsTrue(town.settings.IsOpen, "Ayarlar");
            Assert.IsTrue(Shown(town, "settings"));
            Assert.IsFalse(Shown(town, "titleMenu"), "in the title menu's place");
            Press(input, kb.escapeKey, town.title, town.pause);
            Assert.IsFalse(town.settings.IsOpen, "Esc closes them");
            Assert.IsTrue(Shown(town, "titleMenu"));
            Assert.AreEqual(2, Lit(town), "Ayarlar lit");
            Assert.IsFalse(town.pause.IsOpen);

            town.title.Pick(2);
            Click(town.root.Q<Button>("settingsBack"));
            Assert.IsFalse(town.settings.IsOpen, "Geri closes them");
            Assert.IsFalse(Shown(town, "settings"));
            Assert.IsTrue(Shown(town, "titleMenu"));
            Assert.AreEqual(2, Lit(town));
        }
        finally
        {
            Done(input, town);
        }
        Leave(town);

        Session.Slot = 1;
        var game = MakeTown();
        game.pause.Open();
        game.pause.Pick(1);
        Assert.IsTrue(game.settings.IsOpen);
        Assert.IsFalse(game.root.Q<Button>("settingsBack").focusable);
        Click(game.root.Q<Button>("settingsBack"));
        Assert.IsFalse(game.settings.IsOpen, "Geri from the Esc menu's settings");
        Assert.IsTrue(game.root.Q("pauseMenu").style.display.value == DisplayStyle.Flex, "back to the menu");
        Assert.IsTrue(game.pause.IsOpen);
        Assert.AreEqual(1, game.root.Q("pauseList").Query<Button>().ToList().FindIndex(b => b.ClassListContains("menu-item--on")), "Ayarlar lit");
    }
}
