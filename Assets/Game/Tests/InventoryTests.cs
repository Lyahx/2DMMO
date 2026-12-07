using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Stage 4b Task 6: the inventory panel on I. Wear and take off by click, stats change at once (review focus 2), a full bag
// refuses taking off and nothing is lost or doubled (review focus 1), the hero is held while it is open. EditMode: Time.frameCount
// stays 0, so UiLock's clock is stepped by hand (frame).
public class InventoryTests
{
    const string UxmlPath = "Assets/Game/UI/Hud.uxml", ControlsPath = "Assets/Game/Input/Controls.inputactions";
    static readonly Vector3 Home = new Vector3(-700f, 0f, 700f); // away from anything an open scene has at the origin

    GameObject heroGo, hudGo, npcGo;
    HeroCombat combat;
    HeroInteract interact;
    Hud hud;
    InventoryPanel inv;
    DialogBox dialog;
    VisualElement root;
    FxSprites fx;
    SfxEar ear;
    int frame;

    static void Call(Object component, string message) =>
        component.GetType().GetMethod(message, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, null);

    static void Set(Object component, string field, Object value)
    {
        var so = new SerializedObject(component);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    [SetUp]
    public void Make()
    {
        Travel.NewRun(); // a fresh Session: level 1, iron sword, cloth armour, an empty bag
        frame = 1;
        UiLock.Frame = () => frame;
        ear = new SfxEar();
        heroGo = new GameObject("InvTestHero") { layer = HeroCombat.HeroLayer };
        heroGo.AddComponent<HeroMover>().GetComponent<CharacterController>().radius = 0.25f;
        heroGo.AddComponent<HeroAnimator>();
        heroGo.AddComponent<SpriteFlash>();
        combat = heroGo.AddComponent<HeroCombat>();
        interact = heroGo.AddComponent<HeroInteract>();
        heroGo.transform.position = Home;

        npcGo = new GameObject("InvTestNpc"); // so E has something it would open
        npcGo.transform.position = Home + new Vector3(0f, 0f, 0.8f);
        npcGo.AddComponent<SpriteRenderer>();
        npcGo.AddComponent<BoxCollider>();
        var npc = npcGo.AddComponent<Npc>();
        npc.displayName = "Tüccar Bora";
        npc.lines = new[] { "Bir" };
        Physics.SyncTransforms();

        hudGo = new GameObject("InvTestHud");
        hud = hudGo.AddComponent<Hud>();
        dialog = hudGo.AddComponent<DialogBox>();
        inv = hudGo.AddComponent<InventoryPanel>();
        fx = AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset");
        Set(inv, "hero", combat);
        Set(inv, "sprites", fx);
        root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath).Instantiate();
        dialog.Attach(root);
        inv.Attach(root);
    }

    [TearDown]
    public void Clean()
    {
        foreach (var t in Object.FindObjectsByType<Travel>()) Object.DestroyImmediate(t.gameObject);
        foreach (var go in new[] { heroGo, hudGo, npcGo }) if (go != null) Object.DestroyImmediate(go);
        ear.Dispose();
        UiLock.Frame = () => Time.frameCount;
        Travel.NewRun();
    }

    string Text(string name) => root.Q<Label>(name).text;
    VisualElement Slot(int i) => root.Q("invSlot" + i);
    static Sprite Icon(VisualElement slot) => slot.Q(className: "inv-icon").style.backgroundImage.value.sprite;
    static string Count(VisualElement slot) => slot.Q<Label>().text;
    bool Shown => root.Q("inventory").style.display.value == DisplayStyle.Flex;
    bool TipShown => root.Q("invTip").style.display.value == DisplayStyle.Flex;

    // every item the hero owns, worn or in the bag
    static int Total()
    {
        var bag = Session.Inventory;
        int n = (bag.Weapon != null ? 1 : 0) + (bag.Armor != null ? 1 : 0);
        for (int i = 0; i < Tuning.InventorySlots; i++) n += bag[i]?.Count ?? 0;
        return n;
    }

