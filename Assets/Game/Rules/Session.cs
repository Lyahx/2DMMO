using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>
    /// What carries across scenes for one run, in memory only (no save; quitting resets it).
    /// Static, and domain reload is off on Enter Play Mode, so it survives between Play runs: the game calls Reset() when a run starts.
    /// </summary>
    public static class Session
    {
        // Scene names, the only place they are spelled out.
        public const string Kasaba = "Kasaba", Kat1 = "Kat1";
        /// <summary>Where the crystal can take you, in menu order. Stage 5 adds floor 2.</summary>
        public static readonly IReadOnlyList<string> Places = new[] { Kasaba, Kat1 };

        public static PotionBag Potions { get; private set; } = new PotionBag();
        // Floor 1: the boss stays dead (its door open), the chest stays open.
        public static bool BossDefeated { get; set; }
        public static bool ChestOpened { get; set; }

        public static void Reset()
        {
            Potions = new PotionBag();
            BossDefeated = ChestOpened = false;
        }
    }
}
