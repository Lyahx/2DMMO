using System.Linq;
using System.Reflection;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class HeroEquipmentVisualTests
{
    static readonly MethodInfo AwakeAnimator = typeof(HeroAnimator).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly MethodInfo ShowFrame = typeof(HeroAnimator).GetMethod("ShowFrame", BindingFlags.Instance | BindingFlags.NonPublic);

    [SetUp, TearDown]
    public void ResetRun() => Session.Reset();

    [Test]
    public void GuardEquipmentFollowsAllExistingHeroFramesAtTheirOriginalScaleAndPivot()
    {
        var hero = MakeAnimator(true);
        try
        {
            Equip(ItemId.GuardHelmet, ItemRarity.Rare);
            Equip(ItemId.GuardChest, ItemRarity.Epic);
            Equip(ItemId.SteelSword, ItemRarity.Uncommon);

            var frames = AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/Art/Hero" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(sprite => sprite != null && sprite.name.StartsWith("hero_", System.StringComparison.Ordinal))
                .ToArray();
            Assert.AreEqual(115, frames.Length);

            foreach (var source in frames)
            {
                ShowFrame.Invoke(hero, new object[] { source });
                var worn = hero.Body.sprite;
                Assert.AreNotSame(source, worn, source.name);
                Assert.AreEqual(source.pivot, worn.pivot, source.name);
                Assert.AreEqual(source.rect, worn.rect, source.name);
                Assert.AreEqual(source.pixelsPerUnit, worn.pixelsPerUnit, source.name);
                Assert.AreEqual(FilterMode.Point, worn.texture.filterMode, source.name);
                ShowFrame.Invoke(hero, new object[] { source });
                Assert.AreSame(worn, hero.Body.sprite, source.name + " is cached");
            }
        }
        finally { Object.DestroyImmediate(hero.gameObject); }
    }

    [Test]
    public void StarterSwordUsesCarryArtAndFakePlayersKeepTheirOriginalSprite()
    {
        var source = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Hero/hero_down_idle_0.png");
        Assert.IsNotNull(source);
        var hero = MakeAnimator(true);
        var fake = MakeAnimator(false);
        try
        {
            ShowFrame.Invoke(hero, new object[] { source });
            Assert.AreNotSame(source, hero.Body.sprite);
            Equip(ItemId.GuardHelmet, ItemRarity.Rare);
            ShowFrame.Invoke(hero, new object[] { source });
            Assert.AreNotSame(source, hero.Body.sprite);
            ShowFrame.Invoke(fake, new object[] { source });
            Assert.AreSame(source, fake.Body.sprite);
            Assert.IsTrue(Session.Inventory.Unequip(EquipmentSlot.Head));
            Assert.IsTrue(Session.Inventory.Unequip(EquipmentSlot.MainHand));
            ShowFrame.Invoke(hero, new object[] { source });
            Assert.AreSame(source, hero.Body.sprite);
        }
        finally
        {
            Object.DestroyImmediate(hero.gameObject);
            Object.DestroyImmediate(fake.gameObject);
        }
    }

    [Test]
    public void SwordAloneChangesAllRunAndDodgeFrames()
    {
        Equip(ItemId.SteelSword, ItemRarity.Rare);
        var hero = MakeAnimator(true);
        try
        {
            var frames = AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/Art/Hero" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(sprite => sprite != null && (sprite.name.Contains("_run_") || sprite.name.Contains("_roll_")))
                .ToArray();
            Assert.AreEqual(50, frames.Length);
            foreach (var source in frames)
            {
                ShowFrame.Invoke(hero, new object[] { source });
                Assert.AreNotSame(source, hero.Body.sprite, source.name);
                Assert.AreEqual(source.pivot, hero.Body.sprite.pivot, source.name);
            }
        }
        finally { Object.DestroyImmediate(hero.gameObject); }
    }

    [TestCase(WeaponStyle.Greatsword, ItemId.GuardGreatsword)]
    [TestCase(WeaponStyle.Katana, ItemId.GuardKatana)]
    [TestCase(WeaponStyle.Rapier, ItemId.GuardRapier)]
    [TestCase(WeaponStyle.Dagger, ItemId.GuardDagger)]
    [TestCase(WeaponStyle.Shield, ItemId.GuardShield)]
    [TestCase(WeaponStyle.DualWield, ItemId.SteelSword)]
    public void EquippedFamilyChoosesItsOwnLocomotionAndAttackFrames(WeaponStyle style, ItemId item)
    {
        if (style == WeaponStyle.DualWield)
        {
            Assert.IsTrue(Session.Inventory.TryAdd(item));
            Assert.IsTrue(Session.Inventory.Equip(0, EquipmentSlot.OffHand, allowDual: true));
        }
        else Equip(item, ItemRarity.Common);

        var hero = MakeAnimator(true);
        try
        {
            foreach (string motion in new[] { "idle", "walk", "run", "roll", "swing" })
            {
                hero.PlayClip(motion == "swing" ? motion : null, 1f, style);
                var source = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Hero/hero_diagup_{motion}_1.png");
                Assert.IsNotNull(source, motion);
                ShowFrame.Invoke(hero, new object[] { source });
                StringAssert.EndsWith($"_{style}_equipment", hero.Body.sprite.name, motion);
                Assert.AreEqual(source.pivot, hero.Body.sprite.pivot, motion);
                Assert.AreEqual(source.rect, hero.Body.sprite.rect, motion);
            }
        }
        finally { Object.DestroyImmediate(hero.gameObject); }
    }

    [Test]
    public void OffhandAttacksAndPairedStrikesSelectDifferentWornFrames()
    {
        var source = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Hero/hero_side_swing_1.png");
        Assert.IsNotNull(source);
        var visualType = typeof(HeroAnimator).Assembly.GetType("HeroEquipmentVisual", true);
        var resolver = visualType.GetMethod("Resolve", BindingFlags.Instance | BindingFlags.Public);
        using var visual = (System.IDisposable)System.Activator.CreateInstance(visualType, nonPublic: true);

        Sprite Frame(WeaponStyle style, int variant = 0) =>
            (Sprite)resolver.Invoke(visual, new object[] { source, Session.Inventory, style, variant });

        Equip(ItemId.GuardRapier, ItemRarity.Rare);
        Assert.AreNotSame(source, Frame(WeaponStyle.Rapier));
        Equip(ItemId.GuardDagger, ItemRarity.Uncommon);
        var dagger = Frame(WeaponStyle.Dagger);
        Assert.AreNotSame(Frame(WeaponStyle.Rapier), dagger);
        Assert.AreSame(dagger, Frame(WeaponStyle.Dagger));

        Equip(ItemId.GuardShield, ItemRarity.Epic);
        Assert.AreNotSame(Frame(WeaponStyle.Rapier), Frame(WeaponStyle.Shield));
        Assert.IsTrue(Session.Inventory.Unequip(EquipmentSlot.OffHand));
        Equip(ItemId.SteelSword, ItemRarity.Common);
        Assert.IsTrue(Session.Inventory.TryAdd(new ItemInstance(ItemId.ForestSword, ItemRarity.Rare)));
        int slot = Enumerable.Range(0, Tuning.InventorySlots).First(i => Session.Inventory[i]?.Item == ItemId.ForestSword);
        Assert.IsTrue(Session.Inventory.Equip(slot, EquipmentSlot.OffHand, true));
        Assert.AreEqual(3, new[] { Frame(WeaponStyle.DualWield), Frame(WeaponStyle.DualWield, 1), Frame(WeaponStyle.DualWield, 2) }.Distinct().Count());
    }

    // v1.6 Task 6: copper gear is drawn as the piece it borrows its look from (Items.WornAs); unseen slots change nothing.
    [TestCase(ItemId.CopperSword, ItemId.SteelSword)]
    [TestCase(ItemId.CopperGreatsword, ItemId.GuardGreatsword)]
    [TestCase(ItemId.CopperKatana, ItemId.GuardKatana)]
    [TestCase(ItemId.CopperRapier, ItemId.GuardRapier)]
    [TestCase(ItemId.CopperDagger, ItemId.GuardDagger)]
    [TestCase(ItemId.CopperShield, ItemId.GuardShield)]
    [TestCase(ItemId.CopperHelmet, ItemId.GuardHelmet)]
    [TestCase(ItemId.CopperChest, ItemId.GuardChest)]
    [TestCase(ItemId.CopperGloves, ItemId.GuardGloves)]
    [TestCase(ItemId.CopperBoots, ItemId.GuardBoots)]
    [TestCase(ItemId.CopperLeggings, ItemId.GuardLeggings)]
    [TestCase(ItemId.GroveFang, ItemId.ForestSword)]
    public void CopperGearWearsTheGuardLook(ItemId copper, ItemId guard)
    {
        // the composed textures are not readable: compare the look they are drawn from (head, chest, main hand, off hand)
        var appearance = typeof(HeroAnimator).Assembly.GetType("HeroEquipmentVisual", true)
            .GetMethod("Appearance", BindingFlags.Static | BindingFlags.NonPublic);
        object Worn(ItemId id)
        {
            Session.Reset();
            Equip(id, ItemRarity.Rare);
            return appearance.Invoke(null, new object[] { Session.Inventory });
        }
        Assert.AreEqual(Worn(guard), Worn(copper));
    }

    // v1.6.1 Task 4: the loot sets and the Iron / Frost craft sets are drawn as their twin (loot: the guard piece, craft: the copper piece's look).
    [TestCase(ItemId.SandChest, ItemId.GuardChest)]
    [TestCase(ItemId.RimeChest, ItemId.GuardChest)]
    [TestCase(ItemId.SandHelmet, ItemId.GuardHelmet)]
    [TestCase(ItemId.SandKatana, ItemId.GuardKatana)]
    [TestCase(ItemId.FrostKatana, ItemId.GuardKatana)]
    [TestCase(ItemId.IronKatana, ItemId.GuardKatana)]
    [TestCase(ItemId.MirageCutter, ItemId.GuardKatana)]
    [TestCase(ItemId.CrownBreaker, ItemId.GuardGreatsword)]
    [TestCase(ItemId.SandGreatsword, ItemId.GuardGreatsword)]
    [TestCase(ItemId.RimeRapier, ItemId.GuardRapier)]
    [TestCase(ItemId.SandDagger, ItemId.GuardDagger)]
    [TestCase(ItemId.FrostShield, ItemId.GuardShield)]
    [TestCase(ItemId.IronChest, ItemId.GuardChest)]
    [TestCase(ItemId.FrostHelmet, ItemId.GuardHelmet)]
    [TestCase(ItemId.ForgedIronSword, ItemId.SteelSword)]
    [TestCase(ItemId.SandSword, ItemId.IronSword)]
    public void CraftedAndLootWearTheGuardLook(ItemId piece, ItemId twin)
    {
        var appearance = typeof(HeroAnimator).Assembly.GetType("HeroEquipmentVisual", true)
            .GetMethod("Appearance", BindingFlags.Static | BindingFlags.NonPublic);
        object Worn(ItemId id)
        {
            Session.Reset();
            Equip(id, ItemRarity.Rare);
            return appearance.Invoke(null, new object[] { Session.Inventory });
        }
        Assert.AreEqual(Worn(twin), Worn(piece));
    }

    static HeroAnimator MakeAnimator(bool isHero)
    {
        var go = new GameObject(isHero ? "EquipmentTestHero" : "EquipmentTestFake");
        var body = new GameObject("Body", typeof(SpriteRenderer));
        body.transform.SetParent(go.transform);
        if (isHero) go.AddComponent<HeroCombat>();
        var animator = go.AddComponent<HeroAnimator>();
        var fields = new SerializedObject(animator);
        fields.FindProperty("body").objectReferenceValue = body.GetComponent<SpriteRenderer>();
        fields.ApplyModifiedPropertiesWithoutUndo();
        AwakeAnimator.Invoke(animator, null);
        return animator;
    }

    static void Equip(ItemId id, ItemRarity rarity)
    {
        Assert.IsTrue(Session.Inventory.TryAdd(new ItemInstance(id, rarity)));
        for (int i = 0; i < Tuning.InventorySlots; i++)
        {
            if (Session.Inventory[i]?.Item != id) continue;
            Assert.IsTrue(Session.Inventory.Equip(i));
            return;
        }
        Assert.Fail("Expected the test item in the bag: " + id);
    }
}
