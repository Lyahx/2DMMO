using System;
using System.Linq;
using Game.Rules;
using NUnit.Framework;

public class ShopQuestTests
{
    [SetUp]
    public void ResetSession() => Session.Reset();

    static Inventory Inv => Session.Inventory;

    // Gold, potions, every slot and both equipment slots: a refused call must leave all of it alone.
    static string Snapshot() =>
        $"{Session.Gold}|{Session.Potions.Count}|{Session.Progression.Level}:{Session.Progression.Xp}|"
        + string.Join(",", Enumerable.Range(0, Tuning.InventorySlots).Select(i => Inv[i] is ItemStack s ? $"{s.Item}x{s.Count}" : "-"))
        + $"|{Inv.Weapon}|{Inv.Armor}";

    static ShopEntry Entry(ItemId? item) => Shop.Stock.First(e => e.Item == item);

    static int SlotOf(ItemId item) => Enumerable.Range(0, Tuning.InventorySlots).First(i => Inv[i]?.Item == item);

    // ---- Shop: buying ----
    [Test]
    public void StockKeepsOriginalPricesAndOffersTheNewWeaponTypes()
    {
        Assert.AreEqual(new ItemId?[] { ItemId.SteelSword, ItemId.LeatherArmor, ItemId.ChainArmor, null,
            ItemId.GuardGreatsword, ItemId.GuardKatana, ItemId.GuardRapier, ItemId.GuardDagger, ItemId.GuardShield },
            Shop.Stock.Select(e => e.Item).ToArray());
        Assert.AreEqual(new[] { 120, 100, 250, 20, 180, 165, 155, 95, 110 }, Shop.Stock.Select(e => e.Price).ToArray());
    }

    [Test]
    public void BuyingWithEnoughGoldTakesTheGoldAndGivesTheItem()
    {
        Session.AddGold(300);
        Assert.AreEqual(ShopResult.Ok, Shop.Buy(Entry(ItemId.SteelSword)));
        Assert.AreEqual(180, Session.Gold);
        Assert.AreEqual(1, Inv.Count(ItemId.SteelSword));
    }

    [Test]
    public void BuyingAPotionFillsThePotionBag()
    {
        Session.AddGold(20);
        Assert.AreEqual(ShopResult.Ok, Shop.Buy(Entry(null)));
        Assert.AreEqual(0, Session.Gold);
        Assert.AreEqual(Tuning.StartPotions + 1, Session.Potions.Count);
        Assert.AreEqual(Tuning.InventorySlots, Inv.FreeSlots);
    }

    [Test]
    public void NotEnoughGoldChangesNothing()
    {
        Session.AddGold(119);
        string before = Snapshot();
        Assert.AreEqual(ShopResult.NotEnoughGold, Shop.Buy(Entry(ItemId.SteelSword)));
        Assert.AreEqual(before, Snapshot());
        Session.TrySpend(100);
        Assert.AreEqual(ShopResult.NotEnoughGold, Shop.Buy(Entry(null)));
        Assert.AreEqual(19, Session.Gold);
        Assert.AreEqual(Tuning.StartPotions, Session.Potions.Count);
    }

    [Test]
    public void FullInventoryRefusesItemsButStillSellsPotions()
    {
        Inv.TryAdd(ItemId.SlimeJelly, Tuning.MaxStack * Tuning.InventorySlots);
        Session.AddGold(500);
        string before = Snapshot();
        Assert.AreEqual(ShopResult.InventoryFull, Shop.Buy(Entry(ItemId.ChainArmor)));
        Assert.AreEqual(before, Snapshot());
        Assert.AreEqual(ShopResult.Ok, Shop.Buy(Entry(null)));
        Assert.AreEqual(480, Session.Gold);
    }

    // ---- Shop: selling ----
    [Test]
    public void SellingPaysHalfTheBuyPriceAndEmptiesTheSlot()
    {
        Inv.TryAdd(ItemId.SteelSword);
        Inv.TryAdd(ItemId.ChainArmor);
        Assert.AreEqual(ShopResult.Ok, Shop.Sell(0));
        Assert.AreEqual(60, Session.Gold);
        Assert.IsNull(Inv[0]);
        Assert.AreEqual(ShopResult.Ok, Shop.Sell(1));
        Assert.AreEqual(60 + 125, Session.Gold);
    }

