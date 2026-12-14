using Game.Rules;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

// Bottom-left health bar with the XP bar and "Sv N" under it, the taken quest's tracker top right (QuestText), cooldowns for
// the roll, four assigned skills and the potion, "P · N puan" beside them while a skill point is unspent, the E hint over
// HeroInteract's target (HeroGather's or HeroCraft's bar in its place while gathering or working at a station), "Seviye N!" and a quest's reward over the hero, a short warning over the slots (Warn), "Kaydedildi" bottom right after a save (Saved), the boss's bar at the top while its fight is on, the death screen (grey, "Yenildin") while HeroRespawn.Lost is set, and the travel's black cover (Travel.Black). Reads HeroCombat every frame, no events. Sizes are art pixels (see Hud.uss); widths and heights are whole pixels so edges stay crisp.
[DefaultExecutionOrder(-200)] // Awake before the UIDocument enables, so it starts on this Hud's own panel copy
public class Hud : MonoBehaviour
{
    const float FlashTime = 0.15f;
    const int FillWidth = 60, CoverHeight = 16, BossFillWidth = 156, GatherFillWidth = 24; // ui_hp_fill (and ui_xp_fill), the slot's icon area, ui_boss_fill, the gather bar
    const float LevelUpHeight = 1.6f, LevelUpRise = 12f; // world units over the feet (above the head), art pixels it rises
    static readonly string[] SlotNames = { "slotDodge", "slotDash", "slotSpin", "slotPower", "slotFourth", "slotPotion" };
    static readonly string[] SkillClasses = { "hud-skill-dash", "hud-skill-spin", "hud-skill-power", "hud-skill-guard",
        "hud-skill-cleave", "hud-skill-draw", "hud-skill-thrust", "hud-skill-flurry", "hud-skill-bash", "hud-skill-cross" };
    const int PotionSlot = 5;

    [SerializeField] HeroCombat hero;
    [SerializeField] Boss boss;
    [SerializeField] DesertGuardian desertBoss;
    [SerializeField] FrostGuardian frostBoss;

    VisualElement fill, xpFill, hint, gatherBar, gatherFill, bossBar, bossFill, fade, defeat, potionIcon, tracker;
    Label potionCount, levelText, hpText, skillPoints, levelUp, warning, saved, reward, questName, questGoal, defeatText, bossName;
    readonly VisualElement[] icons = new VisualElement[SlotNames.Length];
    readonly Skill?[] shownSkills = new Skill?[PotionSlot - 1];
    readonly VisualElement[] covers = new VisualElement[SlotNames.Length], flashes = new VisualElement[SlotNames.Length];
    readonly bool[] wasReady = { true, true, true, true, true, true };
    readonly float[] flashLeft = new float[SlotNames.Length];

    PanelSettings panel; // a runtime copy, so the scale set below never dirties the asset
    HudMap map;
    TitleScreen title;

    /// <summary>Art pixels are 640 x 360 at most; the scale is a whole number (857 px tall: 2x), so pixels stay square and sharp.</summary>
    public static int ScaleFor(int screenHeight) => Mathf.Max(1, screenHeight / 360);

    void Awake()
    {
        var doc = GetComponent<UIDocument>();
        panel = Instantiate(doc.panelSettings);
        doc.panelSettings = panel;
    }

    void OnDestroy() => Destroy(panel);

    // Not OnEnable: on a scene load this runs before the UIDocument's OnEnable has built the tree (order -200).
    void Start() => Attach(GetComponent<UIDocument>().rootVisualElement);

    void Update()
    {
        panel.scale = ScaleFor(Screen.height);
        Refresh(Time.unscaledDeltaTime); // unscaled: a hit-stop must not stretch the flash
    }

    void LateUpdate()
    {
        if (map == null || hero == null) return;
        bool inWorld = hero.Alive && !Travel.Busy && (title == null || !title.IsOpen);
        map.Refresh(hero.transform.position, inWorld, hero.MapPressed && !UiLock.Held,
            tracker != null && tracker.visible ? tracker.layout.yMax : 0f);
    }

    public void Attach(VisualElement root)
    {
        fill = root.Q("hpFill");
        hpText = root.Q<Label>("hpText");
        hint = root.Q("interactHint");
        gatherBar = root.Q("gatherBar");
        gatherFill = root.Q("gatherFill");
        bossBar = root.Q("bossBar");
        bossName = root.Q<Label>("bossName");
        bossFill = root.Q("bossFill");
        fade = root.Q("fade");
        defeat = root.Q("defeat");
        defeatText = root.Q<Label>("defeatText");
        potionIcon = root.Q("iconPotion");
        potionCount = root.Q<Label>("potionCount");
        xpFill = root.Q("xpFill");
        levelText = root.Q<Label>("levelText");
        skillPoints = root.Q<Label>("hudSkillPoints");
        levelUp = root.Q<Label>("levelUp");
        warning = root.Q<Label>("warning");
        saved = root.Q<Label>("saved");
        reward = root.Q<Label>("reward");
        tracker = root.Q("questTracker");
        questName = root.Q<Label>("questName");
        questGoal = root.Q<Label>("questGoal");
        MiniBossTags = root.Q("miniBossTags");
        title = GetComponent<TitleScreen>();
        var layout = MapLayout.ForScene(SceneManager.GetActiveScene().name);
        var mapLayer = root.Q("mapLayer");
        if (layout != null && mapLayer != null) map = new HudMap(mapLayer, layout, SceneManager.GetActiveScene().name);
        for (int i = 0; i < SlotNames.Length; i++)
        {
            var slot = root.Q(SlotNames[i]);
            covers[i] = slot.Q(className: "hud-cover");
            flashes[i] = slot.Q(className: "hud-flash");
            icons[i] = slot.Q(className: "hud-icon");
        }
        System.Array.Clear(shownSkills, 0, shownSkills.Length);
    }

