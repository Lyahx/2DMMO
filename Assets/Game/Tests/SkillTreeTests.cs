using System;
using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using NUnit.Framework;

public class SkillTreeTests
{
    // Everything but the one-handed tree follows the same shape: root, active branch, passive branch (spec table).
    static readonly (WeaponStyle style, Skill root, Skill[] actives, PassiveAbility[] passives)[] Families =
    {
        (WeaponStyle.Greatsword, Skill.GreatCleave, new[] { Skill.IronDescent, Skill.FractureMarch, Skill.CrownSweep },
            new[] { PassiveAbility.HammerWeight, PassiveAbility.GreatPoise, PassiveAbility.StoneIntent }),
        (WeaponStyle.Katana, Skill.KatanaDraw, new[] { Skill.PetalStep, Skill.MoonReturn, Skill.EchoBlossom },
            new[] { PassiveAbility.PaperSilk, PassiveAbility.KatanaEdge, PassiveAbility.Afterimage }),
        (WeaponStyle.Rapier, Skill.RapierThrust, new[] { Skill.QuillLunge, Skill.NeedleRiposte, Skill.PiercingTempo },
            new[] { PassiveAbility.LongMeasure, PassiveAbility.RapierPrecision, PassiveAbility.ExactPoint }),
        (WeaponStyle.Dagger, Skill.DaggerFlurry, new[] { Skill.ShadeStep, Skill.ViperFan, Skill.TwinFang },
            new[] { PassiveAbility.SoftLanding, PassiveAbility.DaggerEdge, PassiveAbility.DeepFang }),
        (WeaponStyle.Shield, Skill.ShieldBash, new[] { Skill.RampartMarch, Skill.AegisPulse, Skill.LastBastion },
            new[] { PassiveAbility.TowerFooting, PassiveAbility.ShieldGuard, PassiveAbility.GuardedResolve }),
        (WeaponStyle.DualWield, Skill.DualCross, new[] { Skill.ScissorDash, Skill.ReversalWeave, Skill.TwinTempest },
            new[] { PassiveAbility.MatchedTempo, PassiveAbility.DualRhythm, PassiveAbility.ClosingPair }),
    };

    [Test]
    public void EveryStyleHasTheSpecShape()
    {
        Assert.That(SkillTree.Styles, Is.EqualTo(new[]
        {
            WeaponStyle.OneHanded, WeaponStyle.DualWield, WeaponStyle.Greatsword, WeaponStyle.Katana,
            WeaponStyle.Rapier, WeaponStyle.Dagger, WeaponStyle.Shield,
        }));
        var all = new List<SkillNode>();
        foreach (var style in SkillTree.Styles)
        {
            var nodes = SkillTree.Nodes(style);
            Assert.That(nodes.Count, Is.EqualTo(style == WeaponStyle.OneHanded ? 10 : 7), style.ToString());
            Assert.That(nodes[0].Parent, Is.Null);
            foreach (var node in nodes)
                Assert.That(node.Style, Is.EqualTo(node.Skill is { } skill
                    ? CharacterBuild.SkillStyle(skill) : CharacterBuild.PassiveStyle(node.Passive.Value)));
            all.AddRange(nodes);
        }
        Assert.That(all.Count, Is.EqualTo(52));

        foreach (var general in new[] { PassiveAbility.Vitality, PassiveAbility.Footwork, PassiveAbility.Focus })
            Assert.That(SkillTree.Find(general), Is.Null, general.ToString());
        foreach (Skill skill in Enum.GetValues(typeof(Skill)))
        {
            Assert.That(all.Count(node => node.Skill == skill), Is.EqualTo(1), skill.ToString());
            Assert.That(SkillTree.Find(skill).Skill, Is.EqualTo(skill));
        }
        foreach (PassiveAbility passive in Enum.GetValues(typeof(PassiveAbility)))
        {
            if (passive <= PassiveAbility.Focus) continue;
            Assert.That(all.Count(node => node.Passive == passive), Is.EqualTo(1), passive.ToString());
            Assert.That(SkillTree.Find(passive).Passive, Is.EqualTo(passive));
        }
    }

