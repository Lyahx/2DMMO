using System;
using System.Collections.Generic;

namespace Game.Rules
{
    public enum GatherKind { Ore, Herb }

    /// <summary>One kind of node: what it yields, the skill it asks for (rare ones only) and teaches, and its floor.</summary>
    public sealed class GatherNodeDef
    {
        public ItemId Yield { get; }
        public GatherKind Kind { get; }
        public int Level { get; }
        public bool Rare { get; }
        public string Floor { get; }

        public GatherNodeDef(ItemId yield, GatherKind kind, int level, bool rare, string floor)
        {
            Yield = yield;
            Kind = kind;
            Level = level;
            Rare = rare;
            Floor = floor;
        }
    }

    /// <summary>One node in a scene, at a map cell (the same row and column the elite spawns use).</summary>
    public readonly struct GatherSpot
    {
        public ItemId Yield { get; }
        public int Row { get; }
        public int Column { get; }

        public GatherSpot(ItemId yield, int row, int column)
        {
            Yield = yield;
            Row = row;
            Column = column;
        }
    }

    /// <summary>
    /// The gathering rules: which nodes exist and where, how long a gather takes, what it yields, how it trains the skill,
    /// and when a used node is back. The skill itself lives in Session. Respawn state is not saved: Session.Reset and Load clear it.
    /// </summary>
    public static class Gathering
    {
        static readonly GatherNodeDef[] Nodes =
        {
            new GatherNodeDef(ItemId.CopperOre, GatherKind.Ore, 1, false, Session.Kat1),
            new GatherNodeDef(ItemId.HealingHerb, GatherKind.Herb, 1, false, Session.Kat1),
            new GatherNodeDef(ItemId.SilverOre, GatherKind.Ore, 30, true, Session.Kat1),
            new GatherNodeDef(ItemId.IronOre, GatherKind.Ore, 25, false, Session.Kat2),
            new GatherNodeDef(ItemId.DesertSage, GatherKind.Herb, 25, false, Session.Kat2),
            new GatherNodeDef(ItemId.Sunstone, GatherKind.Ore, 55, true, Session.Kat2),
            new GatherNodeDef(ItemId.FrostIron, GatherKind.Ore, 50, false, Session.Kat3),
            new GatherNodeDef(ItemId.SnowBloom, GatherKind.Herb, 50, false, Session.Kat3),
            new GatherNodeDef(ItemId.FrostCrystal, GatherKind.Ore, 80, true, Session.Kat3),
        };

        // Per floor, in a fixed order (the spot id is scene + ":" + index): 5 ore, 5 herb, 2 rare. Cells are on open ground,
        // 4+ cells apart and from the elites, 4+ from creature packs, the start, the crystal and the gates. Ore sits by the
        // trails, herbs in the quieter stretches, the rare two in far corners.
        static readonly Dictionary<string, GatherSpot[]> Floors = new()
        {
            [Session.Kat1] = Floor(ItemId.CopperOre, ItemId.HealingHerb, ItemId.SilverOre,
                (62, 22), (47, 15), (54, 26), (62, 48), (44, 32),
                (24, 14), (30, 16), (24, 50), (35, 18), (38, 37),
                (17, 10), (39, 53)),
            [Session.Kat2] = Floor(ItemId.IronOre, ItemId.DesertSage, ItemId.Sunstone,
                (49, 20), (30, 29), (39, 26), (34, 16), (42, 34),
                (46, 12), (30, 7), (19, 15), (17, 39), (33, 33),
                (18, 7), (45, 40)),
            [Session.Kat3] = Floor(ItemId.FrostIron, ItemId.SnowBloom, ItemId.FrostCrystal,
                (46, 19), (52, 23), (47, 43), (38, 37), (28, 40),
                (24, 8), (17, 16), (22, 29), (18, 38), (41, 15),
                (18, 10), (24, 49)),
        };

        static GatherSpot[] Floor(ItemId ore, ItemId herb, ItemId rare, params (int Row, int Column)[] cells)
        {
            var spots = new GatherSpot[cells.Length];
            for (int i = 0; i < spots.Length; i++)
                spots[i] = new GatherSpot(i < 5 ? ore : i < 10 ? herb : rare, cells[i].Row, cells[i].Column);
            return spots;
        }

        static readonly Dictionary<string, float> Used = new();

        /// <summary>Null when the item is not a node's yield.</summary>
        public static GatherNodeDef Node(ItemId yield) => Array.Find(Nodes, node => node.Yield == yield);

        /// <summary>The scene's nodes, in a fixed order; none in the town.</summary>
        public static IReadOnlyList<GatherSpot> Spots(string scene) =>
            Floors.TryGetValue(scene, out var spots) ? spots : Array.Empty<GatherSpot>();

        public static bool Unlocked(GatherNodeDef node, int skill) => !node.Rare || skill >= node.Level;

        /// <summary>Seconds a gather takes: GatherTimeSlow at skill 1, GatherTimeFast at the maximum, linear between.</summary>
        public static float Duration(int skill) =>
            Tuning.GatherTimeSlow + (Tuning.GatherTimeFast - Tuning.GatherTimeSlow) * (skill - 1) / (Tuning.GatherSkillMax - 1);

        /// <summary>One item, and a second one with a chance of skill percent.</summary>
        public static int Yield(int skill, Random dice) => dice.NextDouble() < skill / (double)Tuning.GatherSkillMax ? 2 : 1;

        /// <summary>Skill points one successful gather teaches: 1 while the skill is below node level + GatherGainWindow, never past the maximum.</summary>
        public static int Gain(GatherNodeDef node, int skill) =>
            skill < Math.Min(node.Level + Tuning.GatherGainWindow, Tuning.GatherSkillMax) ? 1 : 0;

        /// <summary>The spot id is scene + ":" + index into Spots(scene); now is Time.time.</summary>
        public static bool IsReady(string spotId, float now) => !Used.TryGetValue(spotId, out var at) || now >= at + Tuning.GatherRespawn;

        public static void Deplete(string spotId, float now) => Used[spotId] = now;

        public static void ResetSpots() => Used.Clear();
    }
}
