using System;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using Random = System.Random;

// v1.6.1 Task 2: items carry a floor, upper-floor gear is scaled, and Kat2/Kat3 drop their own loot sets.
public class FloorSetTests
{
    // Guard twin -> Kum (floor 2) -> Kırağı (floor 3), in the order they are appended to ItemId.
    static readonly (ItemId Twin, ItemId Sand, string SandName, ItemId Rime, string RimeName)[] LootSets =
    {
        (ItemId.GuardHelmet, ItemId.SandHelmet, "Kum kafalığı", ItemId.RimeHelmet, "Kırağı kafalığı"),
        (ItemId.GuardChest, ItemId.SandChest, "Kum göğüslüğü", ItemId.RimeChest, "Kırağı göğüslüğü"),
        (ItemId.GuardGloves, ItemId.SandGloves, "Kum eldiveni", ItemId.RimeGloves, "Kırağı eldiveni"),
        (ItemId.GuardBoots, ItemId.SandBoots, "Kum ayakkabısı", ItemId.RimeBoots, "Kırağı ayakkabısı"),
        (ItemId.GuardLeggings, ItemId.SandLeggings, "Kum pantolonu", ItemId.RimeLeggings, "Kırağı pantolonu"),
        (ItemId.GuardNecklace, ItemId.SandNecklace, "Kum kolyesi", ItemId.RimeNecklace, "Kırağı kolyesi"),
        (ItemId.GuardSignet, ItemId.SandSignet, "Kum mühür yüzüğü", ItemId.RimeSignet, "Kırağı mühür yüzüğü"),
        (ItemId.GuardBand, ItemId.SandBand, "Kum hilal yüzüğü", ItemId.RimeBand, "Kırağı hilal yüzüğü"),
        (ItemId.GuardShield, ItemId.SandShield, "Kum kalkanı", ItemId.RimeShield, "Kırağı kalkanı"),
        (ItemId.IronSword, ItemId.SandSword, "Kum kılıcı", ItemId.RimeSword, "Kırağı kılıcı"),
        (ItemId.GuardGreatsword, ItemId.SandGreatsword, "Kum büyük kılıcı", ItemId.RimeGreatsword, "Kırağı büyük kılıcı"),
        (ItemId.GuardKatana, ItemId.SandKatana, "Kum katanası", ItemId.RimeKatana, "Kırağı katanası"),
        (ItemId.GuardRapier, ItemId.SandRapier, "Kum raşpiyeri", ItemId.RimeRapier, "Kırağı raşpiyeri"),
        (ItemId.GuardDagger, ItemId.SandDagger, "Kum hançeri", ItemId.RimeDagger, "Kırağı hançeri"),
    };

    // Copper twin -> Demir (floor 2) -> Ayaz (floor 3).
    static readonly (ItemId Copper, ItemId Iron, string IronName, ItemId Frost, string FrostName)[] CraftSets =
    {
        (ItemId.CopperIngot, ItemId.IronIngot, "Demir külçesi", ItemId.FrostIngot, "Ayaz külçesi"),
        (ItemId.CopperSword, ItemId.ForgedIronSword, "Dövme demir kılıç", ItemId.FrostSword, "Ayaz kılıç"),
        (ItemId.CopperGreatsword, ItemId.IronGreatsword, "Demir büyük kılıç", ItemId.FrostGreatsword, "Ayaz büyük kılıç"),
        (ItemId.CopperKatana, ItemId.IronKatana, "Demir katana", ItemId.FrostKatana, "Ayaz katana"),
        (ItemId.CopperRapier, ItemId.IronRapier, "Demir raşpiyer", ItemId.FrostRapier, "Ayaz raşpiyer"),
        (ItemId.CopperDagger, ItemId.IronDagger, "Demir hançer", ItemId.FrostDagger, "Ayaz hançer"),
        (ItemId.CopperShield, ItemId.IronShield, "Demir kalkan", ItemId.FrostShield, "Ayaz kalkan"),
        (ItemId.CopperHelmet, ItemId.IronHelmet, "Demir kafalık", ItemId.FrostHelmet, "Ayaz kafalık"),
        (ItemId.CopperChest, ItemId.IronChest, "Demir göğüslük", ItemId.FrostChest, "Ayaz göğüslük"),
        (ItemId.CopperGloves, ItemId.IronGloves, "Demir eldiven", ItemId.FrostGloves, "Ayaz eldiven"),
        (ItemId.CopperBoots, ItemId.IronBoots, "Demir ayakkabı", ItemId.FrostBoots, "Ayaz ayakkabı"),
        (ItemId.CopperLeggings, ItemId.IronLeggings, "Demir pantolon", ItemId.FrostLeggings, "Ayaz pantolon"),
    };

