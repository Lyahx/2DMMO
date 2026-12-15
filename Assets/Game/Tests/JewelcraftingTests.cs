using System;
using System.IO;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using Random = System.Random;

// v1.7.4: Kuyumculuk — its items and recipes, the jewelry primaries, the save field, the master row and the two-slot limit with three professions.
public class JewelcraftingTests
{
    sealed class Dice : Random
    {
        readonly double _value;
        public Dice(double value) => _value = value;
        public override double NextDouble() => _value;
        public override int Next(int minValue, int maxValue) => minValue + (int)(_value * (maxValue - minValue));
    }

    string _dir;

    [SetUp]
    public void SetUp()
    {
        Session.Reset();
        _dir = Path.Combine(Path.GetTempPath(), "2dmmo-jewel-tests-" + Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        Session.Reset();
    }

    static void Hold(Profession profession, int skill)
    {
        Assert.AreEqual(LearnResult.Ok, Session.Crafts.Learn(profession));
        Session.Crafts.AddSkill(profession, skill - 1);
    }

    static void Stock(params (ItemId Item, int Count)[] items)
    {
        foreach (var (item, count) in items) Assert.IsTrue(Session.Inventory.TryAdd(item, count), item.ToString());
    }

    static (int, int, int, int, int, int, int) Stats(ItemInstance i) =>
        (i.Attack, i.MaxHp, i.DamageReduction, i.CriticalChance, i.AttackSpeed, i.HealthRegen, i.Sockets);

    // ---- The plan's tables ----
    // Items, in enum order: id, name, floor, sell. Pieces copy their guard twin's slot and bonus; sell is the twin's x1 / 1.4 / 1.8 rounded up, a unique's x2.5.
    static readonly (ItemId Id, string Name, int Floor, int Sell)[] Items15 =
    {
        (ItemId.SilverBar, "Gümüş külçe", 1, 26), (ItemId.PolishedSunstone, "Cilalı güneş taşı", 2, 42), (ItemId.CutCrystal, "Kesilmiş buz kristali", 3, 62),
        (ItemId.SilverNecklace, "Gümüş kolye", 1, 16), (ItemId.SilverSignet, "Gümüş mühür yüzüğü", 1, 14), (ItemId.SilverBand, "Gümüş halka", 1, 14),
        (ItemId.GroveSeal, "Koru Mührü", 1, 35),
        (ItemId.SunNecklace, "Güneş kolyesi", 2, 23), (ItemId.SunSignet, "Güneş mühür yüzüğü", 2, 20), (ItemId.SunBand, "Güneş halkası", 2, 20),
        (ItemId.MirageTorc, "Serap Gerdanlığı", 2, 40),
        (ItemId.CrystalNecklace, "Kristal kolye", 3, 29), (ItemId.CrystalSignet, "Kristal mühür yüzüğü", 3, 26), (ItemId.CrystalBand, "Kristal halka", 3, 26),
        (ItemId.FrostLoop, "Ayaz Halkası", 3, 35),
    };

    // The guard piece each kind copies and its primary.
    static readonly (string Suffix, ItemId Guard, ItemStat Primary)[] Kinds =
    {
        ("Necklace", ItemId.GuardNecklace, ItemStat.HealthRegen),
        ("Signet", ItemId.GuardSignet, ItemStat.Attack),
        ("Band", ItemId.GuardBand, ItemStat.CriticalChance),
    };

    static readonly (string Stem, int Floor)[] Sets = { ("Silver", 1), ("Sun", 2), ("Crystal", 3) };
    static readonly (ItemId Unique, string Suffix)[] Uniques = { (ItemId.GroveSeal, "Signet"), (ItemId.MirageTorc, "Necklace"), (ItemId.FrostLoop, "Band") };

    // Recipes, in enum order: id, level, group, needs, price, AutoAt, master.
    static readonly (RecipeId Id, int Level, string Group, (ItemId, int)[] Needs, int? Price, int? AutoAt, bool Master)[] Rows =
    {
        (RecipeId.SilverBar, 1, "Gümüş", new[] { (ItemId.SilverOre, 2) }, null, 1, false),
        (RecipeId.SilverBand, 1, "Gümüş", new[] { (ItemId.SilverBar, 2), (ItemId.ArcherFletching, 1) }, null, 1, false),
        (RecipeId.SilverSignet, 10, "Gümüş", new[] { (ItemId.SilverBar, 2), (ItemId.SlimeJelly, 2) }, 25, null, false),
        (RecipeId.SilverNecklace, 22, "Gümüş", new[] { (ItemId.SilverBar, 3), (ItemId.BoarTusk, 1) }, 45, null, false),
        (RecipeId.GroveSeal, 30, "Usta", new[] { (ItemId.SilverBar, 5), (ItemId.ForestHeart, 1), (ItemId.AlphaMane, 1) }, null, null, true),
        (RecipeId.PolishedSunstone, 35, "Güneş", new[] { (ItemId.Sunstone, 2) }, null, 35, false),
        (RecipeId.SunBand, 35, "Güneş", new[] { (ItemId.PolishedSunstone, 2), (ItemId.MirageSilk, 1) }, null, 35, false),
        (RecipeId.SunSignet, 45, "Güneş", new[] { (ItemId.PolishedSunstone, 2), (ItemId.ScorpionShell, 2) }, 80, null, false),
        (RecipeId.SunNecklace, 58, "Güneş", new[] { (ItemId.PolishedSunstone, 3), (ItemId.MirageSilk, 2) }, 110, null, false),
        (RecipeId.MirageTorc, 65, "Usta", new[] { (ItemId.PolishedSunstone, 5), (ItemId.DesertHeart, 1), (ItemId.ScorpionShell, 2) }, null, null, true),
        (RecipeId.CutCrystal, 70, "Kristal", new[] { (ItemId.FrostCrystal, 2) }, null, 70, false),
        (RecipeId.CrystalBand, 70, "Kristal", new[] { (ItemId.CutCrystal, 2), (ItemId.RimeShard, 1) }, null, 70, false),
        (RecipeId.CrystalSignet, 80, "Kristal", new[] { (ItemId.CutCrystal, 2), (ItemId.RimeShard, 2) }, 150, null, false),
        (RecipeId.CrystalNecklace, 92, "Kristal", new[] { (ItemId.CutCrystal, 3), (ItemId.FrostPelt, 2) }, 190, null, false),
        (RecipeId.FrostLoop, 98, "Usta", new[] { (ItemId.CutCrystal, 5), (ItemId.FrostHeart, 1), (ItemId.RimeShard, 2) }, null, null, true),
    };

    [Test]
    public void EveryJewelcraftingRowMatchesThePlan()
    {
        Assert.AreEqual("Kuyumculuk", Trainer.Name(Profession.Jewelcrafting));
        for (int i = 0; i < Items15.Length; i++)
        {
            var (id, name, floor, sell) = Items15[i];
            Assert.AreEqual((int)ItemId.SnowVest + 1 + i, (int)id, "appended in the plan's order: " + id);
            var def = Items.Get(id);
            Assert.AreEqual((name, floor, sell, (int?)null), (def.Name, def.Floor, def.Sell, def.Buy), id.ToString());
        }
        Assert.AreEqual(ItemId.FrostLoop, Enum.GetValues(typeof(ItemId)).Cast<ItemId>().Last());
        foreach (var id in new[] { ItemId.SilverBar, ItemId.PolishedSunstone, ItemId.CutCrystal })
            Assert.AreEqual((ItemKind.Loot, (EquipmentSlot?)null), (Items.Get(id).Kind, Items.Get(id).Slot), id.ToString());

        foreach (var (stem, floor) in Sets)
            foreach (var (suffix, guard, primary) in Kinds)
            {
                var piece = Items.Get((ItemId)Enum.Parse(typeof(ItemId), stem + suffix));
                var twin = Items.Get(guard);
                Assert.AreEqual((ItemKind.Armor, twin.Slot, twin.Bonus, floor), (piece.Kind, piece.Slot, piece.Bonus, piece.Floor), piece.Id.ToString());
                Assert.AreEqual(primary, EquipmentRoll.PrimaryOf(piece.Id), piece.Id.ToString());
                Assert.AreEqual(guard, Items.WornAs(piece.Id), piece.Id.ToString());
            }
        foreach (var (unique, suffix) in Uniques)
        {
            var kind = Kinds.Single(k => k.Suffix == suffix);
            Assert.AreEqual((ItemKind.Armor, Items.Get(kind.Guard).Slot), (Items.Get(unique).Kind, Items.Get(unique).Slot), unique.ToString());
            Assert.AreEqual(kind.Primary, EquipmentRoll.PrimaryOf(unique), unique.ToString());
            Assert.AreEqual(kind.Guard, Items.WornAs(unique), unique.ToString());
        }
        Assert.AreEqual(ItemStat.CriticalChance, EquipmentRoll.PrimaryOf(ItemId.GuardSignet), "the loot signet is unchanged");

        for (int i = 0; i < Rows.Length; i++)
        {
            var (id, level, group, needs, price, autoAt, master) = Rows[i];
            Assert.AreEqual((int)RecipeId.SnowVest + 1 + i, (int)id, "appended in the plan's order: " + id);
            var recipe = Recipes.Get(id);
            Assert.AreEqual(id.ToString(), recipe.Output.ToString());
            Assert.AreEqual((level, group, price, autoAt, master), (recipe.Level, recipe.Group, recipe.Price, recipe.AutoAt, recipe.Master), id.ToString());
            Assert.AreEqual(Profession.Jewelcrafting, recipe.Profession);
            CollectionAssert.AreEqual(needs, recipe.Needs, id.ToString());
            Assert.AreEqual(Items.Get(recipe.Output).Slot == null, recipe.IsSmelt, id.ToString());
        }
        Assert.AreEqual(39, Recipes.All.Count(r => r.Profession == Profession.Smithing), "smithing is untouched");
        Assert.AreEqual(21, Recipes.All.Count(r => r.Profession == Profession.Tailoring), "tailoring is untouched");
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, new[] { RecipeId.SilverBar, RecipeId.PolishedSunstone, RecipeId.CutCrystal, RecipeId.GroveSeal }.Select(id => Recipes.Get(id).GroupOrder));
    }