    [Test]
    public void IOpensAndClosesItAndEscClosesIt()
    {
        var input = new InputTestFixture();
        input.Setup();
        try
        {
            var kb = InputSystem.AddDevice<Keyboard>();
            var refs = AssetDatabase.LoadAllAssetsAtPath(ControlsPath).OfType<InputActionReference>()
                .Where(r => (r.hideFlags & HideFlags.HideInHierarchy) == 0).ToList();
            Set(inv, "toggle", refs.Single(r => r.name == "Player/Inventory"));
            Set(inv, "close", refs.Single(r => r.name == "Player/Pause"));
            Call(inv, "OnEnable");

            void Press(UnityEngine.InputSystem.Controls.ButtonControl key, int updates = 1)
            {
                input.Press(key);
                for (int i = 0; i < updates; i++) Call(inv, "Update");
                input.Release(key);
                frame++;
            }

            Press(kb.iKey);
            Assert.IsTrue(inv.IsOpen, "I opens it");
            Assert.IsTrue(Shown);
            Assert.IsTrue(UiLock.Taken, "the hero is held");
            Press(kb.iKey, updates: 2);
            Assert.IsFalse(inv.IsOpen, "I closes it, and the closing press does not open it again in the same frame");
            Assert.IsFalse(Shown);
            Assert.IsFalse(UiLock.Taken);
            Press(kb.iKey);
            Assert.IsTrue(inv.IsOpen, "the next press opens it again");
            Press(kb.escapeKey);
            Assert.IsFalse(inv.IsOpen, "Esc closes it");
            Assert.IsFalse(UiLock.Taken);
        }
        finally
        {
            Call(inv, "OnDisable");
            input.TearDown();
        }
    }

    // review focus: a held hero neither walks, swings, rolls, uses a skill, drinks (Q) nor talks (E)
    [Test]
    public void TheHeroIsHeldWhileItIsOpen()
    {
        combat.Health.TakeDamage(30); // a potion would heal
        int potions = Session.Potions.Count;
        inv.Open();
        Assert.IsTrue(inv.IsOpen);
        Assert.IsFalse(combat.CanAct, "HeroMover walks only when CanAct");
        combat.Attack();
        combat.Dodge();
        combat.UseSkill(0);
        combat.DrinkPotion();
        Assert.AreEqual(HeroCombat.CombatState.Free, combat.State);
        Assert.IsTrue(combat.DodgeCooldown.Ready);
        Assert.AreEqual(potions, Session.Potions.Count);
        Assert.AreEqual(70, combat.Health.Current);
        Assert.IsFalse(interact.TryInteract(), "E does not reach the NPC");
        Assert.IsFalse(dialog.IsOpen);
        CollectionAssert.IsEmpty(ear.Heard);
    }

    [Test]
    public void ItOpensOnlyWhenTheHeroCanAct()
    {
        inv.Open();
        Assert.IsTrue(inv.IsOpen, "free: it opens");
        inv.Close();
        frame++;

        combat.Attack();
        Assert.AreEqual(HeroCombat.CombatState.Swing, combat.State);
        inv.Open();
        Assert.IsFalse(inv.IsOpen, "not mid-swing");
        for (int i = 0; i < 120; i++) combat.Tick(1f / 60f);
        Assert.AreEqual(HeroCombat.CombatState.Free, combat.State);

        dialog.Open("Bora", new[] { "Bir" });
        inv.Open();
        Assert.IsFalse(inv.IsOpen, "not over another panel");
        dialog.Close();
        frame++;

        Travel.Go(Session.Kat1);
        inv.Open();
        Assert.IsFalse(inv.IsOpen, "not during a travel");
    }

    [Test]
    public void AHitClosesItAndTheDeadCannotOpenIt()
    {
        inv.Open();
        combat.TakeHit(new HitInfo { damage = 1, from = Home });
        Assert.IsFalse(inv.IsOpen);
        Assert.IsFalse(Shown);
        Assert.IsFalse(UiLock.Taken);
        for (int i = 0; i < 180; i++) combat.Tick(1f / 60f); // past the hurt stagger and blink
        frame++;
        combat.TakeHit(new HitInfo { damage = combat.Health.Max, from = Home });
        Assert.AreEqual(HeroCombat.CombatState.Dead, combat.State);
        frame++;
        inv.Open();
        Assert.IsFalse(inv.IsOpen, "not when dead");
    }

