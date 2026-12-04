using System.IO;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Reads the built Assets/Scenes/Kasaba.unity (opened additively and closed again, or used as is when already open).
public class KasabaSceneTests
{
    const string ScenePath = KasabaSceneBuilder.ScenePath;

    Scene scene;
    bool openedByTest;
    NavMeshSurface[] othersOff = { };

    [SetUp]
    public void OpenKasaba()
    {
        scene = default;
        openedByTest = false;
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath), $"{ScenePath} is missing: run Tools/HD2D/Build Kasaba Scene");
        scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            openedByTest = true;
        }
        // Diorama and Kat1 also sit at the origin: only Kasaba's NavMesh answers. Never loaded together in game.
        othersOff = Object.FindObjectsByType<NavMeshSurface>().Where(s => s.enabled && s.gameObject.scene != scene).ToArray();
        foreach (var s in othersOff) s.enabled = false;
    }

    [TearDown]
    public void CloseKasaba()
    {
        foreach (var s in othersOff) if (s != null) s.enabled = true;
        if (openedByTest && scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
    }

    GameObject Root(string name)
    {
        var go = scene.GetRootGameObjects().FirstOrDefault(r => r.name == name);
        Assert.IsNotNull(go, $"no root object '{name}' in {ScenePath}");
        return go;
    }

    Transform Find(string name)
    {
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name == name).ToArray();
        Assert.AreEqual(1, all.Length, $"expected one '{name}'");
        return all[0];
    }

    Transform[] Named(string prefix) =>
        scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name.StartsWith(prefix)).ToArray();

    // The inner square (walls excluded, the railing row included), in world units.
    static (float minX, float maxX, float minZ, float maxZ) Inner()
    {
        var map = KasabaSceneBuilder.Map;
        var open = Enumerable.Range(0, map.Length).SelectMany(r => Enumerable.Range(0, map[r].Length)
            .Where(c => map[r][c] != '#' && map[r][c] != '_').Select(c => KasabaSceneBuilder.CellCenter(r, c))).ToArray();
        float h = KasabaSceneBuilder.Cell / 2f;
        return (open.Min(p => p.x) - h, open.Max(p => p.x) + h, open.Min(p => p.z) - h, open.Max(p => p.z) + h);
    }

    [Test]
    public void SceneNameIsTheSessionsKasaba()
    {
        Assert.AreEqual(Session.Kasaba, Path.GetFileNameWithoutExtension(ScenePath));
    }

    [Test]
    public void MapIsClosedAndHasEveryMarker()
    {
        var map = KasabaSceneBuilder.Map;
        int width = map[0].Length;
        Assert.IsTrue(map.All(r => r.Length == width), "every row is as wide as the first");
        Assert.IsTrue(map[0].All(ch => ch == '#'), "north row is wall");
        int Count(char ch) => map.Sum(r => r.Count(c => c == ch));
        foreach (var single in "HXGsqSQ") Assert.AreEqual(1, Count(single), $"one '{single}'");
        Assert.AreEqual(2, Count('T'), "two corner towers");
        Assert.That(Count('h'), Is.InRange(4, 6), "houses");
        var (minX, maxX, minZ, maxZ) = Inner();
        Assert.That(maxX - minX, Is.InRange(36f, 46f), "about 40 u wide");
        Assert.That(maxZ - minZ, Is.InRange(36f, 46f), "about 40 u deep");
    }

    [Test]
    public void EveryPointIsThereAndReachableFromHeroStart()
    {
        var start = Root("HeroStart").transform.position;
        Assert.AreEqual(Vector3.zero, start);
        var crystal = Find("Crystal").position;
        Assert.AreEqual(crystal.x, start.x, 0.5f, "HeroStart is right in front of the crystal");
        Assert.That(crystal.z - start.z, Is.InRange(1f, 2.5f), "...on its south side");
        Assert.IsNotNull(Find("Crystal").GetComponent<SpriteRenderer>());
        Assert.IsTrue(Find("Crystal").GetComponents<Collider>().Any(c => !c.isTrigger), "its base is solid");

        var benches = Named("Bench_");
        var wander = Named("Wander_");
        Assert.That(benches.Length, Is.InRange(3, 4), "benches");
        Assert.That(wander.Length, Is.InRange(8, 12), "wander points");
        var points = new[] { Find("Crystal"), Find("Npc_Shop"), Find("Npc_Quest") }.Concat(benches).Concat(wander);
        foreach (var p in points)
        {
            // the crystal and the props around a point are solid: go to the nearest walkable spot next to it
            Assert.IsTrue(NavMesh.SamplePosition(p.position, out var hit, 1.5f, NavMesh.AllAreas), $"{p.name} is off the NavMesh");
            var path = new NavMeshPath();
            Assert.IsTrue(NavMesh.CalculatePath(start, hit.position, NavMesh.AllAreas, path), $"no path to {p.name}");
            Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, $"path to {p.name} is not complete");
        }
        foreach (var b in benches) Assert.IsTrue(NavMesh.SamplePosition(b.position, out _, 0.3f, NavMesh.AllAreas), $"{b.name}: a fake player stands right there");
    }

    [Test]
    public void EdgeIsClosed()
    {
        var (minX, maxX, minZ, maxZ) = Inner();

        // NavMesh only inside the square, none on the wall tops or the outside grass
        var tri = NavMesh.CalculateTriangulation();
        Assert.Greater(tri.vertices.Length, 0);
        foreach (var v in tri.vertices)
        {
            Assert.Less(v.y, 0.3f, $"NavMesh on top of something at {v}");
            Assert.That(v.x, Is.InRange(minX, maxX));
            Assert.That(v.z, Is.InRange(minZ, maxZ));
        }

        // walking out: every 0.5 u along the four sides, at knee and chest height, a solid collider stops the hero within 2 u
        Physics.SyncTransforms();
        var rail = Find("Railing").position.z;
        void Blocked(Vector3 from, Vector3 dir)
        {
            foreach (float y in new[] { 0.3f, 1f })
                Assert.IsTrue(Physics.Raycast(from + Vector3.up * y, dir, out var hit, 2f) && !hit.collider.isTrigger, $"open edge at {from} towards {dir}");
        }
        for (float x = minX + 0.3f; x < maxX - 0.3f; x += 0.5f)
        {
            Blocked(new Vector3(x, 0f, maxZ - 0.6f), Vector3.forward);
            Blocked(new Vector3(x, 0f, rail + 0.6f), Vector3.back);
        }
        for (float z = rail + 0.3f; z < maxZ - 0.3f; z += 0.5f)
        {
            Blocked(new Vector3(minX + 0.6f, 0f, z), Vector3.left);
            Blocked(new Vector3(maxX - 0.6f, 0f, z), Vector3.right);
        }

        // the camera sees ~11 u past the sides and the north wall: wall tops cover it, no grey gap
        var walls = Root("Walls").GetComponent<MeshRenderer>().bounds;
        Assert.LessOrEqual(walls.min.x, minX - 12f);
        Assert.GreaterOrEqual(walls.max.x, maxX + 12f);
        Assert.GreaterOrEqual(walls.max.z, maxZ + 12f);
        Assert.GreaterOrEqual(walls.max.y, 2.5f, "north, east and west walls are full height");
    }

    [Test]
    public void SouthRailingIsLowerThanHalfTheHero()
    {
        var railing = Find("Railing");
        var hero = Root("Hero").transform.Find("Body").GetComponent<SpriteRenderer>().sprite.bounds.size.y;
        var top = railing.GetComponentsInChildren<SpriteRenderer>().Max(r => r.bounds.max.y);
        Assert.Less(top, hero / 2f, "the railing must not hide the hero (camera looks north)");
        Assert.IsTrue(railing.GetComponentsInChildren<Collider>().Any(c => !c.isTrigger), "the railing is solid");
    }

    [Test]
    public void TownIsBuiltFromTheTownArt()
    {
        Texture Tex(GameObject go, int i = 0) => go.GetComponent<MeshRenderer>().sharedMaterials[i].mainTexture;
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Town/tex_cobble.png"), Tex(Root("Ground")));
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Town/tex_stone_wall.png"), Tex(Root("Walls")));
        Assert.IsNotNull(Root("Walls").GetComponent<MeshCollider>());
        Sprite Sprite(string name) => Find(name).GetComponent<SpriteRenderer>().sprite;
        Assert.AreEqual("spr_gate", Sprite("Gate").name);
        Assert.AreEqual(2, Named("Tower_").Length);
        Assert.That(Named("House_").Length, Is.InRange(4, 6));
        Assert.AreEqual("spr_stall", Sprite("Stall").name);
        Assert.AreEqual("spr_quest_board", Sprite("QuestBoard").name);
        Assert.IsTrue(Named("Crenel").Length > 0 && Named("Crenel").All(c => c.GetComponent<SpriteRenderer>().sprite.name == "spr_wall_crenel"));
        Assert.AreEqual(0, scene.GetRootGameObjects().Sum(r => r.GetComponentsInChildren<Enemy>(true).Length), "no enemies in town");
    }

    [Test]
    public void HeroCameraHudAndSoundAreWired()
    {
        var hero = Root("Hero");
        var start = Root("HeroStart").transform;
        Assert.AreEqual(start.position, hero.transform.position);
        Assert.AreSame(start, hero.GetComponent<HeroRespawn>().start);
        Assert.AreSame(hero.transform, Root("CameraRig").GetComponent<CameraRig>().target);
        Assert.IsNotNull(Root("Hud").GetComponent<Hud>());
        Assert.IsNotNull(Root("Sfx").GetComponent<SfxPlayer>());
        Assert.IsNotNull(Root("NavMesh").GetComponent<NavMeshSurface>().navMeshData);
        Assert.AreEqual("Kasaba_NavMesh", Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(Root("NavMesh").GetComponent<NavMeshSurface>().navMeshData)));
    }

    [Test]
    public void SunIsWarmerThanTheMeadows()
    {
        var sun = Root("Sun").GetComponent<Light>();
        Assert.AreEqual(LightType.Directional, sun.type);
        Assert.Greater(sun.color.r - sun.color.b, 1f - 0.85f, "warmer than the shared (Diorama, Kat1 meadow) sun");
    }

    [Test]
    public void BuildSettingsRunKasabaKat1Diorama()
    {
        string[] order = { ScenePath, Kat1SceneBuilder.ScenePath, DioramaSceneBuilder.ScenePath };
        CollectionAssert.AreEqual(order, EditorBuildSettings.scenes.Take(3).Select(s => s.path).ToArray());
        Assert.IsTrue(EditorBuildSettings.scenes.Take(3).All(s => s.enabled));

        // re-registering any of them (what each builder does) keeps the order
        var before = EditorBuildSettings.scenes;
        try
        {
            foreach (var path in order.Reverse())
            {
                DioramaSceneBuilder.AddToBuildSettings(path);
                CollectionAssert.AreEqual(before.Select(s => (s.path, s.enabled)).ToArray(), EditorBuildSettings.scenes.Select(s => (s.path, s.enabled)).ToArray(), $"after {path}");
            }
        }
        finally { EditorBuildSettings.scenes = before; }
    }
}