    /// <summary>A short line over the hotbar for WarnSeconds ("Envanter dolu"); a new one replaces it.</summary>
    public void Warn(string text)
    {
        Warning = text;
        WarnLeft = Tuning.WarnSeconds;
    }

    /// <summary>"Kaydedildi" in the bottom right corner for SavedSeconds; SaveGame calls it after every save.</summary>
    public void Saved() => SavedLeft = Tuning.SavedSeconds;

    /// <summary>A handed-in quest's "+50 XP  +40 altın", rising over the hero like "Seviye N!" (one line above it).</summary>
    public void Reward(string text)
    {
        RewardText = text;
        RewardLeft = Tuning.LevelUpSeconds;
    }

    /// <summary>The death screen's line: what the death took, or just "Yenildin" when it took nothing.</summary>
    public static string DefeatText(int lost) => lost > 0 ? $"Yenildin — {lost} altın kaybettin" : "Yenildin";

    /// <summary>Where each MiniBossTag puts its name tag (under the map layer).</summary>
    public VisualElement MiniBossTags { get; private set; }
    public string RewardText { get; private set; }
    public float RewardLeft { get; private set; }
    public string Warning { get; private set; }
    public float WarnLeft { get; private set; }
    public float SavedLeft { get; private set; }

    public void Bind(HeroCombat combat, Boss guardian = null)
    {
        hero = combat;
        boss = guardian;
        Refresh(0f);
    }

    public void Refresh(float dt)
    {
        dt = Mathf.Min(dt, Travel.MaxStep); // the first frame after a slow load must not eat "Kaydedildi" (nor a warning)
        if (fade != null) fade.style.opacity = Travel.Black;
        WarnLeft = Mathf.Max(0f, WarnLeft - dt);
        if (warning != null)
        {
            warning.visible = WarnLeft > 0f;
            warning.text = Warning;
        }
        SavedLeft = Mathf.Max(0f, SavedLeft - dt);
        if (saved != null) saved.visible = SavedLeft > 0f;
        RewardLeft = Mathf.Max(0f, RewardLeft - dt);
        if (tracker != null)
        {
            var quests = Session.Quests; // every frame: kills, pickups and the boss move it without telling
            var goal = QuestText.Track(quests);
            tracker.visible = goal != null;
            if (goal != null)
            {
                questName.text = Quests.Name(quests.Current.Value);
                questGoal.text = goal;
            }
        }
        if (hero == null || fill == null) return;
        fill.style.width = Mathf.CeilToInt(FillWidth * (float)hero.Health.Current / hero.Health.Max); // 1 hp still shows
        if (hpText != null) hpText.text = $"HP {hero.Health.Current} / {hero.Health.Max}";
        var death = hero.GetComponent<HeroRespawn>();
        defeat.visible = death != null && death.Lost != null;
        if (defeat.visible) defeatText.text = DefeatText(death.Lost.Value);
        var progress = Session.Progression;
        for (int i = 0; i < covers.Length; i++)
        {
            bool changed = false;
            Cooldown cooldown = i == 0 ? hero.DodgeCooldown : i == PotionSlot ? Session.Potions.Cooldown : null;
            if (i > 0 && i < PotionSlot)
            {
                var assigned = progress.Build.ActiveSkill(i - 1);
                changed = shownSkills[i - 1] != assigned;
                if (changed)
                {
                    foreach (var skillClass in SkillClasses) icons[i].RemoveFromClassList(skillClass);
                    icons[i].style.backgroundImage = StyleKeyword.Null;
                    icons[i].tooltip = assigned is Skill named ? BuildSheet.SkillLabel(named) : string.Empty;
                    if (assigned is Skill skill && (uint)skill < SkillClasses.Length)
                        icons[i].AddToClassList(SkillClasses[(int)skill]);
                    else if (assigned is Skill newSkill && BuildSheet.TrySkillIcon(newSkill, out var icon))
                        icons[i].style.backgroundImage = new StyleBackground(icon);
                    shownSkills[i - 1] = assigned;
                }
                bool usable = assigned is Skill skillId && Session.Inventory.SupportsStyle(CharacterBuild.SkillStyle(skillId));
                icons[i].EnableInClassList("hud-weapon-inactive", assigned.HasValue && !usable);
                if (usable) cooldown = hero.SkillCooldown(assigned.Value);
            }
            bool ready = cooldown?.Ready ?? true;
            covers[i].style.height = Mathf.CeilToInt((cooldown?.Fraction01 ?? 0f) * CoverHeight);
            covers[i].visible = !ready; // its 1 px top edge would still show at height 0
            flashLeft[i] = Mathf.Max(0f, flashLeft[i] - dt);
            if (changed) flashLeft[i] = 0f;
            else if (ready && !wasReady[i]) flashLeft[i] = FlashTime;
            wasReady[i] = ready;
            flashes[i].EnableInClassList("hud-flash--on", flashLeft[i] > 0f);
        }
        int potions = Session.Potions.Count; // every frame: the shop (4b) adds without telling
        potionCount.text = potions.ToString();
        potionIcon.EnableInClassList("hud-icon--empty", potions == 0);
        xpFill.style.width = progress.AtMaxLevel ? FillWidth : Mathf.FloorToInt(FillWidth * (float)progress.Xp / progress.XpToNext);
        levelText.text = "Sv " + progress.Level;
        int unspent = progress.Build.SkillPoints(progress.Level);
        skillPoints.visible = unspent > 0; // only skill points: "P" opens the Skill Path
        skillPoints.text = $"P · {unspent} puan";
        OverHero(levelUp, hero.LevelUpLeft, "Seviye " + progress.Level + "!"); // several levels at once: the last one
        OverHero(reward, RewardLeft, RewardText);
        ShowHint();
        var (activeBoss, activeBossName) = boss != null && boss.Fighting ? (boss.Health, Boss.DisplayName) :
            desertBoss != null && desertBoss.Fighting ? (desertBoss.Health, DesertGuardian.DisplayName) :
            frostBoss != null && frostBoss.Fighting ? (frostBoss.Health, FrostGuardian.DisplayName) : (null, null);
        bossBar.visible = activeBoss != null;
        if (activeBoss != null)
        {
            if (bossName != null) bossName.text = activeBossName;
            bossFill.style.width = Mathf.CeilToInt(BossFillWidth * (float)activeBoss.Current / activeBoss.Max);
        }
    }

