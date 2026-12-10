using System;
using System.Linq;

namespace Game.Rules
{
    /// <summary>What a mini boss came back as: which candidate spot it stands on and its 1 or 2 affixes (sorted).</summary>
    public readonly struct MiniBossRoll
    {
        public readonly int Spot;
        public readonly MiniBossAffix[] Affixes;
        public MiniBossRoll(int spot, MiniBossAffix[] affixes) { Spot = spot; Affixes = affixes; }
    }

    /// <summary>
    /// v1.7.1: a beaten mini boss is back after Tuning.MiniBossRespawnSeconds of play time, with a new roll. The roll is kept in
    /// Session (and the save) from the moment it is made, so leaving a floor and returning, or quitting, shows the same mini boss.
    /// </summary>
    public static class MiniBossRespawn
    {
        /// <summary>A spot, then one or two different affixes with equal odds, sorted so a saved bit mask reads back the same roll.</summary>
        public static MiniBossRoll Roll(MiniBossDesign design, Random dice)
        {
            int spot = dice.Next(design.Spots.Length);
            int kinds = Enum.GetValues(typeof(MiniBossAffix)).Length;
            int first = dice.Next(kinds);
            var affixes = new[] { (MiniBossAffix)first };
            if (dice.Next(2) == 1)
            {
                int second = dice.Next(kinds - 1);
                affixes = new[] { (MiniBossAffix)first, (MiniBossAffix)(second >= first ? second + 1 : second) }.OrderBy(a => a).ToArray();
            }
            return new MiniBossRoll(spot, affixes);
        }

        /// <summary>The roll it stands on: the stored one, or (never beaten, or an old save) a new one that is stored now.</summary>
        public static MiniBossRoll Current(MiniBossDesign design, Random dice)
        {
            if (Session.StoredRoll(design.Index) is { } stored) return stored;
            var roll = Roll(design, dice);
            Session.Store(design.Index, roll);
            return roll;
        }

        /// <summary>Beaten and not back yet. A mini boss that was never beaten (respawn time 0) is ready.</summary>
        public static bool Waiting(MiniBossDesign design, float now) => now < Session.MiniBossRespawnAt(design.Index);

        public static void Defeat(MiniBossDesign design, float now, Random dice)
        {
            Session.SetMiniBossRespawnAt(design.Index, now + Tuning.MiniBossRespawnSeconds);
            Session.Store(design.Index, Roll(design, dice));
        }
    }
}
