using System;
using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using Random = System.Random;

// v1.7.1 Task 2: the Kat1 mini bosses' roster, affixes, respawn and roll, rewards, and the brain's new hooks.
public class MiniBossRulesTests
{
    [SetUp]
    public void SetUp() => Session.Reset();

    [TearDown]
    public void TearDown() => Session.Reset();

    static (int Row, int Column) Cell(char marker)
    {
        var rows = Kat1Map.Rows;
        int row = Array.FindIndex(rows, r => r.Contains(marker));
        return (row, rows[row].IndexOf(marker));
    }

    static int Squared((int Row, int Column) a, (int Row, int Column) b) =>
        (a.Row - b.Row) * (a.Row - b.Row) + (a.Column - b.Column) * (a.Column - b.Column);

    [Test]
    public void TheRosterIsFiveMiniBossesPerBuiltFloorInFoeOrder()
    {
        var all = MiniBossRoster.All;
        Assert.AreEqual(15, all.Count);
        Assert.That(all.Take(5).All(d => d.Floor == Session.Kat1));
        Assert.That(all.Skip(5).Take(5).All(d => d.Floor == Session.Kat2));
        Assert.That(all.Skip(10).All(d => d.Floor == Session.Kat3));
        Assert.AreEqual(15, all.Select(d => d.ArtKey).Distinct().Count());
        for (int i = 0; i < all.Count; i++)
        {
            Assert.AreEqual(i, all[i].Index);
            Assert.AreSame(all[i], MiniBossRoster.Find(all[i].Id));
        }
        Assert.IsNull(MiniBossRoster.Find(Foe.Boss));
        Assert.IsNull(MiniBossRoster.Find(Foe.SnowReaper));
        Assert.IsNull(MiniBossRoster.Find(Foe.Slime));
    }

    [TestCase(Session.Kat1)]
    [TestCase(Session.Kat2)]
    [TestCase(Session.Kat3)]
    public void EachFloorsMiniBossesStandOnLegalSpots(string floor)
    {
        var all = MiniBossRoster.All.Where(d => d.Floor == floor).ToArray();
        Assert.AreEqual(5, all.Length);
        var map = MapLayout.ForScene(floor);
        var apart = floor == Session.Kat1
            ? new List<(int Row, int Column)> { Cell('H'), Cell('X'), Cell('K'), Cell('C'), Cell('D') } // start, crystal, boss, chest, boss gate
            : floor == Session.Kat2 ? new List<(int Row, int Column)> { (44, 21), (43, 19), (9, 22), (13, 22) } // Kat2Map is internal: its H, X, K, D
            : new List<(int Row, int Column)> { (47, 27), (46, 24), (9, 28), (44, 24), (46, 31), (45, 29), (16, 28) }; // Kat3Map's H, X, K, Y, Y, P, D
        int gateRow = floor == Session.Kat1 ? 14 : floor == Session.Kat2 ? 13 : 16; // the boss room is above its gate
        apart.AddRange(EliteRoster.All.Where(e => e.Floor == floor).Select(e => (e.Row, e.Column)));
        foreach (var design in all)
        {
            Assert.That(design.Spots.Length, Is.InRange(2, 3), design.Name);
            Assert.AreEqual(design.Spots.Length, design.Spots.Distinct().Count(), design.Name);
            foreach (var spot in design.Spots)
            {
                string at = $"{design.Name} {spot}";
                Assert.That(map.Tile(spot.Row, spot.Column), Is.EqualTo(MapTile.Floor).Or.EqualTo(MapTile.Path), at);
                Assert.Greater(spot.Row, gateRow, at + ": outside the boss room");
                foreach (var other in apart) Assert.GreaterOrEqual(Squared(spot, other), 36, $"{at} is within 6 cells of {other}");
                foreach (var rival in all.Where(r => r != design).SelectMany(r => r.Spots))
                    Assert.GreaterOrEqual(Squared(spot, rival), 144, $"{at} is within 12 cells of {rival}"); // user: never close to each other
            }
        }
    }

