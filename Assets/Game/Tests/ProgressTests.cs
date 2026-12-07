using System;
using System.Linq;
using Game.Rules;
using NUnit.Framework;

public class ProgressTests
{
    [SetUp]
    public void ResetSession() => Session.Reset();

    // Every bag and equipment slot: an item never vanishes or appears out of nothing.
    static int Total(Inventory inv)
    {
        int n = ((EquipmentSlot[])Enum.GetValues(typeof(EquipmentSlot))).Count(slot => inv.Equipped(slot).HasValue);
        for (int i = 0; i < Tuning.InventorySlots; i++) n += inv[i]?.Count ?? 0;
        return n;
    }

    static string Snapshot(Inventory inv) =>
        string.Join(",", Enumerable.Range(0, Tuning.InventorySlots).Select(i => inv[i] is ItemStack s ? $"{s.Item}x{s.Count}" : "-"))
        + "|" + string.Join(",", ((EquipmentSlot[])Enum.GetValues(typeof(EquipmentSlot))).Select(slot => inv.Equipped(slot)?.Id));

    static Inventory FullOfSwords(int swords = Tuning.InventorySlots)
    {
        var inv = new Inventory();
        for (int i = 0; i < swords; i++) Assert.IsTrue(inv.TryAdd(ItemId.SteelSword));
        return inv;
    }

    // Always rolls the same number: 0 is the lowest roll, 0.999 the highest.
    sealed class FixedDice : Random
    {
        readonly double _value;
        public FixedDice(double value) => _value = value;
        public override double NextDouble() => _value;
        public override int Next(int minValue, int maxValue) => minValue + (int)(_value * (maxValue - minValue));
    }

    // ---- Items ----
    [TestCase(ItemId.IronSword, "Demir kılıç", ItemKind.Weapon, 0, null, 0, "ui_item_iron_sword")]
    [TestCase(ItemId.SteelSword, "Çelik kılıç", ItemKind.Weapon, 5, 120, 60, "ui_item_steel_sword")]
    [TestCase(ItemId.ForestSword, "Orman kılıcı", ItemKind.Weapon, 9, null, 0, "ui_item_forest_sword")]
    [TestCase(ItemId.ClothArmor, "Bez zırh", ItemKind.Armor, 0, null, 0, "ui_item_cloth_armor")]
    [TestCase(ItemId.LeatherArmor, "Deri zırh", ItemKind.Armor, 20, 100, 50, "ui_item_leather_armor")]
    [TestCase(ItemId.ChainArmor, "Zincir zırh", ItemKind.Armor, 45, 250, 125, "ui_item_chain_armor")]
    [TestCase(ItemId.SlimeJelly, "Slime jölesi", ItemKind.Loot, 0, null, 3, "ui_item_slime_jelly")]
    [TestCase(ItemId.WolfPelt, "Kurt postu", ItemKind.Loot, 0, null, 6, "ui_item_wolf_pelt")]
    public void CatalogMatchesTheSpec(ItemId id, string name, ItemKind kind, int bonus, int? buy, int sell, string icon)
    {
        var d = Items.Get(id);
        Assert.AreEqual(id, d.Id);
        Assert.AreEqual(name, d.Name);
        Assert.AreEqual(kind, d.Kind);
        Assert.AreEqual(bonus, d.Bonus);
        Assert.AreEqual(buy, d.Buy);
        Assert.AreEqual(sell, d.Sell);
        Assert.AreEqual(icon, d.Icon);
    }

    // ---- Inventory ----
    [Test]
    public void StartsEmptyWithIronSwordAndClothArmorOn()
    {
        var inv = new Inventory();
        Assert.AreEqual(20, Tuning.InventorySlots);
        Assert.AreEqual(Tuning.InventorySlots, inv.FreeSlots);
        for (int i = 0; i < Tuning.InventorySlots; i++) Assert.IsNull(inv[i]);
        Assert.AreEqual(ItemId.IronSword, inv.Weapon);
        Assert.AreEqual(ItemId.ClothArmor, inv.Armor);
    }