    static int Up(int sell, int tenths) => (sell * tenths + 9) / 10; // sell x 1.4 / x 1.8, rounded up, in integers

    [Test]
    public void NewItemsAppendInTheDocumentedOrder()
    {
        var expected = LootSets.Select(s => s.Sand).Concat(LootSets.Select(s => s.Rime))
            .Concat(CraftSets.Select(s => s.Iron)).Append(ItemId.MirageCutter)
            .Concat(CraftSets.Select(s => s.Frost)).Append(ItemId.CrownBreaker).ToArray();
        Assert.AreEqual(54, expected.Length);
        for (int i = 0; i < expected.Length; i++)
            Assert.AreEqual((int)ItemId.GroveFang + 1 + i, (int)expected[i], expected[i].ToString());
        Assert.AreEqual(ItemId.CrownBreaker + 1, ItemId.TannedLeather, "v1.7 tailoring follows the floor sets");
        for (var id = ItemId.IronSword; id <= ItemId.GroveFang; id++) Assert.AreEqual(1, Items.Get(id).Floor, id + " is a floor 1 item");
    }

    [Test]
    public void EveryNewItemHasItsTwinsShape()
    {
        void Same(ItemId item, ItemId twin, string name, int floor, int sell)
        {
            var d = Items.Get(item);
            var t = Items.Get(twin);
            Assert.AreEqual(name, d.Name, item.ToString());
            Assert.AreEqual(floor, d.Floor, item + " floor");
            Assert.AreEqual((t.Kind, t.Slot, t.Style, t.Bonus), (d.Kind, d.Slot, d.Style, d.Bonus), item + " shape");
            Assert.AreEqual(sell, d.Sell, item + " sell");
            Assert.IsNull(d.Buy, item + " is not for sale");
            Assert.AreEqual(Items.WornAs(twin), Items.WornAs(item), item + " is worn as its twin is");
        }
        foreach (var (twin, sand, sandName, rime, rimeName) in LootSets)
        {
            bool sword = twin == ItemId.IronSword; // the starter sword has no price: 10 and 14
            Same(sand, twin, sandName, 2, sword ? 10 : Up(Items.Get(twin).Sell, 14));
            Same(rime, twin, rimeName, 3, sword ? 14 : Up(Items.Get(twin).Sell, 18));
        }
        foreach (var (copper, iron, ironName, frost, frostName) in CraftSets)
        {
            bool ingot = copper == ItemId.CopperIngot; // ingots are priced by hand: 20 and 30
            Same(iron, copper, ironName, 2, ingot ? 20 : Up(Items.Get(copper).Sell, 14));
            Same(frost, copper, frostName, 3, ingot ? 30 : Up(Items.Get(copper).Sell, 18));
        }
    }

    [Test]
    public void TheTwoUniqueWeapons()
    {
        var cutter = Items.Get(ItemId.MirageCutter);
        Assert.AreEqual(("Serap Kesen", ItemKind.Weapon, WeaponStyle.Katana, (EquipmentSlot?)EquipmentSlot.MainHand, 2, 8, 130),
            (cutter.Name, cutter.Kind, cutter.Style, cutter.Slot, cutter.Floor, cutter.Bonus, cutter.Sell));
        Assert.IsNull(cutter.Buy);
        var crown = Items.Get(ItemId.CrownBreaker);
        Assert.AreEqual(("Taç Kıran", ItemKind.Weapon, WeaponStyle.Greatsword, (EquipmentSlot?)EquipmentSlot.MainHand, 3, 11, 170),
            (crown.Name, crown.Kind, crown.Style, crown.Slot, crown.Floor, crown.Bonus, crown.Sell));
        Assert.IsNull(crown.Buy);
        Assert.AreEqual(ItemId.GuardKatana, Items.WornAs(ItemId.MirageCutter));
        Assert.AreEqual(ItemId.GuardGreatsword, Items.WornAs(ItemId.CrownBreaker));
    }

