using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>One attack of a mini boss. Profile.Pattern names it; the numbers are for that move alone (the brain takes them with SetProfile).</summary>
    public sealed class MiniBossMove
    {
        public EnemyProfile Profile { get; }
        public MiniBossMove(EnemyProfile profile) => Profile = profile;
    }

    public sealed class MiniBossDesign
    {
        public Foe Id { get; }
        public string ArtKey { get; }
        public string Name { get; }
        public string Floor { get; }
        /// <summary>Roster order, and the order of the save's arrays.</summary>
        public int Index => (int)Id - (int)Foe.GreyMane;
        /// <summary>In the order it uses them.</summary>
        public MiniBossMove[] Moves { get; }
        /// <summary>Enraged, the move with this pattern is followed at once by EnragedFollowUp.</summary>
        public ElitePattern EnragedAfter { get; }
        public MiniBossMove EnragedFollowUp { get; }
        /// <summary>The foe its Summon calls up, if it has one.</summary>
        public Foe? Summons { get; }
        /// <summary>Where it can stand when it comes back: (row, column) on the floor's map.</summary>
        public (int Row, int Column)[] Spots { get; }
        public int Xp { get; }
        public int Gold { get; }
        public ItemId[] RareMaterials { get; }

        public MiniBossDesign(Foe id, string artKey, string name, string floor, MiniBossMove[] moves, ElitePattern enragedAfter,
            MiniBossMove enragedFollowUp, Foe? summons, (int Row, int Column)[] spots, int xp, int gold, ItemId[] rareMaterials)
        {
            Id = id;
            ArtKey = artKey;
            Name = name;
            Floor = floor;
            Moves = moves;
            EnragedAfter = enragedAfter;
            EnragedFollowUp = enragedFollowUp;
            Summons = summons;
            Spots = spots;
            Xp = xp;
            Gold = gold;
            RareMaterials = rareMaterials;
        }
    }

    /// <summary>
    /// v1.7.1: the floor's mini bosses (plan tables). Each move is an elite's numbers (EliteRoster.Close and Ranged) with the mini boss shape:
    /// Notice twice the elite's, Recover x0.7, the long leash. HP, damage, Notice and ChaseSpeed are the same in every move of a design.
    /// </summary>
    public static class MiniBossRoster
    {
        static readonly ItemId[] Kat1Materials =
            { ItemId.RootCore, ItemId.SporeSac, ItemId.ThornSilk, ItemId.GroveObsidian, ItemId.VultureFeather };

        public static IReadOnlyList<MiniBossDesign> All { get; } = Array.AsReadOnly(Build());

        public static MiniBossDesign Find(Foe foe)
        {
            int index = (int)foe - (int)Foe.GreyMane;
            return (uint)index < (uint)All.Count ? All[index] : null;
        }

        static MiniBossDesign[] Build()
        {
            // Boz Yele: a wolf pack's master. Rush, Cleave, then howls up three wolves.
            var rush = Move(EliteRoster.Close(420, 24, ElitePattern.Rush, 4.7f, 5.0f, .76f, 3.7f), 15.4f);
            var howl = Move(EliteRoster.Close(420, 24, ElitePattern.Summon, 7f, 0f, .9f, 3.7f), 15.4f, lunge: false);
            howl.Profile.AttackCount = 3;
            var greyMane = new MiniBossDesign(Foe.GreyMane, "bozyele", "Boz Yele", Session.Kat1,
                new[] { rush, Move(EliteRoster.Close(420, 24, ElitePattern.Cleave, 3.15f, 3.9f, .84f, 3.7f), 15.4f), howl },
                ElitePattern.Rush, rush, Foe.Wolf, new[] { (21, 12), (35, 6), (57, 9) }, 165, 45, Kat1Materials);

            // Çürük Diş: a charge that does not stun it on a wall, then a stomp.
            var tuskRush = Move(EliteRoster.Close(480, 27, ElitePattern.Rush, 4.8f, 5.3f, .8f, 3.0f), 15.6f, stun: 0f);
            var tuskStomp = Move(EliteRoster.Close(480, 27, ElitePattern.Stomp, 2.6f, 3.05f, .98f, 3.0f), 15.6f);
            var rotTusk = new MiniBossDesign(Foe.RotTusk, "curukdis", "Çürük Diş", Session.Kat1,
                new[] { tuskRush, tuskStomp }, ElitePattern.Rush, tuskStomp, null,
                new[] { (21, 42), (36, 52), (47, 50) }, 170, 48, Kat1Materials);

            // Bataklık Cadısı: thorns, two ground bursts, then three slimes; enraged it follows thorns with five.
            var thorns = Move(EliteRoster.Ranged(380, 22, ElitePattern.Fan, 6.9f, .85f, 12f, 3), 16.9f);
            var brew = Move(EliteRoster.Ranged(380, 22, ElitePattern.Summon, 6.4f, .9f, 0f, 3), 16.9f);
            var bogWitch = new MiniBossDesign(Foe.BogWitch, "bataklikcadisi", "Bataklık Cadısı", Session.Kat1,
                new[] { thorns, Move(EliteRoster.Ranged(380, 22, ElitePattern.GroundBurst, 6.4f, .91f, 1.26f, 2), 16.9f), brew },
                ElitePattern.Fan, Move(EliteRoster.Ranged(380, 22, ElitePattern.Fan, 6.9f, .85f, 18f, 5), 16.9f), Foe.Slime,
                new[] { (28, 30), (45, 21), (61, 39) }, 160, 46, Kat1Materials);

            // Avcıbaşı: five arrows, a trap; it hops back (RetreatSpeed) farther than an archer does.
            var volley = Hunter(EliteRoster.Ranged(360, 23, ElitePattern.Fan, 7.2f, .84f, 24f, 5), 17.5f);
            var huntmaster = new MiniBossDesign(Foe.Huntmaster, "avcibasi", "Avcıbaşı", Session.Kat1,
                new[] { volley, Hunter(EliteRoster.Ranged(360, 23, ElitePattern.GroundBurst, 6.8f, 1.0f, 1.6f, 1), 17.5f) },
                ElitePattern.Fan, volley, null, new[] { (37, 43), (47, 10), (60, 48) }, 160, 45, Kat1Materials);

            // Kızıl Ayı: cleave, pounce; enraged it follows the pounce with a stomp.
            var redBear = new MiniBossDesign(Foe.RedBear, "kizilayi", "Kızıl Ayı", Session.Kat1,
                new[] { Move(EliteRoster.Close(540, 28, ElitePattern.Cleave, 3.15f, 3.9f, .84f, 3.3f), 12.3f),
                        Move(EliteRoster.Close(540, 28, ElitePattern.Pounce, 2.5f, 3.0f, .62f, 3.3f), 12.3f) },
                ElitePattern.Pounce, Move(EliteRoster.Close(540, 28, ElitePattern.Stomp, 2.6f, 3.05f, .98f, 3.3f), 12.3f), null,
                new[] { (44, 32), (57, 25), (30, 15) }, 180, 52, Kat1Materials);

            return new[] { greyMane, rotTusk, bogWitch, huntmaster, redBear };
        }

        /// <summary>An elite's profile with the mini boss shape. notice: twice the elite formula of the design's first move. stun: -1 keeps the elite's.</summary>
        static MiniBossMove Move(EnemyProfile p, float notice, float stun = -1f, bool lunge = true)
        {
            p.Notice = notice;
            p.Recover *= .7f;
            p.LeashDistance = Tuning.MiniBossLeash;
            if (stun >= 0f) p.StunTime = stun;
            if (!lunge) p.LungeTime = 0f; // a call-up has no lunge distance (Close(.., radius 0) gives LungeSpeed 0)
            return new MiniBossMove(p);
        }

        static MiniBossMove Hunter(EnemyProfile p, float notice)
        {
            p.RetreatSpeed = 8f;
            p.RetreatRange = 3f;
            p.SafeRange = 5f;
            return Move(p, notice);
        }
    }
}