    [Test]
    public void LootStacksTo99ThenOverflowsIntoANewSlot()
    {
        var inv = new Inventory();
        Assert.AreEqual(99, Tuning.MaxStack);
        Assert.IsTrue(inv.TryAdd(ItemId.SlimeJelly, 60));
        Assert.IsTrue(inv.TryAdd(ItemId.SlimeJelly, 39));
        Assert.AreEqual(99, inv[0]?.Count);
        Assert.AreEqual(Tuning.InventorySlots - 1, inv.FreeSlots);
        Assert.IsTrue(inv.TryAdd(ItemId.SlimeJelly));
        Assert.AreEqual(99, inv[0]?.Count);
        Assert.AreEqual(1, inv[1]?.Count);
        Assert.AreEqual(ItemId.SlimeJelly, inv[1]?.Item);
        Assert.AreEqual(100, inv.Count(ItemId.SlimeJelly));
        Assert.IsTrue(inv.TryAdd(ItemId.WolfPelt, 250));
        Assert.AreEqual(250, inv.Count(ItemId.WolfPelt));
        Assert.AreEqual(Tuning.InventorySlots - 5, inv.FreeSlots); // 99+1 jelly, 99+99+52 pelts
    }

    [Test]
    public void WeaponsAndArmorDoNotStack()
    {
        var inv = new Inventory();
        Assert.IsTrue(inv.TryAdd(ItemId.SteelSword, 2));
        Assert.IsTrue(inv.TryAdd(ItemId.ChainArmor));
        Assert.AreEqual(1, inv[0]?.Count);
        Assert.AreEqual(1, inv[1]?.Count);
        Assert.AreEqual(ItemId.ChainArmor, inv[2]?.Item);
        Assert.AreEqual(2, inv.Count(ItemId.SteelSword));
        Assert.AreEqual(Tuning.InventorySlots - 3, inv.FreeSlots);
    }

    [Test]
    public void FullInventoryRejectsEverythingAndChangesNothing()
    {
        var inv = FullOfSwords();
        Assert.AreEqual(0, inv.FreeSlots);
        string before = Snapshot(inv);
        Assert.IsFalse(inv.TryAdd(ItemId.SteelSword));
        Assert.IsFalse(inv.TryAdd(ItemId.SlimeJelly));
        Assert.AreEqual(before, Snapshot(inv));
    }

    [Test]
    public void AnAddThatDoesNotAllFitAddsNothing()
    {
        var inv = FullOfSwords(Tuning.InventorySlots - 2);
        Assert.IsTrue(inv.TryAdd(ItemId.WolfPelt, 98)); // one slot left, one room in the pelt stack: 100 more fit
        string before = Snapshot(inv);
        Assert.IsFalse(inv.TryAdd(ItemId.WolfPelt, 101));
        Assert.IsFalse(inv.TryAdd(ItemId.SteelSword, 2));
        Assert.AreEqual(before, Snapshot(inv));
        Assert.IsTrue(inv.TryAdd(ItemId.WolfPelt, 100));
        Assert.AreEqual(198, inv.Count(ItemId.WolfPelt));
        Assert.AreEqual(0, inv.FreeSlots);
        Assert.IsFalse(inv.TryAdd(ItemId.WolfPelt));
    }

    [Test]
    public void RemoveTakesAcrossStacksAndRejectsMoreThanHeld()
    {
        var inv = new Inventory();
        inv.TryAdd(ItemId.WolfPelt, 150);
        string before = Snapshot(inv);
        Assert.IsFalse(inv.Remove(ItemId.WolfPelt, 151));
        Assert.IsFalse(inv.Remove(ItemId.SlimeJelly));
        Assert.AreEqual(before, Snapshot(inv));
        Assert.IsTrue(inv.Remove(ItemId.WolfPelt, 120));
        Assert.AreEqual(30, inv.Count(ItemId.WolfPelt));
        Assert.AreEqual(Tuning.InventorySlots - 1, inv.FreeSlots);
        Assert.IsTrue(inv.Remove(ItemId.WolfPelt, 30));
        Assert.AreEqual(0, inv.Count(ItemId.WolfPelt));
        Assert.AreEqual(Tuning.InventorySlots, inv.FreeSlots);
    }

