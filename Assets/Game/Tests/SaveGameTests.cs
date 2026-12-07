using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

// Stage 5a Task 2: SaveGame, the one way the game saves (review focus 2), and Continue. Every test writes to its own temp
// folder, never to persistentDataPath; the player's "lastSlot" is put back. The active scene is faked (Kat1).
public class SaveGameTests
{
    const string UxmlPath = "Assets/Game/UI/Hud.uxml";
    static readonly Vector3 Home = new Vector3(-900f, 0f, 900f); // away from anything an open scene has at the origin

    string dir;
    bool hadLast;
    int last;
    System.Func<string> realScene;
    GameObject heroGo, hudGo;
    HeroCombat combat;
    Hud hud;
    DialogBox dialog;
    ShopPanel shop;
    VisualElement root;
    SfxEar ear;

    [SetUp]
    public void Make()
    {
        Travel.NewRun();
        dir = Path.Combine(Path.GetTempPath(), "2dmmo-savegame-tests-" + System.Guid.NewGuid().ToString("N"));
        SaveGame.Slots = new SaveSlots(dir);
        realScene = SaveGame.ActiveScene;
        SaveGame.ActiveScene = () => Session.Kat1;
        hadLast = PlayerPrefs.HasKey(SaveGame.LastSlotKey);
        last = PlayerPrefs.GetInt(SaveGame.LastSlotKey);
        ear = new SfxEar();

        heroGo = new GameObject("SaveTestHero");
        heroGo.transform.position = Home;
        combat = heroGo.AddComponent<HeroCombat>();
        hudGo = new GameObject("SaveTestHud");
        hud = hudGo.AddComponent<Hud>();
        dialog = hudGo.AddComponent<DialogBox>();
        shop = hudGo.AddComponent<ShopPanel>();
        var so = new SerializedObject(shop);
        so.FindProperty("sprites").objectReferenceValue = AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset");
        so.ApplyModifiedPropertiesWithoutUndo();
        root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath).Instantiate();
        hud.Attach(root);
        dialog.Attach(root);
        shop.Attach(root);
    }

    [TearDown]
    public void Clean()
    {
        foreach (var t in Object.FindObjectsByType<Travel>()) Object.DestroyImmediate(t.gameObject);
        foreach (var p in Object.FindObjectsByType<Pickup>()) Object.DestroyImmediate(p.gameObject);
        foreach (var f in Object.FindObjectsByType<SpriteFx>()) Object.DestroyImmediate(f.gameObject);
        foreach (var m in Object.FindObjectsByType<GroundMarker>()) Object.DestroyImmediate(m.gameObject);
        foreach (var go in new[] { heroGo, hudGo }) if (go != null) Object.DestroyImmediate(go);
        ear.Dispose();
        SaveGame.Slots = null;
        SaveGame.ActiveScene = realScene;
        if (hadLast) PlayerPrefs.SetInt(SaveGame.LastSlotKey, last);
        else PlayerPrefs.DeleteKey(SaveGame.LastSlotKey);
        PlayerPrefs.Save();
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Travel.NewRun();
    }

    SaveData Saved(int slot)
    {
        Assert.AreEqual(SlotState.Ok, SaveGame.Slots.Read(slot, out var data), $"slot {slot} holds a whole save");
        return data;
    }

    bool Written(int slot) => File.Exists(Path.Combine(dir, $"slot{slot}.json"));

    static void Awake(HeroCombat hero) => typeof(HeroCombat).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hero, null);

    // ---- Save ----

    [Test]
    public void SaveWritesTheSessionToTheLoadedSlot()
    {
        Session.Slot = 2;
        Session.AddGold(123);
        combat.Health.TakeDamage(30);
        Assert.IsTrue(SaveGame.Save());
        var data = Saved(2);
        Assert.AreEqual(123, data.Gold);
        Assert.AreEqual(combat.Health.Current, data.HeroHp, "the hero's live health");
        Assert.AreEqual(Session.Kat1, data.Scene);
        Assert.AreEqual(Session.Kat1, Session.Scene);
        Assert.IsFalse(Written(1) || Written(3), "only the loaded slot");
        Assert.AreEqual(2, PlayerPrefs.GetInt(SaveGame.LastSlotKey), "the last played slot");

        Assert.AreEqual(Tuning.SavedSeconds, hud.SavedLeft);
        hud.Refresh(0f);
        var label = root.Q<Label>("saved");
        Assert.IsTrue(label.visible, "'Kaydedildi' in the corner");
        Assert.AreEqual("Kaydedildi", label.text);
        for (float t = 0f; t < Tuning.SavedSeconds + 0.01f; t += Travel.MaxStep) hud.Refresh(Travel.MaxStep);
        Assert.IsFalse(label.visible);
    }

    // A slow scene load: the new HUD's first frame carries the whole load time. It counts at most Travel.MaxStep, so the
    // arrival's "Kaydedildi" still shows.
    [Test]
    public void AHugeFirstFrameDoesNotEatTheSavedMark()
    {
        hud.Saved();
        hud.Refresh(5f);
        Assert.IsTrue(root.Q<Label>("saved").visible);
        Assert.AreEqual(Tuning.SavedSeconds - Travel.MaxStep, hud.SavedLeft, 1e-5f);
    }

    [Test]
    public void NoHeroSavesFullHealth()
    {
        Object.DestroyImmediate(heroGo);
        Session.Slot = 1;
        Assert.IsTrue(SaveGame.Save());
        Assert.AreEqual(Stats.MaxHp(Session.Progression, Session.Inventory), Saved(1).HeroHp);
    }

    // review focus 2: no loaded slot, no save
    [Test]
    public void NoSlotWritesNothing()
    {
        Assert.IsNull(Session.Slot);
        Assert.IsFalse(SaveGame.Save());
        Session.AddGold(50);
        HeroCombat.GainXp(Tuning.XpPerLevel);
        shop.Buy(Shop.PotionIndex);
        Assert.IsFalse(Directory.Exists(dir), "no file, not even the folder");
        Assert.IsFalse(PlayerPrefs.HasKey(SaveGame.LastSlotKey) && !hadLast);
        Assert.AreEqual(0f, hud.SavedLeft);
    }

    [Test]
    public void NoSaveOutsideThePlacesOrWhileDead()
    {
        Session.Slot = 1;
        SaveGame.ActiveScene = () => "Diorama";
        Assert.IsFalse(SaveGame.Save(), "nowhere a save could return to");
        SaveGame.ActiveScene = () => Session.Kat1;
        combat.Health.TakeDamage(10000);
        Assert.IsFalse(SaveGame.Save(), "the death saves once the hero stands in town (Task 3)");
        Assert.IsFalse(Written(1));
        Assert.AreEqual(0f, hud.SavedLeft);
    }

    [Test]
    public void ADiskErrorWarnsAndGoesOn()
    {
        Directory.CreateDirectory(dir);
        string blocker = Path.Combine(dir, "blocker");
        File.WriteAllText(blocker, "a file where the folder should be");
        SaveGame.Slots = new SaveSlots(blocker);
        Session.Slot = 1;
        LogAssert.Expect(LogType.Warning, new Regex("^Save failed"));
        bool saved = true;
        Assert.DoesNotThrow(() => saved = SaveGame.Save());
        Assert.IsFalse(saved);
        Assert.AreEqual("Kaydedilemedi", hud.Warning);
        Assert.AreEqual(0f, hud.SavedLeft);
        Assert.IsFalse(PlayerPrefs.HasKey(SaveGame.LastSlotKey) && !hadLast);
    }

    // ---- the save moments (review focus 2) ----

    [Test]
    public void ArrivingSaves()
    {
        Session.Slot = 1;
        var travel = Travel.Go(Session.Kat1);
        travel.load = _ => { };
        Assert.IsFalse(Written(1), "leaving is not arriving");
        travel.Arrive();
        Assert.AreEqual(Session.Kat1, Saved(1).Scene);
    }

    [Test]
    public void LevellingUpSaves()
    {
        Session.Slot = 1;
        HeroCombat.GainXp(1);
        Assert.IsFalse(Written(1), "XP alone is no save moment");
        HeroCombat.GainXp(Tuning.XpPerLevel);
        Assert.AreEqual(2, Saved(1).Level);
    }

    [Test]
    public void HandingInAQuestSaves()
    {
        var yasarGo = new GameObject("SaveTestYasar");
        try
        {
            yasarGo.AddComponent<SpriteRenderer>();
            var yasar = yasarGo.AddComponent<Npc>();
            yasar.role = NpcRole.QuestGiver;
            yasar.displayName = "Muhafız Yaşar";
            Session.Quests.Accept();
            for (int i = 0; i < Quests.Goal(QuestId.SlimeHunt); i++) Session.Quests.OnKill(Foe.Slime);
            Session.Slot = 1;
            yasar.Interact(combat);
            while (!dialog.Choosing) dialog.Next();
            var choices = root.Q("dialogChoices").Query<Button>().ToList().Select(b => b.text).ToList();
            Assert.IsFalse(Written(1), "talking is no save moment");
            dialog.Pick(choices.IndexOf(QuestText.HandIn));
            var data = Saved(1);
            Assert.AreEqual(1, data.Quest, "the next quest");
            Assert.AreEqual(Quests.Reward(QuestId.SlimeHunt).Gold, data.Gold);
        }
        finally
        {
            Object.DestroyImmediate(yasarGo);
        }
    }

    [Test]
    public void TheBossFallingSaves()
    {
        Session.Progression.AddXp(1000000); // the top level: the boss's XP levels nothing, so its own save is the one seen
        Assert.IsTrue(Session.Progression.AtMaxLevel);
        var bossGo = new GameObject("SaveTestBoss");
        try
        {
            var boss = bossGo.AddComponent<Boss>();
            var so = new SerializedObject(boss);
            so.FindProperty("fx").objectReferenceValue = AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset");
            so.ApplyModifiedPropertiesWithoutUndo();
            boss.Brain = new BossBrain(n => (int)BossPattern.Cone);
            Session.Slot = 1;
            boss.Begin();
            Assert.IsFalse(Written(1));
            boss.TakeHit(new HitInfo { damage = Tuning.BossHp });
            Assert.IsTrue(Saved(1).BossDefeated);
        }
        finally
        {
            Object.DestroyImmediate(bossGo);
        }
    }

    [Test]
    public void OpeningTheChestSaves()
    {
        var chestGo = new GameObject("SaveTestChest");
        try
        {
            chestGo.AddComponent<SpriteRenderer>();
            var chest = chestGo.AddComponent<Chest>();
            Session.Slot = 1;
            chest.Interact(combat);
            Assert.IsTrue(Saved(1).ChestOpened);
        }
        finally
        {
            Object.DestroyImmediate(chestGo);
        }
    }

    [Test]
    public void BuyingAndSellingSave()
    {
        Session.Slot = 1;
        Assert.AreEqual(ShopResult.NotEnoughGold, shop.Buy(Shop.PotionIndex));
        Assert.IsFalse(Written(1), "a refused buy changes nothing");
        Session.AddGold(Tuning.PotionPrice);
        Assert.AreEqual(ShopResult.Ok, shop.Buy(Shop.PotionIndex)); // a potion
        var data = Saved(1);
        Assert.AreEqual(0, data.Gold);
        Assert.AreEqual(Tuning.StartPotions + 1, data.Potions);

        SaveGame.Slots.Delete(1);
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.SlimeJelly));
        Assert.AreEqual(ShopResult.Ok, shop.ClickSlot(0));
        data = Saved(1);
        Assert.Greater(data.Gold, 0);
        Assert.AreEqual("", data.Slots[0].Item);
    }

    // Application.quitting (Play stopping, too): the last save, then the slot is let go so nothing after Play writes to it
    [Test]
    public void QuittingSavesAndLetsTheSlotGo()
    {
        var hook = typeof(SaveGame).GetMethod("Hook", BindingFlags.Static | BindingFlags.NonPublic);
        var at = hook.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
        Assert.IsNotNull(at, "hooked when Play starts");
        Assert.AreEqual(RuntimeInitializeLoadType.SubsystemRegistration, at.loadType);

        Session.Slot = 3;
        Session.AddGold(7);
        typeof(SaveGame).GetMethod("Quit", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        Assert.AreEqual(7, Saved(3).Gold);
        Assert.IsNull(Session.Slot);
    }

    // ---- Continue ----

    void Prepare(int slot, int heroHp)
    {
        Session.AddGold(321);
        Session.Progression.AddXp(Tuning.XpPerLevel); // level 2
        Session.Scene = Session.Kat1;
        SaveGame.Slots.Write(slot, Session.ToSave(heroHp));
        Session.Reset();
    }

    [Test]
    public void ContinueLoadsTheSlotAndTravelsToItsScene()
    {
        Prepare(3, 37);
        Assert.IsTrue(SaveGame.Continue(3));
        Assert.AreEqual(3, Session.Slot);
        Assert.AreEqual(321, Session.Gold);
        Assert.AreEqual(2, Session.Progression.Level);
        Assert.IsTrue(Travel.Busy);
        var travel = Object.FindAnyObjectByType<Travel>();
        Assert.AreEqual(Session.Kat1, travel.Destination);
        travel.load = _ => { };

        Object.DestroyImmediate(heroGo); // the old scene's hero goes with it
        heroGo = new GameObject("SaveTestKat1Hero");
        var hero = heroGo.AddComponent<HeroCombat>();
        Awake(hero); // the new scene's hero is set up
        Assert.AreEqual(37, hero.Health.Current, "the saved health");
        travel.Arrive();
        Assert.AreEqual(37, Saved(3).HeroHp, "arriving saves what was loaded");
        Assert.AreEqual(3, PlayerPrefs.GetInt(SaveGame.LastSlotKey));

        var next = new GameObject("SaveTestNextHero");
        try
        {
            var again = next.AddComponent<HeroCombat>();
            Awake(again); // the next scene
            Assert.AreEqual(again.Health.Max, again.Health.Current, "only once: the next scene starts full");
        }
        finally
        {
            Object.DestroyImmediate(next);
        }
    }

    [Test]
    public void LoadedHealthStaysWithinOneAndMax()
    {
        Prepare(1, 100000);
        Assert.IsTrue(SaveGame.Continue(1));
        combat.Health.TakeDamage(50); // so only the loaded health can fill it
        Awake(combat);
        Assert.AreEqual(combat.Health.Max, combat.Health.Current);
        var health = new Health(100);
        health.Restore(0);
        Assert.AreEqual(1, health.Current);
        health.Restore(40);
        Assert.AreEqual(40, health.Current);
    }

    [Test]
    public void ContinueOnAnEmptyOrUnreadableSlotDoesNothing()
    {
        Assert.IsFalse(SaveGame.Continue(1), "empty");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "slot2.json"), "{ not json");
        Assert.IsFalse(SaveGame.Continue(2), "unreadable");
        Assert.IsNull(Session.Slot);
        Assert.IsFalse(Travel.Busy);
        Assert.AreEqual(0, Session.Gold);
        Assert.IsTrue(File.Exists(Path.Combine(dir, "slot2.json")), "never deleted by itself");
    }

    [Test]
    public void ContinueWaitsForATravelToEnd()
    {
        Prepare(1, 50);
        Travel.Go(Session.Kasaba);
        Assert.IsFalse(SaveGame.Continue(1));
        Assert.IsNull(Session.Slot);
        Assert.AreEqual(0, Session.Gold);
    }

    // ---- play time ----

    [Test]
    public void PlayTimeCountsOnlyWithASlot()
    {
        SaveGame.Tick(5f);
        Assert.AreEqual(0f, Session.PlayTime, "an unsaved run");
        Session.Slot = 1;
        SaveGame.Tick(5f);
        SaveGame.Tick(0.5f);
        Assert.AreEqual(5f, Session.PlayTime, "whole seconds only");
        SaveGame.Tick(0.5f);
        Assert.AreEqual(6f, Session.PlayTime, "the carried half second");
    }

    // final review: at 1000 fps a float total stops growing after ~18 h; whole seconds keep it exact.
    [Test]
    public void TinyFramesStillCountOnALongPlayTime()
    {
        Session.Slot = 1;
        Session.PlayTime = 100000f;
        for (int i = 0; i < 1000; i++) SaveGame.Tick(0.001f);
        Assert.AreEqual(100001f, Session.PlayTime);
    }
}
