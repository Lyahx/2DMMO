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

// Stage 5a Task 4: the Esc menu and the volume settings (review focus 4). Esc opens and closes the menu, which holds the hero
// but not the world; an Esc that closes another panel never opens it, nor does one on the death screen or in a travel.
// "Kaydet ve ana menüye dön" saves, lets the slot go and travels to town. The sliders set the volumes and PlayerPrefs, read
// again as the game starts. Saves go to a temp folder; the real PlayerPrefs volumes, lastSlot and the volumes are put back.
// EditMode: Time.frameCount stays 0, so UiLock's clock is stepped by hand (frame).
public class PauseMenuTests
{
    const string UxmlPath = "Assets/Game/UI/Hud.uxml", ControlsPath = "Assets/Game/Input/Controls.inputactions";
    static readonly Vector3 Home = new Vector3(900f, 0f, -900f); // away from anything an open scene has at the origin
    static readonly string[] PrefKeys = { SettingsPanel.MasterKey, SettingsPanel.SfxKey, SettingsPanel.MusicKey, SaveGame.LastSlotKey };

    string dir;
    System.Func<string> realScene;
    (bool has, int value)[] prefs;
    float listener, sfx;
    GameObject heroGo, hudGo;
    HeroCombat combat;
    HeroRespawn death;
    DialogBox dialog;
    InventoryPanel inv;
    PauseMenu menu;
    SettingsPanel settings;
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

    static InputActionReference Action(string name) => AssetDatabase.LoadAllAssetsAtPath(ControlsPath).OfType<InputActionReference>()
        .Single(r => (r.hideFlags & HideFlags.HideInHierarchy) == 0 && r.name == "Player/" + name);

    [SetUp]
    public void Make()
    {
        Travel.NewRun();
        frame = 1;
        UiLock.Frame = () => frame;
        dir = Path.Combine(Path.GetTempPath(), "2dmmo-pause-tests-" + System.Guid.NewGuid().ToString("N"));
        SaveGame.Slots = new SaveSlots(dir);
        realScene = SaveGame.ActiveScene;
        SaveGame.ActiveScene = () => Session.Kat1;
        prefs = PrefKeys.Select(k => (PlayerPrefs.HasKey(k), PlayerPrefs.GetInt(k))).ToArray();
        listener = AudioListener.volume;
        sfx = SfxPlayer.Volume;

        heroGo = new GameObject("PauseTestHero");
        heroGo.transform.position = Home;
        var animator = heroGo.AddComponent<HeroAnimator>();
        var bodyGo = new GameObject("Body", typeof(SpriteRenderer), typeof(Billboard));
        bodyGo.transform.SetParent(heroGo.transform, false);
        Set(animator, "body", bodyGo.GetComponent<SpriteRenderer>());
        combat = heroGo.AddComponent<HeroCombat>();
        death = heroGo.AddComponent<HeroRespawn>();

        hudGo = new GameObject("PauseTestHud");
        dialog = hudGo.AddComponent<DialogBox>();
        inv = hudGo.AddComponent<InventoryPanel>();
        settings = hudGo.AddComponent<SettingsPanel>();
        menu = hudGo.AddComponent<PauseMenu>();
        Set(inv, "hero", combat);
        Set(inv, "sprites", AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset"));
        root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath).Instantiate();
        dialog.Attach(root);
        inv.Attach(root);
        settings.Attach(root);
        menu.Attach(root);
    }

    [TearDown]
    public void Clean()
    {
        foreach (var t in Object.FindObjectsByType<Travel>()) Object.DestroyImmediate(t.gameObject);
        foreach (var go in new[] { heroGo, hudGo }) if (go != null) Object.DestroyImmediate(go);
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
        Time.timeScale = 1f;
    }

    bool MenuShown => root.Q("pauseMenu").style.display.value == DisplayStyle.Flex;
    bool SettingsShown => root.Q("settings").style.display.value == DisplayStyle.Flex;
    SliderInt Slider(string name) => root.Q<SliderInt>(name);

