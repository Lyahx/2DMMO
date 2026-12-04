using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

// Bottom-left health bar with the XP bar and "Sv N" under it, the taken quest's tracker top right (QuestText), the five cooldown slots (Space roll, 1 dash, 2 spin, 3 power, Q potion with Session's count; a skill below its level dimmed under a lock), the E hint over
// HeroInteract's target, "Seviye N!" and a quest's reward over the hero, a short warning over the slots (Warn), "Kaydedildi" bottom right after a save (Saved), the boss's bar at the top while its fight is on, the death screen (grey, "Yenildin") while HeroRespawn.Lost is set, and the travel's black cover (Travel.Black). Reads HeroCombat every frame, no events. Sizes are art pixels (see Hud.uss); widths and heights are whole pixels so edges stay crisp.
[DefaultExecutionOrder(-200)] // Awake before the UIDocument enables, so it starts on this Hud's own panel copy
public class Hud : MonoBehaviour
{
    const float FlashTime = 0.15f;
    const int FillWidth = 60, CoverHeight = 16, BossFillWidth = 156; // ui_hp_fill (and ui_xp_fill), the slot's icon area, ui_boss_fill
    const float LevelUpHeight = 1.6f, LevelUpRise = 12f; // world units over the feet (above the head), art pixels it rises
    static readonly string[] SlotNames = { "slotDodge", "slotDash", "slotSpin", "slotPower", "slotPotion" };
    const int PotionSlot = 4;

    [SerializeField] HeroCombat hero;
    [SerializeField] Boss boss;

    VisualElement fill, xpFill, hint, bossBar, bossFill, fade, defeat, potionIcon, tracker;
    Label potionCount, levelText, levelUp, warning, saved, reward, questName, questGoal, defeatText;
    // the skill slots' (1-3) icon, lock and level; null for the roll and the potion, which never lock
    readonly VisualElement[] icons = new VisualElement[5], locks = new VisualElement[5];
    readonly Label[] lockLevels = new Label[5];
    readonly bool[] wasLocked = new bool[5];
    readonly VisualElement[] covers = new VisualElement[5], flashes = new VisualElement[5];
    readonly bool[] wasReady = { true, true, true, true, true };
    readonly float[] flashLeft = new float[5];

    PanelSettings panel; // a runtime copy, so the scale set below never dirties the asset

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

    public void Attach(VisualElement root)
    {
        fill = root.Q("hpFill");
        hint = root.Q("interactHint");
        bossBar = root.Q("bossBar");
        bossFill = root.Q("bossFill");
        fade = root.Q("fade");
        defeat = root.Q("defeat");
        defeatText = root.Q<Label>("defeatText");
        potionIcon = root.Q("iconPotion");
        potionCount = root.Q<Label>("potionCount");
        xpFill = root.Q("xpFill");
        levelText = root.Q<Label>("levelText");
        levelUp = root.Q<Label>("levelUp");
        warning = root.Q<Label>("warning");
        saved = root.Q<Label>("saved");
        reward = root.Q<Label>("reward");
        tracker = root.Q("questTracker");
        questName = root.Q<Label>("questName");
        questGoal = root.Q<Label>("questGoal");
        for (int i = 0; i < SlotNames.Length; i++)
        {
            var slot = root.Q(SlotNames[i]);
            covers[i] = slot.Q(className: "hud-cover");
            flashes[i] = slot.Q(className: "hud-flash");
            locks[i] = slot.Q(className: "hud-lock");
            if (locks[i] == null) continue;
            icons[i] = slot.Q(className: "hud-icon");
            lockLevels[i] = slot.Q<Label>(className: "hud-lock-level");
            lockLevels[i].text = "Sv " + Progression.UnlockLevel((Skill)(i - 1));
        }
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
        var death = hero.GetComponent<HeroRespawn>();
        defeat.visible = death != null && death.Lost != null;
        if (defeat.visible) defeatText.text = DefeatText(death.Lost.Value);
        for (int i = 0; i < covers.Length; i++)
        {
            var cooldown = i == 0 ? hero.DodgeCooldown : i == PotionSlot ? Session.Potions.Cooldown : hero.SkillCooldown(i - 1);
            bool locked = locks[i] != null && !Session.Progression.IsUnlocked((Skill)(i - 1));
            covers[i].style.height = Mathf.CeilToInt(cooldown.Fraction01 * CoverHeight);
            covers[i].visible = !cooldown.Ready && !locked; // its 1 px top edge would still show at height 0
            flashLeft[i] = Mathf.Max(0f, flashLeft[i] - dt);
            if ((cooldown.Ready && !wasReady[i]) || (wasLocked[i] && !locked)) flashLeft[i] = FlashTime; // ready again, or just unlocked
            wasReady[i] = cooldown.Ready;
            wasLocked[i] = locked;
            if (locks[i] != null)
            {
                locks[i].visible = lockLevels[i].visible = locked;
                icons[i].EnableInClassList("hud-icon--locked", locked);
            }
            flashes[i].EnableInClassList("hud-flash--on", flashLeft[i] > 0f);
        }
        int potions = Session.Potions.Count; // every frame: the shop (4b) adds without telling
        potionCount.text = potions.ToString();
        potionIcon.EnableInClassList("hud-icon--empty", potions == 0);
        var progress = Session.Progression; // every frame: kills and quests add XP without telling
        xpFill.style.width = progress.AtMaxLevel ? FillWidth : Mathf.FloorToInt(FillWidth * (float)progress.Xp / progress.XpToNext);
        levelText.text = "Sv " + progress.Level;
        OverHero(levelUp, hero.LevelUpLeft, "Seviye " + progress.Level + "!"); // several levels at once: the last one
        OverHero(reward, RewardLeft, RewardText);
        ShowHint();
        bool fight = boss != null && boss.Fighting;
        bossBar.visible = fight;
        if (fight) bossFill.style.width = Mathf.CeilToInt(BossFillWidth * (float)boss.Health.Current / boss.Health.Max);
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

    void ShowHint()
    {
        var interact = hero.GetComponent<HeroInteract>();
        var target = interact != null ? interact.Target : null;
        var cam = Camera.main;
        hint.visible = target != null && hint.panel != null && cam != null; // no panel: a test's detached tree
        if (!hint.visible) return;
        var at = RuntimePanelUtils.CameraTransformWorldToPanel(hint.panel, target.HintPoint, cam);
        hint.style.left = Mathf.Round(at.x); // whole art pixels
        hint.style.top = Mathf.Round(at.y);
    }
}