    [Test]
    public void SellingTakesFromTheClickedSlot()
    {
        Inv.TryAdd(ItemId.SteelSword, 2);
        Assert.AreEqual(ShopResult.Ok, Shop.Sell(0));
        Assert.IsNull(Inv[0]);
        Assert.AreEqual(ItemId.SteelSword, Inv[1]?.Item);
    }

    [TestCase(ItemId.IronSword)]
    [TestCase(ItemId.ClothArmor)]
    [TestCase(ItemId.ForestSword)]
    public void StartingItemsAndTheForestSwordCannotBeSold(ItemId item)
    {
        Inv.TryAdd(item);
        string before = Snapshot();
        Assert.AreEqual(ShopResult.CannotSell, Shop.Sell(SlotOf(item)));
        Assert.AreEqual(before, Snapshot());
    }

    [Test]
    public void SellingAnEmptySlotIsRefused()
    {
        Assert.AreEqual(ShopResult.Empty, Shop.Sell(5));
        Assert.AreEqual(0, Session.Gold);
    }

    [Test]
    public void LootSellsPartOfAStackOrAllOfIt()
    {
        Inv.TryAdd(ItemId.SlimeJelly, 10);
        Assert.AreEqual(ShopResult.Ok, Shop.Sell(0, 4));
        Assert.AreEqual(6, Inv[0]?.Count);
        Assert.AreEqual(12, Session.Gold);
        Assert.AreEqual(ShopResult.Ok, Shop.Sell(0, 99)); // more than the stack: sells the stack
        Assert.IsNull(Inv[0]);
        Assert.AreEqual(30, Session.Gold);
    }

    [Test]
    public void RemoveAtRefusesMoreThanTheSlotHolds()
    {
        Inv.TryAdd(ItemId.SlimeJelly, 3);
        string before = Snapshot();
        Assert.IsFalse(Inv.RemoveAt(0, 4));
        Assert.IsFalse(Inv.RemoveAt(1));
        Assert.AreEqual(before, Snapshot());
    }

