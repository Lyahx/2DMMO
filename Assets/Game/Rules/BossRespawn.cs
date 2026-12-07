using System;

namespace Game.Rules
{
    public enum FloorBoss { Grove, Desert, Frost }

    /// <summary>
    /// v1.5.1: a defeated floor boss comes back after Tuning.BossRespawnSeconds of play time. Progress flags
    /// (Session.*Defeated) stay true for good; only the boss's presence in its room is on a timer.
    /// </summary>
    public static class BossRespawn
    {
        public static bool Defeated(FloorBoss boss) => boss switch
        {
            FloorBoss.Grove => Session.BossDefeated,
            FloorBoss.Desert => Session.DesertGuardianDefeated,
            FloorBoss.Frost => Session.FrostGuardianDefeated,
            _ => throw new ArgumentOutOfRangeException(nameof(boss)),
        };

        /// <summary>Beaten and not back yet. A boss with no respawn time (an old save, 0) is ready.</summary>
        public static bool Waiting(FloorBoss boss, float now) => Defeated(boss) && now < Session.RespawnAt(boss);

        public static void Defeat(FloorBoss boss, float now) => Session.SetRespawnAt(boss, now + Tuning.BossRespawnSeconds);

        /// <summary>Whole minutes until it is back, rounded up, never less than 1 (for the HUD).</summary>
        public static int MinutesLeft(FloorBoss boss, float now) =>
            Math.Max(1, (int)Math.Ceiling((Session.RespawnAt(boss) - now) / 60f));

        /// <summary>A repeat kill's Lifeheart: the first kill always gives one, repeats roll this.</summary>
        public static bool RepeatHeart(Random dice) => dice.NextDouble() < Tuning.RepeatHeartChance;
    }
}
