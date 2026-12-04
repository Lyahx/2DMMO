using System.IO;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

// Stage 5a Task 3: the hero's death (review focus 3). At 0 health, once: a tenth of the gold comes off, the hero is held and
// lies down greyed, the HUD greys the screen with "Yenildin", and after DeathScreenSeconds one travel goes to town, where the
// arrival saves a full hero. Saves go to a temp folder; the active scene is faked.
public class DeathTests
{
    const string UxmlPath = "Assets/Game/UI/Hud.uxml";
    static readonly Vector3 Home = new Vector3(-900f, 0f, -900f); // away from anything an open scene has at the origin

    string dir;
    bool hadLast;
    int last;
    System.Func<string> realScene;
    GameObject heroGo, hudGo;
    HeroCombat combat;
    HeroRespawn death;
    SpriteRenderer body;
    Hud hud;
    DialogBox dialog;
    InventoryPanel inv;
    VisualElement root;
    SfxEar ear;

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
        UiLock.Frame = () => 1;
        dir = Path.Combine(Path.GetTempPath(), "2dmmo-death-tests-" + System.Guid.NewGuid().ToString("N"));
        SaveGame.Slots = new SaveSlots(dir);
        realScene = SaveGame.ActiveScene;
        SaveGame.ActiveScene = () => Session.Kat1;
        hadLast = PlayerPrefs.HasKey(SaveGame.LastSlotKey);
        last = PlayerPrefs.GetInt(SaveGame.LastSlotKey);
        ear = new SfxEar();

        heroGo = new GameObject("DeathTestHero");
        heroGo.transform.position = Home;
        var animator = heroGo.AddComponent<HeroAnimator>();
        var bodyGo = new GameObject("Body", typeof(SpriteRenderer), typeof(Billboard));
        bodyGo.transform.SetParent(heroGo.transform, false);
        body = bodyGo.GetComponent<SpriteRenderer>();
        Set(animator, "body", body);
        combat = heroGo.AddComponent<HeroCombat>();
        death = heroGo.AddComponent<HeroRespawn>();