    [Test]
    public void FloorGearScaleIsOneOnePointFourPointEight() =>
        CollectionAssert.AreEqual(new[] { 1.0, 1.4, 1.8 }, Tuning.FloorGearScale);

    [Test]
    public void FloorScalesEveryStat()
    {
        foreach (var (twin, sand, _, rime, _) in LootSets)
            foreach (ItemRarity rarity in Enum.GetValues(typeof(ItemRarity)))
                for (int seed = 0; seed < 20; seed++)
                {
                    var guard = EquipmentRoll.Roll(twin, rarity, new Random(seed));
                    var up2 = EquipmentRoll.Roll(sand, rarity, new Random(seed));
                    var up3 = EquipmentRoll.Roll(rime, rarity, new Random(seed));
                    foreach (ItemStat stat in Enum.GetValues(typeof(ItemStat)))
                    {
                        Assert.AreEqual((int)Math.Ceiling(guard.Get(stat) * 1.4), up2.Get(stat), $"{sand} {rarity} {seed} {stat}");
                        Assert.AreEqual((int)Math.Ceiling(guard.Get(stat) * 1.8), up3.Get(stat), $"{rime} {rarity} {seed} {stat}");
                    }
                    Assert.AreEqual(guard.Sockets, up2.Sockets);
                    Assert.AreEqual(guard.Sockets, up3.Sockets);
                }
        // the plain Epic helmet, spelled out
        var g = EquipmentRoll.Roll(ItemId.GuardHelmet, ItemRarity.Epic, new Random(3));
        var s = EquipmentRoll.Roll(ItemId.SandHelmet, ItemRarity.Epic, new Random(3));
        Assert.Greater(g.MaxHp, 0);
        Assert.AreEqual((int)Math.Ceiling(g.MaxHp * 1.4), s.MaxHp);
    }

    [Test]
    public void CraftedIsFifteenPercentAboveItsFloorsLoot()
    {
        foreach (var (copper, iron, _, frost, _) in CraftSets.Skip(1)) // not the ingot: it has no stats
        {
            var primary = EquipmentRoll.PrimaryOf(copper);
            foreach (ItemRarity rarity in Enum.GetValues(typeof(ItemRarity)))
                for (int seed = 0; seed < 10; seed++)
                {
                    var plain = EquipmentRoll.Roll(copper, rarity, new Random(seed)); // floor 1, scale 1: the raw dice
                    var up2 = EquipmentRoll.Roll(iron, rarity, new Random(seed), Tuning.CraftPrimaryScale);
                    var up3 = EquipmentRoll.Roll(frost, rarity, new Random(seed), Tuning.CraftPrimaryScale);
                    foreach (ItemStat stat in Enum.GetValues(typeof(ItemStat)))
                    {
                        double craft = stat == primary ? 1.15 : 1;
                        Assert.AreEqual((int)Math.Ceiling(plain.Get(stat) * craft * 1.4), up2.Get(stat), $"{iron} {rarity} {seed} {stat}");
                        Assert.AreEqual((int)Math.Ceiling(plain.Get(stat) * craft * 1.8), up3.Get(stat), $"{frost} {rarity} {seed} {stat}");
                    }
                }
        }
        var katana = EquipmentRoll.Roll(ItemId.GuardKatana, ItemRarity.Rare, new Random(5)).Attack;
        Assert.AreEqual((int)Math.Ceiling(katana * 1.15 * 1.4), EquipmentRoll.Roll(ItemId.IronKatana, ItemRarity.Rare, new Random(5), 1.15).Attack);
    }