    // review focus 2: the steel sword's +5 is the attack at once, the iron sword goes back to that slot
    [Test]
    public void WeaponNeedsStrengthThenWearsAndChangesAttackAtOnce()
    {
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.SteelSword));
        inv.Open();
        Assert.AreEqual("Saldırı 10", Text("invAttack"));
        inv.ClickSlot(0);
        Assert.AreEqual(ItemId.IronSword, Session.Inventory.Weapon);
        Assert.AreEqual(ItemId.SteelSword, Session.Inventory[0]?.Item);
        Assert.AreEqual("2 Güç gerekiyor", hud.Warning);

        Session.Progression.AddXp(100);
        Assert.IsTrue(Session.Progression.Build.Spend(HeroAttribute.Strength, Session.Progression.Level));
        Assert.IsTrue(Session.Progression.Build.Spend(HeroAttribute.Strength, Session.Progression.Level));
        inv.ClickSlot(0);
        Assert.AreEqual(ItemId.SteelSword, Session.Inventory.Weapon);
        Assert.AreEqual(ItemId.IronSword, Session.Inventory[0]?.Item, "the old sword goes to the clicked slot");
        Assert.AreEqual(19, Stats.Attack(Session.Progression, Session.Inventory));
        Assert.AreEqual("Saldırı 19", Text("invAttack"));
        Assert.AreSame(fx.items[(int)ItemId.SteelSword], Icon(root.Q("invWeapon")));
        Assert.AreSame(fx.items[(int)ItemId.IronSword], Icon(Slot(0)));
        CollectionAssert.AreEqual(new[] { SfxId.Equip }, ear.Heard);
        Assert.AreEqual(3, Total());
    }

    [Test]
    public void CharacterTabSpendsLearnsAndMovesASkillToTheFourthSlot()
    {
        Session.Progression.AddXp(300);
        inv.Open();
        ClickButton("invBuildTab");
        Assert.AreEqual(DisplayStyle.Flex, root.Q("invBuild").style.display.value);
        Assert.AreEqual(DisplayStyle.None, root.Q("invBag").style.display.value);
        Assert.IsFalse(root.Q<Button>("buildSkillGuardBreak").enabledSelf);

        ClickButton("buildStatVitality");
        Assert.AreEqual(1, Session.Progression.Build.Attribute(HeroAttribute.Vitality));
        Assert.AreEqual(Tuning.HeroMaxHp + 2 * Tuning.HpPerLevel + 5, combat.Health.Max);
        ClickButton("buildPassiveVitality");
        Assert.AreEqual(Tuning.HeroMaxHp + 2 * Tuning.HpPerLevel + 20, combat.Health.Max);
        ClickButton("buildSkillDash");
        ClickButton("buildAssign4");
        Assert.IsNull(Session.Progression.Build.ActiveSkill(0));
        Assert.AreEqual(Skill.Dash, Session.Progression.Build.ActiveSkill(3));
        ClickButton("buildClear4");
        Assert.IsNull(Session.Progression.Build.ActiveSkill(3));
        Assert.IsTrue(Session.Progression.Build.Knows(Skill.Dash));
        ClickButton("invBagTab");
        Assert.AreEqual(DisplayStyle.Flex, root.Q("invBag").style.display.value);
    }

    [Test]
    public void ShieldTreeCanAssignItsSkillBesideTheMainHandTree()
    {
        Session.Progression.AddXp(600);
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.GuardShield));
        inv.Open();
        inv.ClickSlot(0);
        ClickButton("invBuildTab");
        Assert.AreEqual("Tek elli kılıç", Text("buildWeaponTitle"));

        ClickButton("buildSecondaryTree");
        Assert.AreEqual("Kalkan", Text("buildWeaponTitle"));
        Assert.AreEqual(DisplayStyle.None, root.Q("buildSkillDash").style.display.value);
        ClickButton("buildSkillShieldBash");
        ClickButton("buildAssign4");
        Assert.AreEqual(Skill.ShieldBash, Session.Progression.Build.ActiveSkill(3));

        ClickButton("buildMainTree");
        Assert.AreEqual(DisplayStyle.Flex, root.Q("buildSkillDash").style.display.value);
        Assert.AreEqual(Skill.ShieldBash, Session.Progression.Build.ActiveSkill(3));
    }

    [Test]
    public void DualWieldTrainingEnablesTheInventoryOffHandSwordPicker()
    {
        var progress = Session.Progression;
        progress.AddXp(600);
        for (int i = 0; i < CharacterBuild.FamilyPassiveMastery; i++) progress.Build.AwardMastery();
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.IronSword));
        inv.Open();
        Assert.AreEqual(DisplayStyle.None, root.Q("invOffHandSword").style.display.value);

        ClickButton("invBuildTab");
        ClickButton("buildPassiveDualWield");
        ClickButton("invBagTab");
        Assert.AreEqual(DisplayStyle.Flex, root.Q("invOffHandSword").style.display.value);
        ClickButton("invOffHandSword");
        inv.ClickSlot(0);
        Assert.AreEqual(ItemId.IronSword, Session.Inventory.Equipped(EquipmentSlot.OffHand)?.Id);
        Assert.AreEqual(WeaponStyle.DualWield, Session.Inventory.PrimaryStyle);
        ClickButton("invBuildTab");
        Assert.AreEqual("Çift kılıç", Text("buildWeaponTitle"));
    }

    void ClickButton(string name)
    {
        var button = root.Q<Button>(name);
        Assert.IsTrue(button.enabledSelf, name);
        var clicked = (System.Action)typeof(Clickable).GetField("clicked", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(button.clickable);
        clicked.Invoke();
    }

    // review focus 2: armour changes the max, the share stays (80% stays 80%)
    [Test]
    public void ArmourChangesMaxHealthKeepingTheShare()
    {
        combat.Health.TakeDamage(20);
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.LeatherArmor));
        inv.Open();
        Assert.AreEqual("Can 80/100", Text("invHp"));
        inv.ClickSlot(0);
        Assert.AreEqual(ItemId.LeatherArmor, Session.Inventory.Armor);
        Assert.AreEqual(ItemId.ClothArmor, Session.Inventory[0]?.Item);
        Assert.AreEqual(120, combat.Health.Max);
        Assert.AreEqual(96, combat.Health.Current);
        Assert.AreEqual("Can 96/120", Text("invHp"));

        inv.ClickWorn(ItemKind.Armor); // take it off: into the first free slot
        Assert.IsNull(Session.Inventory.Armor);
        Assert.AreEqual(ItemId.LeatherArmor, Session.Inventory[1]?.Item);
        Assert.AreEqual(100, combat.Health.Max);
        Assert.AreEqual(80, combat.Health.Current);
        Assert.AreEqual("Can 80/100", Text("invHp"));
        Assert.IsTrue(root.Q("invArmor").ClassListContains("inv-empty"), "the silhouette shows again");
        Assert.IsNull(Icon(root.Q("invArmor")));
        Assert.AreEqual(3, Total());
        Assert.AreEqual(2, ear.Heard.Count(s => s == SfxId.Equip));
    }

    // review focus 1: a full bag refuses taking off, warns, and loses or doubles nothing; swapping still works
    [Test]
    public void TakingOffIntoAFullBagIsRefusedWithAWarning()
    {
        for (int i = 0; i < Tuning.InventorySlots; i++) Assert.IsTrue(Session.Inventory.TryAdd(ItemId.LeatherArmor));
        int total = Total();
        inv.Open();
        inv.ClickWorn(ItemKind.Weapon);
        Assert.AreEqual(ItemId.IronSword, Session.Inventory.Weapon, "still worn");
        Assert.AreEqual("Envanter dolu", hud.Warning);
        Assert.Greater(hud.WarnLeft, 0f);
        CollectionAssert.IsEmpty(ear.Heard, "no equip tick");
        Assert.AreEqual(total, Total());

        inv.ClickSlot(5); // a swap needs no room
        Assert.AreEqual(ItemId.LeatherArmor, Session.Inventory.Armor);
        Assert.AreEqual(ItemId.ClothArmor, Session.Inventory[5]?.Item);
        Assert.AreEqual(total, Total());
    }

    [Test]
    public void ClickingLootOrNothingDoesNothing()
    {
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.SlimeJelly, 3));
        inv.Open();
        inv.ClickSlot(0);
        inv.ClickSlot(7);
        Assert.AreEqual(3, Session.Inventory[0]?.Count);
        Assert.AreEqual(ItemId.IronSword, Session.Inventory.Weapon);
        inv.ClickWorn(ItemKind.Weapon);
        Assert.IsNull(Session.Inventory.Weapon);
        ear.Heard.Clear();
        inv.ClickWorn(ItemKind.Weapon); // an empty hand
        Assert.IsNull(hud.Warning, "no warning");
        CollectionAssert.IsEmpty(ear.Heard);
        Assert.AreEqual(5, Total());
    }

    [Test]
    public void TheTooltipSaysNameStatAndPrice()
    {
        Assert.AreEqual("+5 saldırı\nSatış: 60 altın\nGerekli Güç: 2", ItemGrid.TipText(ItemId.SteelSword));
        Assert.AreEqual("+20 can\nSatış: 50 altın", ItemGrid.TipText(ItemId.LeatherArmor));
        Assert.AreEqual("+45 can\nSatış: 125 altın", ItemGrid.TipText(ItemId.ChainArmor));
        Assert.AreEqual("+0 saldırı", ItemGrid.TipText(ItemId.IronSword), "cannot be sold: no price");
        Assert.AreEqual("+9 saldırı\nGerekli Güç: 4", ItemGrid.TipText(ItemId.ForestSword));
        Assert.AreEqual("Satış: 3 altın", ItemGrid.TipText(ItemId.SlimeJelly));
        Assert.AreEqual("Satış: 6 altın", ItemGrid.TipText(ItemId.WolfPelt));

        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.WolfPelt, 2));
        inv.Open();
        inv.Hover(Slot(0));
        Assert.IsTrue(TipShown);
        Assert.AreEqual("Kurt postu", Text("invTipName"));
        Assert.AreEqual("Satış: 6 altın", Text("invTipText"));
        inv.Hover(root.Q("invWeapon"));
        Assert.AreEqual("Demir kılıç", Text("invTipName"));
        inv.Hover(Slot(1));
        Assert.IsFalse(TipShown, "none on an empty slot");
        inv.Hover(null);
        Assert.IsFalse(TipShown);
    }

    [Test]
    public void RingSlotsKeepTheirRollsAndShowRarityWithoutATierLabel()
    {
        var signet = new ItemInstance(ItemId.GuardSignet, ItemRarity.Epic, 2, 5, 1, 3, 4, 1, 1);
        var band = new ItemInstance(ItemId.GuardBand, ItemRarity.Uncommon, 1, 4, 0, 0, 0, 0, 0);
        Assert.IsTrue(Session.Inventory.TryAdd(signet));
        Assert.IsTrue(Session.Inventory.TryAdd(band));
        inv.Open();

        inv.Hover(Slot(0));
        Assert.AreEqual(Items.Get(signet.Id).Name, Text("invTipName"));
        var color = EquipmentArt.RarityColor(ItemRarity.Epic);
        Assert.AreEqual(color, root.Q<Label>("invTipName").style.color.value);
        Assert.AreEqual(color, Slot(0).style.borderTopColor.value);
        foreach (string stat in new[] { "+2 saldırı", "+5 can", "1 hasar azaltma", "+%3 kritik şansı", "+%4 saldırı hızı", "+1 can/sn", "Taş yuvası: 1" })
            StringAssert.Contains(stat, Text("invTipText"));

        inv.ClickSlot(0, true);
        Assert.AreEqual(signet, Session.Inventory.Equipped(EquipmentSlot.Ring2));
        Assert.IsNull(Session.Inventory.Equipped(EquipmentSlot.Ring1));
        inv.ClickSlot(1);
        Assert.AreEqual(band, Session.Inventory.Equipped(EquipmentSlot.Ring1));
        Assert.AreEqual(EquipmentArt.RarityColor(ItemRarity.Uncommon), root.Q("invRing1").style.borderTopColor.value);
        Assert.AreEqual("Kritik %3", Text("invCriticalChance"));

        inv.ClickWorn(EquipmentSlot.Ring2);
        Assert.AreEqual(signet, Session.Inventory[0]?.Instance);
        Assert.AreEqual(band, Session.Inventory.Equipped(EquipmentSlot.Ring1));
        Assert.IsNull(Session.Inventory.Equipped(EquipmentSlot.Ring2));
    }

    // the panel reads Session (every opening: Reset makes new objects), the same numbers the HUD shows
    [Test]
    public void ItShowsSessionsNumbers()
    {
        Session.AddGold(125);
        Session.Progression.AddXp(150);
        combat.RefreshStats();
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.SlimeJelly, 7));
        Assert.IsTrue(Session.Inventory.TryAdd(ItemId.SteelSword));
        inv.Open();
        Assert.AreEqual("Sv 2", Text("invLevel"));
        Assert.AreEqual("XP 50/200", Text("invXp"));
        Assert.AreEqual("Can 112/112", Text("invHp"));
        Assert.AreEqual("Saldırı 12", Text("invAttack"));
        Assert.AreEqual("125", Text("invGold"));
        Assert.AreSame(fx.items[(int)ItemId.SlimeJelly], Icon(Slot(0)));
        Assert.AreEqual("7", Count(Slot(0)));
        Assert.AreSame(fx.items[(int)ItemId.SteelSword], Icon(Slot(1)));
        Assert.AreEqual("", Count(Slot(1)), "no number on a single item");
        Assert.IsNull(Icon(Slot(2)));
        Assert.AreSame(fx.items[(int)ItemId.IronSword], Icon(root.Q("invWeapon")));
        Assert.AreSame(fx.items[(int)ItemId.ClothArmor], Icon(root.Q("invArmor")));
        Assert.IsFalse(root.Q("invWeapon").ClassListContains("inv-empty"));
        inv.Close();

        Session.Reset();
        Session.AddGold(5);
        Session.Progression.AddXp(100000);
        frame++;
        inv.Open();
        Assert.AreEqual("5", Text("invGold"), "read again on opening");
        Assert.IsNull(Icon(Slot(0)));
        Assert.AreEqual("Sv 10", Text("invLevel"));
        Assert.AreEqual("XP max", Text("invXp"));
    }
}
