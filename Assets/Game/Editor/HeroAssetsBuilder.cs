using UnityEditor;
using UnityEngine;

public static class HeroAssetsBuilder
{
    const string SetPath = "Assets/Game/Data/HeroSprites.asset";

    [MenuItem("Tools/HD2D/Build Hero Assets")]
    public static void Build()
    {
        var set = AssetDatabase.LoadAssetAtPath<DirectionalSpriteSet>(SetPath);
        if (set == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Game/Data")) AssetDatabase.CreateFolder("Assets/Game", "Data");
            set = ScriptableObject.CreateInstance<DirectionalSpriteSet>();
            AssetDatabase.CreateAsset(set, SetPath);
        }

        set.downIdle = Strip("down", "idle", 4);
        set.downWalk = Strip("down", "walk", 6);
        set.downRun = Strip("down", "run", 6);
        set.upIdle = Strip("up", "idle", 4);
        set.upWalk = Strip("up", "walk", 6);
        set.upRun = Strip("up", "run", 6);
        set.sideIdle = Strip("side", "idle", 4);
        set.sideWalk = Strip("side", "walk", 6);
        set.sideRun = Strip("side", "run", 6);
        set.diagDownIdle = Strip("diagdown", "idle", 4);
        set.diagDownWalk = Strip("diagdown", "walk", 6);
        set.diagDownRun = Strip("diagdown", "run", 6);
        set.diagUpIdle = Strip("diagup", "idle", 4);
        set.diagUpWalk = Strip("diagup", "walk", 6);
        set.diagUpRun = Strip("diagup", "run", 6);

        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssets();
    }

    static Sprite[] Strip(string view, string anim, int count)
    {
        var frames = new Sprite[count];
        for (int i = 0; i < count; i++)
        {
            var path = $"Assets/Art/Hero/hero_{view}_{anim}_{i}.png";
            frames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (frames[i] == null) Debug.LogError($"HeroAssetsBuilder: no sprite at {path}");
        }
        return frames;
    }
}