    // Runs one frame's Updates (in this order) with the key down, then lets it go and steps the frame.
    void Press(InputTestFixture input, ButtonControl key, params MonoBehaviour[] order)
    {
        input.Press(key);
        foreach (var c in order) Call(c, "Update");
        input.Release(key);
        foreach (var c in order) Call(c, "Update"); // the frame the key comes up: nothing happens on a release
        frame++;
    }

    InputTestFixture Input(out Keyboard kb, params MonoBehaviour[] panels)
    {
        var input = new InputTestFixture();
        input.Setup();
        kb = InputSystem.AddDevice<Keyboard>();
        Set(menu, "move", Action("Move"));
        Set(menu, "interact", Action("Interact"));
        Set(menu, "close", Action("Pause"));
        Set(settings, "move", Action("Move"));
        Set(inv, "toggle", Action("Inventory"));
        Set(inv, "close", Action("Pause"));
        Set(dialog, "move", Action("Move"));
        Set(dialog, "interact", Action("Interact"));
        Set(dialog, "close", Action("Pause"));
        foreach (var p in panels) Call(p, "OnEnable");
        return input;
    }

    void Done(InputTestFixture input, params MonoBehaviour[] panels)
    {
        foreach (var p in panels) Call(p, "OnDisable");
        input.TearDown();
    }

    // review focus 4: Esc opens it and closes it, it holds the hero and lets go, the world does not stop (#99)
    [Test]
    public void EscOpensAndClosesTheMenuAndTheWorldGoesOn()
    {
        var input = Input(out var kb, menu, settings);
        try
        {
            Assert.IsFalse(menu.IsOpen);
            Assert.IsFalse(MenuShown);
            Press(input, kb.escapeKey, menu, settings);
            Assert.IsTrue(menu.IsOpen, "Esc opens it");
            Assert.IsTrue(MenuShown);
            Assert.IsTrue(UiLock.Taken, "the hero is held");
            Assert.IsFalse(combat.CanAct);
            Assert.AreEqual(1f, Time.timeScale, "the world goes on");
            CollectionAssert.AreEqual(new[] { "Devam", "Ayarlar", "Kaydet ve ana menüye dön", "Çıkış" },
                root.Q("pauseList").Query<Button>().ToList().Select(b => b.text));
            Assert.AreEqual(0, root.Q("pauseList").Query<Button>().ToList().FindIndex(b => b.ClassListContains("menu-item--on")), "Devam lit");
            // UI Toolkit's own navigation would move a focused button with W/S and click it on Enter, besides ours (Play)
            Assert.IsFalse(root.Q("pauseList").Query<Button>().ToList().Any(b => b.focusable), "no button takes focus");
            Assert.IsFalse(root.Query<SliderInt>().ToList().Any(s => s.focusable), "nor a slider (A/D would move it twice)");

            Press(input, kb.escapeKey, menu, settings);
            Assert.IsFalse(menu.IsOpen, "Esc closes it");
            Assert.IsFalse(MenuShown);
            Assert.IsFalse(UiLock.Taken);
            Assert.IsTrue(combat.CanAct, "the next frame the hero is free");

            Press(input, kb.escapeKey, menu, settings);
            Press(input, kb.sKey, menu, settings);
            Press(input, kb.wKey, menu, settings);
            Press(input, kb.eKey, menu, settings);
            Assert.IsFalse(menu.IsOpen, "S, W and E: Devam closes it");
            Assert.IsFalse(UiLock.Taken);
            Assert.AreEqual(1f, Time.timeScale);
        }
        finally
        {
            Done(input, menu, settings);
        }
    }