    [Test]
    public void CraftedJewelryIsLootScaleTimes115AndUniquesTimes13()
    {
        Hold(Profession.Jewelcrafting, 100);
        Stock((ItemId.PolishedSunstone, 2), (ItemId.ScorpionShell, 2));
        Session.Crafts.Teach(RecipeId.SunSignet);
        var made = Crafting.Craft(RecipeId.SunSignet, 1, null, new Dice(0.5)).Made.Value;
        Assert.AreEqual(Stats(EquipmentRoll.Roll(ItemId.SunSignet, made.Rarity, new Dice(0.5), Tuning.CraftPrimaryScale)), Stats(made));
        Assert.Greater(made.Attack, 0, "a signet's primary is attack");

        Session.Crafts.Teach(RecipeId.FrostLoop);
        Stock((ItemId.CutCrystal, 5), (ItemId.FrostHeart, 1), (ItemId.RimeShard, 2));
        var loop = Crafting.Craft(RecipeId.FrostLoop, 1, null, new Dice(0.5)).Made.Value;
        Assert.AreEqual(Stats(EquipmentRoll.Roll(ItemId.FrostLoop, loop.Rarity, new Dice(0.5), Tuning.MasterArmorScale)), Stats(loop));
    }

    [Test]
    public void EveryJewelcraftingRecipeCanBeCraftedAndRefiningNeverFails()
    {
        foreach (var recipe in Recipes.All.Where(r => r.Profession == Profession.Jewelcrafting))
        {
            Session.Reset();
            Hold(Profession.Jewelcrafting, 100);
            Session.Crafts.Teach(recipe.Id);
            foreach (var (item, n) in recipe.Needs) Stock((item, n));
            var outcome = Crafting.Craft(recipe.Id, 1, null, new Dice(0.999));
            Assert.AreEqual((CraftResult.Ok, (ItemId?)recipe.Output), (outcome.Result, outcome.Made?.Id), recipe.Id.ToString());
            if (recipe.IsSmelt) Assert.AreEqual(0, Crafting.FailChance(recipe, 1), recipe.Id + " never fails");
        }
    }

