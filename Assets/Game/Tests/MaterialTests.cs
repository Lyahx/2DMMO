using Game.Rules;
using NUnit.Framework;
using Random = System.Random;

// v1.5 Task 1: the material catalog, each species' own drop, and the rare drops of elites and bosses.
public class MaterialTests
{
    // Always rolls the same number: 0 is the lowest roll (the item always drops).
    sealed class FixedDice : Random
    {
        readonly double value;
        public FixedDice(double value) => this.value = value;
        public override double NextDouble() => value;
        public override int Next(int minValue, int maxValue) => minValue + (int)(value * (maxValue - minValue));
    }

    // The catalog, in the order the ids are appended to ItemId (the save and FxSprites.items depend on that order).
    static readonly (ItemId Id, int Sell)[] Materials =
    {
        (ItemId.BoarTusk, 7), (ItemId.ArcherFletching, 6), (ItemId.ScorpionShell, 10), (ItemId.MirageSilk, 11),
        (ItemId.FrostPelt, 14), (ItemId.RimeShard, 15), (ItemId.AlphaMane, 20),
        (ItemId.RootCore, 25), (ItemId.SporeSac, 25), (ItemId.ThornSilk, 25), (ItemId.GroveObsidian, 25), (ItemId.VultureFeather, 25),
        (ItemId.GlassHorn, 35), (ItemId.SandPearl, 35), (ItemId.SealStone, 35), (ItemId.AshScale, 35), (ItemId.UrnDust, 35),
        (ItemId.GlacierFang, 45), (ItemId.WraithEssence, 45), (ItemId.RimeWeb, 45), (ItemId.PolarCore, 45), (ItemId.ReaperShard, 45),
        (ItemId.ForestHeart, 60), (ItemId.DesertHeart, 80), (ItemId.FrostHeart, 100),
        (ItemId.CopperOre, 4), (ItemId.HealingHerb, 4), (ItemId.SilverOre, 12),
        (ItemId.IronOre, 8), (ItemId.DesertSage, 8), (ItemId.Sunstone, 20),
        (ItemId.FrostIron, 12), (ItemId.SnowBloom, 12), (ItemId.FrostCrystal, 30),
    };

    [SetUp]
    public void ResetSession() => Session.Reset();

    [Test]
    public void EveryMaterialIsLootWithItsPrice()
    {
        Assert.AreEqual(34, Materials.Length);
        for (int i = 0; i < Materials.Length; i++)
            Assert.AreEqual((int)ItemId.GuardDagger + 1 + i, (int)Materials[i].Id, "appended after GuardDagger in catalog order");
        foreach (var (id, sell) in Materials)
        {
            Assert.AreEqual(ItemKind.Loot, Items.Get(id).Kind, id.ToString());
            Assert.AreEqual(sell, Items.Get(id).Sell, id.ToString());
            Session.Reset();
            Assert.IsTrue(Session.Inventory.TryAdd(id, Tuning.MaxStack), id.ToString());
            Assert.AreEqual(Tuning.InventorySlots - 1, Session.Inventory.FreeSlots, id + " stacks to 99 in one slot");
        }
    }

    [TestCase(Foe.Slime, ItemId.SlimeJelly)]
    [TestCase(Foe.Wolf, ItemId.WolfPelt)]
    [TestCase(Foe.Boar, ItemId.BoarTusk)]
    [TestCase(Foe.Archer, ItemId.ArcherFletching)]
    [TestCase(Foe.Scorpion, ItemId.ScorpionShell)]
    [TestCase(Foe.MirageWeaver, ItemId.MirageSilk)]
    [TestCase(Foe.Frostfang, ItemId.FrostPelt)]
    [TestCase(Foe.Shardkin, ItemId.RimeShard)]
    public void EachNormalSpeciesDropsItsOwnMaterial(Foe foe, ItemId expected) =>
        Assert.AreEqual(expected, Loot.Roll(foe, new FixedDice(0)).Item);

    [Test]
    public void EliteAndBossRareMaterials()
    {
        var elites = new[]
        {
            (Foe.Rootbreaker, ItemId.RootCore), (Foe.SporeMother, ItemId.SporeSac), (Foe.ThornSpider, ItemId.ThornSilk),
            (Foe.GroveSentinel, ItemId.GroveObsidian), (Foe.BlackVulture, ItemId.VultureFeather),
            (Foe.Glasshorn, ItemId.GlassHorn), (Foe.Sandmaw, ItemId.SandPearl), (Foe.SealKeeper, ItemId.SealStone),
            (Foe.Ashwing, ItemId.AshScale), (Foe.UrnSpirit, ItemId.UrnDust),
            (Foe.Glaciermaw, ItemId.GlacierFang), (Foe.FrostWraith, ItemId.WraithEssence), (Foe.RimeWidow, ItemId.RimeWeb),
            (Foe.PolarGolem, ItemId.PolarCore), (Foe.SnowReaper, ItemId.ReaperShard),
        };
        var low = new FixedDice(0);
        foreach (var (foe, item) in elites)
        {
            Assert.AreEqual(item, Loot.RollRareMaterial(foe, low), foe.ToString());
            Assert.IsNull(Loot.RollRareMaterial(foe, new FixedDice(0.99)), foe + " misses on a high roll");
            Assert.AreEqual(item, Loot.RollRareMaterial(foe, new FixedDice(0.55)), foe + " drops under 0.6");
        }
        Assert.AreEqual(ItemId.AlphaMane, Loot.RollRareMaterial(Foe.AlphaWolf, low));
        Assert.IsNull(Loot.RollRareMaterial(Foe.AlphaWolf, new FixedDice(0.55)), "the alpha wolf drops under 0.5 only");
        Assert.AreEqual(ItemId.ForestHeart, Loot.RollRareMaterial(Foe.Boss, low));
        Assert.AreEqual(ItemId.ForestHeart, Loot.RollRareMaterial(Foe.Boss, new FixedDice(0.99)), "the boss always drops it");
        Assert.IsNull(Loot.RollRareMaterial(Foe.Slime, low));
        Assert.IsNull(Loot.RollRareMaterial(Foe.Shardkin, low), "normal species have no rare material");
    }

    [Test]
    public void BoraBuysMaterials()
    {
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.Sunstone, 2));
        int gold = Session.Gold;
        Assert.AreEqual(ShopResult.Ok, Shop.Sell(0, 2));
        Assert.AreEqual(gold + 40, Session.Gold);
    }

    // v1.5 Task 4: the exported art (Tools/pixelart/materials.py) is named after the enum, so a spelling drift shows here.
    [Test]
    public void EveryMaterialHasItsIcon()
    {
        foreach (var (id, _) in Materials)
            Assert.IsNotNull(EquipmentArt.Icon(ItemInstance.Standard(id), null), id.ToString());
    }
}
