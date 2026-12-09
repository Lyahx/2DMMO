using System;
using System.IO;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using Random = System.Random;

// v1.7 Task 2: Terzilik — its items and recipes, per-item primary stats, the unique armor scale, the save field and the master recipe of each profession.
public class TailoringTests
{
    // Always rolls the same number (0 lowest, 0.999 highest) and counts the NextDouble draws.
    sealed class Dice : Random
    {
        readonly double _value;
        public int Draws;
        public Dice(double value) => _value = value;
        public override double NextDouble() { Draws++; return _value; }
        public override int Next(int minValue, int maxValue) => minValue + (int)(_value * (maxValue - minValue));
    }

    string _dir;

    [SetUp]
    public void SetUp()
    {
        Session.Reset();
        _dir = Path.Combine(Path.GetTempPath(), "2dmmo-tailoring-tests-" + Guid.NewGuid().ToString("N"));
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
    // Items, in enum order: id, name, floor, sell. Pieces take their Copper twin's slot and bonus; sell is the twin's x1 / 1.4 / 1.8 rounded up, a unique's the twin's x2.5.
    static readonly (ItemId Id, string Name, int Floor, int Sell)[] Items21 =
    {
        (ItemId.TannedLeather, "Tabaklanmış deri", 1, 15), (ItemId.MirageCloth, "Serap kumaşı", 2, 28), (ItemId.CuredFur, "İşlenmiş kürk", 3, 35),
        (ItemId.HideHelmet, "Deri kafalık", 1, 18), (ItemId.HideChest, "Deri göğüslük", 1, 36), (ItemId.HideGloves, "Deri eldiven", 1, 14),
        (ItemId.HideBoots, "Deri ayakkabı", 1, 16), (ItemId.HideLeggings, "Deri pantolon", 1, 22), (ItemId.GroveGrip, "Koru Pençesi", 1, 35),
        (ItemId.SilkHelmet, "İpek kafalık", 2, 26), (ItemId.SilkChest, "İpek göğüslük", 2, 51), (ItemId.SilkGloves, "İpek eldiven", 2, 20),
        (ItemId.SilkBoots, "İpek ayakkabı", 2, 23), (ItemId.SilkLeggings, "İpek pantolon", 2, 31), (ItemId.MirageStride, "Serap Adımı", 2, 58),
        (ItemId.FurHelmet, "Kürk kafalık", 3, 33), (ItemId.FurChest, "Kürk göğüslük", 3, 65), (ItemId.FurGloves, "Kürk eldiven", 3, 26),
        (ItemId.FurBoots, "Kürk ayakkabı", 3, 29), (ItemId.FurLeggings, "Kürk pantolon", 3, 40), (ItemId.SnowVest, "Kar Yeleği", 3, 163),
    };

    // The Copper piece each slot copies, the slot's leather primary and the guard piece it is drawn as.
    static readonly (string Suffix, ItemId Copper, ItemStat Primary, ItemId Guard)[] Slots =
    {
        ("Helmet", ItemId.CopperHelmet, ItemStat.CriticalChance, ItemId.GuardHelmet),
        ("Chest", ItemId.CopperChest, ItemStat.HealthRegen, ItemId.GuardChest),
        ("Gloves", ItemId.CopperGloves, ItemStat.AttackSpeed, ItemId.GuardGloves),
        ("Boots", ItemId.CopperBoots, ItemStat.AttackSpeed, ItemId.GuardBoots),
        ("Leggings", ItemId.CopperLeggings, ItemStat.CriticalChance, ItemId.GuardLeggings),
    };

    static readonly (string Stem, int Floor)[] Sets = { ("Hide", 1), ("Silk", 2), ("Fur", 3) };
    static readonly (ItemId Unique, string Suffix)[] Uniques = { (ItemId.GroveGrip, "Gloves"), (ItemId.MirageStride, "Boots"), (ItemId.SnowVest, "Chest") };

    // Recipes, in enum order: id, level, group, needs, price, AutoAt, master.
    static readonly (RecipeId Id, int Level, string Group, (ItemId, int)[] Needs, int? Price, int? AutoAt, bool Master)[] Rows =
    {
        (RecipeId.TannedLeather, 1, "Deri", new[] { (ItemId.WolfPelt, 2) }, null, 1, false),
        (RecipeId.HideGloves, 1, "Deri", new[] { (ItemId.TannedLeather, 2), (ItemId.SlimeJelly, 1) }, null, 1, false),
        (RecipeId.HideBoots, 6, "Deri", new[] { (ItemId.TannedLeather, 3), (ItemId.BoarTusk, 1) }, 20, null, false),
        (RecipeId.HideHelmet, 12, "Deri", new[] { (ItemId.TannedLeather, 3), (ItemId.ArcherFletching, 2) }, 30, null, false),
        (RecipeId.HideLeggings, 20, "Deri", new[] { (ItemId.TannedLeather, 4), (ItemId.SlimeJelly, 2) }, null, 20, false),
        (RecipeId.HideChest, 32, "Deri", new[] { (ItemId.TannedLeather, 6), (ItemId.BoarTusk, 3) }, 55, null, false),
        (RecipeId.GroveGrip, 30, "Usta", new[] { (ItemId.TannedLeather, 5), (ItemId.ForestHeart, 1), (ItemId.ArcherFletching, 2) }, null, null, true),
        (RecipeId.MirageCloth, 35, "İpek", new[] { (ItemId.MirageSilk, 2) }, null, 35, false),
        (RecipeId.SilkGloves, 36, "İpek", new[] { (ItemId.MirageCloth, 2), (ItemId.ScorpionShell, 1) }, 60, null, false),
        (RecipeId.SilkBoots, 43, "İpek", new[] { (ItemId.MirageCloth, 3), (ItemId.ScorpionShell, 1) }, 70, null, false),
        (RecipeId.SilkHelmet, 50, "İpek", new[] { (ItemId.MirageCloth, 3), (ItemId.ScorpionShell, 2) }, null, 50, false),
        (RecipeId.SilkLeggings, 57, "İpek", new[] { (ItemId.MirageCloth, 4), (ItemId.ScorpionShell, 2) }, 90, null, false),
        (RecipeId.SilkChest, 66, "İpek", new[] { (ItemId.MirageCloth, 6), (ItemId.ScorpionShell, 3) }, 110, null, false),
        (RecipeId.MirageStride, 65, "Usta", new[] { (ItemId.MirageCloth, 5), (ItemId.DesertHeart, 1), (ItemId.ScorpionShell, 2) }, null, null, true),
        (RecipeId.CuredFur, 70, "Kürk", new[] { (ItemId.FrostPelt, 2) }, null, 70, false),
        (RecipeId.FurGloves, 71, "Kürk", new[] { (ItemId.CuredFur, 2), (ItemId.RimeShard, 1) }, 120, null, false),
        (RecipeId.FurBoots, 77, "Kürk", new[] { (ItemId.CuredFur, 3), (ItemId.RimeShard, 1) }, 140, null, false),
        (RecipeId.FurHelmet, 83, "Kürk", new[] { (ItemId.CuredFur, 3), (ItemId.RimeShard, 2) }, null, 83, false),
        (RecipeId.FurLeggings, 89, "Kürk", new[] { (ItemId.CuredFur, 4), (ItemId.RimeShard, 2) }, 175, null, false),
        (RecipeId.FurChest, 98, "Kürk", new[] { (ItemId.CuredFur, 6), (ItemId.RimeShard, 3) }, 195, null, false),
        (RecipeId.SnowVest, 95, "Usta", new[] { (ItemId.CuredFur, 5), (ItemId.FrostHeart, 1), (ItemId.RimeShard, 2) }, null, null, true),
    };

    [Test]
    public void EveryTailoringRowMatchesThePlan()
    {
        Assert.AreEqual(21, Items21.Length);
        Assert.AreEqual(21, Rows.Length);
        Assert.AreEqual("Terzilik", Trainer.Name(Profession.Tailoring));
        for (int i = 0; i < Items21.Length; i++)
        {
            var (id, name, floor, sell) = Items21[i];
            Assert.AreEqual((int)ItemId.CrownBreaker + 1 + i, (int)id, "appended in the plan's order: " + id);
            var def = Items.Get(id);
            Assert.AreEqual((name, floor, sell, (int?)null), (def.Name, def.Floor, def.Sell, def.Buy), id.ToString());
            Assert.AreEqual(id.ToString(), Enum.GetName(typeof(ItemId), id));
        }
        Assert.AreEqual(ItemId.SnowVest, Enum.GetValues(typeof(ItemId)).Cast<ItemId>().Last());
        foreach (var id in new[] { ItemId.TannedLeather, ItemId.MirageCloth, ItemId.CuredFur })
        {
            Assert.AreEqual((ItemKind.Loot, (EquipmentSlot?)null), (Items.Get(id).Kind, Items.Get(id).Slot), id.ToString());
            Assert.IsNull(Items.Get(id).Primary, id.ToString());
        }

        // pieces: the Copper twin's slot and bonus, the twin's sell scaled by the floor; uniques: the slot's twin, sell given
        foreach (var (stem, floor) in Sets)
            foreach (var (suffix, copper, primary, _) in Slots)
            {
                var piece = Items.Get((ItemId)Enum.Parse(typeof(ItemId), stem + suffix));
                var twin = Items.Get(copper);
                Assert.AreEqual((ItemKind.Armor, twin.Slot, twin.Bonus, (ItemStat?)primary, floor), (piece.Kind, piece.Slot, piece.Bonus, piece.Primary, piece.Floor), piece.Id.ToString());
                Assert.AreEqual((twin.Sell * new[] { 10, 14, 18 }[floor - 1] + 9) / 10, piece.Sell, piece.Id + " sells like its twin x floor scale, rounded up");
            }
        foreach (var (unique, suffix) in Uniques)
        {
            var slot = Slots.Single(s => s.Suffix == suffix);
            var def = Items.Get(unique);
            Assert.AreEqual((ItemKind.Armor, Items.Get(slot.Copper).Slot, Items.Get(slot.Copper).Bonus, (ItemStat?)slot.Primary), (def.Kind, def.Slot, def.Bonus, def.Primary), unique.ToString());
        }

        for (int i = 0; i < Rows.Length; i++)
        {
            var (id, level, group, needs, price, autoAt, master) = Rows[i];
            Assert.AreEqual((int)RecipeId.CrownBreaker + 1 + i, (int)id, "appended in the plan's order: " + id);
            var recipe = Recipes.Get(id);
            Assert.AreEqual(id.ToString(), recipe.Output.ToString(), "each recipe makes the item of its own name");
            Assert.AreEqual((level, group, price, autoAt, master), (recipe.Level, recipe.Group, recipe.Price, recipe.AutoAt, recipe.Master), id.ToString());
            Assert.AreEqual(Profession.Tailoring, recipe.Profession);
            CollectionAssert.AreEqual(needs, recipe.Needs, id.ToString());
            Assert.IsTrue(price != null || autoAt != null || master, id + " is reachable");
            Assert.AreEqual(Items.Get(recipe.Output).Slot == null, recipe.IsSmelt, id + ": only the three refinings make a material");
        }
        Assert.AreEqual(3, Recipes.All.Count(r => r.Profession == Profession.Tailoring && r.IsSmelt));
        Assert.AreEqual(39, Recipes.All.Count(r => r.Profession == Profession.Smithing), "smithing is untouched");
        // Deri, İpek, Kürk, Usta: the heading order, shared with the metals
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, new[] { RecipeId.TannedLeather, RecipeId.MirageCloth, RecipeId.CuredFur, RecipeId.GroveGrip }.Select(id => Recipes.Get(id).GroupOrder));
    }