    [Test]
    public void RemoveFreesTheSlotForTheNextAdd()
    {
        var inv = FullOfSwords();
        Assert.IsTrue(inv.Remove(ItemId.SteelSword));
        Assert.AreEqual(1, inv.FreeSlots);
        Assert.IsTrue(inv.TryAdd(ItemId.SlimeJelly, 99));
        Assert.AreEqual(19, inv.Count(ItemId.SteelSword));
    }

    [Test]
    public void EquipSwapsTheSlotWithWhatIsWorn()
    {
        var inv = new Inventory();
        inv.TryAdd(ItemId.SteelSword);
        inv.TryAdd(ItemId.LeatherArmor);
        Assert.IsTrue(inv.Equip(0));
        Assert.AreEqual(ItemId.SteelSword, inv.Weapon);
        Assert.AreEqual(ItemId.IronSword, inv[0]?.Item);
        Assert.IsTrue(inv.Equip(1));
        Assert.AreEqual(ItemId.LeatherArmor, inv.Armor);
        Assert.AreEqual(ItemId.ClothArmor, inv[1]?.Item);
        Assert.AreEqual(Tuning.InventorySlots - 2, inv.FreeSlots);
        Assert.AreEqual(0, inv.Count(ItemId.SteelSword), "worn items are not counted as held");
    }

    [Test]
    public void LootAndEmptySlotsCannotBeEquipped()
    {
        var inv = new Inventory();
        inv.TryAdd(ItemId.SlimeJelly, 5);
        string before = Snapshot(inv);
        Assert.IsFalse(inv.Equip(0));
        Assert.IsFalse(inv.Equip(1));
        Assert.AreEqual(before, Snapshot(inv));
    }

    [Test]
    public void UnequipMovesToAFreeSlotAndEquipFillsAnEmptyHand()
    {
        var inv = new Inventory();
        Assert.IsTrue(inv.Unequip(ItemKind.Weapon));
        Assert.IsNull(inv.Weapon);
        Assert.AreEqual(ItemId.IronSword, inv[0]?.Item);
        Assert.IsFalse(inv.Unequip(ItemKind.Weapon), "nothing worn");
        Assert.IsFalse(inv.Unequip(ItemKind.Loot));
        Assert.IsTrue(inv.Equip(0));
        Assert.AreEqual(ItemId.IronSword, inv.Weapon);
        Assert.IsNull(inv[0], "an empty hand leaves the slot empty");
        Assert.AreEqual(Tuning.InventorySlots, inv.FreeSlots);
    }

    [Test]
    public void UnequipIsRefusedWhenTheInventoryIsFull()
    {
        var inv = FullOfSwords();
        string before = Snapshot(inv);
        Assert.IsFalse(inv.Unequip(ItemKind.Weapon));
        Assert.IsFalse(inv.Unequip(ItemKind.Armor));
        Assert.AreEqual(before, Snapshot(inv));
        Assert.IsTrue(inv.Equip(5), "a swap needs no free slot");
        Assert.AreEqual(ItemId.IronSword, inv[5]?.Item);
    }

    [Test]
    public void ItemCountStaysConsistentThroughRandomOperations()
    {
        var dice = new Random(4242);
        var items = (ItemId[])Enum.GetValues(typeof(ItemId));
        var inv = new Inventory();
        int expected = Total(inv);
        for (int step = 0; step < 5000; step++)
        {
            var item = items[dice.Next(items.Length)];
            int count = Items.Get(item).Kind == ItemKind.Loot ? dice.Next(1, 120) : dice.Next(1, 3);
            string before = Snapshot(inv);
            bool changed;
            switch (dice.Next(4))
            {
                case 0: changed = inv.TryAdd(item, count); if (changed) expected += count; break;
                case 1: changed = inv.Remove(item, count); if (changed) expected -= count; break;
                case 2: changed = inv.Equip(dice.Next(Tuning.InventorySlots)); break;
                default: changed = inv.Unequip(dice.Next(2) == 0 ? ItemKind.Weapon : ItemKind.Armor); break;
            }
            Assert.AreEqual(expected, Total(inv), $"step {step}");
            if (!changed) Assert.AreEqual(before, Snapshot(inv), $"step {step}: a refused operation changed something");
            for (int i = 0; i < Tuning.InventorySlots; i++)
                if (inv[i] is ItemStack s)
                    Assert.That(s.Count, Is.InRange(1, Items.Get(s.Item).Kind == ItemKind.Loot ? Tuning.MaxStack : 1), $"step {step} slot {i}");
            Assert.That(inv.Weapon == null || Items.Get(inv.Weapon.Value).Kind == ItemKind.Weapon);
            Assert.That(inv.Armor == null || Items.Get(inv.Armor.Value).Kind == ItemKind.Armor);
        }
    }

