using System;
using System.Collections.Generic;

namespace Game.Rules
{
    public enum MiniBossAffix { Swift, Agile, Armored, Regenerating, Shielded, Trail, DeathBurst } // Trail: the floor's own (Kat1 poison, Kat2 fire, Kat3 frost)

    /// <summary>
    /// What the affixes and the enrage do to numbers (plan "Ekler"). Only Swift and Armored are numbers here; the others
    /// (a dash, regeneration, shield, trail, burst) are the body's, in time. Profiles are copied, never edited: apply to the design's own.
    /// </summary>
    public static class MiniBossAffixes
    {
        public static string Name(MiniBossAffix affix, string floor) => affix switch
        {
            MiniBossAffix.Swift => "Hızlı",
            MiniBossAffix.Agile => "Atik",
            MiniBossAffix.Armored => "Zırhlı",
            MiniBossAffix.Regenerating => "Yenilenen",
            MiniBossAffix.Shielded => "Kalkanlı",
            MiniBossAffix.Trail => floor == Session.Kat3 ? "Dondurucu iz" : floor == Session.Kat2 ? "Yanıcı iz" : "Zehirli iz",
            MiniBossAffix.DeathBurst => "Ölünce patlar",
            _ => throw new ArgumentOutOfRangeException(nameof(affix)),
        };

        /// <summary>Swift: faster, quicker to wind up and to recover. Any other affix leaves the profile as it is.</summary>
        public static EnemyProfile Apply(EnemyProfile profile, IReadOnlyList<MiniBossAffix> affixes)
        {
            if (!Has(affixes, MiniBossAffix.Swift)) return profile;
            var result = profile.Copy();
            result.ChaseSpeed *= 1.3f;
            result.Windup *= .8f;
            result.Recover *= .8f;
            return result;
        }

        /// <summary>Under half health, once: faster, shorter windups and recoveries.</summary>
        public static EnemyProfile Enrage(EnemyProfile profile)
        {
            var result = profile.Copy();
            result.ChaseSpeed *= 1.25f;
            result.Windup *= .75f;
            result.Recover *= .75f;
            return result;
        }

        /// <summary>Armored takes 0.7 of a hit, rounded up (integers: 10 * 0.7 must not become 7.000001), at least 1.</summary>
        public static int DamageTaken(int damage, IReadOnlyList<MiniBossAffix> affixes) =>
            Has(affixes, MiniBossAffix.Armored) ? Math.Max(1, (damage * 7 + 9) / 10) : damage;

        static bool Has(IReadOnlyList<MiniBossAffix> affixes, MiniBossAffix affix)
        {
            for (int i = 0; i < affixes.Count; i++)
                if (affixes[i] == affix) return true;
            return false;
        }
    }
}