    [Test]
    public void LeatherPrimariesFollowTheTable()
    {
        Assert.AreEqual(ItemStat.CriticalChance, EquipmentRoll.PrimaryOf(ItemId.HideHelmet));
        Assert.AreEqual(ItemStat.HealthRegen, EquipmentRoll.PrimaryOf(ItemId.SilkChest));
        Assert.AreEqual(ItemStat.AttackSpeed, EquipmentRoll.PrimaryOf(ItemId.FurBoots));
        Assert.AreEqual(ItemStat.MaxHp, EquipmentRoll.PrimaryOf(ItemId.CopperHelmet), "copper is unchanged");
        Assert.AreEqual(ItemStat.DamageReduction, EquipmentRoll.PrimaryOf(ItemId.CopperBoots));
        foreach (var (stem, _) in Sets)
            foreach (var (suffix, _, primary, _) in Slots)
                Assert.AreEqual(primary, EquipmentRoll.PrimaryOf((ItemId)Enum.Parse(typeof(ItemId), stem + suffix)), stem + suffix);
        foreach (var (unique, suffix) in Uniques) Assert.AreEqual(Slots.Single(s => s.Suffix == suffix).Primary, EquipmentRoll.PrimaryOf(unique), unique.ToString());
    }

    [Test]
    public void TailoringPiecesAreDrawnAsTheGuardPieceOfTheirSlot()
    {
        foreach (var (stem, _) in Sets)
            foreach (var (suffix, _, _, guard) in Slots)
                Assert.AreEqual(guard, Items.WornAs((ItemId)Enum.Parse(typeof(ItemId), stem + suffix)), stem + suffix);
        Assert.AreEqual(ItemId.GuardGloves, Items.WornAs(ItemId.GroveGrip));
        Assert.AreEqual(ItemId.GuardBoots, Items.WornAs(ItemId.MirageStride));
        Assert.AreEqual(ItemId.GuardChest, Items.WornAs(ItemId.SnowVest));
    }