    // Foe, art key, name, hp, damage, xp, gold, moves in order, the enrage chain (after, then), what it summons.
    static readonly (Foe Id, string Art, string Name, int Hp, int Damage, int Xp, int Gold, ElitePattern[] Moves, ElitePattern After, ElitePattern Then, Foe? Summons)[] Table =
    {
        (Foe.GreyMane, "bozyele", "Boz Yele", 420, 24, 165, 45, new[] { ElitePattern.Rush, ElitePattern.Cleave, ElitePattern.Summon }, ElitePattern.Rush, ElitePattern.Rush, Foe.Wolf),
        (Foe.RotTusk, "curukdis", "Çürük Diş", 480, 27, 170, 48, new[] { ElitePattern.Rush, ElitePattern.Stomp }, ElitePattern.Rush, ElitePattern.Stomp, null),
        (Foe.BogWitch, "bataklikcadisi", "Bataklık Cadısı", 380, 22, 160, 46, new[] { ElitePattern.Fan, ElitePattern.GroundBurst, ElitePattern.Summon }, ElitePattern.Fan, ElitePattern.Fan, Foe.Slime),
        (Foe.Huntmaster, "avcibasi", "Avcıbaşı", 360, 23, 160, 45, new[] { ElitePattern.Fan, ElitePattern.GroundBurst }, ElitePattern.Fan, ElitePattern.Fan, null),
        (Foe.RedBear, "kizilayi", "Kızıl Ayı", 540, 28, 180, 52, new[] { ElitePattern.Cleave, ElitePattern.Pounce }, ElitePattern.Pounce, ElitePattern.Stomp, null),
        (Foe.ScorpionHerder, "akrepcobani", "Akrep Çobanı", 620, 34, 300, 80, new[] { ElitePattern.Cleave, ElitePattern.Pounce, ElitePattern.Summon }, ElitePattern.Cleave, ElitePattern.Stomp, Foe.Scorpion),
        (Foe.SaltGiant, "tuzdevi", "Tuz Devi", 700, 36, 330, 88, new[] { ElitePattern.Stomp, ElitePattern.Rush }, ElitePattern.Rush, ElitePattern.Stomp, null),
        (Foe.SandSerpent, "kumyilani", "Kum Yılanı", 580, 33, 290, 78, new[] { ElitePattern.Pounce, ElitePattern.GroundBurst }, ElitePattern.Pounce, ElitePattern.Pounce, null),
        (Foe.MirageAcrobat, "serapcambazi", "Serap Cambazı", 560, 31, 285, 76, new[] { ElitePattern.Fan, ElitePattern.GroundBurst }, ElitePattern.Fan, ElitePattern.Fan, null),
        (Foe.SandPriestess, "kumrahibesi", "Kum Rahibesi", 600, 32, 310, 82, new[] { ElitePattern.GroundBurst, ElitePattern.Fan, ElitePattern.Summon }, ElitePattern.GroundBurst, ElitePattern.Fan, Foe.MirageWeaver),
        (Foe.WhiteMammoth, "akmamut", "Ak Mamut", 950, 49, 516, 138, new[] { ElitePattern.Stomp, ElitePattern.Rush, ElitePattern.Cleave }, ElitePattern.Rush, ElitePattern.Stomp, null),
        (Foe.FrozenKnight, "donmussovalye", "Donmuş Şövalye", 840, 45, 470, 125, new[] { ElitePattern.Cleave, ElitePattern.Pounce, ElitePattern.Summon }, ElitePattern.Cleave, ElitePattern.Pounce, Foe.Frostfang),
        (Foe.IceSeer, "buzkahini", "Buz Kâhini", 720, 40, 450, 118, new[] { ElitePattern.GroundBurst, ElitePattern.Fan, ElitePattern.Summon }, ElitePattern.GroundBurst, ElitePattern.Fan, Foe.Shardkin),
        (Foe.BlizzardBird, "tipikusu", "Tipi Kuşu", 660, 38, 435, 112, new[] { ElitePattern.Fan, ElitePattern.Rush }, ElitePattern.Fan, ElitePattern.Fan, null),
        (Foe.SnowGiant, "akdev", "Ak Dev", 900, 47, 490, 132, new[] { ElitePattern.Pounce, ElitePattern.Stomp }, ElitePattern.Pounce, ElitePattern.Stomp, null),
    };

