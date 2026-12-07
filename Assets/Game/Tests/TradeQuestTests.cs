using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Stage 4b Task 7: Bora's shop panel (buy, sell, the warnings, a refusal changes nothing: review focus 1) and Yaşar's quests
// through his dialog choices, with the HUD's tracker and the reward paid once (review focus 3). EditMode: Time.frameCount stays
// 0, so UiLock's clock is stepped by hand (frame). The NPCs are talked to by Interact; the E that reaches them is InteractTests'.
public class TradeQuestTests
{
    const string UxmlPath = "Assets/Game/UI/Hud.uxml";
    static readonly Vector3 Home = new Vector3(-800f, 0f, 800f); // away from anything an open scene has at the origin

    GameObject heroGo, hudGo, boraGo, yasarGo;
    HeroCombat combat;
    Hud hud;
    DialogBox dialog;
    InventoryPanel inv;
    ShopPanel shop;
    Npc bora, yasar;
    VisualElement root;
    FxSprites fx;
    SfxEar ear;
    int frame;

    static void Set(Object component, string field, Object value)
    {
        var so = new SerializedObject(component);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    Npc MakeNpc(string name, NpcRole role, string[] lines, Vector3 at, out GameObject go)
    {
        go = new GameObject("TradeTest" + name);
        go.transform.position = at;
        go.AddComponent<SpriteRenderer>();
        var npc = go.AddComponent<Npc>();
        npc.displayName = name;
        npc.role = role;
        npc.lines = lines;
        return npc;
    }

    [SetUp]
    public void Make()
    {
        Travel.NewRun(); // a fresh Session: level 1, no gold, iron sword, cloth armour, an empty bag, the quests unstarted
        frame = 1;
        UiLock.Frame = () => frame;
        ear = new SfxEar();
        heroGo = new GameObject("TradeTestHero") { layer = HeroCombat.HeroLayer };
        heroGo.AddComponent<HeroMover>().GetComponent<CharacterController>().radius = 0.25f;
        heroGo.AddComponent<HeroAnimator>();
        heroGo.AddComponent<SpriteFlash>();
        combat = heroGo.AddComponent<HeroCombat>();
        heroGo.AddComponent<HeroInteract>();
        heroGo.transform.position = Home;

        bora = MakeNpc("Tüccar Bora", NpcRole.Shopkeeper, new[] { "Hoş geldin!", "Bak bakalım." }, Home + new Vector3(3f, 0f, 3f), out boraGo);
        yasar = MakeNpc("Muhafız Yaşar", NpcRole.QuestGiver, null, Home + new Vector3(-3f, 0f, 3f), out yasarGo);

        hudGo = new GameObject("TradeTestHud");
        hud = hudGo.AddComponent<Hud>();
        dialog = hudGo.AddComponent<DialogBox>();
        inv = hudGo.AddComponent<InventoryPanel>();
        shop = hudGo.AddComponent<ShopPanel>();
        fx = AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset");
        Set(inv, "hero", combat);
        Set(inv, "sprites", fx);
        Set(shop, "sprites", fx);
        root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath).Instantiate();
        hud.Attach(root);
        dialog.Attach(root);
        inv.Attach(root);
        shop.Attach(root);
        hud.Bind(combat);
    }

    [TearDown]
    public void Clean()
    {
        foreach (var t in Object.FindObjectsByType<Travel>()) Object.DestroyImmediate(t.gameObject);
        foreach (var go in new[] { heroGo, hudGo, boraGo, yasarGo }) if (go != null) Object.DestroyImmediate(go);
        ear.Dispose();
        UiLock.Frame = () => Time.frameCount;
        Travel.NewRun();
    }

    string Text(string name) => root.Q<Label>(name).text;
    string Shown => Text("dialogText");
    string[] Choices => root.Q("dialogChoices").Query<Button>().ToList().Select(b => b.text).ToArray();
    bool ShopShown => root.Q("shop").style.display.value == DisplayStyle.Flex;
    VisualElement ShopSlot(int i) => root.Q("shopSlot" + i);
    List<VisualElement> Rows => root.Q("shopStock").Query(className: "shop-row").ToList();
    static Sprite Icon(VisualElement slot) => slot.Q(className: "inv-icon").style.backgroundImage.value.sprite;

    // what a refused buy or sell must leave alone (review focus 1)
    static string Snapshot()
    {
        var bag = Session.Inventory;
        var slots = Enumerable.Range(0, Tuning.InventorySlots).Select(i => bag[i] is ItemStack s ? $"{s.Item}x{s.Count}" : "-");
        return $"gold {Session.Gold} potions {Session.Potions.Count} worn {bag.Weapon}/{bag.Armor} bag {string.Join(",", slots)}";
    }

