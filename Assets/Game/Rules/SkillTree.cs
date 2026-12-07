using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>One skill or passive in a style's tree. Exactly one of Skill and Passive is set.</summary>
    public sealed class SkillNode
    {
        readonly List<SkillNode> children = new();

        public Skill? Skill { get; }
        public PassiveAbility? Passive { get; }
        /// <summary>The style that must be held to learn this node (the Dual Wield passive belongs to OneHanded).</summary>
        public WeaponStyle Style { get; }
        public SkillNode Parent { get; }
        public IReadOnlyList<SkillNode> Children => children;
        /// <summary>Distance from the root, which is row 0.</summary>
        public int Row { get; }
        /// <summary>Leaves take the next whole column, parents sit midway between their first and last child.</summary>
        public float Column { get; internal set; }

        internal SkillNode(Skill? skill, PassiveAbility? passive, WeaponStyle style, SkillNode parent)
        {
            Skill = skill;
            Passive = passive;
            Style = style;
            Parent = parent;
            Row = parent == null ? 0 : parent.Row + 1;
            parent?.children.Add(this);
        }

        public bool IsLearned(CharacterBuild build) => Skill is { } skill ? build.Knows(skill) : build.Knows(Passive.Value);
    }

    public enum RequirementKind { Style, Level, Mastery, Parent, DualWield, Points }

    /// <summary>Value is the style, level, mastery or points needed. Parent and DualWield carry no number; a Parent row names its node.</summary>
    public readonly struct Requirement
    {
        public RequirementKind Kind { get; }
        public int Value { get; }
        public bool Met { get; }
        /// <summary>The skill a Parent row asks for: the direct parent, or the style's root for a family passive. Null for the other kinds.</summary>
        public SkillNode Node { get; }

        internal Requirement(RequirementKind kind, int value, bool met, SkillNode node = null)
        {
            Kind = kind;
            Value = value;
            Met = met;
            Node = node;
        }
    }

    /// <summary>
    /// The skill path: every style's skills and passives as a tree with one parent each (spec "Ağaçların yapısı").
    /// Parent and held-style checks live only here, so saves and CharacterBuild keep their older, looser rules.
    /// </summary>
    public static class SkillTree
    {
        static readonly Dictionary<WeaponStyle, List<SkillNode>> trees = new();
        static readonly Dictionary<Skill, SkillNode> bySkill = new();
        static readonly Dictionary<PassiveAbility, SkillNode> byPassive = new();

        public static IReadOnlyList<WeaponStyle> Styles { get; } = new[]
        {
            WeaponStyle.OneHanded, WeaponStyle.DualWield, WeaponStyle.Greatsword, WeaponStyle.Katana,
            WeaponStyle.Rapier, WeaponStyle.Dagger, WeaponStyle.Shield,
        };

        static SkillTree()
        {
            const WeaponStyle one = WeaponStyle.OneHanded;
            var dash = Node(one, null, Skill.Dash);
            var spin = Node(one, dash, Skill.Spin);
            Node(one, spin, Skill.Power);
            Node(one, spin, Skill.GuardBreak);
            var cut = Node(one, dash, Skill.VanguardCut);
            Node(one, Node(one, cut, Skill.TurningGuard), Skill.SilverLine);
            var discipline = Node(one, dash, PassiveAbility.VanguardDiscipline);
            Node(one, Node(one, discipline, PassiveAbility.DualWield), PassiveAbility.MeasuredBreath);
            Plant(dash);

            Family(WeaponStyle.DualWield, Skill.DualCross, Skill.ScissorDash, Skill.ReversalWeave, Skill.TwinTempest,
                PassiveAbility.MatchedTempo, PassiveAbility.DualRhythm, PassiveAbility.ClosingPair);
            Family(WeaponStyle.Greatsword, Skill.GreatCleave, Skill.IronDescent, Skill.FractureMarch, Skill.CrownSweep,
                PassiveAbility.HammerWeight, PassiveAbility.GreatPoise, PassiveAbility.StoneIntent);
            Family(WeaponStyle.Katana, Skill.KatanaDraw, Skill.PetalStep, Skill.MoonReturn, Skill.EchoBlossom,
                PassiveAbility.PaperSilk, PassiveAbility.KatanaEdge, PassiveAbility.Afterimage);
            Family(WeaponStyle.Rapier, Skill.RapierThrust, Skill.QuillLunge, Skill.NeedleRiposte, Skill.PiercingTempo,
                PassiveAbility.LongMeasure, PassiveAbility.RapierPrecision, PassiveAbility.ExactPoint);
            Family(WeaponStyle.Dagger, Skill.DaggerFlurry, Skill.ShadeStep, Skill.ViperFan, Skill.TwinFang,
                PassiveAbility.SoftLanding, PassiveAbility.DaggerEdge, PassiveAbility.DeepFang);
            Family(WeaponStyle.Shield, Skill.ShieldBash, Skill.RampartMarch, Skill.AegisPulse, Skill.LastBastion,
                PassiveAbility.TowerFooting, PassiveAbility.ShieldGuard, PassiveAbility.GuardedResolve);
        }

        /// <summary>Root first, then depth first in child order. Children are created, so listed, in spec order.</summary>
        public static IReadOnlyList<SkillNode> Nodes(WeaponStyle style) => trees[style];

        public static SkillNode Find(Skill skill) => bySkill.GetValueOrDefault(skill);

        /// <summary>Null for the general passives (Vitality, Footwork, Focus), which belong to no tree.</summary>
        public static SkillNode Find(PassiveAbility passive) => byPassive.GetValueOrDefault(passive);

        public static IReadOnlyList<Requirement> Requirements(SkillNode node, CharacterBuild build, Inventory inventory, int level)
        {
            var list = new List<Requirement>(6)
            {
                new(RequirementKind.Style, (int)node.Style, inventory.SupportsStyle(node.Style)),
            };
            int unlock = node.Skill is { } skill ? Progression.UnlockLevel(skill) : CharacterBuild.PassiveUnlockLevel(node.Passive.Value);
            list.Add(new(RequirementKind.Level, unlock, level >= unlock));

            int mastery = node.Skill == Skill.GuardBreak ? CharacterBuild.GuardBreakMastery :
                node.Passive is { } passive ? CharacterBuild.PassiveMasteryRequired(passive) : 0;
            if (mastery > 0) list.Add(new(RequirementKind.Mastery, mastery, build.MasteryFor(node.Style) >= mastery));

            if (node.Parent != null)
            {
                list.Add(new(RequirementKind.Parent, 0, node.Parent.IsLearned(build), node.Parent));
                // CharacterBuild also wants the style's root skill for a family passive, even when an old save skipped it
                var top = trees[node.Style][0];
                if (top != node.Parent && node.Passive is { } family && NeedsRoot(family))
                    list.Add(new(RequirementKind.Parent, 0, top.IsLearned(build), top));
            }
            if (node.Skill == Skill.DualCross) list.Add(new(RequirementKind.DualWield, 0, build.Knows(PassiveAbility.DualWield)));
            list.Add(new(RequirementKind.Points, 1, build.SkillPoints(level) > 0));
            return list;
        }

        static bool NeedsRoot(PassiveAbility passive) => passive is PassiveAbility.GreatPoise or PassiveAbility.KatanaEdge or
            PassiveAbility.RapierPrecision or PassiveAbility.DaggerEdge or PassiveAbility.ShieldGuard or PassiveAbility.DualRhythm;

        public static bool CanLearn(SkillNode node, CharacterBuild build, Inventory inventory, int level)
        {
            foreach (var requirement in Requirements(node, build, inventory, level))
                if (!requirement.Met) return false;
            return node.Skill is { } skill ? build.CanLearn(skill, level) : build.CanLearn(node.Passive.Value, level);
        }

        public static bool Learn(SkillNode node, CharacterBuild build, Inventory inventory, int level) =>
            CanLearn(node, build, inventory, level) &&
            (node.Skill is { } skill ? build.Learn(skill, level) : build.Learn(node.Passive.Value, level));

        public static int LearnedCount(WeaponStyle style, CharacterBuild build)
        {
            int count = 0;
            foreach (var node in trees[style])
                if (node.IsLearned(build)) count++;
            return count;
        }

        static SkillNode Node(WeaponStyle style, SkillNode parent, Skill skill) => new(skill, null, style, parent);
        static SkillNode Node(WeaponStyle style, SkillNode parent, PassiveAbility passive) => new(null, passive, style, parent);

        /// <summary>Root, an active branch of three, then (created last, so rightmost) a passive branch of three.</summary>
        static void Family(WeaponStyle style, Skill root, Skill first, Skill second, Skill third,
            PassiveAbility basic, PassiveAbility family, PassiveAbility master)
        {
            var top = Node(style, null, root);
            Node(style, Node(style, Node(style, top, first), second), third);
            Node(style, Node(style, Node(style, top, basic), family), master);
            Plant(top);
        }

        static void Plant(SkillNode root)
        {
            var order = new List<SkillNode>();
            int nextLeaf = 0;
            Place(root, order, ref nextLeaf);
            trees[root.Style] = order;
        }

        static void Place(SkillNode node, List<SkillNode> order, ref int nextLeaf)
        {
            order.Add(node);
            if (node.Skill is { } skill) bySkill[skill] = node;
            else byPassive[node.Passive.Value] = node;
            if (node.Children.Count == 0)
            {
                node.Column = nextLeaf++;
                return;
            }
            foreach (var child in node.Children) Place(child, order, ref nextLeaf);
            node.Column = (node.Children[0].Column + node.Children[node.Children.Count - 1].Column) / 2f;
        }
    }
}