    [Test]
    public void ParentsFollowTheSpecTable()
    {
        Assert.That(SkillTree.Find(Skill.Dash).Parent, Is.Null);
        Assert.That(SkillTree.Find(Skill.Spin).Parent.Skill, Is.EqualTo(Skill.Dash));
        Assert.That(SkillTree.Find(Skill.Power).Parent.Skill, Is.EqualTo(Skill.Spin));
        Assert.That(SkillTree.Find(Skill.GuardBreak).Parent.Skill, Is.EqualTo(Skill.Spin));
        Assert.That(SkillTree.Find(Skill.VanguardCut).Parent.Skill, Is.EqualTo(Skill.Dash));
        Assert.That(SkillTree.Find(Skill.TurningGuard).Parent.Skill, Is.EqualTo(Skill.VanguardCut));
        Assert.That(SkillTree.Find(Skill.SilverLine).Parent.Skill, Is.EqualTo(Skill.TurningGuard));
        Assert.That(SkillTree.Find(PassiveAbility.VanguardDiscipline).Parent.Skill, Is.EqualTo(Skill.Dash));
        Assert.That(SkillTree.Find(PassiveAbility.DualWield).Parent.Passive, Is.EqualTo(PassiveAbility.VanguardDiscipline));
        Assert.That(SkillTree.Find(PassiveAbility.MeasuredBreath).Parent.Passive, Is.EqualTo(PassiveAbility.DualWield));
        var dashChildren = SkillTree.Find(Skill.Dash).Children;
        Assert.That(dashChildren.Count, Is.EqualTo(3));
        Assert.That(dashChildren[0].Skill, Is.EqualTo(Skill.Spin));
        Assert.That(dashChildren[1].Skill, Is.EqualTo(Skill.VanguardCut));
        Assert.That(dashChildren[2].Passive, Is.EqualTo(PassiveAbility.VanguardDiscipline), "the passive branch sits last");
        Assert.That(SkillTree.Find(Skill.Spin).Children.Select(child => child.Skill),
            Is.EqualTo(new Skill?[] { Skill.Power, Skill.GuardBreak }));

        Assert.That(SkillTree.Find(Skill.MoonReturn).Parent.Skill, Is.EqualTo(Skill.PetalStep));
        Assert.That(SkillTree.Find(PassiveAbility.PaperSilk).Parent.Skill, Is.EqualTo(Skill.KatanaDraw));
        Assert.That(SkillTree.Find(PassiveAbility.KatanaEdge).Parent.Passive, Is.EqualTo(PassiveAbility.PaperSilk));
        Assert.That(SkillTree.Find(PassiveAbility.Afterimage).Parent.Passive, Is.EqualTo(PassiveAbility.KatanaEdge));

        foreach (var (style, root, actives, passives) in Families)
        {
            var top = SkillTree.Find(root);
            Assert.That(top.Parent, Is.Null, style.ToString());
            Assert.That(top.Children.Count, Is.EqualTo(2), style.ToString());
            Assert.That(top.Children[0].Skill, Is.EqualTo(actives[0]), style.ToString());
            Assert.That(top.Children[1].Passive, Is.EqualTo(passives[0]), style.ToString());
            for (int rank = 1; rank < 3; rank++)
            {
                Assert.That(SkillTree.Find(actives[rank]).Parent.Skill, Is.EqualTo(actives[rank - 1]), style.ToString());
                Assert.That(SkillTree.Find(passives[rank]).Parent.Passive, Is.EqualTo(passives[rank - 1]), style.ToString());
            }
            Assert.That(SkillTree.Nodes(style).Take(4).Select(node => node.Skill),
                Is.EqualTo(new Skill?[] { root, actives[0], actives[1], actives[2] }), "depth first, root first");
        }
    }

    [Test]
    public void LayoutOneHanded()
    {
        AssertSpot(Skill.Dash, 0, 1.75f);
        AssertSpot(Skill.Spin, 1, 0.5f);
        AssertSpot(Skill.Power, 2, 0f);
        AssertSpot(Skill.GuardBreak, 2, 1f);
        AssertSpot(Skill.VanguardCut, 1, 2f);
        AssertSpot(Skill.TurningGuard, 2, 2f);
        AssertSpot(Skill.SilverLine, 3, 2f);
        var discipline = SkillTree.Find(PassiveAbility.VanguardDiscipline);
        Assert.That((discipline.Row, discipline.Column), Is.EqualTo((1, 3f)));
        var dualWield = SkillTree.Find(PassiveAbility.DualWield);
        Assert.That((dualWield.Row, dualWield.Column), Is.EqualTo((2, 3f)));
        var breath = SkillTree.Find(PassiveAbility.MeasuredBreath);
        Assert.That((breath.Row, breath.Column), Is.EqualTo((3, 3f)));
    }

