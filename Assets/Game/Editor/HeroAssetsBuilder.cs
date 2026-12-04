using UnityEditor;
using UnityEngine;

// The hero's sprite set, and the town's fake players: one sprite set per look (the hero's views and moves in that look's
// armour) plus a clips asset with the looping sit (front and side).
public static class HeroAssetsBuilder
{
    const string SetPath = "Assets/Game/Data/HeroSprites.asset";
    public const string PlayersDir = "Assets/Game/Data/Players";
    public const int Looks = 8;

    public static string PlayerSetPath(int look) => $"{PlayersDir}/Player{look}Sprites.asset";
    public static string PlayerClipsPath(int look) => $"{PlayersDir}/Player{look}Clips.asset";

    [MenuItem("Tools/HD2D/Build Hero Assets")]
    public static void Build()
    {
        FillSet(LoadOrCreate<DirectionalSpriteSet>(SetPath), "Hero/hero");
        for (int v = 0; v < Looks; v++)
        {
            FillSet(LoadOrCreate<DirectionalSpriteSet>(PlayerSetPath(v)), $"Players/player{v}");
            var clips = LoadOrCreate<DirectionalClips>(PlayerClipsPath(v));
            clips.clips = new[]
            {
                new DirectionalClips.Clip
                {
                    name = "sit", fps = 2f, loop = true,
                    down = Strip($"Players/player{v}", "down", "sit", 2),
                    side = Strip($"Players/player{v}", "side", "sit", 2),
                },
            };
            EditorUtility.SetDirty(clips);
        }
        AssetDatabase.SaveAssets();
    }

    static void FillSet(DirectionalSpriteSet set, string stem)
    {
        set.downIdle = Strip(stem, "down", "idle", 4);
        set.downWalk = Strip(stem, "down", "walk", 6);
        set.downRun = Strip(stem, "down", "run", 6);
        set.upIdle = Strip(stem, "up", "idle", 4);
        set.upWalk = Strip(stem, "up", "walk", 6);
        set.upRun = Strip(stem, "up", "run", 6);
        set.sideIdle = Strip(stem, "side", "idle", 4);
        set.sideWalk = Strip(stem, "side", "walk", 6);
        set.sideRun = Strip(stem, "side", "run", 6);
        set.diagDownIdle = Strip(stem, "diagdown", "idle", 4);
        set.diagDownWalk = Strip(stem, "diagdown", "walk", 6);
        set.diagDownRun = Strip(stem, "diagdown", "run", 6);
        set.diagUpIdle = Strip(stem, "diagup", "idle", 4);
        set.diagUpWalk = Strip(stem, "diagup", "walk", 6);
        set.diagUpRun = Strip(stem, "diagup", "run", 6);
        EditorUtility.SetDirty(set);
    }

    static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        var dir = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(dir), System.IO.Path.GetFileName(dir));
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    // Assets/Art/<stem>_<view>_<anim>_0..count-1.png
    static Sprite[] Strip(string stem, string view, string anim, int count)
    {
        var frames = new Sprite[count];
        for (int i = 0; i < count; i++)
        {
            var path = $"Assets/Art/{stem}_{view}_{anim}_{i}.png";
            frames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (frames[i] == null) Debug.LogError($"HeroAssetsBuilder: no sprite at {path}");
        }
        return frames;
    }
}