    // review focus 4: the Esc that closes another panel does not open the menu, whichever reads it first
    [Test]
    public void EscClosesAnOpenPanelAndNotTheMenuToo()
    {
        var input = Input(out var kb, menu, settings, inv, dialog);
        try
        {
            foreach (var order in new[] { new MonoBehaviour[] { inv, menu }, new MonoBehaviour[] { menu, inv } })
            {
                inv.Open();
                Assert.IsTrue(inv.IsOpen);
                Press(input, kb.escapeKey, order);
                Assert.IsFalse(inv.IsOpen, "Esc closes the inventory");
                Assert.IsFalse(menu.IsOpen, "and only the inventory");
                Assert.IsFalse(UiLock.Taken);
            }
            var openedFrame = typeof(DialogBox).GetField("openedFrame", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (var order in new[] { new MonoBehaviour[] { dialog, menu }, new MonoBehaviour[] { menu, dialog } })
            {
                dialog.Open("Tüccar Bora", new[] { "Bir", "İki" });
                openedFrame.SetValue(dialog, -1); // frameCount stays 0 in EditMode
                Press(input, kb.escapeKey, order);
                Assert.IsFalse(dialog.IsOpen, "Esc closes the dialog");
                Assert.IsFalse(menu.IsOpen, "and only the dialog");
            }
            Press(input, kb.escapeKey, menu, settings);
            Assert.IsTrue(menu.IsOpen, "the next Esc opens the menu");
            Press(input, kb.iKey, inv, menu);
            Assert.IsFalse(inv.IsOpen, "no inventory over the menu");
        }
        finally
        {
            Done(input, menu, settings, inv, dialog);
        }
    }

    // review focus 4: Ayarlar shows the settings in the menu's place; Esc goes back to the menu, the next Esc closes it
    [Test]
    public void EscClosesTheSettingsBackToTheMenu()
    {
        var input = Input(out var kb, menu, settings);
        try
        {
            Press(input, kb.escapeKey, menu, settings);
            Press(input, kb.sKey, menu, settings);
            Press(input, kb.enterKey, menu, settings);
            Assert.IsTrue(settings.IsOpen, "S and Enter: Ayarlar");
            Assert.IsTrue(SettingsShown);
            Assert.IsFalse(MenuShown, "in the menu's place");
            Assert.IsTrue(menu.IsOpen);
            foreach (var order in new[] { new MonoBehaviour[] { settings, menu }, new MonoBehaviour[] { menu, settings } })
            {
                if (!settings.IsOpen) menu.Pick(1);
                Press(input, kb.escapeKey, order);
                Assert.IsFalse(settings.IsOpen, "Esc closes the settings");
                Assert.IsFalse(SettingsShown);
                Assert.IsTrue(menu.IsOpen, "back to the menu");
                Assert.IsTrue(MenuShown);
                Assert.IsTrue(UiLock.Taken);
            }
            Press(input, kb.escapeKey, menu, settings);
            Assert.IsFalse(menu.IsOpen);
            Assert.IsFalse(UiLock.Taken);

            menu.Open();
            menu.Pick(1);
            combat.TakeHit(new HitInfo { damage = 1, from = Home + Vector3.forward });
            Assert.IsFalse(menu.IsOpen, "a hit closes the menu");
            Assert.IsFalse(settings.IsOpen, "and its settings");
            Assert.IsFalse(SettingsShown);
            Assert.IsFalse(UiLock.Taken);
        }
        finally
        {
            Done(input, menu, settings);
        }
    }

    // review focus 4: not on the death screen, not in a travel
    [Test]
    public void NoMenuWhileDeadOrTravelling()
    {
        var input = Input(out var kb, menu, settings);
        try
        {
            Travel.Go(Session.Kasaba);
            Press(input, kb.escapeKey, menu, settings);
            Assert.IsFalse(menu.IsOpen, "not in a travel");
            foreach (var t in Object.FindObjectsByType<Travel>()) Object.DestroyImmediate(t.gameObject);
            Travel.NewRun();

            combat.TakeHit(new HitInfo { damage = 10000, from = Home + Vector3.forward });
            death.Tick(0f);
            Press(input, kb.escapeKey, menu, settings);
            Assert.IsFalse(menu.IsOpen, "not on the death screen");
        }
        finally
        {
            Done(input, menu, settings);
        }
    }

    // "Kaydet ve ana menüye dön": a save, the slot let go, one travel to town
    [Test]
    public void SaveAndBackToTheTitleSavesLetsTheSlotGoAndGoesToTown()
    {
        Session.Slot = 2;
        Session.AddGold(40);
        menu.Open();
        menu.Pick(2);
        Assert.AreEqual(SlotState.Ok, SaveGame.Slots.Read(2, out var data));
        Assert.AreEqual(40, data.Gold);
        Assert.AreEqual(Session.Kat1, data.Scene);
        Assert.IsNull(Session.Slot, "no slot loaded");
        Assert.IsFalse(menu.IsOpen);
        var travels = Object.FindObjectsByType<Travel>();
        Assert.AreEqual(1, travels.Length);
        Assert.AreEqual(Session.Kasaba, travels[0].Destination);
        Assert.IsFalse(File.Exists(Path.Combine(dir, "slot1.json")), "only its own slot");
    }

    // the sliders set the volumes and PlayerPrefs; W/S picks a slider, A/D moves it
    [Test]
    public void TheSlidersSetTheVolumesAndPlayerPrefs()
    {
        foreach (var key in PrefKeys.Take(3)) PlayerPrefs.DeleteKey(key);
        SettingsPanel.Load();
        Assert.AreEqual(1f, AudioListener.volume, 1e-4f, "Genel 100 by default");
        Assert.AreEqual(0.7f, SfxPlayer.Volume, 1e-4f, "Efekt 70");
        Assert.AreEqual(70, SettingsPanel.Get(SettingsPanel.MusicKey), "Müzik 70");

        var input = Input(out var kb, settings);
        try
        {
            settings.Open();
            Assert.AreEqual(100, Slider("volMaster").value, "the sliders show the settings");
            Assert.AreEqual(70, Slider("volSfx").value);
            Assert.AreEqual(70, Slider("volMusic").value);

            Slider("volMaster").value = 40; // a mouse drag
            Call(settings, "Update");
            Assert.AreEqual(0.4f, AudioListener.volume, 1e-4f);
            Assert.AreEqual(40, PlayerPrefs.GetInt(SettingsPanel.MasterKey));

            Press(input, kb.sKey, settings);
            Press(input, kb.aKey, settings);
            Assert.AreEqual(60, Slider("volSfx").value, "S picks Efekt, A lowers it a step");
            Assert.AreEqual(0.6f, SfxPlayer.Volume, 1e-4f);
            Assert.AreEqual(60, PlayerPrefs.GetInt(SettingsPanel.SfxKey));

            Press(input, kb.sKey, settings);
            Press(input, kb.dKey, settings);
            Press(input, kb.dKey, settings);
            Press(input, kb.dKey, settings);
            Press(input, kb.dKey, settings);
            Assert.AreEqual(100, Slider("volMusic").value, "Müzik up to its top");
            Assert.AreEqual(100, PlayerPrefs.GetInt(SettingsPanel.MusicKey), "only kept");
            Assert.AreEqual(0.4f, AudioListener.volume, 1e-4f, "the others stay");
            Assert.AreEqual(0.6f, SfxPlayer.Volume, 1e-4f);
            settings.Close();
        }
        finally
        {
            Done(input, settings);
        }
    }

    // the game reads them as it starts (a RuntimeInitializeOnLoadMethod), out-of-range values clamped
    [Test]
    public void TheVolumesAreReadAsTheGameStarts()
    {
        PlayerPrefs.SetInt(SettingsPanel.MasterKey, 25);
        PlayerPrefs.SetInt(SettingsPanel.SfxKey, 500);
        PlayerPrefs.SetInt(SettingsPanel.MusicKey, 10);
        SettingsPanel.Load();
        Assert.AreEqual(0.25f, AudioListener.volume, 1e-4f);
        Assert.AreEqual(1f, SfxPlayer.Volume, 1e-4f, "clamped to 100");
        Assert.AreEqual(10, SettingsPanel.Get(SettingsPanel.MusicKey));
        Assert.IsNotNull(typeof(SettingsPanel).GetMethod("Load").GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>(), "as the game starts");

        settings.Open();
        Assert.AreEqual(25, Slider("volMaster").value);
        Assert.AreEqual(100, Slider("volSfx").value);
        Assert.AreEqual(10, Slider("volMusic").value);
        settings.Close();
    }
}
