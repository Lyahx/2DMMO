using System;
using System.Collections.Generic;

namespace Game.Rules
{
    public sealed class EliteSpecies
    {
        public Foe Id { get; }
        public string ArtKey { get; }
        public string Name { get; }
        public string Floor { get; }
        public int Row { get; }
        public int Column { get; }
        public EnemyProfile Profile { get; }
        public int Xp { get; }
        public int Gold { get; }
        public Foe EquipmentPool { get; }

        public EliteSpecies(Foe id, string artKey, string name, string floor, int row, int column,
            EnemyProfile profile, int xp, int gold, Foe equipmentPool)
        {
            Id = id;
            ArtKey = artKey;
            Name = name;
            Floor = floor;
            Row = row;
            Column = column;
            Profile = profile;
            Xp = xp;
            Gold = gold;
            EquipmentPool = equipmentPool;
        }
    }

    public static class EliteRoster
    {
        public static IReadOnlyList<EliteSpecies> All { get; } = Array.AsReadOnly(new[]
        {
            new EliteSpecies(Foe.Rootbreaker, "kokkiran", "Kök Kıran", Session.Kat1, 51, 32,
                Close(162, 24, ElitePattern.Stomp, 2.6f, 3.05f, .98f, 2.25f), 50, 14, Foe.AlphaWolf),
            new EliteSpecies(Foe.SporeMother, "sporana", "Spor Ana", Session.Kat1, 36, 13,
                Ranged(112, 19, ElitePattern.GroundBurst, 6.4f, .91f, 1.26f, 3), 54, 15, Foe.Archer),
            new EliteSpecies(Foe.ThornSpider, "dikenorumcek", "Diken Örümceği", Session.Kat1, 59, 16,
                Close(104, 19, ElitePattern.Pounce, 2.5f, 3.0f, .62f, 4.15f), 46, 14, Foe.Boar),
            new EliteSpecies(Foe.GroveSentinel, "koruobsidyen", "Koru Bekçisi", Session.Kat1, 25, 22,
                Ranged(144, 21, ElitePattern.Fan, 6.9f, .85f, 12f, 3), 57, 17, Foe.Archer),
            new EliteSpecies(Foe.BlackVulture, "karaakbaba", "Kara Akbaba", Session.Kat1, 30, 44,
                Close(123, 22, ElitePattern.Rush, 4.7f, 5.0f, .76f, 3.55f), 56, 16, Foe.AlphaWolf),

            new EliteSpecies(Foe.Glasshorn, "glasshorn", "Cam Boynuz", Session.Kat2, 36, 8,
                Close(187, 28, ElitePattern.Rush, 5.1f, 5.45f, .72f, 3.8f), 96, 25, Foe.Scorpion),
            new EliteSpecies(Foe.Sandmaw, "sandmaw", "Kum Ağzı", Session.Kat2, 25, 20,
                Ranged(208, 30, ElitePattern.GroundBurst, 6.8f, 1.03f, 2.0f, 1), 104, 28, Foe.Scorpion),
            new EliteSpecies(Foe.SealKeeper, "reliquary", "Mühür Muhafızı", Session.Kat2, 17, 25,
                Close(234, 32, ElitePattern.Cleave, 3.15f, 3.9f, .84f, 2.8f), 116, 31, Foe.Scorpion),
            new EliteSpecies(Foe.Ashwing, "dustmoth", "Kül Kanadı", Session.Kat2, 37, 39,
                Ranged(167, 24, ElitePattern.Fan, 7f, .87f, 24f, 5), 90, 25, Foe.MirageWeaver),
            new EliteSpecies(Foe.UrnSpirit, "urnshade", "Kırık Küp Ruhu", Session.Kat2, 27, 39,
                Ranged(179, 26, ElitePattern.GroundBurst, 7.2f, .9f, 1.25f, 2), 102, 27, Foe.MirageWeaver),

            new EliteSpecies(Foe.Glaciermaw, "glaciermaw", "Buzul Çenesi", Session.Kat3, 38, 6,
                Close(264, 37, ElitePattern.Rush, 5.35f, 5.9f, .83f, 3.25f), 152, 38, Foe.Frostfang),
            new EliteSpecies(Foe.FrostWraith, "frostwraith", "Kırağı Hayaleti", Session.Kat3, 41, 48,
                Ranged(220, 32, ElitePattern.Fan, 7.6f, .93f, 29f, 5), 145, 37, Foe.Shardkin),
            new EliteSpecies(Foe.RimeWidow, "rimewidow", "Kırağı Dulu", Session.Kat3, 30, 32,
                Close(234, 34, ElitePattern.Pounce, 3.15f, 3.85f, .68f, 4.65f), 153, 40, Foe.Frostfang),
            new EliteSpecies(Foe.PolarGolem, "polargolem", "Kutup Heykeli", Session.Kat3, 33, 11,
                Close(318, 41, ElitePattern.Stomp, 3.2f, 4.0f, 1.1f, 2.5f), 172, 46, Foe.Frostfang),
            new EliteSpecies(Foe.SnowReaper, "snowmantis", "Kar Orakçısı", Session.Kat3, 23, 39,
                Close(258, 38, ElitePattern.Cleave, 3.4f, 4.4f, .79f, 3.95f), 164, 44, Foe.Shardkin),
        });

        public static EliteSpecies Find(Foe foe)
        {
            int index = (int)foe - (int)Foe.Rootbreaker;
            return (uint)index < (uint)All.Count ? All[index] : null;
        }

        internal static EnemyProfile Close(int hp, int damage, ElitePattern pattern, float range, float radius, float windup, float speed)
        {
            bool rush = pattern == ElitePattern.Rush;
            return new EnemyProfile
            {
                Kind = rush ? EnemyKind.Charger : EnemyKind.Melee,
                Pattern = pattern, MaxHp = hp, Damage = damage, Notice = range + 3f,
                AttackRange = range, ImpactRadius = radius, Windup = windup, ChaseSpeed = speed,
                LungeTime = rush ? .49f : .31f, LungeSpeed = radius / (rush ? .49f : .31f),
                Recover = rush ? 1.08f : .94f, ReturnSpeed = 4f, HurtTime = .24f, StunTime = 1.04f,
            };
        }

        internal static EnemyProfile Ranged(int hp, int damage, ElitePattern pattern, float range, float windup, float spread, int count) =>
            new()
            {
                Kind = EnemyKind.Ranged, Pattern = pattern, MaxHp = hp, Damage = damage, Notice = range + 1.55f,
                AttackRange = range, Windup = windup, AttackCount = count,
                ImpactRadius = pattern == ElitePattern.GroundBurst ? spread : 0f,
                FanAngle = pattern == ElitePattern.Fan ? spread : 0f,
                ChaseSpeed = 2.9f, ReturnSpeed = 3.8f, RetreatRange = 1.95f, SafeRange = 3.9f,
                Recover = 1.12f, HurtTime = .23f,
            };
    }
}
