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

    // Final review guard: the save keeps one Smithing skill field, read for every profession.
    [Test]
    public void OneSaveFieldPerProfession()
    {
        Assert.AreEqual(1, Enum.GetValues(typeof(Profession)).Length, "one save field per profession: extend SaveData/TryReadCrafts/ToSave");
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
        Assert.AreEqual(13, Recipes.All.Count);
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
            Assert.AreEqual(recipe.Id == RecipeId.CopperIngot, recipe.IsSmelt, recipe.Id.ToString());
        }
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