    // Talks to the NPC and reads every line up to the choices.
    List<string> Talk(Npc npc)
    {
        frame++; // the press that closed the last panel is gone
        npc.Interact(combat);
        Assert.IsTrue(dialog.IsOpen, $"{npc.displayName} talks");
        var said = new List<string> { Shown };
        while (!dialog.Choosing)
        {
            dialog.Next();
            Assert.IsTrue(dialog.IsOpen, "every NPC ends on choices");
            said.Add(Shown);
        }
        return said;
    }

    void Choose(string choice)
    {
        int i = System.Array.IndexOf(Choices, choice);
        Assert.GreaterOrEqual(i, 0, $"'{choice}' among {string.Join(", ", Choices)}");
        dialog.Pick(i);
    }

    // ---- the shop ----

    [Test]
    public void BorasShopChoiceOpensTheShopAndGoodbyeDoesNot()
    {
        CollectionAssert.AreEqual(new[] { "Hoş geldin!", "Bak bakalım." }, Talk(bora));
        CollectionAssert.AreEqual(new[] { "Dükkân", "Hoşça kal" }, Choices);
        Choose("Hoşça kal");
        Assert.IsFalse(dialog.IsOpen);
        Assert.IsFalse(shop.IsOpen);
        Assert.IsFalse(UiLock.Taken);

        Talk(bora);
        Choose("Dükkân");
        Assert.IsFalse(dialog.IsOpen);
        Assert.IsTrue(shop.IsOpen);
        Assert.IsTrue(ShopShown);
        Assert.IsTrue(UiLock.Taken, "the shop holds the hero");
    }

    [Test]
    public void YasarAcknowledgesTheGuardianWasDefeatedBeforeOfferingItsQuest()
    {
        Session.BossDefeated = true;
        var quests = new Quests((int)QuestId.Guardian, false, 0);
        var (lines, choices) = QuestText.Talk(quests);
        StringAssert.Contains("yendiğini", lines[0]);
        Assert.AreEqual(QuestText.Take, choices[0]);
        Assert.IsTrue(quests.Accept());
        Assert.AreEqual(QuestState.Ready, quests.State(QuestId.Guardian));
    }

    [Test]
    public void TheStockIsListedWithIconNameAndPrice()
    {
        shop.Open();
        Assert.AreEqual(Shop.Stock.Count, Rows.Count);
        CollectionAssert.AreEqual(new[] { "Çelik kılıç", "Deri zırh", "Zincir zırh", "İksir",
            "Muhafız büyük kılıcı", "Muhafız katanası", "Muhafız raşpiyeri", "Muhafız hançeri", "Muhafız kalkanı" },
            Rows.Select(r => r.Q<Label>(className: "shop-name").text));
        CollectionAssert.AreEqual(new[] { "120", "100", "250", "20", "180", "165", "155", "95", "110" },
            Rows.Select(r => r.Q<Label>(className: "shop-price").text));
        Assert.AreSame(fx.items[(int)ItemId.SteelSword], Icon(Rows[0]));
        Assert.AreSame(fx.items[(int)ItemId.ChainArmor], Icon(Rows[2]));
        Assert.IsTrue(Rows[3].Q(className: "inv-icon").ClassListContains("shop-potion"), "the potion's icon is the HUD's");
        for (int index = 6; index < Rows.Count; index++)
            Assert.NotNull(Icon(Rows[index]), $"new stock row {index} has equipment art");
    }

    [Test]
    public void BuyingTakesTheGoldAndGivesTheItemOrPotion()
    {
        Session.AddGold(200);
        int potions = Session.Potions.Count;
        shop.Open();
        Assert.AreEqual("200", Text("shopGold"));
        Assert.AreEqual(ShopResult.Ok, shop.Buy(0));
        Assert.AreEqual(80, Session.Gold);
        Assert.AreEqual(ItemId.SteelSword, Session.Inventory[0]?.Item);
        CollectionAssert.AreEqual(new[] { SfxId.GoldPickup }, ear.Heard, "a coin's clink");
        Assert.AreEqual("80", Text("shopGold"), "the panel shows it at once");
        Assert.AreSame(fx.items[(int)ItemId.SteelSword], Icon(ShopSlot(0)));

        Assert.AreEqual(ShopResult.Ok, shop.Buy(3));
        Assert.AreEqual(60, Session.Gold);
        Assert.AreEqual(potions + 1, Session.Potions.Count);
        Assert.IsNull(Session.Inventory[1], "a potion is not a bag item");
        Assert.IsNull(hud.Warning);
    }