    [Test]
    public void RingsPreserveTheirRollsAndFillBothSlots()
    {
        var inv = new Inventory();
        var first = new ItemInstance(ItemId.GuardSignet, ItemRarity.Rare, attack: 3, criticalChance: 7, sockets: 1);
        var second = new ItemInstance(ItemId.GuardSignet, ItemRarity.Epic, maxHp: 4, criticalChance: 9, sockets: 2);
        var third = new ItemInstance(ItemId.GuardBand, ItemRarity.Uncommon, criticalChance: 3);
        Assert.IsTrue(inv.TryAdd(first));
        Assert.IsTrue(inv.TryAdd(second));
        Assert.IsTrue(inv.TryAdd(third));
        Assert.AreEqual(1, inv[0]?.Count, "same name does not stack equipment");
        Assert.IsFalse(inv.Equip(0, EquipmentSlot.Head), "a ring cannot replace a helmet");
        Assert.IsTrue(inv.Equip(0));
        Assert.IsTrue(inv.Equip(1));
        Assert.AreEqual(first, inv.Equipped(EquipmentSlot.Ring1));
        Assert.AreEqual(second, inv.Equipped(EquipmentSlot.Ring2));
        Assert.IsTrue(inv.Equip(2, EquipmentSlot.Ring2));
        Assert.AreEqual(third, inv.Equipped(EquipmentSlot.Ring2));
        Assert.AreEqual(second, inv[2]?.Instance, "the displaced roll comes back whole");
        Assert.IsTrue(inv.Unequip(EquipmentSlot.Ring1));
        Assert.AreEqual(first, inv[0]?.Instance);
    }

    [Test]
    public void DroppedEquipmentRollsItsPrimaryAndAddsDistinctBonusesAtHigherRarity()
    {
        var low = EquipmentRoll.Roll(ItemId.GuardSignet, ItemRarity.Common, new FixedDice(0));
        var high = EquipmentRoll.Roll(ItemId.GuardSignet, ItemRarity.Common, new FixedDice(0.999));
        Assert.Less(low.CriticalChance, high.CriticalChance);
        Assert.AreEqual(0, low.Sockets);
        var epic = EquipmentRoll.Roll(ItemId.GuardSignet, ItemRarity.Epic, new FixedDice(0.999));
        Assert.Greater(epic.CriticalChance, high.CriticalChance);
        Assert.AreEqual(3, epic.Sockets);
        Assert.AreEqual(4, new[] { epic.Attack, epic.MaxHp, epic.DamageReduction, epic.CriticalChance, epic.AttackSpeed, epic.HealthRegen }.Count(value => value > 0));
    }

    // ---- Progression ----
    [Test]
    public void StartsAtLevel1NeedingAHundredXp()
    {
        var p = new Progression();
        Assert.AreEqual(1, p.Level);
        Assert.AreEqual(0, p.Xp);
        Assert.AreEqual(100, p.XpToNext);
    }

    [Test]
    public void AHundredXpIsLevel2()
    {
        var p = new Progression();
        Assert.AreEqual(0, p.AddXp(99));
        Assert.AreEqual(1, p.Level);
        Assert.AreEqual(1, p.AddXp(1));
        Assert.AreEqual(2, p.Level);
        Assert.AreEqual(0, p.Xp);
        Assert.AreEqual(200, p.XpToNext);
    }

    [Test]
    public void OneBigGainCanJumpSeveralLevels()
    {
        var p = new Progression();
        Assert.AreEqual(1, p.AddXp(250));
        Assert.AreEqual(2, p.Level);
        Assert.AreEqual(150, p.Xp);
        Assert.AreEqual(2, p.AddXp(550)); // 50 to level 3, 300 to level 4, 200 over
        Assert.AreEqual(4, p.Level);
        Assert.AreEqual(200, p.Xp);
    }

