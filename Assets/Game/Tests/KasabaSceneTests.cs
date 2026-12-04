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
        Assert.That(maxX - minX, Is.InRange(26f, 32f), "about 28 u wide (checkpoint B: compact)");
        Assert.That(maxZ - minZ, Is.InRange(26f, 32f), "about 28 u deep");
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

        // walking out: from every open cell next to a wall (or just north of the railing), rays towards it at three
        // points across the face, at knee and chest height, hit something solid within one cell
        Physics.SyncTransforms();
        var map = KasabaSceneBuilder.Map;
        char At(int r, int c) => r < 0 || c < 0 || r >= map.Length || c >= map[0].Length ? '#' : map[r][c];
        for (int r = 0; r < map.Length; r++)
            for (int c = 0; c < map[0].Length; c++)
            {
                if ("#_-".Contains(At(r, c))) continue;
                foreach (var (dr, dc) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    char next = At(r + dr, c + dc);
                    if (next != '#' && !(next == '-' && dr == 1)) continue;
                    var dir = new Vector3(dc, 0f, -dr);
                    var across = new Vector3(dr, 0f, dc);
                    foreach (float side in new[] { -0.7f, 0f, 0.7f })
                        foreach (float y in new[] { 0.3f, 1f })
                        {
                            var from = KasabaSceneBuilder.CellCenter(r, c) + across * side + Vector3.up * y;
                            Assert.IsTrue(Physics.Raycast(from, dir, out var hit, KasabaSceneBuilder.Cell) && !hit.collider.isTrigger, $"open edge at {from} towards {dir}");
                        }
                }
            }

        // the camera sees ~11 u past the sides and the north wall: wall tops cover it, no grey gap
        var walls = Root("Walls").GetComponent<MeshRenderer>().bounds;
        Assert.LessOrEqual(walls.min.x, minX - 12f);
        Assert.GreaterOrEqual(walls.max.x, maxX + 12f);
        Assert.GreaterOrEqual(walls.max.z, maxZ + 12f);
        Assert.GreaterOrEqual(walls.max.y, 2.5f, "north, east and west walls are full height");
    }

    // Checkpoint B: standing at HeroStart the player sees the crystal, both NPCs and at least two houses.
    [Test]
    public void HeroStartSeesCrystalNpcsAndHouses()
    {
        var rig = Root("CameraRig").GetComponent<CameraRig>();
        var so = new SerializedObject(rig);
        float pitch = so.FindProperty("pitch").floatValue, distance = so.FindProperty("distance").floatValue;
        var go = new GameObject("TestCamera");
        try
        {
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = so.FindProperty("fov").floatValue;
            cam.aspect = 16f / 9f;
            var start = Root("HeroStart").transform.position;
            go.transform.SetPositionAndRotation(start + CameraRig.CameraOffset(pitch, 0f, distance), Quaternion.Euler(pitch, 0f, 0f));
            bool Seen(Vector3 p)
            {
                var v = cam.WorldToViewportPoint(p);
                return v.z > 0f && v.x is > 0.02f and < 0.98f && v.y is > 0.02f and < 0.98f;
            }
            foreach (var name in new[] { "Crystal", "Npc_Shop", "Npc_Quest" })
                Assert.IsTrue(Seen(Find(name).position + Vector3.up), $"{name} is off screen from HeroStart");
            // a house counts when its door (bottom middle, 1 u up) is on screen
            int houses = Named("House_").Count(h => Seen(h.position + Vector3.up));
            Assert.GreaterOrEqual(houses, 2, "houses on screen from HeroStart");
        }
        finally { Object.DestroyImmediate(go); }
    }

    // The camera looks north: a sprite taller than the hero hides the floor right behind it. There must be no walkable
    // floor there (a wall or the prop's own collider), or the hero vanishes. Narrow ones (poles, crystal, people) are fine.
    [Test]
    public void TallSpritesHideNoWalkableFloor()
    {
        float hero = Root("Hero").transform.Find("Body").GetComponent<SpriteRenderer>().sprite.bounds.size.y;
        var tall = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SpriteRenderer>())
            .Where(s => s.GetComponent<Billboard>() != null && s.sprite.bounds.size.y > hero + 0.05f && s.sprite.bounds.size.x >= 1.5f).ToArray();
        Assert.Greater(tall.Length, 4);
        foreach (var s in tall)
        {
            float w = s.sprite.bounds.size.x;
            foreach (float dx in new[] { -w / 3f, 0f, w / 3f })
                foreach (float dz in new[] { 0.8f, 1.6f })
                {
                    var p = s.transform.position + new Vector3(dx, 0f, dz);
                    Assert.IsFalse(NavMesh.SamplePosition(p, out _, 0.25f, NavMesh.AllAreas), $"walkable floor hidden behind {s.name} at {p}");
                }
        }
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
        var combat = hero.GetComponent<HeroCombat>();
        Assert.AreEqual(combat.Health.Max, combat.Health.Current, "a new hero in every scene: full health on entering the town");

        // the crystal and its menu (shared HUD builder: Kat1 and the Diorama have the menu too)
        var crystal = Find("Crystal").GetComponent<Crystal>();
        Assert.IsNotNull(crystal, "E on the crystal opens the travel menu");
        CollectionAssert.AreEqual(Enumerable.Range(0, 4).Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Town/spr_crystal_{i}.png")).ToArray(), crystal.frames);
        var menu = Root("Hud").GetComponent<TravelMenu>();
        Assert.IsNotNull(menu);
        var so = new SerializedObject(menu);
        foreach (var (field, action) in new[] { ("move", "Move"), ("interact", "Interact"), ("close", "Pause") })
            Assert.AreEqual(action, ((UnityEngine.InputSystem.InputActionReference)so.FindProperty(field).objectReferenceValue).action.name, field);
        var dialog = Root("Hud").GetComponent<DialogBox>();
        Assert.IsNotNull(dialog, "the NPCs' dialog box");
        so = new SerializedObject(dialog);
        foreach (var (field, action) in new[] { ("interact", "Interact"), ("click", "Attack"), ("close", "Pause") })
            Assert.AreEqual(action, ((UnityEngine.InputSystem.InputActionReference)so.FindProperty(field).objectReferenceValue).action.name, field);
        Assert.IsNotNull(Root("NavMesh").GetComponent<NavMeshSurface>().navMeshData);
        Assert.AreEqual("Kasaba_NavMesh", Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(Root("NavMesh").GetComponent<NavMeshSurface>().navMeshData)));
    }

    // Task 5: they talk (name, short Turkish lines), idle on two frames, are solid, and the spot in front of them is reachable.
    [Test]
    public void NpcsTalkAreSolidAndReachable()
    {
        var start = Root("HeroStart").transform.position;
        foreach (var (name, shown, art, min, max) in new[] { ("Npc_Shop", "Tüccar Bora", "npc_shop", 2, 3), ("Npc_Quest", "Muhafız Yaşar", "npc_quest", 3, 3) })
        {
            var npc = Find(name).GetComponent<Npc>();
            Assert.IsNotNull(npc, $"{name} talks");
            Assert.AreEqual(shown, npc.displayName);
            Assert.That(npc.lines.Length, Is.InRange(min, max), $"{name} lines");
            foreach (var line in npc.lines) Assert.That(line.Length, Is.InRange(1, 90), $"{name}: short enough for the box: {line}");
            CollectionAssert.AreEqual(Enumerable.Range(0, 2).Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Town/{art}_idle_{i}.png")).ToArray(), npc.frames);

            var solid = npc.GetComponents<Collider>().Where(c => !c.isTrigger).ToArray();
            Assert.AreEqual(1, solid.Length, $"{name}: the hero does not walk through");
            Assert.That(solid[0].bounds.size.x, Is.InRange(0.3f, 1f), $"{name}: a small box");
            Assert.That(solid[0].bounds.size.z, Is.InRange(0.2f, 0.8f), $"{name}: a small box");

            var front = npc.transform.position + Vector3.back * 0.8f;
            Assert.IsTrue(NavMesh.SamplePosition(front, out var hit, 0.3f, NavMesh.AllAreas), $"in front of {name} is walkable");
            var path = new NavMeshPath();
            Assert.IsTrue(NavMesh.CalculatePath(start, hit.position, NavMesh.AllAreas, path));
            Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, $"path to the front of {name}");
            Assert.IsFalse(NavMesh.SamplePosition(npc.transform.position, out _, 0.1f, NavMesh.AllAreas), $"fake players walk round {name}");
        }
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