    [Test]
    public void MasterRowIsTheThreeUniques()
    {
        foreach (var (elite, unique) in new[] { (Foe.Rootbreaker, RecipeId.GroveSeal), (Foe.Glasshorn, RecipeId.MirageTorc), (Foe.Glaciermaw, RecipeId.FrostLoop) })
        {
            Session.Reset();
            Hold(Profession.Jewelcrafting, 1);
            CollectionAssert.AreEqual(new[] { unique }, Crafting.RollMasterRecipes(elite, new Dice(0)), elite.ToString());
        }
    }

    // With three professions the two-slot limit is reachable: the third waits until one is dropped.
    [Test]
    public void TheThirdProfessionWaitsForAFreeSlot()
    {
        Session.Scene = Session.Kasaba;
        Session.AddGold(1000);
        Assert.AreEqual(LearnResult.Ok, Trainer.Learn(Profession.Smithing));
        Assert.AreEqual(LearnResult.Ok, Trainer.Learn(Profession.Tailoring));
        Assert.AreEqual(LearnResult.SlotsFull, Trainer.Learn(Profession.Jewelcrafting));
        Session.Crafts.Drop(Profession.Tailoring);
        Assert.AreEqual(LearnResult.Ok, Trainer.Learn(Profession.Jewelcrafting));
    }

    [Test]
    public void SaveKeepsJewelcraftingAndAnOldSaveOpensWithout()
    {
        Session.Scene = Session.Kasaba;
        Hold(Profession.Smithing, 12);
        var slots = new SaveSlots(_dir);
        slots.Write(1, Session.ToSave(5));
        StringAssert.DoesNotContain("Jewelcrafting", File.ReadAllText(Path.Combine(_dir, "slot1.json")), "an old-style save");
        Session.Reset();
        Assert.AreEqual(SlotState.Ok, slots.Read(1, out var old));
        Session.Load(old);
        Assert.IsFalse(Session.Crafts.Has(Profession.Jewelcrafting));

        Hold(Profession.Jewelcrafting, 44);
        Session.Crafts.Teach(RecipeId.SunSignet);
        slots.Write(2, Session.ToSave(5));
        Session.Reset();
        Assert.AreEqual(SlotState.Ok, slots.Read(2, out var data));
        Session.Load(data);
        CollectionAssert.AreEqual(new[] { Profession.Smithing, Profession.Jewelcrafting }, Session.Crafts.Main);
        Assert.AreEqual((12, 44), (Session.Crafts.Skill(Profession.Smithing), Session.Crafts.Skill(Profession.Jewelcrafting)));
        CollectionAssert.Contains(Session.Crafts.Taught, RecipeId.SunSignet);
    }
}
