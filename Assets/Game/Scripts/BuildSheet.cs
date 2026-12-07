using System;
using System.Linq;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

// The build rules own allocations. This sheet shows and invokes their operations.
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
    static readonly Skill[] Skills = new[] { Skill.Dash, Skill.Spin, Skill.GuardBreak, Skill.Power, Skill.GreatCleave,
        Skill.KatanaDraw, Skill.RapierThrust, Skill.DaggerFlurry, Skill.ShieldBash, Skill.DualCross }
        .Concat(WeaponSkillCatalog.All.Select(definition => definition.Id)).ToArray();
    const int SlotCount = CharacterBuild.ActiveSlotCount;

    readonly (Button button, Label title, Label detail)[] stats = new (Button, Label, Label)[Attributes.Length];
    readonly (Button button, Label title, Label detail)[] passives = new (Button, Label, Label)[Passives.Length];
    readonly (Button button, Label title, Label detail)[] skills = new (Button, Label, Label)[Skills.Length];
    readonly Button[] slots = new Button[SlotCount], clearSlots = new Button[SlotCount];
    readonly Label statPoints, skillPoints, mastery, assignmentHint, weaponTitle;
    readonly VisualElement weaponTabs;
    readonly ScrollView weaponScroll;
    readonly Button mainTab, secondaryTab;
    readonly Action changed;
    Skill? selected;
    bool showingSecondary;
    WeaponStyle? shownStyle;

    public BuildSheet(VisualElement sheet, Action changed)
    {
        this.changed = changed;
        statPoints = sheet.Q<Label>("buildStatPoints");
        skillPoints = sheet.Q<Label>("buildSkillPoints");
        mastery = sheet.Q<Label>("buildMastery");
        weaponTitle = sheet.Q<Label>("buildWeaponTitle");
        assignmentHint = sheet.Q<Label>("buildAssignmentHint");
        weaponTabs = sheet.Q("buildWeaponTabs");
        weaponScroll = sheet.Q<ScrollView>("buildWeaponList");
        mainTab = sheet.Q<Button>("buildMainTree");
        secondaryTab = sheet.Q<Button>("buildSecondaryTree");
        mainTab.clicked += () => ShowSecondary(false);
        secondaryTab.clicked += () => ShowSecondary(true);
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
        var familyPassives = sheet.Q("buildFamilyPassives");
        for (int i = 0; i < Passives.Length; i++)
        {
            var passive = Passives[i];
            var list = CharacterBuild.PassiveStyle(passive.Id) == null ? passiveList : familyPassives;
            passives[i] = AddItem(list, $"buildPassive{passive.Id}", () =>
            {
                var progress = Session.Progression;
                if (progress.Build.Learn(passive.Id, progress.Level)) changed();
            });
        }

        var skillList = sheet.Q("buildSkills");
        for (int i = 0; i < Skills.Length; i++)
        {
            var skill = Skills[i];
            skills[i] = AddItem(skillList, $"buildSkill{skill}", () => Select(skill));
            if (TrySkillIcon(skill, out var icon))
            {
                var glyph = new VisualElement { pickingMode = PickingMode.Ignore };
                glyph.AddToClassList("build-skill-glyph");
                glyph.style.backgroundImage = new StyleBackground(icon);
                skills[i].button.Add(glyph);
                skills[i].button.AddToClassList("build-item--skill-glyph");
            }
            if (skill == Skill.GuardBreak) skills[i].button.AddToClassList("build-dependent");
        }

        var assignments = sheet.Q("buildAssignments");
        for (int i = 0; i < SlotCount; i++)
        {
            int slot = i;
            var area = new VisualElement();
            area.AddToClassList("build-slot");
            slots[i] = MakeButton($"buildAssign{i + 1}", "build-key", () => Assign(slot));
            clearSlots[i] = MakeButton($"buildClear{i + 1}", "build-clear", () => Clear(slot));
            clearSlots[i].text = "×";
            clearSlots[i].tooltip = $"{i + 1}. yuvayı boşalt";
            area.Add(slots[i]);
            area.Add(clearSlots[i]);
            assignments.Add(area);
        }
    }

    public void Deselect() => selected = null;

    void ShowSecondary(bool visible)
    {
        showingSecondary = visible;
        Deselect();
        Refresh();
    }

    void Select(Skill skill)
    {
        var progress = Session.Progression;
        bool learned = !progress.Build.Knows(skill) && progress.Build.Learn(skill, progress.Level);
        if (!progress.Build.Knows(skill)) return;
        selected = selected == skill ? null : skill;
        if (learned) changed();
        else Refresh();
    }

    void Assign(int slot)
    {
        var build = Session.Progression.Build;
        if (selected is not Skill skill || build.ActiveSkill(slot) == skill || !build.Assign(slot, skill)) return;
        selected = null;
        changed();
    }

    void Clear(int slot)
    {
        var build = Session.Progression.Build;
        if (build.ActiveSkill(slot) == null || !build.Assign(slot, null)) return;
        changed();
    }

    public void Refresh()
    {
        var progress = Session.Progression;
        var build = progress.Build;
        var inventory = Session.Inventory;
        var offHandStyle = inventory.SecondaryStyle;
        if (!offHandStyle.HasValue) showingSecondary = false;
        weaponTabs.style.display = offHandStyle.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
        mainTab.EnableInClassList("menu-item--on", !showingSecondary);
        secondaryTab.EnableInClassList("menu-item--on", showingSecondary);
        var equippedStyle = showingSecondary ? offHandStyle.Value : inventory.PrimaryStyle;
        if (shownStyle != equippedStyle)
        {
            shownStyle = equippedStyle;
            weaponScroll.scrollOffset = Vector2.zero;
        }
        if (selected is Skill selection && (!build.Knows(selection) || CharacterBuild.SkillStyle(selection) != equippedStyle)) Deselect();
        int level = progress.Level;
        int points = build.StatPoints(level);
        statPoints.text = $"Stat puanı {points}";
        skillPoints.text = $"Beceri puanı {build.SkillPoints(level)}";
        weaponTitle.text = equippedStyle switch
        {
            WeaponStyle.Greatsword => "İki elli büyük kılıç",
            WeaponStyle.Katana => "Katana",
            WeaponStyle.Rapier => "Raşpiyer",
            WeaponStyle.Dagger => "Hançer",
            WeaponStyle.Shield => "Kalkan",
            WeaponStyle.DualWield => "Çift kılıç",
            _ => "Tek elli kılıç",
        };
        mastery.text = $"Ustalık {build.MasteryFor(equippedStyle)}";

        for (int i = 0; i < stats.Length; i++)
        {
            var (id, name, detail) = Attributes[i];
            SetItem(stats[i], $"{name}  {build.Attribute(id)}  +", detail, points > 0, false);
        }

        for (int i = 0; i < passives.Length; i++)
        {
            var (id, name, detail) = Passives[i];
            var passiveStyle = CharacterBuild.PassiveStyle(id);
            passives[i].button.style.display = passiveStyle == null || passiveStyle == equippedStyle ? DisplayStyle.Flex : DisplayStyle.None;
            bool learned = build.Knows(id);
            bool eligible = build.CanLearn(id, level);
            string state = learned ? "Öğrenildi" : eligible ? "Öğren" : $"Sv {CharacterBuild.PassiveUnlockLevel(id)} · 1 puan";
            if (!learned && !eligible)
            {
                int requiredMastery = CharacterBuild.PassiveMasteryRequired(id);
                if (requiredMastery > 0) detail += $" · {requiredMastery} ustalık";
                if (passiveStyle == WeaponStyle.DualWield && !build.Knows(PassiveAbility.DualWield))
                    detail += " · Çift Kılıç eğitimi";
            }
            SetItem(passives[i], $"{name}  ·  {state}", detail, !learned && eligible, learned);
        }

        for (int i = 0; i < skills.Length; i++)
        {
            Skill skill = Skills[i];
            skills[i].button.style.display = CharacterBuild.SkillStyle(skill) == equippedStyle ? DisplayStyle.Flex : DisplayStyle.None;
            bool learned = build.Knows(skill);
            bool eligible = build.CanLearn(skill, level);
            string state = learned ? "Öğrenildi" : eligible ? "Öğren" : $"Sv {Progression.UnlockLevel(skill)} · 1 puan";
            string detail = WeaponSkillCatalog.Find(skill) is { } definition ?
                $"{definition.Detail} · {definition.Cooldown:0.#} sn temel bekleme" :
                skill switch
            {
                Skill.Dash => "İleri atıl ve vur",
                Skill.Spin => "Çevrendeki düşmanlara vur",
                Skill.Power => "Hazırlık sonrası güçlü darbe",
                Skill.GreatCleave => "Geniş yayda ağır darbe ve sersemletme",
                Skill.KatanaDraw => "Öne adım ve hızlı çekme darbesi",
                Skill.RapierThrust => "İleri adım ve uzun menzilli dürtme",
                Skill.DaggerFlurry => "Peş peşe iki hançer darbesi",
                Skill.ShieldBash => "Önden gelen darbeyi blokla ve sersemlet",
                Skill.DualCross => "İki kılıçla arka arkaya kes",
                _ => learned ? "Geniş ve ağır vuruş" : $"Dönüş Vuruşu + {CharacterBuild.GuardBreakMastery} ustalık",
            };
            if (!learned && !eligible && CharacterBuild.SkillStyle(skill) == WeaponStyle.DualWield &&
                !build.Knows(PassiveAbility.DualWield))
                detail += " · Çift Kılıç eğitimi";
            SetItem(skills[i], $"{SkillLabel(skill)}  ·  {state}", detail, learned || eligible, selected == skill);
        }

        assignmentHint.text = selected is Skill active ? $"{SkillLabel(active)} için bir yuva seç." : "Öğrenilen bir beceriyi seç, sonra yuvasına tıkla.";
        for (int i = 0; i < slots.Length; i++)
        {
            var assigned = build.ActiveSkill(i);
            string label = assigned is Skill skill ? SkillLabel(skill) : "Boş";
            string shortLabel = assigned is Skill activeSkill && WeaponSkillCatalog.Find(activeSkill) is { } assignedDefinition ?
                assignedDefinition.ShortName : assigned switch
            {
                Skill.Spin => "Dönüş",
                Skill.Power => "Darbe",
                Skill.GuardBreak => "Kırıcı",
                Skill.GreatCleave => "Süpürüş",
                Skill.KatanaDraw => "Çekiş",
                Skill.RapierThrust => "Dürtüş",
                Skill.DaggerFlurry => "Seri",
                Skill.ShieldBash => "Kalkan",
                Skill.DualCross => "Çapraz",
                _ => label,
            };
            slots[i].text = $"{i + 1} {shortLabel}";
            slots[i].tooltip = $"{i + 1}. yuva · {label}";
            slots[i].SetEnabled(selected.HasValue);
            clearSlots[i].SetEnabled(assigned.HasValue);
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

    static Button MakeButton(string name, string style, Action clicked)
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
