using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

// Bottom-left health bar and the five cooldown slots (Space roll, 1 dash, 2 spin, 3 power, Q potion with Session's count), the E hint over
// HeroInteract's target, the boss's bar at the top while its fight is on, and the travel's black cover (Travel.Black). Reads HeroCombat every frame, no events. Sizes are art pixels (see Hud.uss); widths and heights are whole pixels so edges stay crisp.
[DefaultExecutionOrder(-200)] // Awake before the UIDocument enables, so it starts on this Hud's own panel copy
public class Hud : MonoBehaviour
{
    const float FlashTime = 0.15f;
    const int FillWidth = 60, CoverHeight = 16, BossFillWidth = 156; // ui_hp_fill, the slot's icon area, ui_boss_fill
    static readonly string[] SlotNames = { "slotDodge", "slotDash", "slotSpin", "slotPower", "slotPotion" };
    const int PotionSlot = 4;

    [SerializeField] HeroCombat hero;
    [SerializeField] Boss boss;

    VisualElement fill, hint, bossBar, bossFill, fade, potionIcon;
    Label potionCount;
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
        potionIcon = root.Q("iconPotion");
        potionCount = root.Q<Label>("potionCount");
        for (int i = 0; i < SlotNames.Length; i++)
        {
            var slot = root.Q(SlotNames[i]);
            covers[i] = slot.Q(className: "hud-cover");
            flashes[i] = slot.Q(className: "hud-flash");
        }
    }

    public void Bind(HeroCombat combat, Boss guardian = null)
    {
        hero = combat;
        boss = guardian;
        Refresh(0f);
    }

    public void Refresh(float dt)
    {
        if (fade != null) fade.style.opacity = Travel.Black;
        if (hero == null || fill == null) return;
        fill.style.width = Mathf.CeilToInt(FillWidth * (float)hero.Health.Current / hero.Health.Max); // 1 hp still shows
        for (int i = 0; i < covers.Length; i++)
        {
            var cooldown = i == 0 ? hero.DodgeCooldown : i == PotionSlot ? Session.Potions.Cooldown : hero.SkillCooldown(i - 1);
            covers[i].style.height = Mathf.CeilToInt(cooldown.Fraction01 * CoverHeight);
            covers[i].visible = !cooldown.Ready; // its 1 px top edge would still show at height 0
            flashLeft[i] = Mathf.Max(0f, flashLeft[i] - dt);
            if (cooldown.Ready && !wasReady[i]) flashLeft[i] = FlashTime;
            wasReady[i] = cooldown.Ready;
            flashes[i].EnableInClassList("hud-flash--on", flashLeft[i] > 0f);
        }
        int potions = Session.Potions.Count; // every frame: the shop (4b) adds without telling
        potionCount.text = potions.ToString();
        potionIcon.EnableInClassList("hud-icon--empty", potions == 0);
        ShowHint();
        bool fight = boss != null && boss.Fighting;
        bossBar.visible = fight;
        if (fight) bossFill.style.width = Mathf.CeilToInt(BossFillWidth * (float)boss.Health.Current / boss.Health.Max);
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