    // Play check: the ranged ones (elite ranges up to 7.6) stood at the screen's top edge; they come 1.5 closer,
    // still out of their back-off range (else they would step back out of reach and in again).
    [Test]
    public void RangedMovesStandInsideTheScreenButBeyondTheirBackOff()
    {
        foreach (var d in MiniBossRoster.All)
            foreach (var p in d.Moves.Select(m => m.Profile).Where(p => p.Kind == EnemyKind.Ranged))
            {
                Assert.LessOrEqual(p.AttackRange, 7.6f - Tuning.MiniBossRangedTrim + 1e-4f, d.Name + " " + p.Pattern);
                Assert.Greater(p.AttackRange, p.SafeRange, d.Name + " " + p.Pattern);
            }
        Assert.AreEqual(1.5f, Tuning.MiniBossRangedTrim);
    }

    [Test]
    public void FoeAndSpeciesAndPatternAreAppendedAtTheEnd()
    {
        Assert.AreEqual((int)Foe.SnowReaper + 1, (int)Foe.GreyMane);
        Assert.AreEqual(new[] { Foe.GreyMane, Foe.RotTusk, Foe.BogWitch, Foe.Huntmaster, Foe.RedBear,
            Foe.ScorpionHerder, Foe.SaltGiant, Foe.SandSerpent, Foe.MirageAcrobat, Foe.SandPriestess,
            Foe.WhiteMammoth, Foe.FrozenKnight, Foe.IceSeer, Foe.BlizzardBird, Foe.SnowGiant }, Table.Select(t => t.Id).ToArray());
        Assert.AreEqual((int)Foe.SnowGiant, Enum.GetValues(typeof(Foe)).Length - 1);
        Assert.AreEqual((int)Foe.SnowGiant, (int)Enemy.Species.SnowGiant);
        Assert.AreEqual((int)ElitePattern.Fan + 1, (int)ElitePattern.Summon);
        Assert.AreEqual((int)Foe.GreyMane, (int)Enemy.Species.GreyMane);
        Assert.AreEqual((int)Foe.RedBear, (int)Enemy.Species.RedBear);
    }

    [Test]
    public void MovesMatchTheTable()
    {
        Assert.AreEqual(Table.Length, MiniBossRoster.All.Count);
        for (int i = 0; i < Table.Length; i++)
        {
            var t = Table[i];
            var d = MiniBossRoster.All[i];
            Assert.AreEqual(t.Id, d.Id);
            Assert.AreEqual(t.Art, d.ArtKey);
            Assert.AreEqual(t.Name, d.Name);
            Assert.AreEqual(t.Xp, d.Xp, t.Name);
            Assert.AreEqual(t.Gold, d.Gold, t.Name);
            Assert.AreEqual(t.Moves, d.Moves.Select(m => m.Profile.Pattern).ToArray(), t.Name);
            Assert.AreEqual(t.After, d.EnragedAfter, t.Name);
            Assert.AreEqual(t.Then, d.EnragedFollowUp.Profile.Pattern, t.Name);
            Assert.AreEqual(t.Summons, d.Summons, t.Name);
            Assert.AreEqual(5, d.RareMaterials.Length, t.Name);
            Assert.AreSame(d.Moves[0].Profile, Enemy.BaseProfile((Enemy.Species)d.Id), t.Name);

            bool ranged = d.Moves[0].Profile.Kind == EnemyKind.Ranged;
            var first = d.Moves[0].Profile;
            float notice = 2f * (first.AttackRange + (ranged ? Tuning.MiniBossRangedTrim + 1.55f : 3f)); // twice the elite formula of the first move (its untrimmed range)
            foreach (var move in d.Moves.Append(d.EnragedFollowUp))
            {
                var p = move.Profile;
                string at = $"{t.Name} {p.Pattern}";
                Assert.AreEqual(t.Hp, p.MaxHp, at);
                Assert.AreEqual(t.Damage, p.Damage, at);
                Assert.AreEqual(notice, p.Notice, 1e-4f, at);
                Assert.AreEqual(Tuning.MiniBossLeash, p.LeashDistance, at);
                Assert.AreEqual(24f, p.LeashDistance, at);
                Assert.AreEqual(first.ChaseSpeed, p.ChaseSpeed, at);
                float elite = p.Kind == EnemyKind.Charger ? 1.08f : p.Kind == EnemyKind.Melee ? .94f : 1.12f;
                Assert.AreEqual(elite * .7f, p.Recover, 1e-4f, at + " recovers 0.7 x an elite's time");
                bool shot = p.Pattern is ElitePattern.Fan or ElitePattern.GroundBurst || (p.Pattern == ElitePattern.Summon && ranged);
                Assert.AreEqual(p.Pattern == ElitePattern.Rush ? EnemyKind.Charger : shot ? EnemyKind.Ranged : EnemyKind.Melee, p.Kind, at);
                Assert.AreEqual(d.Id == Foe.Huntmaster ? 8f : 0f, p.RetreatSpeed, at);
                if (shot) Assert.AreEqual(d.Id == Foe.Huntmaster ? 3f : 1.95f, p.RetreatRange, at);
                if (shot) Assert.AreEqual(d.Id == Foe.Huntmaster ? 5f : 3.9f, p.SafeRange, at);
                if (p.Pattern == ElitePattern.Summon)
                {
                    Assert.AreEqual(.9f, p.Windup, at);
                    Assert.AreEqual(0f, p.LungeSpeed * p.LungeTime, at + ": no lunge distance");
                    Assert.AreEqual(3, p.AttackCount, at);
                }
                if (p.Kind == EnemyKind.Charger) Assert.AreEqual(d.Id == Foe.RotTusk ? 0f : 1.04f, p.StunTime, at);
            }
        }
    }