    [Test]
    public void XpStopsAtLevel10()
    {
        var p = new Progression();
        Assert.AreEqual(8, p.AddXp(4499)); // 100+200+...+900 = 4500 to level 10
        Assert.AreEqual(9, p.Level);
        Assert.AreEqual(899, p.Xp);
        Assert.AreEqual(1, p.AddXp(5000));
        Assert.AreEqual(Tuning.MaxLevel, p.Level);
        Assert.AreEqual(0, p.Xp);
        Assert.AreEqual(0, p.AddXp(1000));
        Assert.AreEqual(10, p.Level);
        Assert.AreEqual(0, p.Xp);
    }

    static Progression AtLevel(int level)
    {
        var p = new Progression();
        int xp = 0;
        for (int l = 1; l < level; l++) xp += l * Tuning.XpPerLevel;
        p.AddXp(xp);
        Assert.AreEqual(level, p.Level);
        return p;
    }

    [TestCase(1, false, false, false)]
    [TestCase(2, true, false, false)]
    [TestCase(3, true, false, false)]
    [TestCase(4, true, true, false)]
    [TestCase(5, true, true, false)]
    [TestCase(6, true, true, true)]
    [TestCase(10, true, true, true)]
    public void SkillsUnlockAtLevels2And4And6(int level, bool dash, bool spin, bool power)
    {
        var p = AtLevel(level);
        Assert.AreEqual(dash, p.IsUnlocked(Skill.Dash));
        Assert.AreEqual(spin, p.IsUnlocked(Skill.Spin));
        Assert.AreEqual(power, p.IsUnlocked(Skill.Power));
        Assert.AreEqual(2, Progression.UnlockLevel(Skill.Dash));
        Assert.AreEqual(4, Progression.UnlockLevel(Skill.Spin));
        Assert.AreEqual(6, Progression.UnlockLevel(Skill.Power));
    }

    // ---- Stats ----
    [Test]
    public void Level1InStartingGearIs100HpAnd10Attack()
    {
        Assert.AreEqual(100, Stats.MaxHp(new Progression(), new Inventory()));
        Assert.AreEqual(10, Stats.Attack(new Progression(), new Inventory()));
    }

    [TestCase(3, ItemId.ForestSword, ItemId.ChainArmor, 100 + 24 + 45, 10 + 4 + 9)]
    [TestCase(10, ItemId.SteelSword, ItemId.LeatherArmor, 100 + 108 + 20, 10 + 18 + 5)]
    [TestCase(2, ItemId.IronSword, ItemId.ClothArmor, 112, 12)]
    public void LevelAndGearAddUp(int level, ItemId weapon, ItemId armor, int hp, int attack)
    {
        var inv = new Inventory();
        inv.TryAdd(weapon);
        inv.TryAdd(armor);
        inv.Equip(0);
        inv.Equip(1);
        var p = AtLevel(level);
        Assert.AreEqual(hp, Stats.MaxHp(p, inv));
        Assert.AreEqual(attack, Stats.Attack(p, inv));
    }

    [Test]
    public void StatsFollowGearChangesAndEmptyHands()
    {
        var inv = new Inventory();
        var p = new Progression();
        inv.TryAdd(ItemId.SteelSword);
        inv.TryAdd(ItemId.ChainArmor);
        inv.Equip(0);
        Assert.AreEqual(15, Stats.Attack(p, inv));
        inv.Equip(1);
        Assert.AreEqual(145, Stats.MaxHp(p, inv));
        inv.Unequip(ItemKind.Weapon);
        inv.Unequip(ItemKind.Armor);
        Assert.AreEqual(10, Stats.Attack(p, inv));
        Assert.AreEqual(100, Stats.MaxHp(p, inv));
    }