    [Test]
    public void UniqueWeaponsScaleWithTheirFloor()
    {
        // Attack is rolled in [max(1,bonus-2)+2t, max(4,bonus+3)+2t) at tier t, then scaled by the floor and rounded up.
        foreach (var (id, bonus, scale) in new[] { (ItemId.MirageCutter, 8, 1.4), (ItemId.CrownBreaker, 11, 1.8) })
            for (int tier = 0; tier <= 3; tier++)
            {
                int low = (int)Math.Ceiling((bonus - 2 + tier * 2) * scale), high = (int)Math.Ceiling((bonus + 2 + tier * 2) * scale);
                int min = int.MaxValue, max = 0;
                for (int seed = 0; seed < 200; seed++)
                {
                    int attack = EquipmentRoll.Roll(id, (ItemRarity)tier, new Random(seed)).Attack;
                    min = Math.Min(min, attack);
                    max = Math.Max(max, attack);
                }
                Assert.AreEqual((low, high), (min, max), $"{id} tier {tier}");
            }
    }

    [Test]
    public void LootTwinSwapsOnlyGuardPieces()
    {
        foreach (var (twin, sand, _, rime, _) in LootSets)
        {
            Assert.AreEqual(twin, Items.LootTwin(twin, 1));
            Assert.AreEqual(sand, Items.LootTwin(twin, 2));
            Assert.AreEqual(rime, Items.LootTwin(twin, 3));
        }
        foreach (var other in new[]
            { ItemId.SteelSword, ItemId.ForestSword, ItemId.LeatherArmor, ItemId.WolfPelt, ItemId.CopperKatana, ItemId.IronKatana, ItemId.SandKatana, ItemId.GroveFang })
            for (int floor = 1; floor <= 3; floor++)
                Assert.AreEqual(other, Items.LootTwin(other, floor), $"{other} on floor {floor}");
    }

    [TestCase(Foe.Slime, 1)] [TestCase(Foe.Wolf, 1)] [TestCase(Foe.Boar, 1)] [TestCase(Foe.Archer, 1)]
    [TestCase(Foe.AlphaWolf, 1)] [TestCase(Foe.Boss, 1)]
    [TestCase(Foe.Scorpion, 2)] [TestCase(Foe.MirageWeaver, 2)]
    [TestCase(Foe.Frostfang, 3)] [TestCase(Foe.Shardkin, 3)]
    [TestCase(Foe.Rootbreaker, 1)] [TestCase(Foe.BlackVulture, 1)]
    [TestCase(Foe.Glasshorn, 2)] [TestCase(Foe.UrnSpirit, 2)]
    [TestCase(Foe.Glaciermaw, 3)] [TestCase(Foe.SnowReaper, 3)]
    public void FloorOfFoe(Foe foe, int floor) => Assert.AreEqual(floor, Loot.FloorOf(foe));

    [Test]
    public void EveryEliteDropsFromItsOwnFloor()
    {
        foreach (var elite in EliteRoster.All)
            Assert.AreEqual(elite.Floor == Session.Kat1 ? 1 : elite.Floor == Session.Kat2 ? 2 : 3, Loot.FloorOf(elite.Id), elite.Id.ToString());
    }

    [Test]
    public void UpperFloorsDropTheirOwnSet()
    {
        var guard = LootSets.Select(s => s.Twin).ToHashSet();
        var sand = LootSets.Select(s => s.Sand).ToHashSet();
        var rime = LootSets.Select(s => s.Rime).ToHashSet();
        var floor1 = new[] { Foe.Slime, Foe.Wolf, Foe.Boar, Foe.Archer, Foe.AlphaWolf, Foe.Boss }
            .Concat(EliteRoster.All.Where(e => e.Floor == Session.Kat1).Select(e => e.Id));
        var floor2 = new[] { Foe.Scorpion, Foe.MirageWeaver }.Concat(EliteRoster.All.Where(e => e.Floor == Session.Kat2).Select(e => e.Id));
        var floor3 = new[] { Foe.Frostfang, Foe.Shardkin }.Concat(EliteRoster.All.Where(e => e.Floor == Session.Kat3).Select(e => e.Id));

        void Only(System.Collections.Generic.IEnumerable<Foe> foes, System.Collections.Generic.HashSet<ItemId> allowed, string label)
        {
            foreach (var foe in foes)
            {
                int drops = 0;
                for (int seed = 0; seed < 200; seed++)
                    if (Loot.RollEquipment(foe, new Random(seed)) is ItemInstance item)
                    {
                        drops++;
                        Assert.IsTrue(allowed.Contains(item.Id), $"{foe} dropped {item.Id}, not a {label} piece");
                    }
                Assert.Greater(drops, 0, $"{foe} dropped nothing in 200 rolls");
            }
        }
        Only(floor1, guard, "Muhafız");
        Only(floor2, sand, "Kum");
        Only(floor3, rime, "Kırağı");
    }