    [Test]
    public void ShotsPerMoveMatchTheTable()
    {
        int Count(Foe id, ElitePattern pattern) => MiniBossRoster.Find(id).Moves.Single(m => m.Profile.Pattern == pattern).Profile.AttackCount;
        Assert.AreEqual(3, Count(Foe.BogWitch, ElitePattern.Fan));
        Assert.AreEqual(2, Count(Foe.BogWitch, ElitePattern.GroundBurst));
        Assert.AreEqual(5, MiniBossRoster.Find(Foe.BogWitch).EnragedFollowUp.Profile.AttackCount);
        Assert.AreEqual(5, Count(Foe.Huntmaster, ElitePattern.Fan));
        Assert.AreEqual(1, Count(Foe.Huntmaster, ElitePattern.GroundBurst));
        Assert.Greater(MiniBossRoster.Find(Foe.BogWitch).EnragedFollowUp.Profile.FanAngle, 0f);
    }

    [Test]
    public void KillGivesXpAndGoldNoDropAndNoMasterRecipe()
    {
        foreach (var d in MiniBossRoster.All)
        {
            var drop = Loot.Roll(d.Id, new Random(3));
            Assert.AreEqual(d.Xp, drop.Xp, d.Name);
            Assert.That(drop.Gold, Is.InRange(d.Gold, d.Gold + 7), d.Name);
            Assert.IsNull(drop.Item, d.Name);
            Assert.IsNull(Loot.RollEquipment(d.Id, new Random(3)), d.Name);
            Assert.IsNull(Loot.RollRareMaterial(d.Id, new Random(3)), d.Name);
            Assert.IsEmpty(Crafting.RollMasterRecipes(d.Id, new Random(3)), d.Name);
            Assert.AreEqual(d.Floor == Session.Kat3 ? 3 : d.Floor == Session.Kat2 ? 2 : 1, Loot.FloorOf(d.Id), d.Name);
        }
        Session.Quests.Accept();
        Session.Quests.OnKill(Foe.GreyMane);
        Assert.AreEqual(0, Session.Quests.Slimes, "only slimes count for the hunt");
    }

