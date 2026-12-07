using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEngine;

public class EliteTests
{
    [TestCase(Session.Kat1, 100, 19)]
    [TestCase(Session.Kat2, 160, 24)]
    [TestCase(Session.Kat3, 215, 32)]
    public void EachFloorHasFiveNewSpeciesOnOwnTiles(string scene, int minimumHp, int minimumDamage)
    {
        var designs = EliteRoster.All.Where(e => e.Floor == scene).ToArray();
        Assert.That(designs.Length, Is.EqualTo(5));
        Assert.That(designs.Select(e => e.ArtKey).Distinct().Count(), Is.EqualTo(5));
        Assert.That(designs.Select(e => (e.Row, e.Column)).Distinct().Count(), Is.EqualTo(5));
        var map = MapLayout.ForScene(scene);
        foreach (var design in designs)
        {
            Assert.That(map.Tile(design.Row, design.Column), Is.EqualTo(MapTile.Floor).Or.EqualTo(MapTile.Path));
            Assert.That(EliteRoster.Find(design.Id), Is.SameAs(design));
            Assert.That(Enemy.BaseProfile((Enemy.Species)design.Id), Is.SameAs(design.Profile));
            Assert.That(design.Profile.MaxHp, Is.GreaterThanOrEqualTo(minimumHp));
            Assert.That(design.Profile.Damage, Is.GreaterThanOrEqualTo(minimumDamage));
            Assert.That(design.Profile.Pattern, Is.Not.EqualTo(ElitePattern.None));
            Assert.That(Loot.Roll(design.Id, new System.Random(22)).Xp, Is.EqualTo(design.Xp));
        }
    }

    [TestCase(Foe.Sandmaw, 7f, 0f, true)]
    [TestCase(Foe.Sandmaw, 7f, 4f, false)]
    [TestCase(Foe.SealKeeper, 2f, 1f, true)]
    [TestCase(Foe.SealKeeper, 0f, 2f, false)]
    public void AreaHitUsesTheOriginalTargetAndLeavesAnEscape(Foe id, float x, float z, bool hits)
    {
        var holder = new GameObject("Elite Test Origin");
        var attacker = new GameObject("Elite Test Attacker");
        var heroObject = new GameObject("Elite Test Target");
        try
        {
            attacker.transform.SetParent(holder.transform, false);
            var attack = attacker.AddComponent<EliteAttack>();
            heroObject.AddComponent<HeroMover>();
            var hero = heroObject.AddComponent<HeroCombat>();
            var profile = EliteRoster.Find(id).Profile;
            var target = id == Foe.Sandmaw ? Vector3.right * 7f : Vector3.right * 2f;
            attack.Begin(profile, target, Vector3.forward, .8f);
            heroObject.transform.position = new Vector3(x, 0f, z);
            attack.Clear(); // the warning vanishes on impact, but the stored target does not move
            attack.Strike(profile, hero);
            Assert.That(hero.Health.Current < hero.Health.Max, Is.EqualTo(hits));
        }
        finally
        {
            Object.DestroyImmediate(holder);
            Object.DestroyImmediate(heroObject);
        }
    }
}
