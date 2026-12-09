using System;
using System.IO;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using Random = System.Random;

// v1.6 Task 3: the crafting rules — colours, failure, rarity, guiding materials, crafting and the master-recipe roll.
public class CraftingTests
{
    // Always rolls the same number: 0 is the lowest roll, 0.999 the highest.
    sealed class FixedDice : Random
    {
        readonly double _value;
        public FixedDice(double value) => _value = value;
        public override double NextDouble() => _value;
        public override int Next(int minValue, int maxValue) => minValue + (int)(_value * (maxValue - minValue));
    }

    // NextDouble answers the listed numbers in turn (the last one repeats); Next always gives the lowest value.
    sealed class SeqDice : Random
    {
        readonly double[] _values;
        int _i;
        public SeqDice(params double[] values) => _values = values;
        public override double NextDouble() => _values[Math.Min(_i++, _values.Length - 1)];
        public override int Next(int minValue, int maxValue) => minValue;
    }

    string _dir;

    [SetUp]
    public void SetUp()
    {
        Session.Reset();
        _dir = Path.Combine(Path.GetTempPath(), "2dmmo-crafting-tests-" + Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        Session.Reset();
    }

    static void Smith(int skill)
    {
        Session.Crafts.Learn(Profession.Smithing);
        Session.Crafts.AddSkill(Profession.Smithing, skill - 1);
    }

    static void Stock(params (ItemId Item, int Count)[] items)
    {
        foreach (var (item, count) in items) Assert.IsTrue(Session.Inventory.TryAdd(item, count), item.ToString());
    }

    static void KatanaKit(params ItemId[] extra)
    {
        Session.Crafts.Teach(RecipeId.CopperKatana);
        Stock((ItemId.CopperIngot, 4), (ItemId.WolfPelt, 2));
        foreach (var item in extra) Stock((item, 1));
    }

    static string Bag() =>
        string.Join(",", Enumerable.Range(0, Tuning.InventorySlots).Select(i => Session.Inventory[i] is ItemStack s ? $"{s.Item}x{s.Count}" : "-"))
        + "|" + Session.Crafts.Skill(Profession.Smithing);

    static (int, int, int, int, int, int, int) Stats(ItemInstance i) =>
        (i.Attack, i.MaxHp, i.DamageReduction, i.CriticalChance, i.AttackSpeed, i.HealthRegen, i.Sockets);

    // ---- Colours, failure, rarity ----
    [TestCase(19, CraftColor.Orange)]
    [TestCase(20, CraftColor.Yellow)]
    [TestCase(29, CraftColor.Yellow)]
    [TestCase(30, CraftColor.Green)]
    [TestCase(39, CraftColor.Green)]
    [TestCase(40, CraftColor.Gray)]
    public void ColorBands(int skill, CraftColor expected) => Assert.AreEqual(expected, Crafting.Color(10, skill));

    [Test]
    public void FailByColor()
    {
        var katana = Recipes.Get(RecipeId.CopperKatana); // L28
        Assert.AreEqual(0.30, Crafting.FailChance(katana, 28));
        Assert.AreEqual(0.12, Crafting.FailChance(katana, 38));
        Assert.AreEqual(0.04, Crafting.FailChance(katana, 48));
        Assert.AreEqual(0, Crafting.FailChance(katana, 58));
        Assert.AreEqual(0, Crafting.FailChance(Recipes.Get(RecipeId.CopperIngot), 1), "an ingot never fails, even in orange");
    }

    [Test]
    public void RarityBySkill()
    {
        Assert.AreEqual(ItemRarity.Common, Crafting.RollRarity(1, new FixedDice(.59)));
        Assert.AreEqual(ItemRarity.Uncommon, Crafting.RollRarity(1, new FixedDice(.61)));
        Assert.AreEqual(ItemRarity.Common, Crafting.RollRarity(100, new FixedDice(.19)));
        Assert.AreEqual(ItemRarity.Uncommon, Crafting.RollRarity(100, new FixedDice(.21)));
        Assert.AreEqual(ItemRarity.Epic, Crafting.RollRarity(100, new FixedDice(.91)));
        Assert.AreEqual(ItemRarity.Rare, Crafting.RollRarity(100, new FixedDice(.89)));
    }

    [Test]
    public void RarityNames()
    {
        Assert.AreEqual("Sıradan", Crafting.RarityName(ItemRarity.Common));
        Assert.AreEqual("Seçkin", Crafting.RarityName(ItemRarity.Uncommon));
        Assert.AreEqual("Nadir", Crafting.RarityName(ItemRarity.Rare));
        Assert.AreEqual("Destansı", Crafting.RarityName(ItemRarity.Epic));
    }

    // ---- Guiding materials ----
    [TestCase(ItemId.AlphaMane, ItemStat.Attack, 2)]
    [TestCase(ItemId.RootCore, ItemStat.MaxHp, 7)]
    [TestCase(ItemId.GroveObsidian, ItemStat.DamageReduction, 1)]
    [TestCase(ItemId.VultureFeather, ItemStat.CriticalChance, 3)]
    [TestCase(ItemId.ThornSilk, ItemStat.AttackSpeed, 4)]
    [TestCase(ItemId.SporeSac, ItemStat.HealthRegen, 1)]
    [TestCase(ItemId.GlassHorn, ItemStat.Attack, 3)]
    [TestCase(ItemId.UrnDust, ItemStat.MaxHp, 9)]
    [TestCase(ItemId.SealStone, ItemStat.DamageReduction, 2)]
    [TestCase(ItemId.AshScale, ItemStat.CriticalChance, 4)]
    [TestCase(ItemId.SandPearl, ItemStat.HealthRegen, 2)]
    [TestCase(ItemId.GlacierFang, ItemStat.Attack, 4)]
    [TestCase(ItemId.PolarCore, ItemStat.MaxHp, 11)]
    [TestCase(ItemId.RimeWeb, ItemStat.DamageReduction, 2)]
    [TestCase(ItemId.ReaperShard, ItemStat.CriticalChance, 5)]
    [TestCase(ItemId.WraithEssence, ItemStat.AttackSpeed, 6)]
    public void GuideTable(ItemId id, ItemStat stat, int value)
    {
        Assert.AreEqual((stat, value), Crafting.Guide(id));
        Assert.IsTrue(Crafting.IsGuide(id));
        Assert.IsFalse(Crafting.IsHeart(id));
    }

    [Test]
    public void HeartsGuideWithoutAStat()
    {
        foreach (var heart in new[] { ItemId.ForestHeart, ItemId.DesertHeart, ItemId.FrostHeart })
        {
            Assert.IsTrue(Crafting.IsHeart(heart));
            Assert.IsTrue(Crafting.IsGuide(heart));
            Assert.IsNull(Crafting.Guide(heart));
        }
        Assert.IsFalse(Crafting.IsGuide(ItemId.SlimeJelly));
        Assert.IsNull(Crafting.Guide(ItemId.CopperIngot));
    }

    // ---- Check ----
    // Final review: Koru Dişi already needs a heart, so a heart guide would only burn a second one.
    [Test]
    public void AHeartIsNoGuideForAHeartRecipe()
    {
        Smith(30);
        Session.Crafts.Teach(RecipeId.GroveFang);
        Stock((ItemId.CopperIngot, 5), (ItemId.ForestHeart, 2), (ItemId.WolfPelt, 2), (ItemId.RootCore, 1));
        Assert.AreEqual(CraftResult.BadGuide, Crafting.Check(RecipeId.GroveFang, 1, ItemId.ForestHeart));
        Assert.AreEqual(CraftResult.Ok, Crafting.Check(RecipeId.GroveFang, 1, null));
        Assert.AreEqual(CraftResult.Ok, Crafting.Check(RecipeId.GroveFang, 1, ItemId.RootCore), "a stat guide still helps");
    }

    [Test]
    public void CheckRefusesWithoutChange()
    {
        Assert.AreEqual(CraftResult.UnknownRecipe, Crafting.Check(RecipeId.CopperIngot, 1, null), "no profession");
        Smith(10);
        Assert.AreEqual(CraftResult.UnknownRecipe, Crafting.Check((RecipeId)99, 1, null), "no such recipe");
        Assert.AreEqual(CraftResult.UnknownRecipe, Crafting.Check(RecipeId.CopperKatana, 1, null), "not taught");

        Session.Crafts.Teach(RecipeId.CopperKatana);
        Assert.AreEqual(CraftResult.SkillTooLow, Crafting.Check(RecipeId.CopperKatana, 1, null));

        Session.Crafts.AddSkill(Profession.Smithing, 18); // skill 28
        Assert.AreEqual(CraftResult.MissingMaterials, Crafting.Check(RecipeId.CopperKatana, 1, null));

        Stock((ItemId.CopperIngot, 4), (ItemId.WolfPelt, 2));
        Assert.AreEqual(CraftResult.BadGuide, Crafting.Check(RecipeId.CopperKatana, 1, ItemId.SlimeJelly), "not a guide");
        Assert.AreEqual(CraftResult.MissingMaterials, Crafting.Check(RecipeId.CopperKatana, 1, ItemId.RootCore), "a guide not in the bag");
        Assert.AreEqual(CraftResult.Ok, Crafting.Check(RecipeId.CopperKatana, 1, null));

        Stock((ItemId.CopperOre, 2));
        Assert.AreEqual(CraftResult.BadGuide, Crafting.Check(RecipeId.CopperIngot, 1, ItemId.RootCore), "an ingot takes no guide");

        for (int i = Session.Inventory.FreeSlots; i > 0; i--) Stock((ItemId.SteelSword, 1));
        Assert.AreEqual(CraftResult.InventoryFull, Crafting.Check(RecipeId.CopperKatana, 1, null));

        string before = Bag();
        foreach (var guide in new ItemId?[] { null, ItemId.RootCore, ItemId.SlimeJelly })
            Crafting.Check(RecipeId.CopperKatana, 1, guide);
        Assert.AreEqual(before, Bag(), "Check changes nothing");
    }

    [Test]
    public void RefusedCraftChangesNothingAndDrawsNoDice()
    {
        Smith(46);
        KatanaKit();
        for (int i = Session.Inventory.FreeSlots; i > 0; i--) Stock((ItemId.SteelSword, 1));
        string before = Bag();
        var outcome = Crafting.Craft(RecipeId.CopperKatana, 1, null, new SeqDice()); // SeqDice() has nothing to give: a draw would throw
        Assert.AreEqual(CraftResult.InventoryFull, outcome.Result);
        Assert.IsNull(outcome.Made);
        Assert.AreEqual((0, 0), (outcome.Count, outcome.Gain));
        Assert.AreEqual(before, Bag());
    }

    // ---- Smelting ----
    [Test]
    public void SmeltTurnsTwoOreIntoOneIngot()
    {
        Smith(1);
        Stock((ItemId.CopperOre, 6));
        var outcome = Crafting.Craft(RecipeId.CopperIngot, 3, null, new FixedDice(0)); // a dice that would fail anything
        Assert.AreEqual(CraftResult.Ok, outcome.Result);
        Assert.AreEqual(3, Session.Inventory.Count(ItemId.CopperIngot));
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.CopperOre));
        Assert.AreEqual(ItemId.CopperIngot, outcome.Made?.Id);
        Assert.AreEqual((3, 3), (outcome.Count, outcome.Gain), "each ingot teaches");
        Assert.AreEqual(4, Session.Crafts.Skill(Profession.Smithing));
    }

    [Test]
    public void SmeltBatchChangesColourPartWay()
    {
        Smith(29); // ingot L1: green until 30, gray from 31
        Stock((ItemId.CopperOre, 8));
        var outcome = Crafting.Craft(RecipeId.CopperIngot, 4, null, new FixedDice(0)); // a roll of 0 always gains on green; only gray stops it
        Assert.AreEqual((CraftResult.Ok, 4, 2), (outcome.Result, outcome.Count, outcome.Gain), "the first two gain, the gray ones do not");
        Assert.AreEqual(31, Session.Crafts.Skill(Profession.Smithing));
        Assert.AreEqual(4, Session.Inventory.Count(ItemId.CopperIngot));
    }

    [Test]
    public void MaxSmeltIsBoundByOreAndRoom()
    {
        Smith(1);
        Assert.AreEqual(0, Crafting.MaxSmelt(RecipeId.CopperIngot));
        Stock((ItemId.CopperOre, 9));
        Assert.AreEqual(4, Crafting.MaxSmelt(RecipeId.CopperIngot), "an odd ore is left over");

        Session.Reset();
        Smith(1);
        Stock((ItemId.CopperOre, 300), (ItemId.CopperIngot, 90)); // 4 ore stacks + 1 ingot stack with room for 9 more
        for (int i = Session.Inventory.FreeSlots; i > 0; i--) Stock((ItemId.SteelSword, 1));
        Assert.AreEqual(9, Crafting.MaxSmelt(RecipeId.CopperIngot));
        Assert.AreEqual(CraftResult.InventoryFull, Crafting.Check(RecipeId.CopperIngot, 10, null));
        Assert.AreEqual(CraftResult.Ok, Crafting.Check(RecipeId.CopperIngot, 9, null));
    }

    // Review focus 3: each ingot counts its own ore and its own room, never the copper ore.
    [Test]
    public void MaxSmeltCountsTheRecipesOwnOre()
    {
        Smith(70);
        Stock((ItemId.CopperOre, 10), (ItemId.IronOre, 4));
        Assert.AreEqual(5, Crafting.MaxSmelt(RecipeId.CopperIngot));
        Assert.AreEqual(2, Crafting.MaxSmelt(RecipeId.IronIngot));
        Assert.AreEqual(0, Crafting.MaxSmelt(RecipeId.FrostIngot), "no Ayaz demiri");

        Session.Reset();
        Smith(35);
        Stock((ItemId.CopperOre, 10), (ItemId.IronOre, 4), (ItemId.CopperIngot, 1)); // a copper stack with room, no stack for iron
        for (int i = Session.Inventory.FreeSlots; i > 0; i--) Stock((ItemId.SteelSword, 1));
        Assert.AreEqual(0, Crafting.MaxSmelt(RecipeId.IronIngot), "no room for an iron ingot");
        Assert.AreEqual(5, Crafting.MaxSmelt(RecipeId.CopperIngot), "the copper ingot still has room");
        Assert.AreEqual(CraftResult.InventoryFull, Crafting.Check(RecipeId.IronIngot, 1, null));
    }

    [Test]
    public void IronAndFrostIngotsSmelt()
    {
        Smith(34);
        Assert.IsFalse(Session.Crafts.Knows(RecipeId.IronIngot));
        Session.Reset();
        Smith(35);
        Assert.IsTrue(Session.Crafts.Knows(RecipeId.IronIngot));
        Assert.IsFalse(Session.Crafts.Knows(RecipeId.FrostIngot));
        Assert.AreEqual(0, Crafting.FailChance(Recipes.Get(RecipeId.IronIngot), 35), "smelting never fails, even on orange");
        Stock((ItemId.IronOre, 4));
        var outcome = Crafting.Craft(RecipeId.IronIngot, 2, null, new FixedDice(0)); // a roll of 0 would fail any craft that can fail
        Assert.AreEqual((CraftResult.Ok, (ItemId?)ItemId.IronIngot, 2, 2), (outcome.Result, outcome.Made?.Id, outcome.Count, outcome.Gain));
        Assert.AreEqual((2, 0), (Session.Inventory.Count(ItemId.IronIngot), Session.Inventory.Count(ItemId.IronOre)));

        Session.Reset();
        Smith(69);
        Assert.IsFalse(Session.Crafts.Knows(RecipeId.FrostIngot));
        Session.Reset();
        Smith(70);
        Assert.IsTrue(Session.Crafts.Knows(RecipeId.FrostIngot));
        Stock((ItemId.FrostIron, 4));
        outcome = Crafting.Craft(RecipeId.FrostIngot, 2, null, new FixedDice(0));
        Assert.AreEqual((CraftResult.Ok, (ItemId?)ItemId.FrostIngot, 2), (outcome.Result, outcome.Made?.Id, outcome.Count));
        Assert.AreEqual((2, 0), (Session.Inventory.Count(ItemId.FrostIngot), Session.Inventory.Count(ItemId.FrostIron)));
    }

    [Test]
    public void EachNewPieceCanBeCrafted()
    {
        foreach (var recipe in Recipes.All.Where(r => r.Id >= RecipeId.IronIngot && r.Profession == Profession.Smithing && !r.IsSmelt))
        {
            Session.Reset();
            Smith(100);
            Session.Crafts.Teach(recipe.Id);
            foreach (var (item, n) in recipe.Needs) Stock((item, n));
            var outcome = Crafting.Craft(recipe.Id, 1, null, new FixedDice(.999)); // a roll that never fails
            Assert.AreEqual((CraftResult.Ok, (ItemId?)recipe.Output, 1), (outcome.Result, outcome.Made?.Id, outcome.Count), recipe.Id.ToString());
            Assert.AreEqual(1, Session.Inventory.Count(recipe.Output), recipe.Id.ToString());
            foreach (var (item, _) in recipe.Needs) Assert.AreEqual(0, Session.Inventory.Count(item), recipe.Id + " spent " + item);
        }
    }

    // Serap Kesen and Taç Kıran already take a heart, so a heart guide is refused and nothing is burned.
    [Test]
    public void HeartIsNotABurnedGuideForMasterRecipes()
    {
        Smith(100);
        Session.Crafts.Teach(RecipeId.MirageCutter);
        Session.Crafts.Teach(RecipeId.CrownBreaker);
        Stock((ItemId.IronIngot, 5), (ItemId.MirageSilk, 2), (ItemId.DesertHeart, 2));
        Assert.AreEqual(CraftResult.BadGuide, Crafting.Check(RecipeId.MirageCutter, 1, ItemId.DesertHeart));
        Assert.AreEqual(CraftResult.BadGuide, Crafting.Check(RecipeId.CrownBreaker, 1, ItemId.FrostHeart));
        Assert.AreEqual(CraftResult.BadGuide, Crafting.Craft(RecipeId.MirageCutter, 1, ItemId.DesertHeart, new FixedDice(0)).Result);
        Assert.AreEqual(2, Session.Inventory.Count(ItemId.DesertHeart), "nothing was spent");

        var outcome = Crafting.Craft(RecipeId.MirageCutter, 1, null, new FixedDice(0));
        Assert.AreEqual((CraftResult.Ok, (ItemId?)ItemId.MirageCutter), (outcome.Result, outcome.Made?.Id));
        Assert.AreEqual(1, Session.Inventory.Count(ItemId.DesertHeart), "only the recipe's heart is gone");
    }

    // ---- Crafting ----
    [Test]
    public void FailureTakesEverythingAndStillTeaches()
    {
        Smith(28);
        KatanaKit(ItemId.RootCore);
        var outcome = Crafting.Craft(RecipeId.CopperKatana, 1, ItemId.RootCore, new FixedDice(0));
        Assert.AreEqual(CraftResult.Failed, outcome.Result);
        Assert.IsNull(outcome.Made);
        Assert.AreEqual((0, 1), (outcome.Count, outcome.Gain));
        Assert.AreEqual(Tuning.InventorySlots, Session.Inventory.FreeSlots, "inputs and the guide are gone, no item came");
        Assert.AreEqual(29, Session.Crafts.Skill(Profession.Smithing));
    }

    [Test]
    public void CraftMakesTheItemAndTeaches()
    {
        Smith(28);
        KatanaKit();
        var dice = new FixedDice(.5);
        var outcome = Crafting.Craft(RecipeId.CopperKatana, 1, null, dice);
        Assert.AreEqual(CraftColor.Orange, Crafting.Color(28, 28));
        Assert.AreEqual(CraftResult.Ok, outcome.Result);
        var made = outcome.Made.Value;
        Assert.AreEqual(ItemId.CopperKatana, made.Id);
        Assert.AreEqual(Crafting.RollRarity(28, dice), made.Rarity);
        var plain = EquipmentRoll.Roll(ItemId.GuardKatana, made.Rarity, dice);
        Assert.GreaterOrEqual(made.Attack, (int)Math.Ceiling(plain.Attack * 1.15));
        Assert.AreEqual((1, 1), (outcome.Count, outcome.Gain));
        Assert.AreEqual(1, Session.Inventory.Count(ItemId.CopperKatana));
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.CopperIngot) + Session.Inventory.Count(ItemId.WolfPelt));
        Assert.AreEqual(29, Session.Crafts.Skill(Profession.Smithing));
    }

    [TestCase(.49, 1)]
    [TestCase(.51, 0)]
    public void GreenGainsHalfTheTime(double roll, int gain)
    {
        Smith(48); // L28 + 20: green
        KatanaKit();
        var outcome = Crafting.Craft(RecipeId.CopperKatana, 1, null, new FixedDice(roll));
        Assert.AreEqual(CraftResult.Ok, outcome.Result);
        Assert.AreEqual(gain, outcome.Gain);
        Assert.AreEqual(48 + gain, Session.Crafts.Skill(Profession.Smithing));
    }

    [Test]
    public void GrayGainsNothing()
    {
        Smith(58);
        KatanaKit();
        var outcome = Crafting.Craft(RecipeId.CopperKatana, 1, null, new FixedDice(0));
        Assert.AreEqual((CraftResult.Ok, 0), (outcome.Result, outcome.Gain));
        Assert.AreEqual(58, Session.Crafts.Skill(Profession.Smithing));
    }

    [Test]
    public void DiceAreDrawnInTheOrderFailRarityRollGain()
    {
        Smith(48); // green: fail 0.04, gain 0.5
        KatanaKit();
        // fail .99: no failure; rarity .95: Epic at skill 48; gain .49: +1. Any other order reads a different number.
        var outcome = Crafting.Craft(RecipeId.CopperKatana, 1, null, new SeqDice(.99, .95, .49));
        Assert.AreEqual(ItemRarity.Epic, outcome.Made?.Rarity);
        Assert.AreEqual(1, outcome.Gain);
    }

    // Skill 58 is gray for the katana (L28): no failure, no skill gain, so the same seed always makes an item.
    static ItemInstance MakeKatana(ItemId? guide, int seed)
    {
        Session.Reset();
        Smith(58);
        KatanaKit(guide is ItemId g ? new[] { g } : Array.Empty<ItemId>());
        var outcome = Crafting.Craft(RecipeId.CopperKatana, 1, guide, new Random(seed));
        Assert.AreEqual(CraftResult.Ok, outcome.Result);
        if (guide is ItemId used) Assert.AreEqual(0, Session.Inventory.Count(used), "the guide is used up");
        return outcome.Made.Value;
    }

    [Test]
    public void GuideGuaranteesItsStat()
    {
        for (int seed = 0; seed < 12; seed++)
        {
            var plain = MakeKatana(null, seed);
            var rooted = MakeKatana(ItemId.RootCore, seed); // MaxHp is a side stat on a katana: at least 7
            Assert.AreEqual(Math.Max(plain.MaxHp, 7), rooted.MaxHp, $"seed {seed}");
            Assert.AreEqual((plain.Attack, plain.Sockets, plain.Rarity), (rooted.Attack, rooted.Sockets, rooted.Rarity));

            var horned = MakeKatana(ItemId.GlassHorn, seed); // Attack is the primary: added on top
            Assert.AreEqual(plain.Attack + 3, horned.Attack, $"seed {seed}");
            Assert.AreEqual((plain.MaxHp, plain.CriticalChance, plain.AttackSpeed), (horned.MaxHp, horned.CriticalChance, horned.AttackSpeed));
        }
    }

    [Test]
    public void HeartMakesItAtLeastRare()
    {
        Smith(58);
        KatanaKit(ItemId.ForestHeart);
        var outcome = Crafting.Craft(RecipeId.CopperKatana, 1, ItemId.ForestHeart, new FixedDice(0)); // 0 rolls Common
        Assert.AreEqual(ItemRarity.Rare, outcome.Made?.Rarity);
        Assert.AreEqual(1, outcome.Made.Value.Sockets);
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.ForestHeart));

        Session.Reset();
        Smith(58);
        KatanaKit();
        Assert.AreEqual(ItemRarity.Common, Crafting.Craft(RecipeId.CopperKatana, 1, null, new FixedDice(0)).Made?.Rarity, "control");

        Session.Reset();
        Smith(58);
        KatanaKit(ItemId.ForestHeart);
        Assert.AreEqual(ItemRarity.Epic, Crafting.Craft(RecipeId.CopperKatana, 1, ItemId.ForestHeart, new FixedDice(.99)).Made?.Rarity, "a heart never lowers it");
    }

    // Final review: the only guide that is also an ingredient is a heart on Koru Dişi, which is now refused (BadGuide), so
    // the second heart is never burned; without a guide the recipe's own heart makes it Rare.
    [Test]
    public void HeartGuideOnAHeartRecipeSpendsNothing()
    {
        Smith(60);
        Session.Crafts.Teach(RecipeId.GroveFang);
        Stock((ItemId.CopperIngot, 5), (ItemId.WolfPelt, 2), (ItemId.ForestHeart, 2));
        Assert.AreEqual(CraftResult.BadGuide, Crafting.Craft(RecipeId.GroveFang, 1, ItemId.ForestHeart, new FixedDice(0)).Result);
        Assert.AreEqual(2, Session.Inventory.Count(ItemId.ForestHeart), "nothing was spent");

        var outcome = Crafting.Craft(RecipeId.GroveFang, 1, null, new FixedDice(0));
        Assert.AreEqual(CraftResult.Ok, outcome.Result);
        Assert.AreEqual(ItemRarity.Rare, outcome.Made?.Rarity, "the recipe's own heart already makes it Rare");
        Assert.AreEqual(1, Session.Inventory.Count(ItemId.ForestHeart), "only the recipe's heart is gone");
    }

    // ---- Master recipe ----
    // A smith alone: at most one recipe comes back, so the single-recipe asserts below read as before.
    static RecipeId? Master(Foe foe, Random dice) => Crafting.RollMasterRecipes(foe, dice).Select(r => (RecipeId?)r).FirstOrDefault();

    [Test]
    public void GroveFangFromFloorOneElitesOnce()
    {
        Session.Crafts.Learn(Profession.Smithing);
        Assert.AreEqual(RecipeId.GroveFang, Master(Foe.Rootbreaker, new FixedDice(.07)));
        Assert.IsNull(Master(Foe.Rootbreaker, new FixedDice(.09)));
        foreach (var elite in new[] { Foe.SporeMother, Foe.ThornSpider, Foe.GroveSentinel, Foe.BlackVulture })
            Assert.AreEqual(RecipeId.GroveFang, Master(elite, new FixedDice(0)), elite.ToString());
        Assert.IsNull(Master(Foe.AlphaWolf, new FixedDice(0)), "not an elite");

        Session.Crafts.Teach(RecipeId.GroveFang);
        Assert.IsNull(Master(Foe.Rootbreaker, new FixedDice(0)), "already taught");
    }

    // Review focus 4: an elite only ever teaches its own floor's master recipe, and a known one draws no die.
    [Test]
    public void MasterRecipeFollowsTheElitesFloor()
    {
        Session.Crafts.Learn(Profession.Smithing);
        var floors = new (RecipeId Recipe, Foe[] Elites)[]
        {
            (RecipeId.GroveFang, new[] { Foe.Rootbreaker, Foe.SporeMother, Foe.ThornSpider, Foe.GroveSentinel, Foe.BlackVulture }),
            (RecipeId.MirageCutter, new[] { Foe.Glasshorn, Foe.Sandmaw, Foe.SealKeeper, Foe.Ashwing, Foe.UrnSpirit }),
            (RecipeId.CrownBreaker, new[] { Foe.Glaciermaw, Foe.FrostWraith, Foe.RimeWidow, Foe.PolarGolem, Foe.SnowReaper }),
        };
        foreach (var (recipe, elites) in floors)
            foreach (var elite in elites)
                Assert.AreEqual(recipe, Master(elite, new FixedDice(0)), elite.ToString());
        Assert.AreEqual(RecipeId.MirageCutter, Master(Foe.Glasshorn, new FixedDice(.07)));
        Assert.IsNull(Master(Foe.Glasshorn, new FixedDice(.09)));
        Assert.IsNull(Master(Foe.Scorpion, new FixedDice(0)), "a floor-2 creature is not an elite");
        Assert.IsNull(Master(Foe.Frostfang, new FixedDice(0)), "a floor-3 creature is not an elite");

        Session.Crafts.Teach(RecipeId.GroveFang);
        Assert.AreEqual(RecipeId.MirageCutter, Master(Foe.Glasshorn, new FixedDice(0)), "knowing Koru Dişi changes nothing on floor 2");
        // SeqDice() has nothing to give: any draw would throw
        foreach (var (recipe, elites) in floors)
        {
            Session.Crafts.Teach(recipe);
            foreach (var elite in elites) Assert.IsNull(Master(elite, new SeqDice()), "already taught: " + elite);
        }
        Assert.IsNull(Master(Foe.AlphaWolf, new SeqDice()), "not an elite");
    }

    // ---- Save ----
    [Test]
    public void CraftedCopperItemSurvivesASave()
    {
        Session.Scene = Session.Kasaba;
        Smith(58);
        KatanaKit(ItemId.RootCore);
        var made = Crafting.Craft(RecipeId.CopperKatana, 1, ItemId.RootCore, new FixedDice(.99)).Made.Value; // an Epic with sockets
        Assert.AreEqual(ItemRarity.Epic, made.Rarity);
        var slots = new SaveSlots(_dir);
        slots.Write(1, Session.ToSave(57));
        Session.Reset();
        Assert.AreEqual(SlotState.Ok, slots.Read(1, out var data));
        Session.Load(data);
        var loaded = Enumerable.Range(0, Tuning.InventorySlots).Select(i => Session.Inventory[i])
            .First(s => s?.Item == ItemId.CopperKatana).Value.Instance;
        Assert.AreEqual(Stats(made), Stats(loaded));
        Assert.AreEqual(made.Rarity, loaded.Rarity);
        Assert.Greater(loaded.Attack, 0);
    }
}