    [Test]
    public void RollPicksOneOrTwoDistinctAffixesAndASpot()
    {
        foreach (var d in MiniBossRoster.All)
        {
            var spots = new HashSet<int>();
            var seen = new HashSet<MiniBossAffix>();
            var counts = new HashSet<int>();
            for (int seed = 0; seed < 200; seed++)
            {
                var roll = MiniBossRespawn.Roll(d, new Random(seed));
                Assert.That(roll.Affixes.Length, Is.InRange(1, 2), d.Name);
                Assert.AreEqual(roll.Affixes.Length, roll.Affixes.Distinct().Count(), d.Name);
                Assert.That(roll.Spot, Is.InRange(0, d.Spots.Length - 1), d.Name);
                CollectionAssert.IsOrdered(roll.Affixes, "affixes come sorted, so a save round trip returns the same roll");
                spots.Add(roll.Spot);
                counts.Add(roll.Affixes.Length);
                seen.UnionWith(roll.Affixes);
            }
            Assert.AreEqual(d.Spots.Length, spots.Count, d.Name + " every spot comes up");
            Assert.AreEqual(Enum.GetValues(typeof(MiniBossAffix)).Length, seen.Count, d.Name + " every affix comes up");
            Assert.AreEqual(2, counts.Count, d.Name + " one and two affixes both come up");
        }
    }

    [Test]
    public void AffixNumbers()
    {
        var p = MiniBossRoster.Find(Foe.GreyMane).Moves[0].Profile;
        float chase0 = p.ChaseSpeed, windup0 = p.Windup, recover0 = p.Recover;
        var swift = MiniBossAffixes.Apply(p, new[] { MiniBossAffix.Swift });
        Assert.AreEqual(p.ChaseSpeed * 1.3f, swift.ChaseSpeed);
        Assert.AreEqual(p.Windup * .8f, swift.Windup);
        Assert.AreEqual(p.Recover * .8f, swift.Recover);
        Assert.AreEqual(p.Damage, swift.Damage);
        Assert.AreEqual(p.AttackRange, swift.AttackRange);
        Assert.AreEqual(p.LeashDistance, swift.LeashDistance);
        Assert.AreNotSame(p, swift);

        foreach (var other in Enum.GetValues(typeof(MiniBossAffix)).Cast<MiniBossAffix>().Where(a => a != MiniBossAffix.Swift))
        {
            var same = MiniBossAffixes.Apply(p, new[] { other });
            Assert.AreEqual(p.ChaseSpeed, same.ChaseSpeed, other.ToString());
            Assert.AreEqual(p.Windup, same.Windup, other.ToString());
            Assert.AreEqual(p.Recover, same.Recover, other.ToString());
        }
        Assert.AreEqual(p.ChaseSpeed * 1.3f, MiniBossAffixes.Apply(p, new[] { MiniBossAffix.Armored, MiniBossAffix.Swift }).ChaseSpeed);

        var armored = new[] { MiniBossAffix.Armored };
        Assert.AreEqual(7, MiniBossAffixes.DamageTaken(10, armored));
        Assert.AreEqual(1, MiniBossAffixes.DamageTaken(1, armored));
        Assert.AreEqual(3, MiniBossAffixes.DamageTaken(3, armored)); // 2.1 rounds up
        Assert.AreEqual(11, MiniBossAffixes.DamageTaken(15, armored)); // 10.5 rounds up
        Assert.AreEqual(70, MiniBossAffixes.DamageTaken(100, armored));
        Assert.AreEqual(10, MiniBossAffixes.DamageTaken(10, new[] { MiniBossAffix.Swift, MiniBossAffix.Shielded }));
        Assert.AreEqual(10, MiniBossAffixes.DamageTaken(10, Array.Empty<MiniBossAffix>()));

        var enraged = MiniBossAffixes.Enrage(p);
        Assert.AreEqual(p.ChaseSpeed * 1.25f, enraged.ChaseSpeed);
        Assert.AreEqual(p.Windup * .75f, enraged.Windup);
        Assert.AreEqual(p.Recover * .75f, enraged.Recover);
        Assert.AreEqual(p.Damage, enraged.Damage);
        Assert.AreEqual(p.MaxHp, enraged.MaxHp);
        Assert.AreEqual(p.Pattern, enraged.Pattern);
        Assert.AreNotSame(p, enraged);
        Assert.AreEqual((chase0, windup0, recover0), (p.ChaseSpeed, p.Windup, p.Recover), "the design's own profile is never edited");
    }