    [Test]
    public void SellingZeroIsABug() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Shop.Sell(0, 0));

    // Review focus 1: a long random run of buys and sells against a simple model. Every Ok moves exactly the
    // price and exactly the items; every refusal changes nothing.
    [Test]
    public void GoldAndItemsStayConsistentOverManyTrades()
    {
        var dice = new Random(7);
        var items = (ItemId[])Enum.GetValues(typeof(ItemId));
        var sellable = items.Where(i => Items.Get(i).Sell > 0).ToArray(); // unsellable ones would fill the bag for good
        Session.AddGold(2000);
        int gold = 2000, potions = Session.Potions.Count;
        var held = items.ToDictionary(i => i, i => 0);
        foreach (var keep in new[] { ItemId.IronSword, ItemId.ClothArmor, ItemId.ForestSword }) { Inv.TryAdd(keep); held[keep]++; }
        for (int step = 0; step < 4000; step++)
        {
            string before = Snapshot();
            ShopResult result;
            if (dice.Next(3) == 0)
            {
                var entry = Shop.Stock[dice.Next(Shop.Stock.Count)];
                result = Shop.Buy(entry);
                if (result == ShopResult.Ok)
                {
                    gold -= entry.Price;
                    if (entry.Item is ItemId bought) held[bought]++; else potions++;
                }
            }
            else if (dice.Next(4) == 0)
            {
                var loot = sellable[dice.Next(sellable.Length)];
                int n = Items.Get(loot).Kind == ItemKind.Loot ? dice.Next(1, 30) : 1;
                if (Inv.TryAdd(loot, n)) held[loot] += n;
                continue;
            }
            else
            {
                int slot = dice.Next(Tuning.InventorySlots), count = dice.Next(1, 40);
                var stack = Inv[slot];
                result = Shop.Sell(slot, count);
                if (result == ShopResult.Ok)
                {
                    int sold = Math.Min(count, stack.Value.Count);
                    gold += Items.Get(stack.Value.Item).Sell * sold;
                    held[stack.Value.Item] -= sold;
                }
            }
            if (result != ShopResult.Ok) Assert.AreEqual(before, Snapshot(), $"step {step}: {result}");
            Assert.AreEqual(gold, Session.Gold, $"step {step}");
            Assert.AreEqual(potions, Session.Potions.Count, $"step {step}");
            foreach (var i in items) Assert.AreEqual(held[i], Inv.Count(i), $"step {step}: {i}");
        }
    }

    // ---- Quests ----
    static Quests Q => Session.Quests;

    [Test]
    public void QuestTable()
    {
        Assert.AreEqual(new[] { "Çayırda 5 slime avla", "3 kurt postu getir", "1. katın koruyucusunu yen" },
            new[] { QuestId.SlimeHunt, QuestId.WolfPelts, QuestId.Guardian }.Select(Quests.Name).ToArray());
        Assert.AreEqual(new[] { 5, 3, 1 }, new[] { QuestId.SlimeHunt, QuestId.WolfPelts, QuestId.Guardian }.Select(Quests.Goal).ToArray());
        Assert.AreEqual(50, Quests.Reward(QuestId.SlimeHunt).Xp);
        Assert.AreEqual(40, Quests.Reward(QuestId.SlimeHunt).Gold);
        Assert.AreEqual(80, Quests.Reward(QuestId.WolfPelts).Xp);
        Assert.AreEqual(60, Quests.Reward(QuestId.WolfPelts).Gold);
        Assert.AreEqual(300, Quests.Reward(QuestId.Guardian).Xp);
        Assert.AreEqual(200, Quests.Reward(QuestId.Guardian).Gold);
    }

    [Test]
    public void FirstQuestIsOpenTheRestLocked()
    {
        Assert.AreEqual(QuestId.SlimeHunt, Q.Current);
        Assert.AreEqual(QuestState.Available, Q.State(QuestId.SlimeHunt));
        Assert.AreEqual(QuestState.Locked, Q.State(QuestId.WolfPelts));
        Assert.AreEqual(QuestState.Locked, Q.State(QuestId.Guardian));
    }

    [Test]
    public void AllThreeQuestsEndToEnd()
    {
        // Slimes
        Assert.IsTrue(Q.Accept());
        Assert.AreEqual(QuestState.Active, Q.State(QuestId.SlimeHunt));
        Assert.IsFalse(Q.Accept(), "already active");
        for (int i = 0; i < 4; i++) Q.OnKill(Foe.Slime);
        Q.OnKill(Foe.Wolf);
        Assert.AreEqual(4, Q.Progress(QuestId.SlimeHunt));
        Assert.AreEqual(QuestState.Active, Q.State(QuestId.SlimeHunt));
        Q.OnKill(Foe.Slime);
        Q.OnKill(Foe.Slime);
        Assert.AreEqual(5, Q.Progress(QuestId.SlimeHunt), "stops at the goal");
        Assert.AreEqual(QuestState.Ready, Q.State(QuestId.SlimeHunt));
        Assert.IsTrue(Q.TurnIn(out _));
        Assert.AreEqual(40, Session.Gold);
        Assert.AreEqual(50, Session.Progression.Xp);
        Assert.AreEqual(QuestState.Done, Q.State(QuestId.SlimeHunt));
        Assert.AreEqual(QuestState.Available, Q.State(QuestId.WolfPelts));
        Assert.AreEqual(QuestState.Locked, Q.State(QuestId.Guardian));
        Assert.AreEqual(QuestId.WolfPelts, Q.Current);

        // Pelts
        Assert.IsTrue(Q.Accept());
        Inv.TryAdd(ItemId.WolfPelt, 2);
        Assert.AreEqual(2, Q.Progress(QuestId.WolfPelts));
        Assert.AreEqual(QuestState.Active, Q.State(QuestId.WolfPelts));
        Inv.TryAdd(ItemId.WolfPelt, 3);
        Assert.AreEqual(3, Q.Progress(QuestId.WolfPelts));
        Assert.AreEqual(QuestState.Ready, Q.State(QuestId.WolfPelts));
        Assert.IsTrue(Q.TurnIn(out _));
        Assert.AreEqual(2, Inv.Count(ItemId.WolfPelt), "three pelts handed over");
        Assert.AreEqual(100, Session.Gold);
        Assert.AreEqual(2, Session.Progression.Level); // 50 + 80 XP
        Assert.AreEqual(30, Session.Progression.Xp);

        // Guardian
        Assert.AreEqual(QuestState.Available, Q.State(QuestId.Guardian));
        Assert.IsTrue(Q.Accept());
        Assert.AreEqual(0, Q.Progress(QuestId.Guardian));
        Assert.AreEqual(QuestState.Active, Q.State(QuestId.Guardian));
        Session.BossDefeated = true; // what Boss does when it dies
        Assert.AreEqual(1, Q.Progress(QuestId.Guardian));
        Assert.AreEqual(QuestState.Ready, Q.State(QuestId.Guardian));
        Assert.IsTrue(Q.TurnIn(out _));
        Assert.AreEqual(300, Session.Gold);
        Assert.AreEqual(QuestState.Done, Q.State(QuestId.Guardian));
        Assert.IsNull(Q.Current);
        Assert.IsFalse(Q.Accept());
        Assert.IsFalse(Q.TurnIn(out _));
    }

    [Test]
    public void SlimesOnlyCountWhileTheHuntIsActive()
    {
        for (int i = 0; i < 5; i++) Q.OnKill(Foe.Slime);
        Q.Accept();
        Assert.AreEqual(0, Q.Progress(QuestId.SlimeHunt));
        Assert.AreEqual(QuestState.Active, Q.State(QuestId.SlimeHunt));
        FinishSlimes();
        Q.Accept();
        Q.OnKill(Foe.Slime);
        Assert.AreEqual(QuestState.Done, Q.State(QuestId.SlimeHunt));
        Assert.AreEqual(5, Q.Progress(QuestId.SlimeHunt));
    }

    static void FinishSlimes()
    {
        if (Q.State(QuestId.SlimeHunt) == QuestState.Available) Q.Accept();
        for (int i = 0; i < 5; i++) Q.OnKill(Foe.Slime);
        Assert.IsTrue(Q.TurnIn(out _));
    }

    [Test]
    public void PeltQuestDropsBackToActiveWhenPeltsAreSold()
    {
        FinishSlimes();
        Q.Accept();
        Inv.TryAdd(ItemId.WolfPelt, 3);
        Assert.AreEqual(QuestState.Ready, Q.State(QuestId.WolfPelts));
        Assert.AreEqual(ShopResult.Ok, Shop.Sell(SlotOf(ItemId.WolfPelt)));
        Assert.AreEqual(QuestState.Active, Q.State(QuestId.WolfPelts));
        Assert.AreEqual(2, Q.Progress(QuestId.WolfPelts));
        string before = Snapshot();
        Assert.IsFalse(Q.TurnIn(out _));
        Assert.AreEqual(before, Snapshot());
    }

    [Test]
    public void PeltsHeldBeforeAcceptingCount()
    {
        Inv.TryAdd(ItemId.WolfPelt, 3);
        FinishSlimes();
        Assert.AreEqual(QuestState.Available, Q.State(QuestId.WolfPelts));
        Q.Accept();
        Assert.AreEqual(QuestState.Ready, Q.State(QuestId.WolfPelts));
    }

    [Test]
    public void GuardianIsReadyAtOnceWhenTheBossIsAlreadyDead()
    {
        Session.BossDefeated = true;
        FinishSlimes();
        Q.Accept();
        Inv.TryAdd(ItemId.WolfPelt, 3);
        Q.TurnIn(out _);
        Assert.AreEqual(QuestState.Available, Q.State(QuestId.Guardian), "not before it is accepted");
        Q.Accept();
        Assert.AreEqual(QuestState.Ready, Q.State(QuestId.Guardian));
    }

    // Review focus 3: the reward comes once.
    [Test]
    public void RewardIsGivenOnce()
    {
        FinishSlimes();
        string before = Snapshot();
        Assert.IsFalse(Q.TurnIn(out int levels));
        Assert.AreEqual(0, levels);
        Assert.AreEqual(before, Snapshot());
        Assert.AreEqual(40, Session.Gold);
    }

    [Test]
    public void TurnInIsRefusedUnlessReady()
    {
        string before = Snapshot();
        Assert.IsFalse(Q.TurnIn(out _), "available");
        Q.Accept();
        for (int i = 0; i < 4; i++) Q.OnKill(Foe.Slime);
        Assert.IsFalse(Q.TurnIn(out _), "active");
        Assert.AreEqual(before, Snapshot());
        Assert.AreEqual(QuestState.Active, Q.State(QuestId.SlimeHunt));
    }

    [Test]
    public void TurnInReportsLevelsGained()
    {
        Session.Progression.AddXp(60);
        Q.Accept();
        for (int i = 0; i < 5; i++) Q.OnKill(Foe.Slime);
        Assert.IsTrue(Q.TurnIn(out int levels));
        Assert.AreEqual(1, levels);
        Assert.AreEqual(2, Session.Progression.Level);
        Assert.AreEqual(10, Session.Progression.Xp);
    }

    [Test]
    public void ResetStartsTheQuestsOver()
    {
        FinishSlimes();
        Session.Reset();
        Assert.AreEqual(QuestState.Available, Session.Quests.State(QuestId.SlimeHunt));
        Assert.AreEqual(QuestState.Locked, Session.Quests.State(QuestId.WolfPelts));
    }
}
