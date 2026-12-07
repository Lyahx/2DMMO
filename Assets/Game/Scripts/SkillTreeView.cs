using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

// The tree page's canvas: a button per node in its auto-laid (Column, Row) cell and the lines from each parent behind them
// (Painter2D). SkillPathPanel owns the selection and the detail panel; this only draws and reports clicks.
public sealed class SkillTreeView
{
    // One cell holds the ring, the name and the "sv 5" line. 56 leaves room for a two-line name.
    public const float ColumnWidth = 54f, RowHeight = 56f;
    const float Ring = 24f; // the ring's box in Hud.uss (.sp-node-ring), which a line's end is centred on
    static readonly Color Gold = new Color32(255, 214, 120, 255), Dim = new Color32(74, 68, 88, 255);

    readonly VisualElement canvas;
    readonly Action<SkillNode> pick;
    readonly List<(SkillNode node, Button button)> nodes = new();
    readonly HashSet<SkillNode> lit = new(); // nodes whose line from the parent is gold

    public SkillTreeView(VisualElement canvas, Action<SkillNode> pick)
    {
        this.canvas = canvas;
        this.pick = pick;
        canvas.generateVisualContent += Draw;
    }

    /// <summary>The line from the node's parent is gold while the parent is learned.</summary>
    public bool LineLit(SkillNode node) => lit.Contains(node);

    public void Show(WeaponStyle style, CharacterBuild build, Inventory bag, int level)
    {
        canvas.Clear();
        nodes.Clear();
        lit.Clear();
        float columns = 0, rows = 0;
        foreach (var node in SkillTree.Nodes(style))
        {
            var button = new Button { name = node.Skill is { } skill ? "spSkill" + skill : "spPassive" + node.Passive, focusable = false };
            button.AddToClassList("sp-node");
            if (node.Passive != null) button.AddToClassList("sp-node--passive");
            if (node.Passive == PassiveAbility.DualWield) button.AddToClassList("sp-node--unlocks-style");
            button.clicked += () => pick(node);
            button.style.left = node.Column * ColumnWidth;
            button.style.top = node.Row * RowHeight;
            button.style.width = ColumnWidth;
            button.style.height = RowHeight;
            AddFace(button, node);
            AddLabel(button, "sp-node-name", NodeName(node));
            AddLabel(button, "sp-node-req", Brief(SkillTree.Requirements(node, build, bag, level)));
            canvas.Add(button);
            nodes.Add((node, button));
            columns = Mathf.Max(columns, node.Column + 1);
            rows = Mathf.Max(rows, node.Row + 1);
        }
        // the canvas keeps its full size so the ScrollView around it scrolls instead of squeezing the nodes
        canvas.style.width = columns * ColumnWidth;
        canvas.style.height = rows * RowHeight;
        canvas.MarkDirtyRepaint();
    }

    public void Refresh(CharacterBuild build, Inventory bag, int level, SkillNode selected)
    {
        bool moved = false;
        foreach (var (node, button) in nodes)
        {
            bool learned = node.IsLearned(build), can = SkillTree.CanLearn(node, build, bag, level); // can: points, style and parents too
            button.EnableInClassList("sp-node--learned", learned);
            button.EnableInClassList("sp-node--available", can);
            button.EnableInClassList("sp-node--locked", !learned && !can);
            button.EnableInClassList("sp-node--selected", node == selected);
            if (node.Parent != null && node.Parent.IsLearned(build) != lit.Contains(node))
            {
                if (!lit.Remove(node)) lit.Add(node);
                moved = true;
            }
        }
        if (moved) canvas.MarkDirtyRepaint();
    }

    internal static string NodeName(SkillNode node) =>
        node.Skill is { } skill ? BuildSheet.SkillLabel(skill) : Array.Find(BuildSheet.Passives, p => p.Id == node.Passive).Name;

    internal static string PassiveDetail(PassiveAbility passive) => Array.Find(BuildSheet.Passives, p => p.Id == passive).Detail;

    // the skill's icon where it has one, else the name's first letter
    static void AddFace(VisualElement button, SkillNode node)
    {
        var ring = Child(button, "sp-node-ring");
        if (node.Skill is { } skill && BuildSheet.TrySkillIcon(skill, out var icon))
            Child(ring, "sp-node-icon").style.backgroundImage = new StyleBackground(icon);
        else
            AddLabel(ring, "sp-node-glyph", NodeName(node).Substring(0, 1));
    }

    static string Brief(IReadOnlyList<Requirement> requirements)
    {
        int level = 0, mastery = 0;
        foreach (var requirement in requirements)
        {
            if (requirement.Kind == RequirementKind.Level) level = requirement.Value;
            else if (requirement.Kind == RequirementKind.Mastery) mastery = requirement.Value;
        }
        return mastery > 0 ? $"sv {level} · ust {mastery}" : $"sv {level}";
    }

    static VisualElement Child(VisualElement parent, string className)
    {
        var child = new VisualElement { pickingMode = PickingMode.Ignore };
        child.AddToClassList(className);
        parent.Add(child);
        return child;
    }

    static void AddLabel(VisualElement parent, string className, string text)
    {
        var label = new Label(text) { pickingMode = PickingMode.Ignore };
        label.AddToClassList(className);
        parent.Add(label);
    }

    static Vector2 Center(SkillNode node) => new((node.Column + 0.5f) * ColumnWidth, node.Row * RowHeight + Ring / 2f);

    // Dim lines first, gold over them: where two lines share a stretch the gold one shows
    void Draw(MeshGenerationContext context)
    {
        var painter = context.painter2D;
        painter.lineWidth = 2f;
        foreach (bool gold in new[] { false, true })
        {
            painter.strokeColor = gold ? Gold : Dim;
            painter.BeginPath();
            foreach (var (node, _) in nodes)
            {
                if (node.Parent == null || lit.Contains(node) != gold) continue;
                var from = Center(node.Parent);
                var to = Center(node);
                float bend = (to.y - from.y) / 2f; // an S: leaves the parent downwards, arrives at the child from above
                painter.MoveTo(from);
                painter.BezierCurveTo(from + new Vector2(0f, bend), to - new Vector2(0f, bend), to);
            }
            painter.Stroke();
        }
    }
}