    [Test]
    public void AffixNamesAreTurkish()
    {
        CollectionAssert.AreEqual(
            new[] { "Hızlı", "Atik", "Zırhlı", "Yenilenen", "Kalkanlı", "Zehirli iz", "Ölünce patlar" },
            Enum.GetValues(typeof(MiniBossAffix)).Cast<MiniBossAffix>().Select(a => MiniBossAffixes.Name(a, Session.Kat1)).ToArray());
        Assert.AreEqual("Yanıcı iz", MiniBossAffixes.Name(MiniBossAffix.Trail, Session.Kat2)); // the trail is the floor's own
        Assert.AreEqual("Dondurucu iz", MiniBossAffixes.Name(MiniBossAffix.Trail, Session.Kat3));
        CollectionAssert.AreEqual(
            new[] { MiniBossAffix.Swift, MiniBossAffix.Agile, MiniBossAffix.Armored, MiniBossAffix.Regenerating,
                MiniBossAffix.Shielded, MiniBossAffix.Trail, MiniBossAffix.DeathBurst },
            Enum.GetValues(typeof(MiniBossAffix)).Cast<MiniBossAffix>().ToArray());
    }

    [Test]
    public void RespawnWaitsTenMinutesAndRerolls()
    {
        var d = MiniBossRoster.All[2];
        Assert.IsFalse(MiniBossRespawn.Waiting(d, 0f), "never beaten: ready");
        Assert.IsNull(Session.StoredRoll(d.Index));

        var first = MiniBossRespawn.Current(d, new Random(1));
        AssertSame(first, MiniBossRespawn.Current(d, new Random(2)));
        AssertSame(first, Session.StoredRoll(d.Index));
        Assert.IsFalse(MiniBossRespawn.Waiting(d, 50f));

        MiniBossRespawn.Defeat(d, 100f, new Random(5));
        Assert.AreEqual(700f, Session.MiniBossRespawnAt(d.Index));
        Assert.IsTrue(MiniBossRespawn.Waiting(d, 699f));
        Assert.IsFalse(MiniBossRespawn.Waiting(d, 700f));
        Assert.AreEqual(Tuning.MiniBossRespawnSeconds, 600f);

        var next = MiniBossRespawn.Current(d, new Random(99));
        AssertSame(MiniBossRespawn.Roll(d, new Random(5)), next); // the roll Defeat stored, from its own dice
        AssertSame(next, MiniBossRespawn.Current(d, new Random(100)));
        Assert.IsFalse(MiniBossRespawn.Waiting(MiniBossRoster.All[0], 150f), "the others are not waiting");
    }

    [Test]
    public void SessionKeepsTheRollsApartPerMiniBoss()
    {
        Session.Store(1, new MiniBossRoll(2, new[] { MiniBossAffix.Swift }));
        Session.Store(4, new MiniBossRoll(0, new[] { MiniBossAffix.Armored, MiniBossAffix.DeathBurst }));
        Assert.IsNull(Session.StoredRoll(0));
        Assert.AreEqual(2, Session.StoredRoll(1).Value.Spot);
        CollectionAssert.AreEqual(new[] { MiniBossAffix.Armored, MiniBossAffix.DeathBurst }, Session.StoredRoll(4).Value.Affixes);
        Session.Reset();
        for (int i = 0; i < MiniBossRoster.All.Count; i++)
        {
            Assert.IsNull(Session.StoredRoll(i));
            Assert.AreEqual(0f, Session.MiniBossRespawnAt(i));
        }
    }

    [Test]
    public void ResetClearsTheRespawnTimes()
    {
        MiniBossRespawn.Defeat(MiniBossRoster.All[3], 10f, new Random(1));
        Assert.AreEqual(610f, Session.MiniBossRespawnAt(3));
        Session.Reset();
        Assert.AreEqual(0f, Session.MiniBossRespawnAt(3));
        Assert.IsFalse(MiniBossRespawn.Waiting(MiniBossRoster.All[3], 0f));
    }

    static void AssertSame(MiniBossRoll expected, MiniBossRoll? actual)
    {
        Assert.IsTrue(actual.HasValue);
        Assert.AreEqual(expected.Spot, actual.Value.Spot);
        CollectionAssert.AreEqual(expected.Affixes, actual.Value.Affixes);
    }