    // review focus 1: a refused buy warns and changes nothing
    [Test]
    public void NotEnoughGoldAndAFullBagWarnAndChangeNothing()
    {
        Session.AddGold(50);
        shop.Open();
        var before = Snapshot();
        Assert.AreEqual(ShopResult.NotEnoughGold, shop.Buy(0));
        Assert.AreEqual("Altın yetmiyor", hud.Warning);
        Assert.Greater(hud.WarnLeft, 0f);
        Assert.AreEqual(before, Snapshot());
        CollectionAssert.IsEmpty(ear.Heard);

        Session.AddGold(450);
        for (int i = 0; i < Tuning.InventorySlots; i++) Assert.IsTrue(Session.Inventory.TryAdd(ItemId.LeatherArmor));
        before = Snapshot();
        Assert.AreEqual(ShopResult.InventoryFull, shop.Buy(2));
        Assert.AreEqual("Envanter dolu", hud.Warning);
        Assert.AreEqual(before, Snapshot());
        CollectionAssert.IsEmpty(ear.Heard);

        Assert.AreEqual(ShopResult.Ok, shop.Buy(3), "a potion needs no room");
        Assert.AreEqual(480, Session.Gold);
    }

    [Test]
    public void AClickSellsOneAndShiftClickTheStack()
    {
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.SlimeJelly, 4));
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.WolfPelt, 2));
        shop.Open();
        Assert.AreEqual(ShopResult.Ok, shop.ClickSlot(0));
        Assert.AreEqual(3, Session.Gold);
        Assert.AreEqual(3, Session.Inventory[0]?.Count);
        Assert.AreEqual("3", ShopSlot(0).Q<Label>().text, "the stack's count");
        CollectionAssert.AreEqual(new[] { SfxId.Sell }, ear.Heard);

        Assert.AreEqual(ShopResult.Ok, shop.ClickSlot(0, all: true));
        Assert.AreEqual(12, Session.Gold);
        Assert.IsNull(Session.Inventory[0]);
        Assert.IsNull(Icon(ShopSlot(0)));
        Assert.AreEqual(ShopResult.Ok, shop.ClickSlot(1, all: true));
        Assert.AreEqual(24, Session.Gold);
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.WolfPelt));
        Assert.AreEqual("24", Text("shopGold"));
        Assert.IsNull(hud.Warning);
    }

    // review focus 1: starting gear and the forest sword stay; an empty slot does nothing
    [Test]
    public void WhatCannotBeSoldWarnsAndStays()
    {
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.ForestSword));
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.IronSword));
        shop.Open();
        var before = Snapshot();
        Assert.AreEqual(ShopResult.CannotSell, shop.ClickSlot(0, all: true));
        Assert.AreEqual("Bu satılmaz", hud.Warning);
        Assert.AreEqual(ShopResult.CannotSell, shop.ClickSlot(1));
        Assert.AreEqual(before, Snapshot());
        CollectionAssert.IsEmpty(ear.Heard);

        for (float t = 0f; t < Tuning.WarnSeconds + 0.01f; t += Travel.MaxStep) hud.Refresh(Travel.MaxStep); // the warning runs out
        Assert.AreEqual(ShopResult.Empty, shop.ClickSlot(5));
        Assert.AreEqual(0f, hud.WarnLeft, "no warning for an empty slot");
        Assert.AreEqual(before, Snapshot());
    }

    [Test]
    public void TheTooltipShowsTheSalePrice()
    {
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.WolfPelt, 2));
        shop.Open();
        shop.Hover(ShopSlot(0));
        Assert.AreEqual(DisplayStyle.Flex, root.Q("shopTip").style.display.value);
        Assert.AreEqual("Kurt postu", root.Q("shopTip").Q<Label>(className: "inv-tip-name").text);
        Assert.AreEqual("Satış: 6 altın", root.Q("shopTip").Q<Label>(className: "inv-tip-text").text);
        shop.Hover(ShopSlot(1));
        Assert.AreEqual(DisplayStyle.None, root.Q("shopTip").style.display.value, "none on an empty slot");
    }

    // the hero is held, I does not open the inventory over it, a hit closes it, Esc closes it
    [Test]
    public void TheShopHoldsTheHeroAndAHitOrEscClosesIt()
    {
        shop.Open();
        Assert.IsFalse(combat.CanAct);
        combat.Attack();
        Assert.AreEqual(HeroCombat.CombatState.Free, combat.State);
        inv.Open();
        Assert.IsFalse(inv.IsOpen, "no inventory over the shop");
        combat.TakeHit(new HitInfo { damage = 1, from = Home });
        Assert.IsFalse(shop.IsOpen);
        Assert.IsFalse(ShopShown);
        Assert.IsFalse(UiLock.Taken);

        var input = new InputTestFixture();
        input.Setup();
        try
        {
            var kb = InputSystem.AddDevice<Keyboard>();
            var pause = AssetDatabase.LoadAllAssetsAtPath("Assets/Game/Input/Controls.inputactions").OfType<InputActionReference>()
                .Single(r => r.name == "Player/Pause" && (r.hideFlags & HideFlags.HideInHierarchy) == 0);
            Set(shop, "close", pause);
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(ShopPanel).GetMethod("OnEnable", flags).Invoke(shop, null);
            frame++;
            shop.Open();
            input.Press(kb.escapeKey);
            typeof(ShopPanel).GetMethod("Update", flags).Invoke(shop, null);
            Assert.IsFalse(shop.IsOpen, "Esc closes it");
            Assert.IsFalse(UiLock.Taken);
            typeof(ShopPanel).GetMethod("OnDisable", flags).Invoke(shop, null);
        }
        finally
        {
            input.TearDown();
        }
    }

    // ---- Yaşar's quests ----

    bool TrackerShown { get { hud.Refresh(0f); return root.Q("questTracker").visible; } }

    // review focus 3: offer, accept, the tracker counts, Ready, hand in pays once (with the level-up), the next is offered
    [Test]
    public void TheSlimeHuntFromOfferToReward()
    {
        Assert.IsFalse(TrackerShown, "no quest taken: no tracker");
        var offer = Talk(yasar);
        Assert.That(offer.Count, Is.InRange(1, 2));
        CollectionAssert.AreEqual(new[] { "Görevi al", "Hoşça kal" }, Choices);
        Choose("Hoşça kal");
        Assert.AreEqual(QuestState.Available, Session.Quests.State(QuestId.SlimeHunt));
        Assert.IsFalse(TrackerShown);

        Talk(yasar);
        Choose("Görevi al");
        Assert.AreEqual(QuestState.Active, Session.Quests.State(QuestId.SlimeHunt));
        Assert.IsFalse(dialog.IsOpen);
        Assert.IsTrue(TrackerShown);
        Assert.AreEqual("Çayırda 5 slime avla", Text("questName"));
        Assert.AreEqual("Slime 0/5", Text("questGoal"));

        for (int i = 0; i < 3; i++) Session.Quests.OnKill(Foe.Slime);
        Session.Quests.OnKill(Foe.Wolf);
        Assert.IsTrue(TrackerShown);
        Assert.AreEqual("Slime 3/5", Text("questGoal"));
        var reminder = Talk(yasar);
        StringAssert.Contains("Slime 3/5", string.Join(" ", reminder));
        CollectionAssert.AreEqual(new[] { "Hoşça kal" }, Choices);
        Choose("Hoşça kal");
        Assert.AreEqual(QuestState.Active, Session.Quests.State(QuestId.SlimeHunt));

        for (int i = 0; i < 2; i++) Session.Quests.OnKill(Foe.Slime);
        Assert.IsTrue(TrackerShown);
        Assert.AreEqual("Yaşar'a dön", Text("questGoal"));

        Session.Progression.AddXp(60); // the quest's 50 XP crosses into level 2
        ear.Heard.Clear();
        Talk(yasar);
        CollectionAssert.AreEqual(new[] { "Teslim et", "Hoşça kal" }, Choices);
        Choose("Teslim et");
        Assert.AreEqual(QuestState.Done, Session.Quests.State(QuestId.SlimeHunt));
        Assert.AreEqual(40, Session.Gold);
        Assert.AreEqual(2, Session.Progression.Level);
        Assert.AreEqual(10, Session.Progression.Xp);
        Assert.Greater(combat.LevelUpLeft, 0f, "the level-up show");
        Assert.AreEqual(112, combat.Health.Max);
        Assert.Contains(SfxId.QuestDone, ear.Heard);
        Assert.Contains(SfxId.LevelUp, ear.Heard);
        Assert.AreEqual("+50 XP  +40 altın", hud.RewardText);
        Assert.Greater(hud.RewardLeft, 0f);
        hud.Refresh(0f);
        Assert.IsTrue(root.Q<Label>("reward").visible);
        Assert.AreEqual("+50 XP  +40 altın", Text("reward"));
        Assert.IsFalse(TrackerShown, "the next quest is not taken yet");

        Talk(yasar);
        CollectionAssert.AreEqual(new[] { "Görevi al", "Hoşça kal" }, Choices, "the pelts are offered next");
        Assert.AreEqual(40, Session.Gold, "paid once");
        Assert.AreEqual(QuestId.WolfPelts, Session.Quests.Current);
    }

    // review focus 1 and 3: three pelts are taken on handing in, the rest stay; a boss killed before accepting is Ready at once;
    // after the last quest Yaşar has only a goodbye and the tracker is gone
    [Test]
    public void PeltsAreTakenAndABossKilledEarlyIsReadyOnAccepting()
    {
        Assert.IsTrue(Session.Quests.Accept()); // the hunt, done by the rules
        for (int i = 0; i < 5; i++) Session.Quests.OnKill(Foe.Slime);
        Assert.IsTrue(Session.Quests.TurnIn(out _));
        Session.BossDefeated = true;

        Talk(yasar);
        Choose("Görevi al");
        Assert.IsTrue(TrackerShown);
        Assert.AreEqual("3 kurt postu getir", Text("questName"));
        Assert.AreEqual("Kurt postu 0/3", Text("questGoal"));
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.WolfPelt, 2));
        Assert.IsTrue(TrackerShown);
        Assert.AreEqual("Kurt postu 2/3", Text("questGoal"));
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.WolfPelt, 2));
        Assert.IsTrue(TrackerShown);
        Assert.AreEqual("Yaşar'a dön", Text("questGoal"));
        int gold = Session.Gold;
        Talk(yasar);
        Choose("Teslim et");
        Assert.AreEqual(1, Session.Inventory.Count(ItemId.WolfPelt), "three taken, one stays");
        Assert.AreEqual(gold + 60, Session.Gold);

        Talk(yasar);
        Choose("Görevi al");
        Assert.AreEqual(QuestState.Ready, Session.Quests.State(QuestId.Guardian), "the boss fell before: ready at once");
        Assert.IsTrue(TrackerShown);
        Assert.AreEqual("Yaşar'a dön", Text("questGoal"));
        Talk(yasar);
        Choose("Teslim et");
        Assert.AreEqual(gold + 260, Session.Gold);
        Assert.IsNull(Session.Quests.Current);
        Assert.IsFalse(TrackerShown, "all done: no tracker");

        var last = Talk(yasar);
        Assert.AreEqual(1, last.Count, "a closing line");
        CollectionAssert.AreEqual(new[] { "Hoşça kal" }, Choices);
        Choose("Hoşça kal");
        Assert.AreEqual(gold + 260, Session.Gold, "nothing more to pay");
    }

    [Test]
    public void TheGuardianTrackerAsksForTheBossUntilItFalls()
    {
        Assert.IsTrue(Session.Quests.Accept());
        for (int i = 0; i < 5; i++) Session.Quests.OnKill(Foe.Slime);
        Assert.IsTrue(Session.Quests.TurnIn(out _));
        Assert.IsTrue(Session.Quests.Accept());
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.WolfPelt, 3));
        Assert.IsTrue(Session.Quests.TurnIn(out _));

        Talk(yasar);
        Choose("Görevi al");
        Assert.IsTrue(TrackerShown);
        Assert.AreEqual("1. katın koruyucusunu yen", Text("questName"));
        Assert.AreEqual("Ağaç koruyucuyu yen", Text("questGoal"));
        Session.BossDefeated = true;
        Assert.IsTrue(TrackerShown);
        Assert.AreEqual("Yaşar'a dön", Text("questGoal"));
    }

    // every line Yaşar says fits the dialog box
    [Test]
    public void QuestLinesAreShort()
    {
        void Check(IEnumerable<string> said)
        {
            foreach (var line in said) Assert.That(line.Length, Is.InRange(1, 90), line);
        }
        Check(Talk(yasar));
        Choose("Görevi al");
        Check(Talk(yasar));
        dialog.Close();
        for (int i = 0; i < 5; i++) Session.Quests.OnKill(Foe.Slime);
        Check(Talk(yasar));
        Choose("Teslim et");
        Check(Talk(yasar));
        Choose("Görevi al");
        Check(Talk(yasar));
        dialog.Close();
        Session.Inventory.TryAdd(ItemId.WolfPelt, 3);
        Check(Talk(yasar));
        Choose("Teslim et");
        Check(Talk(yasar));
        Choose("Görevi al");
        Check(Talk(yasar));
        dialog.Close();
        Session.BossDefeated = true;
        Check(Talk(yasar));
        Choose("Teslim et");
        Check(Talk(yasar));
    }
}