    // Final review 1: the rows a floor's foes and elites draw from must together reach the floor's whole 14-piece set.
    [Test]
    public void EachFloorCanDropItsWholeSet()
    {
        var floors = new[]
        {
            (Set: LootSets.Select(s => s.Sand).ToHashSet(), Foes: new[] { Foe.Scorpion, Foe.MirageWeaver }.Concat(EliteRoster.All.Where(e => e.Floor == Session.Kat2).Select(e => e.Id))),
            (Set: LootSets.Select(s => s.Rime).ToHashSet(), Foes: new[] { Foe.Frostfang, Foe.Shardkin }.Concat(EliteRoster.All.Where(e => e.Floor == Session.Kat3).Select(e => e.Id))),
        };
        // Floors 2 and 3 only: floor 1's rows are pinned bit for bit by FloorOneRollsAreUnchanged.
        for (int floor = 2; floor <= 3; floor++)
        {
            var seen = new System.Collections.Generic.HashSet<ItemId>();
            foreach (var foe in floors[floor - 2].Foes)
                for (int seed = 0; seed < 3000; seed++)
                    if (Loot.RollEquipment(foe, new Random(seed)) is ItemInstance item) seen.Add(item.Id);
            CollectionAssert.AreEquivalent(floors[floor - 2].Set, seen, $"floor {floor}");
        }
    }

    [Test]
    public void AKnownItemIsNotSwappedByItsSource()
    {
        // the chest sword and the Grove sword are rolled with the item given, never through the pool table
        Assert.AreEqual(ItemId.SteelSword, Loot.RollEquipment(ItemId.SteelSword, Foe.Scorpion, new Random(1)).Id);
        Assert.AreEqual(ItemId.ForestSword, Loot.RollEquipment(ItemId.ForestSword, Foe.Boss, new Random(1)).Id);
        Assert.AreEqual(ItemId.GuardKatana, Loot.RollEquipment(ItemId.GuardKatana, Foe.Frostfang, new Random(1)).Id);
    }

    [Test]
    public void RequirementsGrowWithTheFloor()
    {
        Assert.AreEqual(5, Stats.RequiredAgility(ItemId.GuardKatana));
        Assert.AreEqual(10, Stats.RequiredAgility(ItemId.SandKatana));
        Assert.AreEqual(15, Stats.RequiredAgility(ItemId.RimeKatana));
        Assert.AreEqual(10, Stats.RequiredAgility(ItemId.IronKatana));
        Assert.AreEqual(15, Stats.RequiredAgility(ItemId.FrostKatana));
        Assert.AreEqual(10, Stats.RequiredAgility(ItemId.MirageCutter));
        Assert.AreEqual(5, Stats.RequiredStrength(ItemId.GuardGreatsword));
        Assert.AreEqual(10, Stats.RequiredStrength(ItemId.SandGreatsword));
        Assert.AreEqual(15, Stats.RequiredStrength(ItemId.RimeGreatsword));
        Assert.AreEqual(15, Stats.RequiredStrength(ItemId.CrownBreaker));
        Assert.AreEqual(4, Stats.RequiredStrength(ItemId.GroveFang));
        Assert.AreEqual(4, Stats.RequiredStrength(ItemId.ForgedIronSword)); // Copper sword's twin is the Steel sword: 2 x floor
        Assert.AreEqual(6, Stats.RequiredStrength(ItemId.FrostSword));
        Assert.AreEqual(8, Stats.RequiredAgility(ItemId.IronRapier)); // 4 x 2
        Assert.AreEqual(6, Stats.RequiredAgility(ItemId.FrostDagger)); // 2 x 3
        Assert.AreEqual(0, Stats.RequiredStrength(ItemId.SandSword)); // the starter sword has no gate, whatever the floor
        Assert.AreEqual(0, Stats.RequiredAgility(ItemId.RimeChest));
    }