    [Test]
    public void LayoutKatana()
    {
        AssertSpot(Skill.KatanaDraw, 0, 0.5f);
        AssertSpot(Skill.PetalStep, 1, 0f);
        AssertSpot(Skill.MoonReturn, 2, 0f);
        AssertSpot(Skill.EchoBlossom, 3, 0f);
        foreach (var (passive, row) in new[] { (PassiveAbility.PaperSilk, 1), (PassiveAbility.KatanaEdge, 2), (PassiveAbility.Afterimage, 3) })
        {
            var node = SkillTree.Find(passive);
            Assert.That((node.Row, node.Column), Is.EqualTo((row, 1f)), passive.ToString());
        }
    }

    [Test]
    public void ParentMustBeLearnedFirst()
    {
        var build = new CharacterBuild();
        var bag = Wielding(ItemId.GuardKatana);
        var moonReturn = SkillTree.Find(Skill.MoonReturn);
        Assert.That(SkillTree.Learn(SkillTree.Find(Skill.KatanaDraw), build, bag, 5), Is.True);

        Assert.That(SkillTree.CanLearn(moonReturn, build, bag, 5), Is.False);
        Assert.That(Req(moonReturn, build, bag, 5, RequirementKind.Parent).Met, Is.False);
        Assert.That(SkillTree.Learn(SkillTree.Find(Skill.PetalStep), build, bag, 5), Is.True);
        Assert.That(Req(moonReturn, build, bag, 5, RequirementKind.Parent).Met, Is.True);
        Assert.That(SkillTree.CanLearn(moonReturn, build, bag, 5), Is.True);
    }

    [Test]
    public void OnlyTheHeldStyleLearns()
    {
        var build = new CharacterBuild();
        var bag = new Inventory();
        var draw = SkillTree.Find(Skill.KatanaDraw);
        Assert.That(SkillTree.CanLearn(draw, build, bag, 5), Is.False);
        Assert.That(Req(draw, build, bag, 5, RequirementKind.Style).Met, Is.False);
        Assert.That(SkillTree.Learn(draw, build, bag, 5), Is.False);
        Assert.That(build.Knows(Skill.KatanaDraw), Is.False);
        Assert.That(build.SkillPoints(5), Is.EqualTo(4));

        Assert.That(SkillTree.CanLearn(SkillTree.Find(Skill.Dash), build, bag, 5), Is.True);
    }

    [Test]
    public void DualSwordsLockTheOneHandedTree()
    {
        var build = new CharacterBuild();
        for (int hit = 0; hit < CharacterBuild.FamilyPassiveMastery; hit++) build.AwardMastery();
        var dualWield = SkillTree.Find(PassiveAbility.DualWield);
        var dash = SkillTree.Find(Skill.Dash);
        Assert.That(SkillTree.Learn(dash, build, new Inventory(), 6), Is.True);
        Assert.That(SkillTree.Learn(SkillTree.Find(PassiveAbility.VanguardDiscipline), build, new Inventory(), 6), Is.True);
        Assert.That(SkillTree.CanLearn(dualWield, build, new Inventory(), 6), Is.True, "free of the lock");

        var swords = DualSwords();
        Assert.That(swords.PrimaryStyle, Is.EqualTo(WeaponStyle.DualWield));
        Assert.That(SkillTree.CanLearn(dualWield, build, swords, 6), Is.False);
        Assert.That(Req(dualWield, build, swords, 6, RequirementKind.Style).Met, Is.False);
        Assert.That(SkillTree.CanLearn(SkillTree.Find(Skill.Spin), build, swords, 6), Is.False);

        var cross = SkillTree.Find(Skill.DualCross);
        Assert.That(Req(cross, build, swords, 6, RequirementKind.DualWield).Met, Is.False);
        Assert.That(SkillTree.CanLearn(cross, build, swords, 6), Is.False, "needs the Dual Wield passive first");
        Assert.That(SkillTree.Learn(dualWield, build, new Inventory(), 6), Is.True);
        Assert.That(Req(cross, build, swords, 6, RequirementKind.DualWield).Met, Is.True);
        Assert.That(SkillTree.CanLearn(cross, build, swords, 6), Is.True);
        Assert.That(SkillTree.CanLearn(cross, build, new Inventory(), 6), Is.False, "the sword pair must be held");
    }

