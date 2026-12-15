using Game.Rules;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class CombatAssetsTests
{
    [Test]
    public void HeroAndEnemyLayersAreDefined()
    {
        Assert.AreEqual(8, LayerMask.NameToLayer("Hero"));
        Assert.AreEqual(9, LayerMask.NameToLayer("Enemy"));
    }

    // Fx are drawn flat on the ground around a centre (the hero, a hit), so their pivot is the middle, not the feet.
    [TestCase("Assets/Art/Fx/fx_slash_0.png")]
    [TestCase("Assets/Art/Fx/fx_slash_2.png")]
    [TestCase("Assets/Art/Fx/fx_spin.png")]
    [TestCase("Assets/Art/Fx/fx_shock.png")]
    [TestCase("Assets/Art/Fx/fx_spark_0.png")]
    public void FxSpritesPivotAtTheirCentre(string path)
    {
        var settings = new TextureImporterSettings();
        ((TextureImporter)AssetImporter.GetAtPath(path)).ReadTextureSettings(settings);
        Assert.AreEqual(0.5f, settings.spritePivot.x, 1e-4f, path);
        Assert.AreEqual(0.5f, settings.spritePivot.y, 1e-4f, path);
        Assert.AreEqual(24f, settings.spritePixelsPerUnit, path);
    }

    [TestCase("Enemies/slime_idle_0", 64, 48, 48f)]
    [TestCase("Enemies/wolf_side_run_0", 64, 48, 48f)]
    [TestCase("Enemies/boar_side_idle_0", 64, 48, 48f)]
    [TestCase("Enemies/archer_side_draw_1", 64, 64, 48f)]
    [TestCase("Boss/boss_slam_1", 128, 192, 48f)]
    [TestCase("Enemies/arrow", 16, 5, 24f)]
    public void EnemySpritesKeepTheirScaleAndPivot(string name, int width, int height, float pixelsPerUnit)
    {
        var path = $"Assets/Art/{name}.png";
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        Assert.IsNotNull(sprite, path);
        Assert.AreEqual(new Rect(0, 0, width, height), sprite.rect, path);
        Assert.AreEqual(pixelsPerUnit, sprite.pixelsPerUnit, path);
        Assert.AreEqual(new Vector2(width / 2f, 0f), sprite.pivot, path);
    }

    [Test]
    public void DigitStripIsSlicedIntoTenCells()
    {
        const string path = "Assets/Art/Fx/fx_digits.png";
        var cells = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name);
        Assert.AreEqual(10, cells.Count);
        for (int d = 0; d < 10; d++)
        {
            Assert.IsTrue(cells.TryGetValue($"fx_digits_{d}", out var cell), $"fx_digits_{d}");
            Assert.AreEqual(new Rect(d * 7, 0, 7, 9), cell.rect, $"fx_digits_{d}");
        }
    }

    static T Load<T>(string name) where T : Object
    {
        var path = $"Assets/Game/Data/{name}.asset";
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        Assert.IsNotNull(asset, path);
        return asset;
    }

    [TestCase("HeroCombatClips", "swing", 3)]
    [TestCase("HeroCombatClips", "roll", 4)]
    [TestCase("SlimeClips", "idle", 4)]
    [TestCase("SlimeClips", "hop", 4)]
    [TestCase("SlimeClips", "windup", 2)]
    [TestCase("SlimeClips", "leap", 2)]
    [TestCase("SlimeClips", "hurt", 1)]
    [TestCase("WolfClips", "idle", 2)]
    [TestCase("WolfClips", "run", 6)]
    [TestCase("WolfClips", "crouch", 1)]
    [TestCase("WolfClips", "bite", 2)]
    [TestCase("WolfClips", "hurt", 1)]
    [TestCase("BossClips", "idle", 2)]
    [TestCase("BossClips", "root", 3)]
    [TestCase("BossClips", "slam", 3)]
    [TestCase("BossClips", "rain", 2)]
    [TestCase("BossClips", "roar", 2)]
    [TestCase("BossClips", "hurt", 1)]
    [TestCase("BossClips", "death", 3)]
    public void ClipIsCompleteInEveryDirection(string asset, string clip, int frames)
    {
        var set = Load<DirectionalClips>(asset);
        // only the hero has diagonal views; enemies pick from the 4 straight ones (ViewFacing)
        var facings = asset == "HeroCombatClips"
            ? (Facing[])System.Enum.GetValues(typeof(Facing))
            : new[] { Facing.Down, Facing.Up, Facing.Left, Facing.Right };
        foreach (var f in facings)
        {
            var sprites = set.Get(clip, f);
            Assert.AreEqual(frames, sprites?.Length, $"{asset} {clip} {f}");
            foreach (var sprite in sprites) Assert.IsNotNull(sprite, $"{asset} {clip} {f}");
        }
        Assert.Greater(set.Find(clip).fps, 0f, $"{asset} {clip} fps");
    }

    [Test]
    public void ClipSetsHoldExactlyTheirClips()
    {
        Assert.AreEqual(2, Load<DirectionalClips>("HeroCombatClips").clips.Length);
        Assert.AreEqual(5, Load<DirectionalClips>("SlimeClips").clips.Length);
        Assert.AreEqual(5, Load<DirectionalClips>("WolfClips").clips.Length);
        Assert.AreEqual(7, Load<DirectionalClips>("BossClips").clips.Length);
        Assert.IsFalse(Load<DirectionalClips>("BossClips").Find("death").loop, "holds its last frame");
    }

    [Test]
    public void SideClipsServeLeftAndRight_AndSlimeShowsOneViewEverywhere()
    {
        var wolf = Load<DirectionalClips>("WolfClips");
        Assert.AreSame(wolf.Get("run", Facing.Left), wolf.Get("run", Facing.Right)); // Left is the side view, flipped by the renderer
        Assert.AreNotEqual(wolf.Get("run", Facing.Down)[0], wolf.Get("run", Facing.Up)[0]);
        Assert.AreNotEqual(wolf.Get("run", Facing.Down)[0], wolf.Get("run", Facing.Right)[0]);

        var slime = Load<DirectionalClips>("SlimeClips");
        foreach (var clip in slime.clips)
        {
            CollectionAssert.AreEqual(clip.down, clip.up, clip.name);   // serialization copies the array, so compare contents
            CollectionAssert.AreEqual(clip.down, clip.side, clip.name);
        }
    }

    // Expected to fail until the hero_diagdown_* / hero_diagup_* swing and roll PNGs are imported and the builder has run.
    [TestCase("swing")]
    [TestCase("roll")]
    public void HeroDiagonalClipsAreTheirOwnArt(string name)
    {
        var clip = Load<DirectionalClips>("HeroCombatClips").Find(name);
        Assert.IsNotNull(clip.diagDown?.Length > 0 ? clip.diagDown[0] : null, $"{name} diagDown");
        Assert.IsNotNull(clip.diagUp?.Length > 0 ? clip.diagUp[0] : null, $"{name} diagUp");
        Assert.AreNotEqual(clip.side[0], clip.diagDown[0], name);
        Assert.AreNotEqual(clip.side[0], clip.diagUp[0], name);
        Assert.AreNotEqual(clip.diagDown[0], clip.diagUp[0], name);
    }

    [Test]
    public void ClipLoopFlagsAndLookup()
    {
        Assert.IsTrue(Load<DirectionalClips>("WolfClips").Find("run").loop);
        Assert.IsFalse(Load<DirectionalClips>("HeroCombatClips").Find("swing").loop);
        Assert.IsNull(Load<DirectionalClips>("WolfClips").Get("fly", Facing.Down));
        Assert.IsNull(Load<DirectionalClips>("WolfClips").Find("fly"));
    }

    [Test]
    public void FxSpritesAreComplete()
    {
        var fx = Load<FxSprites>("FxSprites");
        Assert.AreEqual(3, fx.slash.Length);
        Assert.AreEqual(2, fx.charge.Length);
        Assert.AreEqual(4, fx.spark.Length);
        Assert.AreEqual(4, fx.teleport.Length, "the travel's light column");
        foreach (var sprite in fx.teleport) Assert.IsNotNull(sprite);
        Assert.AreEqual(4, fx.heal.Length, "the potion's green glow");
        foreach (var sprite in fx.heal) Assert.IsNotNull(sprite);
        Assert.AreEqual(5, fx.levelup.Length, "the level-up's gold column");
        foreach (var sprite in fx.levelup) Assert.IsNotNull(sprite);
        Assert.AreEqual(3, fx.pickup.Length, "the pickup sparkle");
        CollectionAssert.AreEqual(new[] { "spr_gold_coin_0", "spr_gold_coin_1", "spr_gold_coin_2", "spr_gold_coin_3" }, fx.coin.Select(s => s.name));
        CollectionAssert.AreEqual(new[] { "spr_gold_pile_0", "spr_gold_pile_1", "spr_gold_pile_2", "spr_gold_pile_3" }, fx.pile.Select(s => s.name));
        var ids = ((ItemId[])System.Enum.GetValues(typeof(ItemId))).Take((int)ItemId.GuardHelmet);
        CollectionAssert.AreEqual(ids.Select(id => Items.Get(id).Icon), fx.items.Select(s => s.name));
        Assert.AreEqual("spr_shadow_blob", fx.shadow.name);
        Assert.AreEqual(10, fx.digits.Length);
        foreach (var group in new[] { fx.slash, fx.charge, fx.spark, fx.digits })
            foreach (var sprite in group) Assert.IsNotNull(sprite);
        Assert.IsNotNull(fx.spin);
        Assert.IsNotNull(fx.shock);
        for (int d = 0; d < 10; d++) Assert.AreEqual($"fx_digits_{d}", fx.digits[d].name);
        // by BossPattern: cone, ring, rain (circle)
        CollectionAssert.AreEqual(new[] { "fx_mark_cone_line", "fx_mark_ring_line", "fx_mark_circle_line" }, fx.markLine.Select(s => s.name));
        CollectionAssert.AreEqual(new[] { "fx_mark_cone_fill", "fx_mark_ring_fill", "fx_mark_circle_fill" }, fx.markFill.Select(s => s.name));
        CollectionAssert.AreEqual(new[] { "fx_leaf_0", "fx_leaf_1", "fx_fruit" }, fx.rain.Select(s => s.name));
    }

    // SpriteFlash is driven by Tick(dt) from Update; the tests step it by hand.
    static float FlashAmount(SpriteRenderer renderer)
    {
        var block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        return block.GetFloat("_FlashAmount");
    }

    [Test]
    public void FlashStartsFullAndFadesToZero()
    {
        var go = new GameObject("FlashTest");
        try
        {
            var renderer = go.AddComponent<SpriteRenderer>();
            var flash = go.AddComponent<SpriteFlash>();
            flash.Flash(Color.red, 0.2f);
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            Assert.AreEqual(Color.red, block.GetColor("_FlashColor"));
            Assert.AreEqual(1f, FlashAmount(renderer), 1e-4f);
            flash.Tick(0.1f);
            Assert.AreEqual(0.5f, FlashAmount(renderer), 1e-4f);
            flash.Tick(0.5f);
            Assert.AreEqual(0f, FlashAmount(renderer));
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void FlashFindsTheRendererOnAChild_AndAnotherFlashRestartsIt()
    {
        var go = new GameObject("FlashTest");
        try
        {
            var child = new GameObject("Body");
            child.transform.SetParent(go.transform);
            var renderer = child.AddComponent<SpriteRenderer>();
            var flash = go.AddComponent<SpriteFlash>();
            flash.Flash(Color.white, 0.2f);
            flash.Tick(0.15f);
            flash.Flash(Color.white, 0.2f);
            Assert.AreEqual(1f, FlashAmount(renderer), 1e-4f);
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void BlinkFlickersThenRestoresFullAlpha()
    {
        var go = new GameObject("BlinkTest");
        try
        {
            var renderer = go.AddComponent<SpriteRenderer>();
            var flash = go.AddComponent<SpriteFlash>();
            flash.Blink(0.3f);
            bool sawLow = renderer.color.a < 0.5f, sawFull = renderer.color.a >= 1f;
            for (int i = 0; i < 5; i++)
            {
                flash.Tick(0.05f);
                sawLow |= renderer.color.a < 0.5f;
                sawFull |= renderer.color.a >= 1f;
            }
            Assert.IsTrue(sawLow && sawFull, "blink should alternate");
            flash.Tick(0.1f);
            Assert.AreEqual(1f, renderer.color.a);
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void DisablingClearsFlashAndBlink()
    {
        var go = new GameObject("FlashTest");
        try
        {
            var renderer = go.AddComponent<SpriteRenderer>();
            var flash = go.AddComponent<SpriteFlash>();
            flash.Flash(Color.red, 1f);
            flash.Blink(1f);
            // EditMode never runs OnDisable for a plain component, so call it the way Unity would.
            typeof(SpriteFlash).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(flash, null);
            Assert.AreEqual(0f, FlashAmount(renderer));
            Assert.AreEqual(1f, renderer.color.a);
        }
        finally { Object.DestroyImmediate(go); }
    }

    // Every item from SandHelmet on has its own icon: the v1.6.1 floor 2/3 pieces and the v1.7 tailoring pieces in all
    // four rarities, the materials (ingots, tanned leather, mirage cloth, cured fur) as Common. The bag finds a material
    // through EquipmentArt, so that path is checked too.
    [Test]
    public void EveryNewItemHasItsIcons()
    {
        var ids = ((ItemId[])System.Enum.GetValues(typeof(ItemId))).Where(id => id >= ItemId.SandHelmet).ToArray();
        var materials = ids.Where(id => Items.Get(id).Kind == ItemKind.Loot).ToArray();
        CollectionAssert.AreEquivalent(new[] { ItemId.IronIngot, ItemId.FrostIngot, ItemId.TannedLeather, ItemId.MirageCloth, ItemId.CuredFur,
            ItemId.SilverBar, ItemId.PolishedSunstone, ItemId.CutCrystal }, materials);
        Assert.AreEqual(52 + 18 + 12, ids.Length - materials.Length);
        foreach (var id in ids.Except(materials))
            foreach (ItemRarity tier in System.Enum.GetValues(typeof(ItemRarity)))
                AssertIcon($"{id}_{tier}");
        foreach (var id in materials)
        {
            AssertIcon($"{id}_Common");
            Assert.IsNotNull(EquipmentArt.Icon(ItemInstance.Standard(id), null), $"{id} in the bag");
        }
    }

    // v1.7: Terzi Sırma's two idle frames and the cutting bench import like Tunç and the anvil (HD town sprites).
    [Test]
    public void TailorSpritesExist()
    {
        var smith = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Town/npc_smith_idle_0.png");
        foreach (var name in new[] { "npc_tailor_idle_0", "npc_tailor_idle_1", "spr_tailor_bench" })
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Town/{name}.png");
            Assert.IsNotNull(sprite, name);
            Assert.AreEqual(FilterMode.Point, sprite.texture.filterMode, name);
            Assert.AreEqual(smith.pixelsPerUnit, sprite.pixelsPerUnit, name);
            Assert.AreEqual(new Vector2(sprite.rect.width / 2f, 0f), sprite.pivot, name);
        }
        var tailor = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Town/npc_tailor_idle_0.png");
        Assert.AreEqual(smith.rect.size, tailor.rect.size);
        var bench = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Town/spr_tailor_bench.png");
        Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Town/spr_anvil.png").rect.height, bench.rect.height);
    }

    static void AssertIcon(string name)
    {
        var sprite = Resources.Load<Sprite>("Equipment/Icons/" + name);
        Assert.IsNotNull(sprite, name);
        Assert.AreEqual(FilterMode.Point, sprite.texture.filterMode, name);
        Assert.AreEqual(64f, sprite.pixelsPerUnit, name);
        Assert.AreEqual(sprite.rect.size / 2f, sprite.pivot, name);
    }
}