    [TestCase(Session.Kat1, 1)]
    [TestCase(Session.Kat2, 2)]
    [TestCase(Session.Kat3, 3)]
    public void RewardsAreTwoDistinctFloorMaterialsAndOneBossGear(string floor, int floorNumber)
    {
        var kat1 = EliteRoster.All.Where(e => e.Floor == floor).Select(e => Loot.RollRareMaterial(e.Id, new FixedLow())).ToArray();
        Assert.AreEqual(5, kat1.Distinct().Count());
        var bossRow = new[] { ItemId.GuardChest, ItemId.GuardShield, ItemId.GuardNecklace, ItemId.GuardKatana } // the Foe.Boss row
            .Select(item => Items.LootTwin(item, floorNumber)).ToArray(); // as the floor's twins
        var materials = new HashSet<ItemId>();
        var gear = new HashSet<ItemId>();
        var rarities = new HashSet<ItemRarity>();
        foreach (var d in MiniBossRoster.All.Where(d => d.Floor == floor))
            for (int seed = 0; seed < 300; seed++)
            {
                var dropped = Loot.MiniBossMaterials(d.Id, new Random(seed));
                Assert.AreEqual(2, dropped.Count, d.Name);
                Assert.AreNotEqual(dropped[0], dropped[1], d.Name);
                foreach (var item in dropped) CollectionAssert.Contains(kat1.Select(m => m.Value).ToArray(), item);
                materials.UnionWith(dropped);

                var piece = Loot.MiniBossGear(d.Id, new Random(seed));
                CollectionAssert.Contains(bossRow, piece.Id, d.Name);
                Assert.Greater(piece.Attack + piece.MaxHp + piece.DamageReduction + piece.CriticalChance + piece.AttackSpeed + piece.HealthRegen, 0, "a rolled piece");
                gear.Add(piece.Id);
                rarities.Add(piece.Rarity);
            }
        Assert.AreEqual(5, materials.Count, "every floor material comes up");
        Assert.AreEqual(4, gear.Count, "every piece of the boss row comes up");
        Assert.AreEqual(4, rarities.Count, "the boss table's four rarities come up");
    }

    sealed class FixedLow : Random
    {
        public override double NextDouble() => 0;
    }

    [Test]
    public void ElitesAndBossesUnchanged()
    {
        // 40 seeded kills of every foe that existed before v1.7.1: Roll, then RollEquipment, then RollRareMaterial on one dice.
        // The digest was taken before the mini bosses were added; a changed draw order or table fails it.
        var text = new System.Text.StringBuilder();
        foreach (Foe foe in Enum.GetValues(typeof(Foe)))
        {
            if ((int)foe > (int)Foe.SnowReaper) continue;
            for (int seed = 0; seed < 40; seed++)
            {
                var dice = new Random(seed);
                var roll = Loot.Roll(foe, dice);
                var gear = Loot.RollEquipment(foe, dice);
                var material = Loot.RollRareMaterial(foe, dice);
                text.Append(foe).Append(seed).Append(':').Append(roll.Xp).Append(',').Append(roll.Gold).Append(',').Append(roll.Item).Append(',');
                if (gear is ItemInstance g)
                    text.Append(g.Id).Append(g.Rarity).Append(g.Attack).Append('/').Append(g.MaxHp).Append('/').Append(g.DamageReduction).Append('/')
                        .Append(g.CriticalChance).Append('/').Append(g.AttackSpeed).Append('/').Append(g.HealthRegen).Append('/').Append(g.Sockets);
                text.Append(',').Append(material).Append(';');
            }
        }
        ulong hash = 14695981039346656037UL;
        foreach (char c in text.ToString()) { hash ^= c; hash *= 1099511628211UL; }
        Assert.AreEqual("2034366458657108315 42063", hash + " " + text.Length);
    }

    // ---- EnemyBrain hooks ----

    static EnemyProfile Melee(float leash = 0f) => new()
    {
        Kind = EnemyKind.Melee, MaxHp = 10, Damage = 1, Notice = 10f, AttackRange = 1f, Windup = .2f,
        LungeTime = .2f, Recover = .5f, HurtTime = .2f, ChaseSpeed = 2f, LeashDistance = leash,
    };

