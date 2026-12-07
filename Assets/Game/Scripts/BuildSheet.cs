using System;
using System.Linq;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

// The build rules own allocations. This sheet (the Character tab) shows and invokes stat and general passive spending; weapon skills, slots and
// family passives are the Skill Path's (SkillPathPanel).
sealed class BuildSheet
{
    static readonly (HeroAttribute Id, string Name, string Detail)[] Attributes =
    {
        (HeroAttribute.Strength, "Güç", "+1 saldırı"),
        (HeroAttribute.Agility, "Çeviklik", "+%1 kritik ve saldırı hızı"),
        (HeroAttribute.Vitality, "Dayanıklılık", "+5 azami can"),
    };
    internal static readonly (PassiveAbility Id, string Name, string Detail)[] Passives = new[]
    {
        (PassiveAbility.Vitality, "Canlılık", "+15 azami can"),
        (PassiveAbility.Footwork, "Hafif Adım", "Kaçış daha erken hazırlanır"),
        (PassiveAbility.Focus, "Odak", "+%4 kritik şansı"),
        (PassiveAbility.GreatPoise, "Dengeli Duruş", "+2 hasar azaltma"),
        (PassiveAbility.KatanaEdge, "Keskin Sezgi", "+%4 kritik şansı"),
        (PassiveAbility.RapierPrecision, "Hassas Uç", "+%4 kritik şansı"),
        (PassiveAbility.DaggerEdge, "İkinci Kesik", "Hançer kesişlerine +%25 hasar"),
        (PassiveAbility.ShieldGuard, "Sağlam Siper", "+2 hasar azaltma"),
        (PassiveAbility.DualRhythm, "İkili Ritim", "+%6 saldırı hızı"),
        (PassiveAbility.DualWield, "Çift Kılıç", "İkinci ele tek elli kılıç takmayı açar"),
    }.Concat(WeaponSkillCatalog.Passives.Select(definition => (definition.Id, definition.Name, definition.Detail))).ToArray();
    static readonly (PassiveAbility Id, string Name, string Detail)[] General =
        Passives.Where(passive => CharacterBuild.PassiveStyle(passive.Id) == null).ToArray(); // the rest are tree nodes (SkillPathPanel)

    readonly (Button button, Label title, Label detail)[] stats = new (Button, Label, Label)[Attributes.Length];
    readonly (Button button, Label title, Label detail)[] passives = new (Button, Label, Label)[General.Length];
    readonly Label statPoints, skillPoints;

    public BuildSheet(VisualElement sheet, Action changed)
    {
        statPoints = sheet.Q<Label>("buildStatPoints");
        skillPoints = sheet.Q<Label>("buildSkillPoints");
        var statList = sheet.Q("buildStats");
        for (int i = 0; i < Attributes.Length; i++)
        {
            var attribute = Attributes[i];
            stats[i] = AddItem(statList, $"buildStat{attribute.Id}", () =>
            {
                var progress = Session.Progression;
                if (progress.Build.Spend(attribute.Id, progress.Level)) changed();
            });
        }

        var passiveList = sheet.Q("buildPassive");
        for (int i = 0; i < General.Length; i++)
        {
            var passive = General[i];
            passives[i] = AddItem(passiveList, $"buildPassive{passive.Id}", () =>
            {
                var progress = Session.Progression;
                if (progress.Build.Learn(passive.Id, progress.Level)) changed();
            });
        }
    }

    public void Refresh()
    {
        var progress = Session.Progression;
        var build = progress.Build;
        int level = progress.Level;
        int points = build.StatPoints(level);
        statPoints.text = $"Stat puanı {points}";
        skillPoints.text = $"Genel ağaç · Beceri puanı {build.SkillPoints(level)}";

        for (int i = 0; i < stats.Length; i++)
        {
            var (id, name, detail) = Attributes[i];
            SetItem(stats[i], $"{name}  {build.Attribute(id)}  +", detail, points > 0, false);
        }

        for (int i = 0; i < passives.Length; i++)
        {
            var (id, name, detail) = General[i];
            bool learned = build.Knows(id);
            bool eligible = build.CanLearn(id, level);
            string state = learned ? "Öğrenildi" : eligible ? "Öğren" : $"Sv {CharacterBuild.PassiveUnlockLevel(id)} · 1 puan";
            SetItem(passives[i], $"{name}  ·  {state}", detail, !learned && eligible, learned);
        }
    }

    static void SetItem((Button button, Label title, Label detail) element, string title, string detail, bool enabled, bool highlighted)
    {
        element.title.text = title;
        element.detail.text = detail;
        element.button.SetEnabled(enabled);
        element.button.EnableInClassList("menu-item--on", highlighted);
    }

    static (Button, Label, Label) AddItem(VisualElement parent, string name, Action click)
    {
        var button = MakeButton(name, "build-item", click);
        var title = new Label { pickingMode = PickingMode.Ignore };
        title.AddToClassList("build-item-title");
        var detail = new Label { pickingMode = PickingMode.Ignore };
        detail.AddToClassList("build-note");
        button.Add(title);
        button.Add(detail);
        parent.Add(button);
        return (button, title, detail);
    }

    internal static Button MakeButton(string name, string style, Action clicked)
    {
        var button = new Button(clicked) { name = name, focusable = false };
        button.AddToClassList("menu-item");
        button.AddToClassList(style);
        return button;
    }

    internal static bool TrySkillIcon(Skill skill, out Texture2D icon)
    {
        if (WeaponSkillCatalog.Find(skill) is { } definition)
        {
            icon = WeaponSkillIcon.Get(definition.Style, definition.Rank);
            return true;
        }
        icon = null;
        return false;
    }

    public static string SkillLabel(Skill skill) => WeaponSkillCatalog.Find(skill) is { } definition ? definition.Name : skill switch
    {
        Skill.Dash => "Atılma",
        Skill.Spin => "Dönüş Vuruşu",
        Skill.Power => "Güçlü Darbe",
        Skill.GuardBreak => "Savunma Kırıcı",
        Skill.GreatCleave => "Ağır Süpürüş",
        Skill.KatanaDraw => "Çekme Kesimi",
        Skill.RapierThrust => "İleri Dürtüş",
        Skill.DaggerFlurry => "Seri Kesik",
        Skill.ShieldBash => "Kalkan Darbesi",
        Skill.DualCross => "Çapraz Kesim",
        _ => "",
    };
}