        hudGo = new GameObject("DeathTestHud");
        hud = hudGo.AddComponent<Hud>();
        dialog = hudGo.AddComponent<DialogBox>();
        inv = hudGo.AddComponent<InventoryPanel>();
        Set(inv, "hero", combat);
        Set(inv, "sprites", AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset"));
        root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath).Instantiate();
        hud.Attach(root);
        dialog.Attach(root);
        inv.Attach(root);
        hud.Bind(combat);
    }

    [TearDown]
    public void Clean()
    {
        foreach (var t in Object.FindObjectsByType<Travel>()) Object.DestroyImmediate(t.gameObject);
        foreach (var go in new[] { heroGo, hudGo }) if (go != null) Object.DestroyImmediate(go);
        ear.Dispose();
        SaveGame.Slots = null;
        SaveGame.ActiveScene = realScene;
        if (hadLast) PlayerPrefs.SetInt(SaveGame.LastSlotKey, last);
        else PlayerPrefs.DeleteKey(SaveGame.LastSlotKey);
        PlayerPrefs.Save();
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        UiLock.Frame = () => Time.frameCount;
        Travel.NewRun();
    }

    void Kill() => combat.TakeHit(new HitInfo { damage = 10000, from = Home + Vector3.forward });

    static int Travels => Object.FindObjectsByType<Travel>().Length;

    // review focus 3: the gold comes off once, one travel, to town, after the death screen
    [Test]
    public void DyingTakesTheGoldOnceAndTravelsToTownOnce()
    {
        Session.AddGold(125);
        death.Tick(1f);
        Assert.IsNull(death.Lost, "alive: nothing happens");
        Assert.AreEqual(125, Session.Gold);

        Kill();
        death.Tick(0f);
        Assert.AreEqual(12, death.Lost);
        Assert.AreEqual(113, Session.Gold);

        Assert.AreEqual(0, combat.TakeHit(new HitInfo { damage = 10 }), "the enemies may swing on, the body stays at 0");
        Assert.AreEqual(0, combat.Health.Current);
        death.Tick(Tuning.DeathScreenSeconds - 0.1f);
        Assert.AreEqual(113, Session.Gold, "once");
        Assert.AreEqual(0, Travels, "the death screen first");

        death.Tick(0.1f);
        Assert.AreEqual(1, Travels);
        Assert.AreEqual(Session.Kasaba, Object.FindAnyObjectByType<Travel>().Destination);
        for (int i = 0; i < 10; i++) death.Tick(1f);
        Assert.AreEqual(1, Travels, "one travel");
        Assert.AreEqual(113, Session.Gold);
        Assert.AreEqual(12, death.Lost);
    }

    // review focus 3: held from the fatal hit on, open panels close, no potion, swing, skill or panel
    [Test]
    public void TheDeadHeroIsHeldAndNothingWorks()
    {
        dialog.Open("Tüccar Bora", new[] { "Bir", "İki" });
        Assert.IsTrue(dialog.IsOpen);
        Kill();
        Assert.IsFalse(dialog.IsOpen, "the fatal hit closes the dialog");
        death.Tick(0f);
        Assert.IsTrue(UiLock.Taken, "the death holds the hero (and the Esc menu)");

        ear.Heard.Clear();
        int potions = Session.Potions.Count;
        combat.DrinkPotion();
        combat.Attack();
        combat.UseSkill(0);
        combat.Dodge();
        inv.Open();
        Assert.AreEqual(potions, Session.Potions.Count);
        Assert.AreEqual(0, combat.Health.Current);
        Assert.AreEqual(HeroCombat.CombatState.Dead, combat.State);
        Assert.IsTrue(combat.DodgeCooldown.Ready);
        Assert.IsFalse(inv.IsOpen);
        CollectionAssert.IsEmpty(ear.Heard, "swallowed, not refused with a tick");
    }

    [Test]
    public void TheHeroLiesDownGreyAndTheScreenSaysYenildin()
    {
        var defeat = root.Q("defeat");
        var text = root.Q<Label>("defeatText");
        hud.Refresh(0f);
        Assert.IsFalse(defeat.visible, "alive: no death screen");

        Session.AddGold(125);
        Kill();
        death.Tick(0f);
        hud.Refresh(0f);
        Assert.IsTrue(defeat.visible);
        Assert.AreEqual("Yenildin — 12 altın kaybettin", text.text);

        Assert.IsFalse(heroGo.GetComponent<HeroAnimator>().enabled, "the last frame stays");
        Assert.IsFalse(body.GetComponent<Billboard>().enabled);
        Assert.AreEqual(90f, Quaternion.Angle(Quaternion.identity, body.transform.localRotation), 1e-3f, "lying on its side");
        Assert.Less(body.color.r, 1f, "greyed");
        Assert.AreEqual(1f, body.color.a);

        Assert.AreEqual("Yenildin", Hud.DefeatText(0), "nothing to lose");
    }

    // review focus 3: the death saves at once, as if the hero already stood in town, so quitting on the death screen
    // keeps the penalty; quitting itself saves nothing more while the hero lies dead
    [Test]
    public void DyingSavesTheTownAndThePenaltyAtOnce()
    {
        Session.Slot = 1;
        Session.AddGold(125);
        Kill();
        Assert.IsFalse(File.Exists(Path.Combine(dir, "slot1.json")), "the hit alone saves nothing");
        death.Tick(0f);
        Assert.AreEqual(SlotState.Ok, SaveGame.Slots.Read(1, out var data));
        Assert.AreEqual(113, data.Gold);
        Assert.AreEqual(Session.Kasaba, data.Scene);
        Assert.AreEqual(Stats.MaxHp(Session.Progression, Session.Inventory), data.HeroHp, "full, as the town's hero will be");
        Assert.AreEqual(Tuning.SavedSeconds, hud.SavedLeft, "'Kaydedildi'");

        Session.AddGold(5); // whatever happens on the death screen is not saved
        typeof(SaveGame).GetMethod("Quit", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        SaveGame.Slots.Read(1, out data);
        Assert.AreEqual(113, data.Gold);
        Assert.AreEqual(Session.Kasaba, data.Scene);
    }

    // review focus 3: the town's hero stands full and the arrival saves (again)
    [Test]
    public void InTownTheHeroStandsFullAndTheArrivalSaves()
    {
        Session.Slot = 1;
        Session.AddGold(125);
        Kill();
        death.Tick(0f);
        Assert.IsFalse(SaveGame.Save(), "no save while dead");
        SaveGame.Slots.Delete(1); // the death's own save: the arrival must write its own
        death.Tick(Tuning.DeathScreenSeconds);
        var travel = Object.FindAnyObjectByType<Travel>();
        travel.load = _ => { };

        Object.DestroyImmediate(heroGo); // Kat1 goes, Kasaba comes
        heroGo = new GameObject("DeathTestTownHero");
        var town = heroGo.AddComponent<HeroCombat>();
        typeof(HeroCombat).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(town, null);
        SaveGame.ActiveScene = () => Session.Kasaba;
        travel.Arrive();

        Assert.IsTrue(town.Alive);
        Assert.AreEqual(town.Health.Max, town.Health.Current, "full");
        Assert.AreEqual(SlotState.Ok, SaveGame.Slots.Read(1, out var data));
        Assert.AreEqual(Session.Kasaba, data.Scene);
        Assert.AreEqual(113, data.Gold, "the penalty is in the save");
        Assert.AreEqual(town.Health.Max, data.HeroHp);
    }
}