    // ---- Crafting ----
    [Test]
    public void CraftedLeatherIsLootScaleTimes115()
    {
        Hold(Profession.Tailoring, 100); // gray: no failure die matters
        Stock((ItemId.MirageCloth, 3), (ItemId.ScorpionShell, 2));
        var outcome = Crafting.Craft(RecipeId.SilkHelmet, 1, null, new Dice(0.5));
        Assert.AreEqual(CraftResult.Ok, outcome.Result);
        var made = outcome.Made.Value;
        var expected = EquipmentRoll.Roll(ItemId.SilkHelmet, made.Rarity, new Dice(0.5), Tuning.CraftPrimaryScale);
        Assert.AreEqual(1.15, Tuning.CraftPrimaryScale);
        Assert.AreEqual(Stats(expected), Stats(made));
        Assert.Greater(made.CriticalChance, 0, "a helmet's primary is critical chance");
    }

    [Test]
    public void EveryTailoringPieceCanBeCrafted()
    {
        foreach (var recipe in Recipes.All.Where(r => r.Profession == Profession.Tailoring && !r.IsSmelt))
        {
            Session.Reset();
            Hold(Profession.Tailoring, 100);
            Session.Crafts.Teach(recipe.Id);
            foreach (var (item, n) in recipe.Needs) Stock((item, n));
            var outcome = Crafting.Craft(recipe.Id, 1, null, new Dice(0.999)); // a roll that never fails
            Assert.AreEqual((CraftResult.Ok, (ItemId?)recipe.Output, 1), (outcome.Result, outcome.Made?.Id, outcome.Count), recipe.Id.ToString());
            foreach (var (item, _) in recipe.Needs) Assert.AreEqual(0, Session.Inventory.Count(item), recipe.Id + " spent " + item);
        }
    }

