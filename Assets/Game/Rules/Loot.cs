using System;

namespace Game.Rules
{
    /// <summary>Who drops what. Slime..AlphaWolf in Enemy.Species order, so (Foe)species maps straight across.</summary>
    public enum Foe { Slime, Wolf, Boar, Archer, AlphaWolf, Boss }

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
            new Row(30, 6, 10),
            new Row(24, 5, 8),
            new Row(60, 15, 25, ItemId.WolfPelt, 0.35),
            new Row(300, 150, 150, ItemId.ForestSword, 1),
        };

        /// <summary>The floor 1 chest, first opening only.</summary>
        public static readonly Drop Chest = new Drop(0, 30, ItemId.SteelSword);

        /// <summary>Gold is rolled first, then the item. Pass a seeded or fake Random to fix the outcome.</summary>
        public static Drop Roll(Foe foe, Random dice)
        {
            var r = Rows[(int)foe];
            int gold = dice.Next(r.GoldMin, r.GoldMax + 1);
            return new Drop(r.Xp, gold, dice.NextDouble() < r.Chance ? r.Item : null);
        }
    }
}
