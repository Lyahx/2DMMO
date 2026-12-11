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
        static readonly ItemId[] Kat2Materials =
            { ItemId.GlassHorn, ItemId.SandPearl, ItemId.SealStone, ItemId.AshScale, ItemId.UrnDust };
        static readonly ItemId[] Kat3Materials =
            { ItemId.GlacierFang, ItemId.WraithEssence, ItemId.RimeWeb, ItemId.PolarCore, ItemId.ReaperShard };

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

            // v1.7.2, Kat2 (desert): the Kat2 elites' numbers, the same mini boss shape.
            // Akrep Çobanı: a desert scorpion herder. Staff sweep, a leap, three scorpions; enraged the sweep is followed by a stomp.
            var herderCall = Move(EliteRoster.Close(620, 34, ElitePattern.Summon, 7f, 0f, .9f, 3.9f), 12.3f, lunge: false);
            herderCall.Profile.AttackCount = 3;
            var scorpionHerder = new MiniBossDesign(Foe.ScorpionHerder, "akrepcobani", "Akrep Çobanı", Session.Kat2,
                new[] { Move(EliteRoster.Close(620, 34, ElitePattern.Cleave, 3.15f, 3.9f, .84f, 3.9f), 12.3f),
                        Move(EliteRoster.Close(620, 34, ElitePattern.Pounce, 2.5f, 3.0f, .62f, 3.9f), 12.3f), herderCall },
                ElitePattern.Cleave, Move(EliteRoster.Close(620, 34, ElitePattern.Stomp, 2.6f, 3.05f, .98f, 3.9f), 12.3f), Foe.Scorpion,
                new[] { (16, 8), (36, 17), (41, 27) }, 300, 80, Kat2Materials);

            // Tuz Devi: stomp, charge; enraged the charge is followed by a stomp.
            var saltStomp = Move(EliteRoster.Close(700, 36, ElitePattern.Stomp, 2.6f, 3.05f, .98f, 2.6f), 11.2f);
            var saltGiant = new MiniBossDesign(Foe.SaltGiant, "tuzdevi", "Tuz Devi", Session.Kat2,
                new[] { saltStomp, Move(EliteRoster.Close(700, 36, ElitePattern.Rush, 5.1f, 5.45f, .72f, 2.6f), 11.2f) },
                ElitePattern.Rush, saltStomp, null, new[] { (30, 7), (34, 33), (40, 45) }, 330, 88, Kat2Materials);

            // Kum Yılanı: a lunge, then two sand bursts from range; enraged it lunges twice.
            var serpentLunge = Move(EliteRoster.Close(580, 33, ElitePattern.Pounce, 2.5f, 3.0f, .62f, 4.2f), 11f);
            var serpentBurst = Move(EliteRoster.Ranged(580, 33, ElitePattern.GroundBurst, 6.8f, 1.03f, 2.0f, 2), 11f);
            serpentBurst.Profile.ChaseSpeed = 4.2f; // one chase speed for the whole design
            var sandSerpent = new MiniBossDesign(Foe.SandSerpent, "kumyilani", "Kum Yılanı", Session.Kat2,
                new[] { serpentLunge, serpentBurst }, ElitePattern.Pounce, serpentLunge, null,
                new[] { (19, 36), (23, 13), (29, 25) }, 290, 78, Kat2Materials);

            // Serap Cambazı: five blades, one burst; enraged the blades come twice.
            var blades = Move(EliteRoster.Ranged(560, 31, ElitePattern.Fan, 7f, .87f, 24f, 5), 17.1f);
            var mirageAcrobat = new MiniBossDesign(Foe.MirageAcrobat, "serapcambazi", "Serap Cambazı", Session.Kat2,
                new[] { blades, Move(EliteRoster.Ranged(560, 31, ElitePattern.GroundBurst, 6.8f, 1.0f, 1.6f, 1), 17.1f) },
                ElitePattern.Fan, blades, null, new[] { (43, 36), (50, 18), (50, 26) }, 285, 76, Kat2Materials);

            // Kum Rahibesi: three bursts, three shards, three mirage weavers; enraged the bursts are followed by the shards.
            var shards = Move(EliteRoster.Ranged(600, 32, ElitePattern.Fan, 7f, .87f, 12f, 3), 17.5f);
            var sandPriestess = new MiniBossDesign(Foe.SandPriestess, "kumrahibesi", "Kum Rahibesi", Session.Kat2,
                new[] { Move(EliteRoster.Ranged(600, 32, ElitePattern.GroundBurst, 7.2f, .9f, 1.25f, 3), 17.5f), shards,
                        Move(EliteRoster.Ranged(600, 32, ElitePattern.Summon, 6.4f, .9f, 0f, 3), 17.5f) },
                ElitePattern.GroundBurst, shards, Foe.MirageWeaver, new[] { (31, 45), (44, 8), (50, 8) }, 310, 82, Kat2Materials);

            // v1.7.3, Kat3 (ice): the Kat3 elites' numbers, the same mini boss shape.
            // Ak Mamut: stomp, charge, tusk sweep; enraged the charge is followed by a stomp.
            var mammothStomp = Move(EliteRoster.Close(950, 49, ElitePattern.Stomp, 3.2f, 4.0f, 1.1f, 2.5f), 12.4f);
            var whiteMammoth = new MiniBossDesign(Foe.WhiteMammoth, "akmamut", "Ak Mamut", Session.Kat3,
                new[] { mammothStomp, Move(EliteRoster.Close(950, 49, ElitePattern.Rush, 5.35f, 5.9f, .83f, 2.5f), 12.4f),
                        Move(EliteRoster.Close(950, 49, ElitePattern.Cleave, 3.4f, 4.4f, .79f, 2.5f), 12.4f) },
                ElitePattern.Rush, mammothStomp, null, new[] { (34, 25), (38, 15), (52, 34) }, 516, 138, Kat3Materials);

            // Donmuş Şövalye: sword sweep, a lunge, three frost wolves; enraged the sweep is followed by the lunge.
            var knightLunge = Move(EliteRoster.Close(840, 45, ElitePattern.Pounce, 3.15f, 3.85f, .68f, 3.6f), 12.8f);
            var knightCall = Move(EliteRoster.Close(840, 45, ElitePattern.Summon, 7f, 0f, .9f, 3.6f), 12.8f, lunge: false);
            knightCall.Profile.AttackCount = 3;
            var frozenKnight = new MiniBossDesign(Foe.FrozenKnight, "donmussovalye", "Donmuş Şövalye", Session.Kat3,
                new[] { Move(EliteRoster.Close(840, 45, ElitePattern.Cleave, 3.4f, 4.4f, .79f, 3.6f), 12.8f), knightLunge, knightCall },
                ElitePattern.Cleave, knightLunge, Foe.Frostfang, new[] { (23, 49), (24, 21), (38, 38) }, 470, 125, Kat3Materials);

            // Buz Kâhini: three ice spikes, three crystal shards, three shardkin; enraged the spikes are followed by the shards.
            var seerShards = Move(EliteRoster.Ranged(720, 40, ElitePattern.Fan, 7.6f, .93f, 12f, 3), 18.3f);
            var iceSeer = new MiniBossDesign(Foe.IceSeer, "buzkahini", "Buz Kâhini", Session.Kat3,
                new[] { Move(EliteRoster.Ranged(720, 40, ElitePattern.GroundBurst, 7.6f, .93f, 1.3f, 3), 18.3f), seerShards,
                        Move(EliteRoster.Ranged(720, 40, ElitePattern.Summon, 6.8f, .9f, 0f, 3), 18.3f) },
                ElitePattern.GroundBurst, seerShards, Foe.Shardkin, new[] { (27, 9), (29, 42), (34, 48) }, 450, 118, Kat3Materials);

            // Tipi Kuşu: five feathers from range, then a diving charge; enraged the feathers come twice.
            var feathers = Move(EliteRoster.Ranged(660, 38, ElitePattern.Fan, 7.6f, .93f, 29f, 5), 18.3f);
            feathers.Profile.ChaseSpeed = 4.4f; // one chase speed for the whole design
            var blizzardBird = new MiniBossDesign(Foe.BlizzardBird, "tipikusu", "Tipi Kuşu", Session.Kat3,
                new[] { feathers, Move(EliteRoster.Close(660, 38, ElitePattern.Rush, 5.35f, 5.9f, .83f, 4.4f), 18.3f) },
                ElitePattern.Fan, feathers, null, new[] { (17, 14), (20, 31), (47, 42) }, 435, 112, Kat3Materials);

            // Ak Dev: leaps onto the hero, stomps; enraged the leap is followed by a stomp.
            var giantStomp = Move(EliteRoster.Close(900, 47, ElitePattern.Stomp, 3.2f, 4.0f, 1.1f, 3.0f), 12.3f);
            var snowGiant = new MiniBossDesign(Foe.SnowGiant, "akdev", "Ak Dev", Session.Kat3,
                new[] { Move(EliteRoster.Close(900, 47, ElitePattern.Pounce, 3.15f, 3.85f, .68f, 3.0f), 12.3f), giantStomp },
                ElitePattern.Pounce, giantStomp, null, new[] { (47, 10), (48, 18), (52, 23) }, 490, 132, Kat3Materials);

            return new[] { greyMane, rotTusk, bogWitch, huntmaster, redBear,
                scorpionHerder, saltGiant, sandSerpent, mirageAcrobat, sandPriestess,
                whiteMammoth, frozenKnight, iceSeer, blizzardBird, snowGiant };
        }

        /// <summary>An elite's profile with the mini boss shape. notice: twice the elite formula of the design's first move. stun: -1 keeps the elite's.</summary>
        static MiniBossMove Move(EnemyProfile p, float notice, float stun = -1f, bool lunge = true)
        {
            p.Notice = notice;
            if (p.Kind == EnemyKind.Ranged) p.AttackRange -= Tuning.MiniBossRangedTrim; // the elite's reach stands at the screen's edge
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