    static EnemyProfile Archer(float leash = 0f) => new()
    {
        Kind = EnemyKind.Ranged, MaxHp = 10, Damage = 1, Notice = 10f, AttackRange = 7f, Windup = .2f,
        Recover = .5f, ChaseSpeed = 2f, RetreatRange = 3f, SafeRange = 5f, LeashDistance = leash,
    };

    [TestCase(0f, 13f, EnemyState.Return)]   // the default leash is Tuning.GiveUpDistance (12)
    [TestCase(0f, 11f, EnemyState.Chase)]
    [TestCase(24f, 13f, EnemyState.Chase)]
    [TestCase(24f, 25f, EnemyState.Return)]
    public void ChaseGivesUpAtTheLeash(float leash, float fromHome, EnemyState expected)
    {
        var brain = new EnemyBrain(Melee(leash));
        brain.Tick(.1f, 5f, 0f);
        Assert.AreEqual(EnemyState.Chase, brain.State);
        brain.Tick(.1f, 5f, fromHome);
        Assert.AreEqual(expected, brain.State);
    }

    [TestCase(0f, 13f, EnemyState.Return)]
    [TestCase(24f, 13f, EnemyState.Retreat)]
    [TestCase(24f, 25f, EnemyState.Return)]
    public void RetreatGivesUpAtTheLeash(float leash, float fromHome, EnemyState expected)
    {
        var brain = new EnemyBrain(Archer(leash));
        brain.Tick(.1f, 6f, 0f);
        brain.Tick(.1f, 2f, 0f);
        Assert.AreEqual(EnemyState.Retreat, brain.State);
        brain.Tick(.1f, 2f, fromHome);
        Assert.AreEqual(expected, brain.State);
    }

    [Test]
    public void SkipRecoverGoesToChaseOnlyFromRecover()
    {
        var brain = new EnemyBrain(Melee());
        brain.SkipRecover();
        Assert.AreEqual(EnemyState.Idle, brain.State);
        brain.Tick(.1f, 5f, 0f);
        brain.SkipRecover();
        Assert.AreEqual(EnemyState.Chase, brain.State);
        brain.Tick(.1f, .5f, 0f);
        Assert.AreEqual(EnemyState.Windup, brain.State);
        brain.SkipRecover();
        Assert.AreEqual(EnemyState.Windup, brain.State);
        brain.Tick(.2f, .5f, 0f);
        brain.Tick(.2f, .5f, 0f);
        Assert.AreEqual(EnemyState.Recover, brain.State);
        brain.SkipRecover();
        Assert.AreEqual(EnemyState.Chase, brain.State);
        Assert.AreEqual(0f, brain.StateTime);
    }

    [Test]
    public void SetProfileSwapsTheNumbersAndKeepsTheState()
    {
        var brain = new EnemyBrain(Melee());
        brain.Tick(.1f, 5f, 0f);
        brain.Tick(.3f, 5f, 0f);
        float time = brain.StateTime;
        var far = Melee();
        far.AttackRange = 8f;
        brain.SetProfile(far);
        Assert.AreEqual(EnemyState.Chase, brain.State);
        Assert.AreEqual(time, brain.StateTime);
        brain.Tick(.1f, 5f, 0f);
        Assert.AreEqual(EnemyState.Windup, brain.State, "the new range applies");
    }

    [Test]
    public void AChargeIntoAWallEndsAtOnceWhenItHasNoStun()
    {
        foreach (float stun in new[] { 0f, 1.5f })
        {
            var charger = Melee();
            charger.Kind = EnemyKind.Charger;
            charger.StunTime = stun;
            charger.LungeTime = 1f;
            var brain = new EnemyBrain(charger);
            brain.Tick(.1f, 5f, 0f);
            brain.Tick(.1f, .5f, 0f);
            brain.Tick(.2f, .5f, 0f);
            Assert.AreEqual(EnemyState.Charge, brain.State);
            brain.HitWall();
            Assert.AreEqual(stun > 0f ? EnemyState.Stunned : EnemyState.Recover, brain.State, $"stun {stun}");
        }
    }
}