    [Test]
    public void NoPointsNoLearning()
    {
        var build = new CharacterBuild();
        var bag = new Inventory();
        var dash = SkillTree.Find(Skill.Dash);
        Assert.That(build.Learn(PassiveAbility.Vitality, 2), Is.True);
        Assert.That(build.SkillPoints(2), Is.Zero);
        Assert.That(Req(dash, build, bag, 2, RequirementKind.Points).Met, Is.False);
        Assert.That(Req(dash, build, bag, 2, RequirementKind.Level).Met, Is.True);
        Assert.That(SkillTree.CanLearn(dash, build, bag, 2), Is.False);
        Assert.That(SkillTree.Learn(dash, build, bag, 2), Is.False);
    }

    [Test]
    public void RequirementsListOnlyWhatApplies()
    {
        var build = new CharacterBuild();
        var bag = new Inventory();
        Assert.That(Kinds(Skill.Dash), Is.EqualTo(new[] { RequirementKind.Style, RequirementKind.Level, RequirementKind.Points }));
        Assert.That(Kinds(Skill.DualCross), Is.EqualTo(new[]
            { RequirementKind.Style, RequirementKind.Level, RequirementKind.DualWield, RequirementKind.Points }));
        Assert.That(Kinds(Skill.Power), Is.EqualTo(new[]
            { RequirementKind.Style, RequirementKind.Level, RequirementKind.Parent, RequirementKind.Points }));

        var guardBreak = Req(SkillTree.Find(Skill.GuardBreak), build, bag, 5, RequirementKind.Mastery);
        Assert.That(guardBreak.Value, Is.EqualTo(CharacterBuild.GuardBreakMastery));
        Assert.That(guardBreak.Met, Is.False);
        foreach (var (passive, mastery) in new[]
            { (PassiveAbility.VanguardDiscipline, 8), (PassiveAbility.DualWield, 12), (PassiveAbility.MeasuredBreath, 16),
              (PassiveAbility.KatanaEdge, 12), (PassiveAbility.Afterimage, 16) })
            Assert.That(Req(SkillTree.Find(passive), build, bag, 10, RequirementKind.Mastery).Value, Is.EqualTo(mastery), passive.ToString());

        var level = Req(SkillTree.Find(Skill.SilverLine), build, bag, 6, RequirementKind.Level);
        Assert.That((level.Value, level.Met), Is.EqualTo((7, false)));
        for (int hit = 0; hit < CharacterBuild.GuardBreakMastery; hit++) build.AwardMastery();
        Assert.That(Req(SkillTree.Find(Skill.GuardBreak), build, bag, 5, RequirementKind.Mastery).Met, Is.True);

        IEnumerable<RequirementKind> Kinds(Skill skill) =>
            SkillTree.Requirements(SkillTree.Find(skill), new CharacterBuild(), new Inventory(), 5).Select(r => r.Kind);
    }

    [Test]
    public void SkippedParentFromAnOldSaveStaysLearned()
    {
        var saved = new BuildSnapshot { Learned = 1 << (int)Skill.MoonReturn, Active = new[] { -1, -1, -1, -1 } };
        Assert.That(CharacterBuild.TryRestore(saved, 5, out var build), Is.True);
        var bag = Wielding(ItemId.GuardKatana);
        var petalStep = SkillTree.Find(Skill.PetalStep);

        Assert.That(SkillTree.Find(Skill.MoonReturn).IsLearned(build), Is.True);
        Assert.That(SkillTree.LearnedCount(WeaponStyle.Katana, build), Is.EqualTo(1));
        Assert.That(SkillTree.CanLearn(petalStep, build, bag, 5), Is.False, "its own parent, the katana root, is still missing");
        Assert.That(SkillTree.Learn(SkillTree.Find(Skill.KatanaDraw), build, bag, 5), Is.True);
        Assert.That(SkillTree.CanLearn(petalStep, build, bag, 5), Is.True);
        Assert.That(petalStep.IsLearned(build), Is.False);
    }