    [Test]
    public void MasterArmorUsesItsOwnScale()
    {
        Assert.AreEqual(1.3, Tuning.MasterArmorScale);
        Hold(Profession.Tailoring, 100);
        Hold(Profession.Smithing, 100);
        Session.Crafts.Teach(RecipeId.GroveGrip);
        Session.Crafts.Teach(RecipeId.GroveFang);
        Stock((ItemId.TannedLeather, 5), (ItemId.ForestHeart, 2), (ItemId.ArcherFletching, 2), (ItemId.CopperIngot, 5), (ItemId.WolfPelt, 2));

        var grip = Crafting.Craft(RecipeId.GroveGrip, 1, null, new Dice(0.5)).Made.Value;
        Assert.AreEqual(ItemRarity.Rare, grip.Rarity, "its own heart makes it Rare");
        Assert.AreEqual(Stats(EquipmentRoll.Roll(ItemId.GroveGrip, ItemRarity.Rare, new Dice(0.5), Tuning.MasterArmorScale)), Stats(grip));
        Assert.AreNotEqual(EquipmentRoll.Roll(ItemId.GroveGrip, ItemRarity.Rare, new Dice(0.5), Tuning.CraftPrimaryScale).AttackSpeed, grip.AttackSpeed, "not x1.15");

        var fang = Crafting.Craft(RecipeId.GroveFang, 1, null, new Dice(0.5)).Made.Value;
        Assert.AreEqual(Stats(EquipmentRoll.Roll(ItemId.GroveFang, ItemRarity.Rare, new Dice(0.5), Tuning.CraftPrimaryScale)), Stats(fang), "a unique weapon keeps x1.15");
    }

