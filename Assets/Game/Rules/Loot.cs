using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Enemy species share the numeric values used here. Boss is reserved for the first guardian.</summary>
    public enum Foe
    {
        Slime, Wolf, Boar, Archer, AlphaWolf, Boss, Scorpion, MirageWeaver, Frostfang, Shardkin,
        Rootbreaker, SporeMother, ThornSpider, GroveSentinel, BlackVulture,
        Glasshorn, Sandmaw, SealKeeper, Ashwing, UrnSpirit,
        Glaciermaw, FrostWraith, RimeWidow, PolarGolem, SnowReaper,
        GreyMane, RotTusk, BogWitch, Huntmaster, RedBear, // v1.7.1 mini bosses (MiniBossRoster)
        ScorpionHerder, SaltGiant, SandSerpent, MirageAcrobat, SandPriestess, // v1.7.2
        WhiteMammoth, FrozenKnight, IceSeer, BlizzardBird, SnowGiant // v1.7.3
    }

    /// <summary>What a kill or the chest gives: XP (straight to the hero), gold, and at most one item.</summary>
    public readonly struct Drop
    {
        public readonly int Xp;
        public readonly int Gold;
        public readonly ItemId? Item;
        public Drop(int xp, int gold, ItemId? item) { Xp = xp; Gold = gold; Item = item; }
    }

    /// <summary>Kill rewards (spec "Varsayılan sayılar", decisions #58, #62, #63), the only place they live.</summary>
    public static class Loot
    {
        readonly struct Row
        {
            public readonly int Xp, GoldMin, GoldMax;
            public readonly ItemId? Item;
            public readonly double Chance;
            public Row(int xp, int goldMin, int goldMax, ItemId? item = null, double chance = 0)
            { Xp = xp; GoldMin = goldMin; GoldMax = goldMax; Item = item; Chance = chance; }
        }

        static readonly Row[] Rows = // by Foe
        {
            new Row(10, 2, 4, ItemId.SlimeJelly, 0.30),
            new Row(18, 4, 8, ItemId.WolfPelt, 0.35),
            new Row(30, 6, 10, ItemId.BoarTusk, 0.30),
            new Row(24, 5, 8, ItemId.ArcherFletching, 0.30),
            new Row(60, 15, 25, ItemId.WolfPelt, 0.35),
            new Row(300, 150, 150, ItemId.ForestSword, 1),
            new Row(34, 9, 15, ItemId.ScorpionShell, 0.30),
            new Row(42, 12, 18, ItemId.MirageSilk, 0.30),
            new Row(52, 14, 21, ItemId.FrostPelt, 0.30),
            new Row(62, 17, 24, ItemId.RimeShard, 0.30),
        };

        static readonly (double Chance, ItemId[] Items)[] EquipmentDrops =
        {
            (0.14, new[] { ItemId.IronSword, ItemId.GuardGloves, ItemId.GuardBoots }),
            (0.18, new[] { ItemId.GuardHelmet, ItemId.GuardLeggings, ItemId.GuardBand, ItemId.GuardDagger }),
            (0.25, new[] { ItemId.GuardChest, ItemId.GuardShield, ItemId.GuardBoots, ItemId.GuardGreatsword }),
            (0.25, new[] { ItemId.GuardNecklace, ItemId.GuardSignet, ItemId.GuardGloves, ItemId.GuardKatana, ItemId.GuardRapier }),
            (0.50, new[] { ItemId.GuardHelmet, ItemId.GuardShield, ItemId.GuardChest, ItemId.GuardSignet, ItemId.GuardGreatsword }),
            (1.00, new[] { ItemId.GuardChest, ItemId.GuardShield, ItemId.GuardNecklace, ItemId.GuardKatana }),
            // rows 6-9 (floor 2 and 3 species and their elites): each pair together covers the floor's whole 14-piece set
            (0.32, new[] { ItemId.GuardBoots, ItemId.GuardLeggings, ItemId.GuardDagger, ItemId.GuardShield, ItemId.GuardHelmet, ItemId.GuardChest, ItemId.IronSword }),
            (0.36, new[] { ItemId.GuardRapier, ItemId.GuardNecklace, ItemId.GuardSignet, ItemId.GuardKatana, ItemId.GuardGloves, ItemId.GuardBand, ItemId.GuardGreatsword }),
            (0.40, new[] { ItemId.GuardGreatsword, ItemId.GuardGloves, ItemId.GuardBoots, ItemId.GuardShield, ItemId.GuardHelmet, ItemId.GuardLeggings, ItemId.GuardDagger }),
            (0.43, new[] { ItemId.GuardChest, ItemId.GuardRapier, ItemId.GuardBand, ItemId.GuardNecklace, ItemId.GuardSignet, ItemId.IronSword, ItemId.GuardKatana }),
        };

        /// <summary>The floor 1 chest, first opening only.</summary>
        public static readonly Drop Chest = new Drop(0, 30, ItemId.SteelSword);

        /// <summary>Gold is rolled first, then the item. Pass a seeded or fake Random to fix the outcome.</summary>
        public static Drop Roll(Foe foe, Random dice)
        {
            if (EliteRoster.Find(foe) is { } elite)
                return new Drop(elite.Xp, dice.Next(elite.Gold, elite.Gold + 8), null);
            if (MiniBossRoster.Find(foe) is { } mini) // its materials and gear come from MiniBossMaterials and MiniBossGear
                return new Drop(mini.Xp, dice.Next(mini.Gold, mini.Gold + 8), null);
            var r = Rows[(int)foe];
            int gold = dice.Next(r.GoldMin, r.GoldMax + 1);
            return new Drop(r.Xp, gold, dice.NextDouble() < r.Chance ? r.Item : null);
        }

        /// <summary>
        /// The rare material of an elite (EliteMaterialChance), the alpha wolf and the floor 1 boss; null for every other foe,
        /// which draws nothing. Rolled after everything else a kill draws, so the existing seeded rolls keep their sequence.
        /// </summary>
        public static ItemId? RollRareMaterial(Foe foe, Random dice)
        {
            ItemId? item = foe switch
            {
                Foe.AlphaWolf => ItemId.AlphaMane, Foe.Boss => ItemId.ForestHeart,
                Foe.Rootbreaker => ItemId.RootCore, Foe.SporeMother => ItemId.SporeSac, Foe.ThornSpider => ItemId.ThornSilk,
                Foe.GroveSentinel => ItemId.GroveObsidian, Foe.BlackVulture => ItemId.VultureFeather,
                Foe.Glasshorn => ItemId.GlassHorn, Foe.Sandmaw => ItemId.SandPearl, Foe.SealKeeper => ItemId.SealStone,
                Foe.Ashwing => ItemId.AshScale, Foe.UrnSpirit => ItemId.UrnDust,
                Foe.Glaciermaw => ItemId.GlacierFang, Foe.FrostWraith => ItemId.WraithEssence, Foe.RimeWidow => ItemId.RimeWeb,
                Foe.PolarGolem => ItemId.PolarCore, Foe.SnowReaper => ItemId.ReaperShard,
                _ => null,
            };
            if (item == null) return null;
            double chance = foe == Foe.Boss ? Tuning.BossMaterialChance : foe == Foe.AlphaWolf ? Tuning.AlphaMaterialChance : Tuning.EliteMaterialChance;
            return dice.NextDouble() < chance ? item : null;
        }

        /// <summary>The floor a foe lives on, 1..3: an elite's own floor, the floor 2 and 3 species, else floor 1 (alpha wolf and the grove boss too).</summary>
        public static int FloorOf(Foe foe) =>
            (EliteRoster.Find(foe)?.Floor ?? MiniBossRoster.Find(foe)?.Floor) is { } scene ? scene == Session.Kat3 ? 3 : scene == Session.Kat2 ? 2 : 1
            : foe switch { Foe.Scorpion or Foe.MirageWeaver => 2, Foe.Frostfang or Foe.Shardkin => 3, _ => 1 };

        /// <summary>Additional equipment is independent of the legacy materials and quest drops. The table names guard pieces; the foe's floor turns each into its own floor's twin.</summary>
        public static ItemInstance? RollEquipment(Foe foe, Random dice)
        {
            if (MiniBossRoster.Find(foe) != null) return null; // a mini boss has no chance roll: it always gives MiniBossGear
            var elite = EliteRoster.Find(foe);
            var row = EquipmentDrops[(int)(elite?.EquipmentPool ?? foe)];
            if (dice.NextDouble() >= (elite == null ? row.Chance : .65)) return null;
            return RollEquipment(Items.LootTwin(row.Items[dice.Next(row.Items.Length)], FloorOf(foe)), foe, dice);
        }

        /// <summary>Rolls the rarity and stats of a known equipment reward once, at its source.</summary>
        public static ItemInstance RollEquipment(ItemId item, Foe? foe, Random dice)
        {
            double quality = dice.NextDouble();
            var elite = foe.HasValue ? EliteRoster.Find(foe.Value) : null;
            var rarity = elite != null ? Tier(quality, .24, .66, .92) : foe switch
            {
                Foe.Boss => Tier(quality, 0.10, 0.42, 0.88),
                Foe.AlphaWolf => Tier(quality, 0.35, 0.76, 0.96),
                Foe.Scorpion or Foe.MirageWeaver => Tier(quality, 0.45, 0.82, 0.975),
                Foe.Frostfang or Foe.Shardkin => Tier(quality, 0.33, 0.75, 0.96),
                Foe.Boar or Foe.Archer or null => Tier(quality, 0.55, 0.87, 0.985),
                _ => Tier(quality, 0.72, 0.95, 0.995),
            };
            return EquipmentRoll.Roll(item, rarity, dice);
        }

        /// <summary>A mini boss's two guaranteed rare materials: two different ones of its floor's elites.</summary>
        public static IReadOnlyList<ItemId> MiniBossMaterials(Foe foe, Random dice)
        {
            var pool = MiniBossRoster.Find(foe).RareMaterials;
            int first = dice.Next(pool.Length), second = dice.Next(pool.Length - 1);
            return new[] { pool[first], pool[second >= first ? second + 1 : second] };
        }

        /// <summary>A mini boss's guaranteed piece of gear: the floor 1 boss's table, turned into its floor's twin, with the boss's rarity table.</summary>
        public static ItemInstance MiniBossGear(Foe foe, Random dice)
        {
            var row = EquipmentDrops[(int)Foe.Boss];
            return RollEquipment(Items.LootTwin(row.Items[dice.Next(row.Items.Length)], FloorOf(foe)), Foe.Boss, dice);
        }

        static ItemRarity Tier(double quality, double common, double uncommon, double rare) =>
            quality < common ? ItemRarity.Common : quality < uncommon ? ItemRarity.Uncommon :
            quality < rare ? ItemRarity.Rare : ItemRarity.Epic;
    }
}
