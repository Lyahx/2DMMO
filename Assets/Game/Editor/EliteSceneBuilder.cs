using Game.Rules;
using UnityEngine;

// Each point is explicitly authored in the corresponding floor's grid.
internal static class EliteSceneBuilder
{
    internal const string RootName = "Elit Yaratıklar";

    internal static void Build(string scene, DioramaSceneBuilder.Inputs inputs, HeroCombat hero, Sprite projectile = null)
    {
        var layout = MapLayout.ForScene(scene);
        var root = new GameObject(RootName).transform;
        foreach (var design in EliteRoster.All)
        {
            if (design.Floor != scene) continue;
            var spriteFolder = $"Assets/Art/EliteMobs/{scene}/";
            var clips = Kat2SceneBuilder.BuildClips("Elite_" + design.ArtKey, design.ArtKey, spriteFolder);
            var point = new GameObject(design.Name + " Yuvası");
            point.transform.SetParent(root, false);
            point.transform.position = new Vector3(layout.WorldX(design.Column), 0f, layout.WorldZ(design.Row));
            var spawn = point.AddComponent<EnemySpawn>();
            spawn.enemy = DioramaSceneBuilder.BuildEnemy(inputs, point.transform, hero, (Enemy.Species)design.Id,
                clips, projectile, displayName: design.Name);
        }
    }
}
