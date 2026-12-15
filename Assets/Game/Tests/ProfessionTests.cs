using System;
using System.IO;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using Random = System.Random;

// v1.6 Task 2: copper items, the recipe table, the profession book and its save fields.
public class ProfessionTests
{
    string _dir;

    [SetUp]
    public void SetUp()
    {
        Session.Reset();
        _dir = Path.Combine(Path.GetTempPath(), "2dmmo-profession-tests-" + Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        Session.Reset();
    }

    // Final review guard: the save keeps one skill field per profession, named like it.
    [Test]
    public void OneSaveFieldPerProfession()
    {
        foreach (var profession in Enum.GetValues(typeof(Profession)))
            Assert.IsNotNull(typeof(SaveData).GetField(profession.ToString()), $"{profession}: extend SaveData/TryReadCrafts/ToSave");
    }

    // Final review fix: every profession's skill survives ToSave -> Write -> Read -> Load, so a missed SkillOf/SetSkill/field fails here, not in a player's save.
    [Test]
    public void EveryProfessionsSkillRoundTripsThroughTheSave()
    {
        int step = 0;
        foreach (Profession profession in Enum.GetValues(typeof(Profession)))
        {
            Session.Reset();
            Session.Scene = Session.Kasaba;
            Assert.AreEqual(LearnResult.Ok, Session.Crafts.Learn(profession));
            int skill = 10 + 7 * step++;
            Session.Crafts.AddSkill(profession, skill - 1);
            var save = Session.ToSave(57);
            Assert.AreEqual(skill, save.SkillOf(profession), $"{profession}: ToSave");
            var slots = new SaveSlots(_dir);
            slots.Write(1, save);
            Session.Reset();
            Assert.AreEqual(SlotState.Ok, slots.Read(1, out var data), profession.ToString());
            Session.Load(data);
            CollectionAssert.AreEqual(new[] { profession }, Session.Crafts.Main, profession.ToString());
            Assert.AreEqual(skill, Session.Crafts.Skill(profession), profession.ToString());
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => new SaveData().SkillOf((Profession)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SaveData().SetSkill((Profession)99, 1));
    }

    [Test]
    public void CopperItemsAppendAfterFrostCrystal()
    {
        Assert.AreEqual((int)ItemId.FrostCrystal + 1, (int)ItemId.CopperIngot);
        Assert.AreEqual((int)ItemId.GroveFang + 1, (int)ItemId.SandHelmet, "v1.6.1 appends its floor sets right after GroveFang");
        Assert.AreEqual("Bakır külçesi", Items.Get(ItemId.CopperIngot).Name);
        Assert.AreEqual(ItemKind.Loot, Items.Get(ItemId.CopperIngot).Kind);
        var katana = Items.Get(ItemId.CopperKatana);
        Assert.AreEqual((4, 40, WeaponStyle.Katana), (katana.Bonus, katana.Sell, katana.Style));
        Assert.AreEqual(EquipmentSlot.OffHand, Items.Get(ItemId.CopperDagger).Slot);
        Assert.AreEqual(EquipmentSlot.Legs, Items.Get(ItemId.CopperLeggings).Slot);
        Assert.AreEqual((9, 90), (Items.Get(ItemId.GroveFang).Bonus, Items.Get(ItemId.GroveFang).Sell));
        for (var id = ItemId.CopperIngot; id <= ItemId.GroveFang; id++)
            Assert.IsNull(Items.Get(id).Buy, id.ToString());
    }

    [TestCase(ItemId.CopperGreatsword, ItemId.GuardGreatsword, ItemStat.Attack)]
    [TestCase(ItemId.CopperKatana, ItemId.GuardKatana, ItemStat.Attack)]
    [TestCase(ItemId.CopperRapier, ItemId.GuardRapier, ItemStat.Attack)]
    [TestCase(ItemId.CopperDagger, ItemId.GuardDagger, ItemStat.Attack)]
    [TestCase(ItemId.CopperChest, ItemId.GuardChest, ItemStat.MaxHp)]
    [TestCase(ItemId.CopperShield, ItemId.GuardShield, ItemStat.DamageReduction)]
    [TestCase(ItemId.CopperGloves, ItemId.GuardGloves, ItemStat.AttackSpeed)]
    [TestCase(ItemId.CopperBoots, ItemId.GuardBoots, ItemStat.DamageReduction)]
    public void CopperRollIsFifteenPercentAboveGuard(ItemId copper, ItemId guard, ItemStat primary)
    {
        Assert.AreEqual(primary, EquipmentRoll.PrimaryOf(copper));
        Assert.AreEqual(primary, EquipmentRoll.PrimaryOf(guard));
        foreach (ItemRarity rarity in Enum.GetValues(typeof(ItemRarity)))
        {
            var plain = EquipmentRoll.Roll(guard, rarity, new Random(7));
            var scaled = EquipmentRoll.Roll(copper, rarity, new Random(7), Tuning.CraftPrimaryScale);
            Assert.AreEqual((int)Math.Ceiling(plain.Get(primary) * 1.15), scaled.Get(primary), $"{copper} {rarity}");
            foreach (ItemStat other in Enum.GetValues(typeof(ItemStat)))
                if (other != primary) Assert.AreEqual(plain.Get(other), scaled.Get(other), $"{copper} {rarity} {other}");
            Assert.AreEqual(plain.Sockets, scaled.Sockets);
        }
    }

    [Test]
    public void ItemStatGetAndWithAddressEveryField()
    {
        var item = new ItemInstance(ItemId.CopperKatana, ItemRarity.Rare, 1, 2, 3, 4, 5, 6, 1);
        int expected = 1;
        foreach (ItemStat stat in Enum.GetValues(typeof(ItemStat)))
            Assert.AreEqual(expected++, item.Get(stat), stat.ToString());
        var changed = item.With(ItemStat.CriticalChance, 40);
        Assert.AreEqual(40, changed.CriticalChance);
        Assert.AreEqual((1, 2, 3, 5, 6, 1), (changed.Attack, changed.MaxHp, changed.DamageReduction, changed.AttackSpeed, changed.HealthRegen, changed.Sockets));
        Assert.AreEqual(4, item.CriticalChance, "With returns a copy");
    }

    [Test]
    public void RecipeTableMatchesPlan()
    {
        Assert.AreEqual(13 + 26 + 21 + 15, Recipes.All.Count);
        var katana = Recipes.Get(RecipeId.CopperKatana);
        Assert.AreEqual((28, ItemId.CopperKatana, (int?)50, (int?)null, false, "Bakır"), (katana.Level, katana.Output, katana.Price, katana.AutoAt, katana.Master, katana.Group));
        Assert.AreEqual("Bakır katana", katana.Name);
        Assert.AreEqual(Profession.Smithing, katana.Profession);
        CollectionAssert.AreEqual(new[] { (ItemId.CopperIngot, 4), (ItemId.WolfPelt, 2) }, katana.Needs);

        var ingot = Recipes.Get(RecipeId.CopperIngot);
        Assert.IsTrue(ingot.IsSmelt);
        Assert.AreEqual(1, ingot.AutoAt);
        CollectionAssert.AreEqual(new[] { (ItemId.CopperOre, 2) }, ingot.Needs);

        var fang = Recipes.Get(RecipeId.GroveFang);
        Assert.IsTrue(fang.Master);
        Assert.AreEqual("Usta", fang.Group);
        Assert.IsNull(fang.Price);
        Assert.IsNull(fang.AutoAt);
        Assert.AreEqual(30, fang.Level);
        CollectionAssert.Contains(fang.Needs, (ItemId.ForestHeart, 1));

        Assert.AreEqual(ItemId.CopperChest, Recipes.Get(RecipeId.CopperChest).Output);
        Assert.AreEqual(55, Recipes.Get(RecipeId.CopperChest).Price);
        Assert.AreEqual(1, Recipes.Get(RecipeId.CopperDagger).AutoAt);
        Assert.AreEqual(15, Recipes.Get(RecipeId.CopperSword).AutoAt);
        Assert.AreEqual(25, Recipes.Get(RecipeId.CopperShield).AutoAt);
        foreach (var recipe in Recipes.All)
        {
            Assert.AreEqual(recipe.Id, Recipes.All[(int)recipe.Id].Id);
            Assert.AreEqual(Items.Get(recipe.Output).Name, recipe.Name);
            Assert.IsTrue(recipe.Price != null || recipe.AutoAt != null || recipe.Master, recipe.Id.ToString());
            Assert.AreEqual(recipe.Id is RecipeId.CopperIngot or RecipeId.IronIngot or RecipeId.FrostIngot or RecipeId.TannedLeather or RecipeId.MirageCloth or RecipeId.CuredFur, recipe.IsSmelt, recipe.Id.ToString());
        }
    }

    // The plan's "Tarifler" table for v1.6.1, in enum order: id, level, group, needs (k = that metal's ingot, A..D the creature materials), price, AutoAt, master.
    static readonly (RecipeId Id, int Level, string Group, (ItemId, int)[] Needs, int? Price, int? AutoAt, bool Master)[] NewRecipes =
    {
        (RecipeId.IronIngot, 35, "Demir", new[] { (ItemId.IronOre, 2) }, null, 35, false),
        (RecipeId.IronDagger, 36, "Demir", new[] { (ItemId.IronIngot, 2), (ItemId.ScorpionShell, 1) }, 60, null, false),
        (RecipeId.IronGloves, 40, "Demir", new[] { (ItemId.IronIngot, 2), (ItemId.MirageSilk, 2) }, 65, null, false),
        (RecipeId.IronBoots, 43, "Demir", new[] { (ItemId.IronIngot, 3), (ItemId.ScorpionShell, 1) }, 70, null, false),
        (RecipeId.IronHelmet, 47, "Demir", new[] { (ItemId.IronIngot, 3), (ItemId.MirageSilk, 2) }, 75, null, false),
        (RecipeId.ForgedIronSword, 50, "Demir", new[] { (ItemId.IronIngot, 4), (ItemId.ScorpionShell, 2) }, null, 50, false),
        (RecipeId.IronLeggings, 53, "Demir", new[] { (ItemId.IronIngot, 4), (ItemId.ScorpionShell, 2) }, 85, null, false),
        (RecipeId.IronRapier, 57, "Demir", new[] { (ItemId.IronIngot, 4), (ItemId.MirageSilk, 2) }, 90, null, false),
        (RecipeId.IronShield, 60, "Demir", new[] { (ItemId.IronIngot, 5), (ItemId.ScorpionShell, 2) }, null, 60, false),
        (RecipeId.IronKatana, 63, "Demir", new[] { (ItemId.IronIngot, 4), (ItemId.MirageSilk, 2) }, 105, null, false),
        (RecipeId.IronChest, 66, "Demir", new[] { (ItemId.IronIngot, 6), (ItemId.ScorpionShell, 3) }, 110, null, false),
        (RecipeId.IronGreatsword, 70, "Demir", new[] { (ItemId.IronIngot, 6), (ItemId.ScorpionShell, 2), (ItemId.MirageSilk, 2) }, 120, null, false),
        (RecipeId.MirageCutter, 65, "Usta", new[] { (ItemId.IronIngot, 5), (ItemId.DesertHeart, 1), (ItemId.MirageSilk, 2) }, null, null, true),
        (RecipeId.FrostIngot, 70, "Ayaz", new[] { (ItemId.FrostIron, 2) }, null, 70, false),
        (RecipeId.FrostDagger, 71, "Ayaz", new[] { (ItemId.FrostIngot, 2), (ItemId.FrostPelt, 1) }, 120, null, false),
        (RecipeId.FrostGloves, 74, "Ayaz", new[] { (ItemId.FrostIngot, 2), (ItemId.RimeShard, 2) }, 130, null, false),
        (RecipeId.FrostBoots, 77, "Ayaz", new[] { (ItemId.FrostIngot, 3), (ItemId.FrostPelt, 1) }, 140, null, false),
        (RecipeId.FrostHelmet, 80, "Ayaz", new[] { (ItemId.FrostIngot, 3), (ItemId.RimeShard, 2) }, 150, null, false),
        (RecipeId.FrostSword, 83, "Ayaz", new[] { (ItemId.FrostIngot, 4), (ItemId.FrostPelt, 2) }, null, 83, false),
        (RecipeId.FrostLeggings, 86, "Ayaz", new[] { (ItemId.FrostIngot, 4), (ItemId.FrostPelt, 2) }, 165, null, false),
        (RecipeId.FrostRapier, 89, "Ayaz", new[] { (ItemId.FrostIngot, 4), (ItemId.RimeShard, 2) }, 175, null, false),
        (RecipeId.FrostShield, 92, "Ayaz", new[] { (ItemId.FrostIngot, 5), (ItemId.FrostPelt, 2) }, null, 92, false),
        (RecipeId.FrostKatana, 95, "Ayaz", new[] { (ItemId.FrostIngot, 4), (ItemId.RimeShard, 2) }, 185, null, false),
        (RecipeId.FrostChest, 98, "Ayaz", new[] { (ItemId.FrostIngot, 6), (ItemId.FrostPelt, 3) }, 195, null, false),
        (RecipeId.FrostGreatsword, 100, "Ayaz", new[] { (ItemId.FrostIngot, 6), (ItemId.FrostPelt, 2), (ItemId.RimeShard, 2) }, 200, null, false),
        (RecipeId.CrownBreaker, 95, "Usta", new[] { (ItemId.FrostIngot, 5), (ItemId.FrostHeart, 1), (ItemId.FrostPelt, 2) }, null, null, true),
    };

    [Test]
    public void EveryNewRecipeMatchesTheTable()
    {
        Assert.AreEqual(26, NewRecipes.Length);
        for (int i = 0; i < NewRecipes.Length; i++)
        {
            var (id, level, group, needs, price, autoAt, master) = NewRecipes[i];
            Assert.AreEqual((int)RecipeId.GroveFang + 1 + i, (int)id, "appended in the plan's order: " + id);
            var recipe = Recipes.Get(id);
            Assert.AreEqual(id.ToString(), recipe.Output.ToString(), "each recipe makes the item of its own name");
            Assert.AreEqual((level, group, price, autoAt, master), (recipe.Level, recipe.Group, recipe.Price, recipe.AutoAt, recipe.Master), id.ToString());
            Assert.AreEqual(Profession.Smithing, recipe.Profession);
            CollectionAssert.AreEqual(needs, recipe.Needs, id.ToString());
            Assert.IsTrue(price != null || autoAt != null || master, id + " is reachable");
        }
        // Bakır, Demir, Ayaz, Usta: the heading order
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, new[] { RecipeId.CopperIngot, RecipeId.IronIngot, RecipeId.FrostIngot, RecipeId.GroveFang }.Select(id => Recipes.Get(id).GroupOrder));
    }

    [Test]
    public void LearnFillsASlotAtSkillOne()
    {
        var book = new ProfessionBook();
        Assert.IsFalse(book.Has(Profession.Smithing));
        Assert.AreEqual(0, book.Skill(Profession.Smithing));
        Assert.AreEqual(LearnResult.Ok, book.Learn(Profession.Smithing));
        Assert.IsTrue(book.Has(Profession.Smithing));
        Assert.AreEqual(1, book.Skill(Profession.Smithing));
        CollectionAssert.AreEqual(new[] { Profession.Smithing }, book.Main);
        Assert.AreEqual(LearnResult.AlreadyKnown, book.Learn(Profession.Smithing));
        book.AddSkill(Profession.Smithing, 500);
        Assert.AreEqual(Tuning.ProfessionSkillMax, book.Skill(Profession.Smithing));
        book.AddSkill(Profession.Smithing, -500);
        Assert.AreEqual(1, book.Skill(Profession.Smithing));
        Assert.AreEqual("Demircilik", Trainer.Name(Profession.Smithing));
        Assert.AreEqual(LearnResult.Ok, Trainer.Learn(Profession.Smithing));
        Assert.IsTrue(Session.Crafts.Has(Profession.Smithing));
        Assert.AreEqual(LearnResult.AlreadyKnown, Trainer.Learn(Profession.Smithing));
    }

    // Smithing is the only profession so far, so a full set of slots is faked with a book that has none.
    [Test]
    public void ThirdProfessionNeedsAFreeSlot()
    {
        var full = new ProfessionBook(slots: 0);
        Assert.AreEqual(LearnResult.SlotsFull, full.Learn(Profession.Smithing));
        Assert.IsFalse(full.Has(Profession.Smithing));
        Assert.AreEqual(0, full.Skill(Profession.Smithing));
        full.AddSkill(Profession.Smithing, 5); // not learned: nothing to train
        Assert.AreEqual(0, full.Skill(Profession.Smithing));
        Assert.AreEqual(2, Tuning.MainProfessionSlots);
    }

    [Test]
    public void AutoRecipesOpenWithSkill()
    {
        var book = new ProfessionBook();
        Assert.IsFalse(book.Knows(RecipeId.CopperIngot), "no profession, no recipes");
        book.Learn(Profession.Smithing);
        Assert.IsTrue(book.Knows(RecipeId.CopperIngot));
        Assert.IsTrue(book.Knows(RecipeId.CopperDagger));
        book.AddSkill(Profession.Smithing, 13);
        Assert.AreEqual(14, book.Skill(Profession.Smithing));
        Assert.IsFalse(book.Knows(RecipeId.CopperSword));
        book.AddSkill(Profession.Smithing, 1);
        Assert.IsTrue(book.Knows(RecipeId.CopperSword));
        Assert.IsFalse(book.Knows(RecipeId.CopperShield));
        book.AddSkill(Profession.Smithing, 100);
        Assert.IsTrue(book.Knows(RecipeId.CopperShield));
        Assert.IsFalse(book.Knows(RecipeId.CopperKatana), "a trainer recipe is bought, not earned");
        Assert.IsFalse(book.Knows(RecipeId.GroveFang), "a master recipe is dropped, not earned");
    }

    [Test]
    public void BuyNeedsGoldSkillAndProfession()
    {
        Assert.AreEqual(LearnResult.NoProfession, Trainer.Buy(RecipeId.CopperKatana));
        Trainer.Learn(Profession.Smithing);
        Assert.AreEqual(LearnResult.SkillTooLow, Trainer.Buy(RecipeId.CopperKatana)); // skill 1 < 28
        Session.Crafts.AddSkill(Profession.Smithing, 27);
        Assert.AreEqual(LearnResult.NotEnoughGold, Trainer.Buy(RecipeId.CopperKatana));
        Session.AddGold(60);
        Assert.AreEqual(LearnResult.Ok, Trainer.Buy(RecipeId.CopperKatana));
        Assert.AreEqual(10, Session.Gold);
        Assert.IsTrue(Session.Crafts.Knows(RecipeId.CopperKatana));
        Assert.AreEqual(LearnResult.AlreadyKnown, Trainer.Buy(RecipeId.CopperKatana));
        Assert.AreEqual(10, Session.Gold, "a refused buy costs nothing");
        Assert.AreEqual(LearnResult.NotForSale, Trainer.Buy(RecipeId.GroveFang));
        Assert.AreEqual(LearnResult.NotForSale, Trainer.Buy(RecipeId.CopperSword));
        Assert.AreEqual(10, Session.Gold);
    }

    [Test]
    public void DropThenRelearnKeepsTaughtRecipes()
    {
        var book = new ProfessionBook();
        book.Learn(Profession.Smithing);
        book.AddSkill(Profession.Smithing, 49);
        book.Teach(RecipeId.CopperKatana);
        book.Teach(RecipeId.GroveFang);
        Assert.IsTrue(book.Knows(RecipeId.CopperSword));

        book.Drop(Profession.Smithing);
        Assert.IsFalse(book.Has(Profession.Smithing));
        Assert.AreEqual(0, book.Skill(Profession.Smithing));
        CollectionAssert.IsEmpty(book.Main);
        Assert.IsFalse(book.Knows(RecipeId.CopperKatana), "no profession, no recipes");
        Assert.IsFalse(book.Knows(RecipeId.CopperSword));
        CollectionAssert.AreEquivalent(new[] { RecipeId.CopperKatana, RecipeId.GroveFang }, book.Taught);

        book.Learn(Profession.Smithing);
        Assert.AreEqual(1, book.Skill(Profession.Smithing));
        Assert.IsTrue(book.Knows(RecipeId.CopperKatana));
        Assert.IsTrue(book.Knows(RecipeId.GroveFang));
        Assert.IsFalse(book.Knows(RecipeId.CopperSword), "the skill is gone, so the earned recipes wait");
        book.AddSkill(Profession.Smithing, 14);
        Assert.IsTrue(book.Knows(RecipeId.CopperSword));
        book.Teach(RecipeId.CopperKatana);
        Assert.AreEqual(2, book.Taught.Count(), "teaching twice is the same recipe");
    }

    [Test]
    public void SaveRoundTripsProfessions()
    {
        Session.Scene = Session.Kasaba;
        Trainer.Learn(Profession.Smithing);
        Session.Crafts.AddSkill(Profession.Smithing, 41);
        Session.Crafts.Teach(RecipeId.CopperKatana);
        Session.Crafts.Teach(RecipeId.GroveFang);
        var slots = new SaveSlots(_dir);
        slots.Write(1, Session.ToSave(57));
        Session.Reset();
        Assert.IsFalse(Session.Crafts.Has(Profession.Smithing));
        Assert.AreEqual(SlotState.Ok, slots.Read(1, out var data));
        Session.Load(data);
        CollectionAssert.AreEqual(new[] { Profession.Smithing }, Session.Crafts.Main);
        Assert.AreEqual(42, Session.Crafts.Skill(Profession.Smithing));
        CollectionAssert.AreEqual(new[] { RecipeId.CopperKatana, RecipeId.GroveFang }, Session.Crafts.Taught);
        Assert.IsTrue(Session.Crafts.Knows(RecipeId.CopperShield));
    }

    [Test]
    public void OldSaveHasNoProfession()
    {
        Session.Scene = Session.Kasaba;
        var save = Session.ToSave(57);
        Assert.IsNull(save.Professions, "no profession: the fields stay out of the file");
        Assert.IsNull(save.Recipes);
        Assert.AreEqual(0, save.Smithing);
        var slots = new SaveSlots(_dir);
        slots.Write(1, save);
        Trainer.Learn(Profession.Smithing);
        Session.Crafts.Teach(RecipeId.CopperKatana);
        Assert.AreEqual(SlotState.Ok, slots.Read(1, out var data));
        Session.Load(data);
        CollectionAssert.IsEmpty(Session.Crafts.Main);
        CollectionAssert.IsEmpty(Session.Crafts.Taught);
        Assert.AreEqual(0, Session.Crafts.Skill(Profession.Smithing));

        Trainer.Learn(Profession.Smithing);
        Session.Reset();
        Assert.IsFalse(Session.Crafts.Has(Profession.Smithing), "Reset starts a fresh book");
    }

    [Test]
    public void BadProfessionFieldsAreRejected()
    {
        Session.Scene = Session.Kasaba;
        Trainer.Learn(Profession.Smithing);
        Session.Crafts.AddSkill(Profession.Smithing, 9);
        Session.Crafts.Teach(RecipeId.CopperKatana);
        var good = Session.ToSave(57);
        var slots = new SaveSlots(_dir);
        slots.Write(1, good);

        void Rejected(string why, Action<SaveData> damage)
        {
            Session.Reset();
            Session.Scene = Session.Kasaba;
            Trainer.Learn(Profession.Smithing);
            Session.Crafts.AddSkill(Profession.Smithing, 9);
            Session.Crafts.Teach(RecipeId.CopperKatana);
            var save = Session.ToSave(57);
            damage(save);
            Assert.Throws<ArgumentException>(() => slots.Write(2, save), why);
        }
        Rejected("unknown profession", s => s.Professions = new[] { "Alchemy" });
        Rejected("a number is not a name", s => s.Professions = new[] { "0" });
        Rejected("empty name", s => s.Professions = new[] { "" });
        Rejected("null name", s => s.Professions = new string[] { null });
        Rejected("three professions", s => s.Professions = new[] { "Smithing", "Smithing", "Smithing" });
        Rejected("the same profession twice", s => s.Professions = new[] { "Smithing", "Smithing" });
        Rejected("skill over the maximum", s => s.Smithing = 101);
        Rejected("negative skill", s => s.Smithing = -1);
        Rejected("skill without a profession", s => s.Professions = null);
        Rejected("skill without a profession (empty list)", s => s.Professions = new string[0]);
        Rejected("a profession with no skill", s => s.Smithing = 0);
        Rejected("unknown recipe", s => s.Recipes = new[] { "Mithril" });
        Rejected("null recipe", s => s.Recipes = new string[] { null });
        Rejected("the same recipe twice", s => s.Recipes = new[] { "CopperKatana", "CopperKatana" });

        // A book after Drop: no profession, no skill, recipes kept. That is a valid file.
        Session.Reset();
        Session.Scene = Session.Kasaba;
        Session.Crafts.Teach(RecipeId.CopperKatana);
        slots.Write(3, Session.ToSave(57));
        Assert.AreEqual(SlotState.Ok, slots.Read(3, out var data));
        Session.Load(data);
        CollectionAssert.AreEqual(new[] { RecipeId.CopperKatana }, Session.Crafts.Taught);
    }

    [Test]
    public void WornAsMapsCopperToGuardLooks()
    {
        Assert.AreEqual(ItemId.SteelSword, Items.WornAs(ItemId.CopperSword));
        Assert.AreEqual(ItemId.ForestSword, Items.WornAs(ItemId.GroveFang));
        Assert.AreEqual(ItemId.GuardGreatsword, Items.WornAs(ItemId.CopperGreatsword));
        Assert.AreEqual(ItemId.GuardKatana, Items.WornAs(ItemId.CopperKatana));
        Assert.AreEqual(ItemId.GuardRapier, Items.WornAs(ItemId.CopperRapier));
        Assert.AreEqual(ItemId.GuardDagger, Items.WornAs(ItemId.CopperDagger));
        Assert.AreEqual(ItemId.GuardShield, Items.WornAs(ItemId.CopperShield));
        Assert.AreEqual(ItemId.GuardChest, Items.WornAs(ItemId.CopperChest));
        Assert.AreEqual(ItemId.GuardHelmet, Items.WornAs(ItemId.CopperHelmet));
        foreach (var same in new[] { ItemId.IronSword, ItemId.GuardKatana, ItemId.CopperIngot, ItemId.CopperGloves, ItemId.CopperBoots, ItemId.CopperLeggings })
            Assert.AreEqual(same, Items.WornAs(same), same.ToString());
    }
}