    // ---- Loot ----
    [TestCase(Foe.Slime, 10, 2, 4, ItemId.SlimeJelly, 0.30)]
    [TestCase(Foe.Wolf, 18, 4, 8, ItemId.WolfPelt, 0.35)]
    [TestCase(Foe.AlphaWolf, 60, 15, 25, ItemId.WolfPelt, 0.35)]
    [TestCase(Foe.Boar, 30, 6, 10, ItemId.BoarTusk, 0.30)]
    [TestCase(Foe.Archer, 24, 5, 8, ItemId.ArcherFletching, 0.30)]
    public void FoeDropsXpGoldAndSometimesLoot(Foe foe, int xp, int goldMin, int goldMax, ItemId? item, double chance)
    {
        var low = Loot.Roll(foe, new FixedDice(0));
        Assert.AreEqual(xp, low.Xp);
        Assert.AreEqual(goldMin, low.Gold);
        Assert.AreEqual(item, low.Item);
        var high = Loot.Roll(foe, new FixedDice(0.999));
        Assert.AreEqual(xp, high.Xp);
        Assert.AreEqual(goldMax, high.Gold);
        Assert.IsNull(high.Item);
        if (item != null)
        {
            Assert.AreEqual(item, Loot.Roll(foe, new FixedDice(chance - 0.001)).Item);
            Assert.IsNull(Loot.Roll(foe, new FixedDice(chance)).Item);
        }
    }

    [Test]
    public void RealDiceStayInsideTheGoldRangeAndHitEveryValue()
    {
        var dice = new Random(7);
        var seen = new System.Collections.Generic.HashSet<int>();
        int jellies = 0;
        for (int i = 0; i < 2000; i++)
        {
            var d = Loot.Roll(Foe.Slime, dice);
            Assert.That(d.Gold, Is.InRange(2, 4));
            seen.Add(d.Gold);
            if (d.Item == ItemId.SlimeJelly) jellies++;
        }
        CollectionAssert.AreEquivalent(new[] { 2, 3, 4 }, seen);
        Assert.That(jellies, Is.InRange(500, 700), "about 30%");
    }

    [Test]
    public void BossAlwaysDropsTheForestSword()
    {
        foreach (double roll in new[] { 0, 0.5, 0.999 })
        {
            var d = Loot.Roll(Foe.Boss, new FixedDice(roll));
            Assert.AreEqual(300, d.Xp);
            Assert.AreEqual(150, d.Gold);
            Assert.AreEqual(ItemId.ForestSword, d.Item);
        }
    }

    [Test]
    public void ChestHoldsASteelSwordAndThirtyGold()
    {
        Assert.AreEqual(0, Loot.Chest.Xp);
        Assert.AreEqual(30, Loot.Chest.Gold);
        Assert.AreEqual(ItemId.SteelSword, Loot.Chest.Item);
    }

    [Test]
    public void FoeNamesLineUpWithEnemySpecies()
    {
        foreach (Enemy.Species s in Enum.GetValues(typeof(Enemy.Species)))
            Assert.AreEqual((int)s, (int)Enum.Parse(typeof(Foe), s.ToString()), s.ToString());
    }

    // ---- Session ----
    [Test]
    public void GoldNeverGoesBelowZero()
    {
        Assert.AreEqual(0, Session.Gold);
        Session.AddGold(50);
        Assert.IsFalse(Session.TrySpend(51));
        Assert.AreEqual(50, Session.Gold);
        Assert.IsTrue(Session.TrySpend(50));
        Assert.AreEqual(0, Session.Gold);
        Assert.IsFalse(Session.TrySpend(1));
        Assert.AreEqual(0, Session.Gold);
    }

    [Test]
    public void ResetStartsGoldInventoryAndProgressionOver()
    {
        Session.AddGold(99);
        Session.Inventory.TryAdd(ItemId.SteelSword);
        Session.Inventory.Equip(0);
        Session.Progression.AddXp(1000);
        Session.Reset();
        Assert.AreEqual(0, Session.Gold);
        Assert.AreEqual(Tuning.InventorySlots, Session.Inventory.FreeSlots);
        Assert.AreEqual(ItemId.IronSword, Session.Inventory.Weapon);
        Assert.AreEqual(ItemId.ClothArmor, Session.Inventory.Armor);
        Assert.AreEqual(1, Session.Progression.Level);
        Assert.AreEqual(0, Session.Progression.Xp);
    }
}
