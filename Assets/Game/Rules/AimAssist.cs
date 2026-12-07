using System;
using System.Collections.Generic;
using System.Numerics;

namespace Game.Rules
{
    public static class AimAssist
    {
        /// <summary>Offsets are enemy minus hero on the ground plane (x, z). Returns the nearest inside the cone and range, or -1.</summary>
        public static int Pick(Vector2 facing, IReadOnlyList<Vector2> enemyOffsets, float range = Tuning.AimRange)
        {
            float minCos = MathF.Cos(Tuning.AimAngleDegrees * MathF.PI / 180f);
            float f = facing.Length();
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < enemyOffsets.Count; i++)
            {
                float d = enemyOffsets[i].Length();
                if (d > range || d >= bestDist) continue;
                // zero facing or zero offset gives NaN, which fails the test: no direction, no pick
                if (Vector2.Dot(facing, enemyOffsets[i]) / (f * d) >= minCos)
                {
                    best = i;
                    bestDist = d;
                }
            }
            return best;
        }
    }
}