    // Like a damage number, but text: rises over the head easing out, opaque for the first half, then fades. left: seconds of
    // Tuning.LevelUpSeconds still to show.
    void OverHero(Label label, float left, string text)
    {
        label.visible = left > 0f;
        if (!label.visible) return;
        label.text = text;
        float t = 1f - left / Tuning.LevelUpSeconds;
        label.style.opacity = Mathf.Clamp01(2f * (1f - t));
        var cam = Camera.main;
        if (label.panel == null || cam == null) return; // a test's detached tree
        var at = RuntimePanelUtils.CameraTransformWorldToPanel(label.panel, hero.transform.position + Vector3.up * LevelUpHeight, cam);
        label.style.left = Mathf.Round(at.x);
        label.style.top = Mathf.Round(at.y - LevelUpRise * (1f - (1f - t) * (1f - t)));
    }

    /// <summary>The gather/craft bar at worldPoint (the node's or station's HintPoint), progress01 full; null hides it.</summary>
    public void ShowGather(float? progress01, Vector3 worldPoint)
    {
        var cam = Camera.main;
        gatherBar.visible = progress01.HasValue && gatherBar.panel != null && cam != null; // no panel: a test's detached tree
        if (!gatherBar.visible) return;
        gatherFill.style.width = Mathf.RoundToInt(GatherFillWidth * progress01.Value);
        var at = RuntimePanelUtils.CameraTransformWorldToPanel(gatherBar.panel, worldPoint, cam);
        gatherBar.style.left = Mathf.Round(at.x);
        gatherBar.style.top = Mathf.Round(at.y);
    }

    void ShowHint()
    {
        var gather = hero.GetComponent<HeroGather>();
        var craft = hero.GetComponent<HeroCraft>();
        Interactable working = gather != null && gather.Node != null ? gather.Node : craft != null && craft.Station != null ? craft.Station : null;
        float? progress = working == null ? null : working is GatherNode ? gather.Progress01 : craft.Progress01;
        if (gatherBar != null) ShowGather(progress, working != null ? working.HintPoint : default);
        var interact = hero.GetComponent<HeroInteract>();
        var target = interact != null && working == null ? interact.Target : null; // the bar takes the E's place
        var cam = Camera.main;
        hint.visible = target != null && hint.panel != null && cam != null; // no panel: a test's detached tree
        if (!hint.visible) return;
        var at = RuntimePanelUtils.CameraTransformWorldToPanel(hint.panel, target.HintPoint, cam);
        hint.style.left = Mathf.Round(at.x); // whole art pixels
        hint.style.top = Mathf.Round(at.y);
    }
}
