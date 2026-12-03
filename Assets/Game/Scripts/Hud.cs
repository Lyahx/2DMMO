using UnityEngine;
using UnityEngine.UIElements;

// Bottom-left health bar and the four cooldown slots (Space roll, 1 dash, 2 spin, 3 power), and the E hint over
// HeroInteract's target. Reads HeroCombat every frame, no events. Sizes are art pixels (see Hud.uss); widths and heights are whole pixels so edges stay crisp.
[DefaultExecutionOrder(-200)] // Awake before the UIDocument enables, so it starts on this Hud's own panel copy
public class Hud : MonoBehaviour
{
    const float FlashTime = 0.15f;
    const int FillWidth = 60, CoverHeight = 16; // ui_hp_fill, the slot's icon area
    static readonly string[] SlotNames = { "slotDodge", "slotDash", "slotSpin", "slotPower" };

    [SerializeField] HeroCombat hero;

    VisualElement fill, hint;
    readonly VisualElement[] covers = new VisualElement[4], flashes = new VisualElement[4];
    readonly bool[] wasReady = { true, true, true, true };
    readonly float[] flashLeft = new float[4];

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

    void OnEnable() => Attach(GetComponent<UIDocument>().rootVisualElement);

    void Update()
    {
        panel.scale = ScaleFor(Screen.height);
        Refresh(Time.unscaledDeltaTime); // unscaled: a hit-stop must not stretch the flash
    }

    public void Attach(VisualElement root)
    {
        fill = root.Q("hpFill");
        hint = root.Q("interactHint");
        for (int i = 0; i < SlotNames.Length; i++)
        {
            var slot = root.Q(SlotNames[i]);
            covers[i] = slot.Q(className: "hud-cover");
            flashes[i] = slot.Q(className: "hud-flash");
        }
    }

    public void Bind(HeroCombat combat)
    {
        hero = combat;
        Refresh(0f);
    }

    public void Refresh(float dt)
    {
        if (hero == null || fill == null) return;
        fill.style.width = Mathf.CeilToInt(FillWidth * (float)hero.Health.Current / hero.Health.Max); // 1 hp still shows
        for (int i = 0; i < covers.Length; i++)
        {
            var cooldown = i == 0 ? hero.DodgeCooldown : hero.SkillCooldown(i - 1);
            covers[i].style.height = Mathf.CeilToInt(cooldown.Fraction01 * CoverHeight);
            covers[i].visible = !cooldown.Ready; // its 1 px top edge would still show at height 0
            flashLeft[i] = Mathf.Max(0f, flashLeft[i] - dt);
            if (cooldown.Ready && !wasReady[i]) flashLeft[i] = FlashTime;
            wasReady[i] = cooldown.Ready;
            flashes[i].EnableInClassList("hud-flash--on", flashLeft[i] > 0f);
        }
        ShowHint();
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