    [Test]
    public void FamilyPassiveListsTheStyleRootWhenAnOldSaveSkippedIt()
    {
        var saved = new BuildSnapshot
            { KatanaMastery = CharacterBuild.FamilyPassiveMastery, Passives = 1 << (int)PassiveAbility.PaperSilk, Active = new[] { -1, -1, -1, -1 } };
        Assert.That(CharacterBuild.TryRestore(saved, 6, out var build), Is.True);
        var bag = Wielding(ItemId.GuardKatana);
        var edge = SkillTree.Find(PassiveAbility.KatanaEdge);
        var draw = SkillTree.Find(Skill.KatanaDraw);

        var parents = ParentRows(edge);
        Assert.That(parents.Select(r => r.Node), Is.EqualTo(new[] { SkillTree.Find(PassiveAbility.PaperSilk), draw }));
        Assert.That(parents.Select(r => r.Met), Is.EqualTo(new[] { true, false }));
        Assert.That(SkillTree.CanLearn(edge, build, bag, 6), Is.False, "CharacterBuild wants the root: the missing row says so");

        Assert.That(SkillTree.Learn(draw, build, bag, 6), Is.True);
        Assert.That(ParentRows(edge).Select(r => r.Met), Is.EqualTo(new[] { true, true }));
        Assert.That(SkillTree.CanLearn(edge, build, bag, 6), Is.True);

        Assert.That(ParentRows(SkillTree.Find(PassiveAbility.PaperSilk)).Count, Is.EqualTo(1), "its parent is the root: one row");
        Assert.That(ParentRows(SkillTree.Find(Skill.MoonReturn)).Count, Is.EqualTo(1), "only the six family passives add the root");

        List<Requirement> ParentRows(SkillNode node) =>
            SkillTree.Requirements(node, build, bag, 6).Where(r => r.Kind == RequirementKind.Parent).ToList();
    }

    [Test]
    public void LearnSpendsAPointAndUsesTheFirstFreeSlot()
    {
        var build = new CharacterBuild();
        var bag = new Inventory();
        Assert.That(build.SkillPoints(4), Is.EqualTo(3));
        Assert.That(SkillTree.Learn(SkillTree.Find(Skill.Dash), build, bag, 4), Is.True);
        Assert.That(SkillTree.Learn(SkillTree.Find(Skill.Spin), build, bag, 4), Is.True);
        Assert.That(build.Knows(Skill.Spin), Is.True);
        Assert.That(build.SkillPoints(4), Is.EqualTo(1));
        Assert.That(build.ActiveSkill(0), Is.EqualTo(Skill.Dash));
        Assert.That(build.ActiveSkill(1), Is.EqualTo(Skill.Spin));

        Assert.That(SkillTree.Learn(SkillTree.Find(PassiveAbility.VanguardDiscipline), build, bag, 4), Is.False, "mastery 8 is missing");
        Assert.That(SkillTree.Learn(SkillTree.Find(Skill.Spin), build, bag, 4), Is.False, "already learned");
        Assert.That(build.SkillPoints(4), Is.EqualTo(1));
    }

    static void AssertSpot(Skill skill, int row, float column)
    {
        var node = SkillTree.Find(skill);
        Assert.That(node.Row, Is.EqualTo(row), skill.ToString());
        Assert.That(node.Column, Is.EqualTo(column).Within(1e-4f), skill.ToString());
    }

    static Requirement Req(SkillNode node, CharacterBuild build, Inventory bag, int level, RequirementKind kind) =>
        SkillTree.Requirements(node, build, bag, level).Single(r => r.Kind == kind);

    static Inventory Wielding(ItemId weapon)
    {
        var bag = new Inventory();
        Assert.That(bag.TryAdd(weapon), Is.True);
        Assert.That(bag.Equip(0), Is.True);
        return bag;
    }

    static Inventory DualSwords()
    {
        var bag = new Inventory();
        Assert.That(bag.TryAdd(ItemId.IronSword), Is.True);
        Assert.That(bag.Equip(0, EquipmentSlot.OffHand, allowDual: true), Is.True);
        return bag;
    }
}
