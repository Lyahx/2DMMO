using UnityEditor;
using UnityEngine;

// Builds the Stage 2 data assets from the combat art (HeroAssetsBuilder style) and makes sure the Hero/Enemy layers exist.
public static class CombatAssetsBuilder
{
    const string DataDir = "Assets/Game/Data";
    const int HeroLayer = 8, EnemyLayer = 9;

    [MenuItem("Tools/HD2D/Build Combat Assets")]
    public static void Build()
    {
        EnsureLayer(HeroLayer, "Hero");
        EnsureLayer(EnemyLayer, "Enemy");

        // fps is only a default: Stage 2's PlayClip(name, duration) stretches the non-looping clips to their real time.
        Save("HeroCombatClips",
            FiveViews("Hero", "hero", "swing", 3, 20f, false),   // 0.15 s
            FiveViews("Hero", "hero", "roll", 4, 12f, false));   // 0.33 s, the roll lasts 0.35
        Save("SlimeClips",
            OneView("Enemies", "slime", "idle", 4, 5f, true),
            OneView("Enemies", "slime", "hop", 4, 8f, true),      // a chase is hop after hop
            OneView("Enemies", "slime", "windup", 2, 4f, false),  // 0.5 s, the slime's windup
            OneView("Enemies", "slime", "leap", 2, 8f, false),
            OneView("Enemies", "slime", "hurt", 1, 8f, false));
        Save("WolfClips",
            ThreeViews("Enemies", "wolf", "idle", 2, 3f, true),
            ThreeViews("Enemies", "wolf", "run", 6, 12f, true),
            ThreeViews("Enemies", "wolf", "crouch", 1, 8f, false),
            ThreeViews("Enemies", "wolf", "bite", 2, 10f, false),
            ThreeViews("Enemies", "wolf", "hurt", 1, 8f, false));
        Save("BoarClips",
            ThreeViews("Enemies", "boar", "idle", 2, 3f, true),
            ThreeViews("Enemies", "boar", "run", 4, 10f, true),
            ThreeViews("Enemies", "boar", "paw", 2, 7f, true),     // scrapes 2-3 times in the 0.6 s windup
            ThreeViews("Enemies", "boar", "charge", 2, 12f, true),
            ThreeViews("Enemies", "boar", "stun", 2, 4f, true),
            ThreeViews("Enemies", "boar", "hurt", 1, 8f, false));
        Save("ArcherClips",
            ThreeViews("Enemies", "archer", "idle", 2, 3f, true),
            ThreeViews("Enemies", "archer", "walk", 4, 8f, true),
            ThreeViews("Enemies", "archer", "draw", 2, 4f, false),  // stretched over the 0.6 s draw
            ThreeViews("Enemies", "archer", "shoot", 1, 8f, false), // held through the recover
            ThreeViews("Enemies", "archer", "hurt", 1, 8f, false));

        Save("BossClips", // the tree guardian, front view only; Telegraph stretches the windup frames, the last is the blow
            OneView("Boss", "boss", "idle", 2, 2f, true),
            OneView("Boss", "boss", "root", 3, 8f, false),
            OneView("Boss", "boss", "slam", 3, 8f, false),
            OneView("Boss", "boss", "rain", 2, 8f, false),
            OneView("Boss", "boss", "roar", 2, 8f, true),
            OneView("Boss", "boss", "hurt", 1, 8f, false),
            OneView("Boss", "boss", "death", 3, 4f, false)); // holds the fallen tree

        var fx = LoadOrCreate<FxSprites>("FxSprites");
        fx.slash = Strip("Fx", "fx_slash", 3);
        fx.spin = LoadSprite("Fx/fx_spin");
        fx.charge = Strip("Fx", "fx_charge", 2);
        fx.shock = LoadSprite("Fx/fx_shock");
        fx.spark = Strip("Fx", "fx_spark", 4);
        fx.stun = Strip("Fx", "fx_stun", 3);
        fx.teleport = Strip("Fx", "fx_teleport", 4);
        fx.heal = Strip("Fx", "fx_heal", 4);
        fx.levelup = Strip("Fx", "fx_levelup", 5);
        fx.pickup = Strip("Fx", "fx_pickup", 3);
        fx.coin = Strip("Items", "spr_gold_coin", 4);
        fx.pile = Strip("Items", "spr_gold_pile", 4);
        // The original ItemId values map to the serialized fallback atlas. New gear uses EquipmentArt's rarity sprites.
        fx.items = new Sprite[(int)Game.Rules.ItemId.GuardHelmet];
        for (int i = 0; i < fx.items.Length; i++)
            fx.items[i] = LoadSprite("Ui/" + Game.Rules.Items.Get((Game.Rules.ItemId)i).Icon);
        fx.shadow = LoadSprite("Diorama/spr_shadow_blob");
        fx.markLine = new[] { LoadSprite("Fx/fx_mark_cone_line"), LoadSprite("Fx/fx_mark_ring_line"), LoadSprite("Fx/fx_mark_circle_line") };
        fx.markFill = new[] { LoadSprite("Fx/fx_mark_cone_fill"), LoadSprite("Fx/fx_mark_ring_fill"), LoadSprite("Fx/fx_mark_circle_fill") };
        fx.rain = new[] { LoadSprite("Fx/fx_leaf_0"), LoadSprite("Fx/fx_leaf_1"), LoadSprite("Fx/fx_fruit") };
        fx.digits = new Sprite[10];
        foreach (var cell in AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Fx/fx_digits.png"))
            if (cell is Sprite s && s.name.StartsWith("fx_digits_") && int.TryParse(s.name.Substring(10), out int d) && d >= 0 && d < 10)
                fx.digits[d] = s;
        EditorUtility.SetDirty(fx);

        AssetDatabase.SaveAssets();
    }

    static void Save(string name, params DirectionalClips.Clip[] clips)
    {
        var set = LoadOrCreate<DirectionalClips>(name);
        set.clips = clips;
        EditorUtility.SetDirty(set);
    }

    static T LoadOrCreate<T>(string name) where T : ScriptableObject
    {
        var path = $"{DataDir}/{name}.asset";
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    // hero_down_swing_0..n, hero_up_swing_0..n, hero_side_swing_0..n
    static DirectionalClips.Clip ThreeViews(string folder, string who, string name, int count, float fps, bool loop) => new DirectionalClips.Clip
    {
        name = name, fps = fps, loop = loop,
        down = Strip(folder, $"{who}_down_{name}", count),
        up = Strip(folder, $"{who}_up_{name}", count),
        side = Strip(folder, $"{who}_side_{name}", count),
    };

    // ThreeViews plus hero_diagdown_swing_0..n, hero_diagup_swing_0..n
    static DirectionalClips.Clip FiveViews(string folder, string who, string name, int count, float fps, bool loop)
    {
        var clip = ThreeViews(folder, who, name, count, fps, loop);
        clip.diagDown = Strip(folder, $"{who}_diagdown_{name}", count);
        clip.diagUp = Strip(folder, $"{who}_diagup_{name}", count);
        return clip;
    }

    // slime_idle_0..n: one view, shown for every direction
    static DirectionalClips.Clip OneView(string folder, string who, string name, int count, float fps, bool loop)
    {
        var frames = Strip(folder, $"{who}_{name}", count);
        return new DirectionalClips.Clip { name = name, fps = fps, loop = loop, down = frames, up = frames, side = frames };
    }

    static Sprite[] Strip(string folder, string stem, int count)
    {
        var frames = new Sprite[count];
        for (int i = 0; i < count; i++) frames[i] = LoadSprite($"{folder}/{stem}_{i}");
        return frames;
    }

    static Sprite LoadSprite(string artPath)
    {
        var path = $"Assets/Art/{artPath}.png";
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) Debug.LogError($"CombatAssetsBuilder: no sprite at {path}");
        return sprite;
    }

    // Layer names live in ProjectSettings/TagManager.asset; go through the serialized object, never the YAML.
    static void EnsureLayer(int index, string name)
    {
        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layer = tagManager.FindProperty("layers").GetArrayElementAtIndex(index);
        if (layer.stringValue == name) return;
        if (!string.IsNullOrEmpty(layer.stringValue))
        {
            Debug.LogError($"CombatAssetsBuilder: layer {index} is already '{layer.stringValue}', cannot make it '{name}'");
            return;
        }
        layer.stringValue = name;
        tagManager.ApplyModifiedPropertiesWithoutUndo();
    }
}