    // Review Focus 1: a save written before floors held a Guard piece dropped on floor 2 with the old, unscaled stats.
    [Test]
    public void OldGuardPieceStillLoads()
    {
        Session.Reset();
        var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "2dmmo-floorset-" + Guid.NewGuid().ToString("N"));
        try
        {
            var old = new ItemInstance(ItemId.GuardKatana, ItemRarity.Rare, attack: 12, damageReduction: 1, criticalChance: 4, sockets: 1);
            Assert.IsTrue(Session.Inventory.TryAdd(old));
            Assert.IsTrue(Session.Inventory.Equip(0));
            Session.BossDefeated = true; // a save in Kat2 needs the floor 1 boss down
            Session.Scene = Session.Kat2;
            var slots = new SaveSlots(dir);
            slots.Write(1, Session.ToSave(50));
            Session.Reset();
            Assert.AreEqual(SlotState.Ok, slots.Read(1, out var data));
            Session.Load(data);
            var loaded = Session.Inventory.Equipped(EquipmentSlot.MainHand);
            Assert.IsNotNull(loaded);
            Assert.AreEqual(ItemId.GuardKatana, loaded.Value.Id);
            Assert.AreEqual(1, Items.Get(loaded.Value.Id).Floor);
            Assert.AreEqual((ItemRarity.Rare, 12, 0, 1, 4, 0, 0, 1),
                (loaded.Value.Rarity, loaded.Value.Attack, loaded.Value.MaxHp, loaded.Value.DamageReduction,
                 loaded.Value.CriticalChance, loaded.Value.AttackSpeed, loaded.Value.HealthRegen, loaded.Value.Sockets));
            Assert.AreEqual(5, Stats.RequiredAgility(ItemId.GuardKatana), "it keeps the floor 1 gate");
        }
        finally
        {
            if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            Session.Reset();
        }
    }

    static string Describe(ItemInstance? r, Random d)
    {
        string s = r is ItemInstance i
            ? $"{i.Id}/{i.Rarity}/{i.Attack},{i.MaxHp},{i.DamageReduction},{i.CriticalChance},{i.AttackSpeed},{i.HealthRegen},{i.Sockets}"
            : "null";
        return s + "|" + d.Next(); // the next draw proves the dice were used the same number of times
    }

    // Review Focus 2: pinned against the code before floors existed (v1.6 final), so floor 1 stays bit for bit.
    [TestCase(Foe.Wolf, 16, "GuardBand/Rare/0,7,2,8,0,0,1|2055178271")]
    [TestCase(Foe.Boar, 14, "GuardGreatsword/Uncommon/9,0,0,3,0,0,0|384014813")]
    [TestCase(Foe.Boss, 0, "GuardKatana/Rare/8,0,2,0,0,1,1|2099272109")]
    [TestCase(Foe.Rootbreaker, 3, "GuardSignet/Rare/3,0,1,6,0,0,1|748827235")]
    [TestCase(Foe.SporeMother, 3, "GuardKatana/Rare/6,9,0,1,0,0,1|748827235")]
    [TestCase(Foe.Wolf, 0, "null|1755192844")]
    public void FloorOneRollsAreUnchanged(Foe foe, int seed, string expected)
    {
        var dice = new Random(seed);
        Assert.AreEqual(expected, Describe(Loot.RollEquipment(foe, dice), dice));
    }

    [Test]
    public void FloorOneRollsAreUnchangedOverManySeeds()
    {
        var foes = new[]
        {
            Foe.Wolf, Foe.Slime, Foe.Boar, Foe.Archer, Foe.AlphaWolf, Foe.Boss,
            Foe.Rootbreaker, Foe.SporeMother, Foe.ThornSpider, Foe.GroveSentinel, Foe.BlackVulture,
        };
        long hash = 17;
        foreach (var foe in foes)
            for (int seed = 0; seed < 400; seed++)
            {
                var dice = new Random(seed);
                foreach (char c in Describe(Loot.RollEquipment(foe, dice), dice)) hash = unchecked(hash * 31 + c);
            }
        Assert.AreEqual(5819186226224756972L, hash);
    }
}
