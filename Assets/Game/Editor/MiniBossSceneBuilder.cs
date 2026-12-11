using System;
using Game.Rules;
using UnityEngine;

// v1.7.1: the floor's mini bosses (MiniBossRoster). Under "{Name} Yuvası": the mini boss on a manual spawn (MiniBoss moves
// that spawn to its rolled spot) and, for a summoner, three hidden helpers, each on its own manual spawn so they never move
// with it. Everything starts on the design's first spot.
internal static class MiniBossSceneBuilder
{
    internal const string RootName = "Mini Bosslar";
    const int PoolSize = 3;

    /// <param name="helperArt">The helpers' clips and projectile, as the floor's own packs have them; null: the shared Kat1 art.</param>
    /// <param name="shot">The ranged mini bosses' projectile, the floor's own; null: the shared arrow.</param>
    internal static void Build(string scene, DioramaSceneBuilder.Inputs inputs, HeroCombat hero,
        Func<Foe, (DirectionalClips Clips, Sprite Projectile)> helperArt = null, Sprite shot = null)
    {
        var layout = MapLayout.ForScene(scene);
        var root = new GameObject(RootName).transform;
        foreach (var design in MiniBossRoster.All)
        {
            if (design.Floor != scene) continue;
            var clips = Kat2SceneBuilder.BuildClips("MiniBoss_" + design.ArtKey, design.ArtKey, $"Assets/Art/MiniBosses/{scene}/");
            var home = new GameObject(design.Name + " Yuvası").transform;
            home.SetParent(root, false);
            var (row, column) = design.Spots[0];
            home.position = new Vector3(layout.WorldX(column), 0f, layout.WorldZ(row));
            var spawn = Spawn("Doğuş", home);
            spawn.enemy = DioramaSceneBuilder.BuildEnemy(inputs, spawn.transform, hero, (Enemy.Species)design.Id, clips,
                shot, displayName: design.Name);
            var boss = spawn.enemy.GetComponent<MiniBoss>();
            if (design.Summons is not { } helper) continue;
            boss.minions = new Enemy[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var pool = Spawn("Yardımcı_" + i, home);
                var art = helperArt?.Invoke(helper);
                pool.enemy = DioramaSceneBuilder.BuildEnemy(inputs, pool.transform, hero, (Enemy.Species)helper, art?.Clips, art?.Projectile);
                pool.enemy.summoned = true;
                pool.enemy.gameObject.SetActive(false); // hidden until a call-up
                boss.minions[i] = pool.enemy;
            }
        }
    }

    static EnemySpawn Spawn(string name, Transform home)
    {
        var go = new GameObject(name);
        go.transform.SetParent(home, false);
        var spawn = go.AddComponent<EnemySpawn>();
        spawn.manual = true;
        return spawn;
    }
}