    [Test]
    public void RefiningNeverFailsAndMakesCount()
    {
        Hold(Profession.Tailoring, 1); // orange: a piece could fail here, a refining never
        Assert.AreEqual(0, Crafting.FailChance(Recipes.Get(RecipeId.TannedLeather), 1));
        Stock((ItemId.WolfPelt, 6));
        Assert.AreEqual(3, Crafting.MaxSmelt(RecipeId.TannedLeather));
        var outcome = Crafting.Craft(RecipeId.TannedLeather, 3, null, new Dice(0)); // a die of 0 fails every failable craft
        Assert.AreEqual(CraftResult.Ok, outcome.Result);
        Assert.AreEqual((ItemId.TannedLeather, 3), (outcome.Made.Value.Id, outcome.Count));
        Assert.AreEqual(3, Session.Inventory.Count(ItemId.TannedLeather));
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.WolfPelt));
        Assert.AreEqual(CraftResult.BadGuide, Crafting.Check(RecipeId.TannedLeather, 1, ItemId.VultureFeather), "no guide on a refining");
    }

    [Test]
    public void GuideWorksOnLeather()
    {
        Hold(Profession.Tailoring, 100);
        Session.Crafts.Teach(RecipeId.HideHelmet);
        Session.Crafts.Teach(RecipeId.GroveGrip);
        Stock((ItemId.TannedLeather, 3), (ItemId.ArcherFletching, 2), (ItemId.VultureFeather, 1));
        var outcome = Crafting.Craft(RecipeId.HideHelmet, 1, ItemId.VultureFeather, new Dice(0.5));
        Assert.AreEqual(CraftResult.Ok, outcome.Result);
        var made = outcome.Made.Value;
        var plain = EquipmentRoll.Roll(ItemId.HideHelmet, made.Rarity, new Dice(0.5), Tuning.CraftPrimaryScale);
        var (stat, value) = Crafting.Guide(ItemId.VultureFeather).Value;
        Assert.AreEqual(ItemStat.CriticalChance, stat);
        Assert.AreEqual(plain.CriticalChance + value, made.CriticalChance, "the feather adds to the helmet's own primary");
        Assert.AreEqual(0, Session.Inventory.Count(ItemId.VultureFeather), "the guide is spent");

        // a heart is no guide where the recipe already takes one
        Stock((ItemId.TannedLeather, 5), (ItemId.ForestHeart, 2), (ItemId.ArcherFletching, 2));
        Assert.AreEqual(CraftResult.BadGuide, Crafting.Craft(RecipeId.GroveGrip, 1, ItemId.ForestHeart, new Dice(0.5)).Result);
        Assert.AreEqual(2, Session.Inventory.Count(ItemId.ForestHeart), "nothing was spent");
    }

    // Final review fix: the bench previews a leather chest with the stats it is crafted with, not the copper twin's "+8 can".
    [Test]
    public void LeatherChestPreviewHasNoMaxHp()
    {
        foreach (var id in new[] { ItemId.HideChest, ItemId.SilkChest, ItemId.FurChest, ItemId.SnowVest })
            Assert.AreEqual(0, ItemInstance.Standard(id).MaxHp, id.ToString());
        Assert.AreEqual(8, ItemInstance.Standard(ItemId.CopperChest).MaxHp);
    }

    // ---- Master recipes ----
    // Final review fix: every profession has a master-table row for each floor (a missing row would never drop anything).
    [Test]
    public void EveryProfessionHasAMasterRecipeOnEveryFloor()
    {
        foreach (Profession profession in Enum.GetValues(typeof(Profession)))
            foreach (var elite in new[] { Foe.Rootbreaker, Foe.Glasshorn, Foe.Glaciermaw })
            {
                Session.Reset();
                Hold(profession, 1);
                var dropped = Crafting.RollMasterRecipes(elite, new Dice(0));
                Assert.AreEqual(1, dropped.Count, $"{profession} {elite}");
                Assert.IsTrue(Recipes.Get(dropped[0]).Master);
                Assert.AreEqual(profession, Recipes.Get(dropped[0]).Profession);
            }
    }

    [Test]
    public void MasterRecipesOnlyForHeldProfessions()
    {
        var none = new Dice(0);
        CollectionAssert.IsEmpty(Crafting.RollMasterRecipes(Foe.Rootbreaker, none));
        Assert.AreEqual(0, none.Draws, "no profession, no die");

        Hold(Profession.Tailoring, 1);
        var tailor = new Dice(0);
        CollectionAssert.AreEqual(new[] { RecipeId.GroveGrip }, Crafting.RollMasterRecipes(Foe.Rootbreaker, tailor));
        Assert.AreEqual(1, tailor.Draws);

        Hold(Profession.Smithing, 1);
        var both = new Dice(0);
        CollectionAssert.AreEqual(new[] { RecipeId.GroveFang, RecipeId.GroveGrip }, Crafting.RollMasterRecipes(Foe.Rootbreaker, both), "Profession order");
        Assert.AreEqual(2, both.Draws);
        var miss = new Dice(0.09);
        CollectionAssert.IsEmpty(Crafting.RollMasterRecipes(Foe.Rootbreaker, miss));
        Assert.AreEqual(2, miss.Draws, "each profession draws its own die");

        var notElite = new Dice(0);
        CollectionAssert.IsEmpty(Crafting.RollMasterRecipes(Foe.AlphaWolf, notElite));
        Assert.AreEqual(0, notElite.Draws, "not an elite: no die");

        Session.Crafts.Teach(RecipeId.GroveFang);
        var one = new Dice(0);
        CollectionAssert.AreEqual(new[] { RecipeId.GroveGrip }, Crafting.RollMasterRecipes(Foe.Rootbreaker, one));
        Assert.AreEqual(1, one.Draws, "a known recipe draws no die");

        Session.Crafts.Teach(RecipeId.GroveGrip);
        var known = new Dice(0);
        CollectionAssert.IsEmpty(Crafting.RollMasterRecipes(Foe.Rootbreaker, known));
        Assert.AreEqual(0, known.Draws);
    }

    [Test]
    public void EachFloorsEliteTeachesItsOwnFloorsRecipes()
    {
        Hold(Profession.Smithing, 1);
        Hold(Profession.Tailoring, 1);
        CollectionAssert.AreEqual(new[] { RecipeId.GroveFang, RecipeId.GroveGrip }, Crafting.RollMasterRecipes(Foe.SporeMother, new Dice(0)));
        CollectionAssert.AreEqual(new[] { RecipeId.MirageCutter, RecipeId.MirageStride }, Crafting.RollMasterRecipes(Foe.Glasshorn, new Dice(0)));
        CollectionAssert.AreEqual(new[] { RecipeId.CrownBreaker, RecipeId.SnowVest }, Crafting.RollMasterRecipes(Foe.Glaciermaw, new Dice(0)));
        CollectionAssert.IsEmpty(Crafting.RollMasterRecipes(Foe.Scorpion, new Dice(0)), "a floor-2 creature is not an elite");
    }

    // ---- Save ----
    [Test]
    public void SaveKeepsTailoring()
    {
        Session.Scene = Session.Kasaba;
        Hold(Profession.Smithing, 37);
        Hold(Profession.Tailoring, 55);
        Session.Crafts.Teach(RecipeId.HideBoots);
        Session.Crafts.Teach(RecipeId.GroveGrip);
        Stock((ItemId.TannedLeather, 5));
        Assert.IsTrue(Session.Inventory.TryAdd(EquipmentRoll.Roll(ItemId.HideHelmet, ItemRarity.Rare, new Dice(0.5), Tuning.CraftPrimaryScale)));
        var slots = new SaveSlots(_dir);
        slots.Write(1, Session.ToSave(57));
        Session.Reset();
        Assert.AreEqual(SlotState.Ok, slots.Read(1, out var data));
        Session.Load(data);
        CollectionAssert.AreEqual(new[] { Profession.Smithing, Profession.Tailoring }, Session.Crafts.Main);
        Assert.AreEqual((37, 55), (Session.Crafts.Skill(Profession.Smithing), Session.Crafts.Skill(Profession.Tailoring)));
        CollectionAssert.AreEquivalent(new[] { RecipeId.HideBoots, RecipeId.GroveGrip }, Session.Crafts.Taught);
        Assert.AreEqual(5, Session.Inventory.Count(ItemId.TannedLeather));
        Assert.AreEqual(1, Session.Inventory.Count(ItemId.HideHelmet));
        Assert.AreEqual(SaveData.CurrentVersion, data.Version);
        Assert.AreEqual(4, SaveData.CurrentVersion, "the version stays");
    }

    [Test]
    public void OldSaveWithoutTheFieldOpensWithSmithingOnly()
    {
        Session.Scene = Session.Kasaba;
        Hold(Profession.Smithing, 37);
        var slots = new SaveSlots(_dir);
        slots.Write(1, Session.ToSave(57));
        StringAssert.DoesNotContain("Tailoring", File.ReadAllText(Path.Combine(_dir, "slot1.json")), "an unset field stays out of the file: this is an old-style save");
        Session.Reset();
        Assert.AreEqual(SlotState.Ok, slots.Read(1, out var data));
        Session.Load(data);
        CollectionAssert.AreEqual(new[] { Profession.Smithing }, Session.Crafts.Main);
        Assert.AreEqual(37, Session.Crafts.Skill(Profession.Smithing));
        Assert.IsFalse(Session.Crafts.Has(Profession.Tailoring));
        Assert.AreEqual(0, Session.Crafts.Skill(Profession.Tailoring));
    }

    [Test]
    public void BadTailoringFieldsAreRejected()
    {
        var slots = new SaveSlots(_dir);
        void Rejected(string why, Action<SaveData> damage)
        {
            Session.Reset();
            Session.Scene = Session.Kasaba;
            Hold(Profession.Tailoring, 9);
            var save = Session.ToSave(57);
            damage(save);
            Assert.Throws<ArgumentException>(() => slots.Write(2, save), why);
        }
        Rejected("Terzilik held with no skill", s => s.Tailoring = 0);
        Rejected("Terzilik skill over the maximum", s => s.Tailoring = 101);
        Rejected("negative skill", s => s.Tailoring = -1);
        Rejected("a skill without the profession", s => s.Professions = null);
        Rejected("Smithing's skill without the profession", s => s.Smithing = 5);
        Rejected("two professions, one skill", s => s.Professions = new[] { "Tailoring", "Smithing" });

        Session.Reset();
        Session.Scene = Session.Kasaba;
        Hold(Profession.Tailoring, 9);
        slots.Write(1, Session.ToSave(57)); // the undamaged save is fine
    }

    [Test]
    public void DroppedTailoringKeepsBoughtRecipes()
    {
        Session.Scene = Session.Kasaba;
        Assert.AreEqual(LearnResult.Ok, Trainer.Learn(Profession.Tailoring));
        Session.Crafts.AddSkill(Profession.Tailoring, 5);
        Session.AddGold(20);
        Assert.AreEqual(LearnResult.Ok, Trainer.Buy(RecipeId.HideBoots));
        Assert.IsTrue(Session.Crafts.Knows(RecipeId.HideBoots));

        Session.Crafts.Drop(Profession.Tailoring);
        Assert.IsFalse(Session.Crafts.Knows(RecipeId.HideBoots), "no profession, no crafting");
        var slots = new SaveSlots(_dir);
        var save = Session.ToSave(57);
        Assert.AreEqual((0, 0), (save.Tailoring, save.Smithing));
        slots.Write(1, save);
        Session.Reset();
        Assert.AreEqual(SlotState.Ok, slots.Read(1, out var data));
        Session.Load(data);
        CollectionAssert.AreEqual(new[] { RecipeId.HideBoots }, Session.Crafts.Taught, "the bought recipe stays");
        Assert.IsFalse(Session.Crafts.Has(Profession.Tailoring));
        Assert.AreEqual(CraftResult.UnknownRecipe, Crafting.Check(RecipeId.HideBoots, 1, null), "the bench says learn it first");

        Assert.AreEqual(LearnResult.Ok, Trainer.Learn(Profession.Tailoring));
        Assert.AreEqual(1, Session.Crafts.Skill(Profession.Tailoring), "learning again starts at 1");
        Assert.IsTrue(Session.Crafts.Knows(RecipeId.HideBoots), "the recipe is back");
    }
}
