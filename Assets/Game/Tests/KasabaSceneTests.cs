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
        foreach (var single in "HXGsqSQkmyz") Assert.AreEqual(1, Count(single), $"one '{single}'");
        Assert.AreEqual(2, Count('T'), "two corner towers");
        foreach (char house in "ABCDEF") Assert.AreEqual(2, Count(house), $"two houses of type {house}");
        var (minX, maxX, minZ, maxZ) = Inner();
        Assert.AreEqual(42f, maxX - minX, "compact town width");
        Assert.AreEqual(36f, maxZ - minZ, "includes the south railing cell");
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
                if ("#_-xpABCDEF".Contains(At(r, c))) continue;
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
            foreach (var name in new[] { "Crystal", "Npc_Shop", "Stall" })
                Assert.IsTrue(Seen(Find(name).position + Vector3.up), $"{name} is off screen from HeroStart");
            // a house counts when its door (bottom middle, 1 u up) is on screen
            int types = Named("House_").Where(h => Seen(h.position + Vector3.up)).Select(h => h.name[6]).Distinct().Count();
            Assert.GreaterOrEqual(types, 2, "different house types on screen from HeroStart");
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void HousesHaveSolidFootprintsAndNoWalkableRoofs()
    {
        var houses = Named("House_");
        Assert.AreEqual(12, houses.Length);
        CollectionAssert.AreEquivalent(new[] { 4, 6, 2 }, houses.GroupBy(h => KasabaSceneBuilder.Storeys(h.name[6])).Select(g => g.Count()));
        foreach (var house in houses)
        {
            var body = house.Find("BuildingVolume").GetComponent<BoxCollider>();
            var roof = house.Find("Roof").GetComponent<MeshRenderer>();
            Assert.IsNotNull(body, house.name);
            Assert.IsNotNull(roof, house.name);
            var center = body.bounds.center;
            Assert.IsFalse(NavMesh.SamplePosition(new Vector3(center.x, 0f, center.z), out _, 0.4f, NavMesh.AllAreas), house.name);
            Assert.IsFalse(NavMesh.SamplePosition(roof.bounds.center, out _, 0.8f, NavMesh.AllAreas), house.name);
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
        Assert.AreEqual(6, Named("House_").Select(h => h.Find("Facade").GetComponent<SpriteRenderer>().sprite).Distinct().Count());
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
        Assert.IsNotNull(hero.GetComponent<HeroRespawn>(), "the shared hero; nothing kills it in town");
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
        foreach (var (field, action) in new[] { ("move", "Move"), ("interact", "Interact"), ("click", "Attack"), ("close", "Pause") })
            Assert.AreEqual(action, ((UnityEngine.InputSystem.InputActionReference)so.FindProperty(field).objectReferenceValue).action.name, field);
        var shop = Root("Hud").GetComponent<ShopPanel>();
        Assert.IsNotNull(shop, "Bora's shop panel");
        so = new SerializedObject(shop);
        Assert.AreEqual("Pause", ((UnityEngine.InputSystem.InputActionReference)so.FindProperty("close").objectReferenceValue).action.name);
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset"), so.FindProperty("sprites").objectReferenceValue, "the shop's icons");
        var inventory = Root("Hud").GetComponent<InventoryPanel>();
        Assert.IsNotNull(inventory, "the inventory panel on I");
        so = new SerializedObject(inventory);
        foreach (var (field, action) in new[] { ("toggle", "Inventory"), ("close", "Pause") })
            Assert.AreEqual(action, ((UnityEngine.InputSystem.InputActionReference)so.FindProperty(field).objectReferenceValue).action.name, field);
        Assert.AreSame(combat, so.FindProperty("hero").objectReferenceValue);
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset"), so.FindProperty("sprites").objectReferenceValue, "the item icons");
        var skillPath = Root("Hud").GetComponent<SkillPathPanel>();
        Assert.IsNotNull(skillPath, "the Skill Path on P");
        so = new SerializedObject(skillPath);
        foreach (var (field, action) in new[] { ("toggle", "Skills"), ("close", "Pause") })
            Assert.AreEqual(action, ((UnityEngine.InputSystem.InputActionReference)so.FindProperty(field).objectReferenceValue).action.name, field);
        Assert.AreSame(combat, so.FindProperty("hero").objectReferenceValue);
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset"), so.FindProperty("sprites").objectReferenceValue, "the skill icons");
        var pause = Root("Hud").GetComponent<PauseMenu>();
        Assert.IsNotNull(pause, "the Esc menu");
        so = new SerializedObject(pause);
        foreach (var (field, action) in new[] { ("move", "Move"), ("interact", "Interact"), ("close", "Pause") })
            Assert.AreEqual(action, ((UnityEngine.InputSystem.InputActionReference)so.FindProperty(field).objectReferenceValue).action.name, field);
        var settings = Root("Hud").GetComponent<SettingsPanel>();
        Assert.IsNotNull(settings, "the volume settings");
        Assert.AreEqual("Move", ((UnityEngine.InputSystem.InputActionReference)new SerializedObject(settings).FindProperty("move").objectReferenceValue).action.name);
        var title = Root("Hud").GetComponent<TitleScreen>();
        Assert.IsNotNull(title, "the town's title mode (Stage 5a)");
        so = new SerializedObject(title);
        foreach (var (field, action) in new[] { ("move", "Move"), ("interact", "Interact"), ("close", "Pause") })
            Assert.AreEqual(action, ((UnityEngine.InputSystem.InputActionReference)so.FindProperty(field).objectReferenceValue).action.name, field);
        Assert.AreSame(combat, so.FindProperty("hero").objectReferenceValue);
        Assert.AreSame(Root("CameraRig").GetComponent<CameraRig>(), so.FindProperty("rig").objectReferenceValue);
        Assert.IsNotNull(Root("NavMesh").GetComponent<NavMeshSurface>().navMeshData);
        Assert.AreEqual("Kasaba_NavMesh", Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(Root("NavMesh").GetComponent<NavMeshSurface>().navMeshData)));
    }

    // Task 5: they talk (name, short Turkish lines), idle on two frames, are solid, and the spot in front of them is reachable.
    [Test]
    public void NpcsTalkAreSolidAndReachable()
    {
        var start = Root("HeroStart").transform.position;
        // Task 7: Bora's own lines lead to the shop; Yaşar's come from the quests (QuestText), none of his own
        foreach (var (name, shown, art, role, min, max) in new[] { ("Npc_Shop", "Tüccar Bora", "npc_shop", NpcRole.Shopkeeper, 2, 3), ("Npc_Quest", "Muhafız Yaşar", "npc_quest", NpcRole.QuestGiver, 0, 0),
            ("Npc_Smith", "Demirci Tunç", "npc_smith", NpcRole.Trainer, 2, 2), ("Npc_Tailor", "Terzi Sırma", "npc_tailor", NpcRole.Trainer, 2, 2) })
        {
            var npc = Find(name).GetComponent<Npc>();
            Assert.IsNotNull(npc, $"{name} talks");
            Assert.AreEqual(shown, npc.displayName);
            Assert.AreEqual(role, npc.role);
            Assert.That(npc.lines?.Length ?? 0, Is.InRange(min, max), $"{name} lines");
            foreach (var line in npc.lines ?? new string[0]) Assert.That(line.Length, Is.InRange(1, 90), $"{name}: short enough for the box: {line}");
            CollectionAssert.AreEqual(Enumerable.Range(0, 2).Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Town/{art}_idle_{i}.png")).ToArray(), npc.frames);

            var solid = npc.GetComponents<Collider>().Where(c => !c.isTrigger).ToArray();
            Assert.AreEqual(1, solid.Length, $"{name}: the hero does not walk through");
            Assert.That(solid[0].bounds.size.x, Is.InRange(0.3f, 1f), $"{name}: a small box");
            Assert.That(solid[0].bounds.size.z, Is.InRange(0.2f, 1.2f), $"{name}: a small box");

            var front = npc.transform.position + Vector3.back * 0.8f;
            Assert.IsTrue(NavMesh.SamplePosition(front, out var hit, 0.3f, NavMesh.AllAreas), $"in front of {name} is walkable");
            var path = new NavMeshPath();
            Assert.IsTrue(NavMesh.CalculatePath(start, hit.position, NavMesh.AllAreas, path));
            Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, $"path to the front of {name}");
            Assert.IsFalse(NavMesh.SamplePosition(npc.transform.position, out _, 0.1f, NavMesh.AllAreas), $"fake players walk round {name}");
        }
    }

    // Task 6: walking straight at an NPC, the hero stops 0.6-0.8 u short of it (its sprite no longer hides the NPC's lower half)
    // and E still reaches it.
    [Test]
    public void HeroStopsClearOfNpcsWithinReach()
    {
        var hero = Root("Hero");
        var cc = hero.GetComponent<CharacterController>();
        foreach (var name in new[] { "Npc_Shop", "Npc_Quest", "Npc_Smith", "Npc_Tailor" })
        {
            var npc = Find(name);
            hero.transform.position = npc.position + Vector3.back * 2f;
            Physics.SyncTransforms();
            cc.Move(Vector3.forward * 2f);
            float standOff = npc.position.z - hero.transform.position.z;
            Assert.That(standOff, Is.InRange(0.6f, 0.8f), $"{name}: the hero stands this far in front");
            Assert.AreSame(npc.GetComponent<Npc>(), hero.GetComponent<HeroInteract>().Nearest(), $"{name}: E reaches it from there");
        }
    }

    // v1.6 Task 6: Tunç and the anvil side by side in front of the smithy (a type-D house); E reaches the anvil, the way there is open.
    [Test]
    public void SmithAndAnvilStandInTown()
    {
        var smith = Find("Npc_Smith");
        CollectionAssert.AreEqual(new[] { "Ateş, çekiç, sabır. Ben Tunç, kasabanın demircisiyim.", "Bakırı eritip külçe yapmadan iş başlamaz." },
            smith.GetComponent<Npc>().lines);
        var anvil = Find("Anvil");
        Assert.AreEqual(Profession.Smithing, anvil.GetComponent<CraftStation>().profession);
        Assert.AreEqual("spr_anvil", anvil.GetComponent<SpriteRenderer>().sprite.name);
        Assert.IsTrue(anvil.GetComponents<Collider>().Any(c => !c.isTrigger), "the anvil is solid");
        Assert.That(Vector3.Distance(anvil.position, smith.position), Is.LessThanOrEqualTo(KasabaSceneBuilder.Cell + 0.01f), "side by side");
        Assert.IsTrue(Named("House_D").Any(h => Mathf.Abs(h.position.x - anvil.position.x) <= KasabaSceneBuilder.Cell &&
            h.position.z - anvil.position.z is > 0f and <= KasabaSceneBuilder.Cell), "right in front of the smithy");

        var start = Root("HeroStart").transform.position;
        var front = anvil.position + Vector3.back * 0.8f;
        Assert.IsTrue(NavMesh.SamplePosition(front, out var hit, 0.3f, NavMesh.AllAreas), "in front of the anvil is walkable");
        var path = new NavMeshPath();
        Assert.IsTrue(NavMesh.CalculatePath(start, hit.position, NavMesh.AllAreas, path));
        Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, "path to the anvil");

        var hero = Root("Hero");
        hero.transform.position = anvil.position + Vector3.back * 2f;
        Physics.SyncTransforms();
        hero.GetComponent<CharacterController>().Move(Vector3.forward * 2f);
        Assert.AreSame(anvil.GetComponent<CraftStation>(), hero.GetComponent<HeroInteract>().Nearest(), "E reaches the anvil");
    }

    // v1.7 Task 4: Sırma and her cutting bench side by side in front of the far-west shop house (type E), the bench on her left as the anvil is on Tunç's.
    [Test]
    public void TownHasTailorAndBench()
    {
        var map = KasabaSceneBuilder.Map;
        foreach (var marker in "yz") Assert.AreEqual(1, map.Sum(r => r.Count(c => c == marker)), $"one '{marker}'");

        var tailor = Find("Npc_Tailor");
        var npc = tailor.GetComponent<Npc>();
        Assert.AreEqual(Profession.Tailoring, npc.profession);
        Assert.AreEqual(Profession.Smithing, Find("Npc_Smith").GetComponent<Npc>().profession);
        CollectionAssert.AreEqual(new[] { "İğne, iplik, sabır. Ben Sırma, kasabanın terzisiyim.", "Postu tabaklamadan iş başlamaz." }, npc.lines);

        var bench = Find("CuttingBench");
        Assert.AreEqual(Profession.Tailoring, bench.GetComponent<CraftStation>().profession);
        Assert.AreEqual("spr_tailor_bench", bench.GetComponent<SpriteRenderer>().sprite.name);
        Assert.IsTrue(bench.GetComponents<Collider>().Any(c => !c.isTrigger), "the bench is solid");
        Assert.That(Vector3.Distance(bench.position, tailor.position), Is.LessThanOrEqualTo(KasabaSceneBuilder.Cell + 0.01f), "side by side");

        var start = Root("HeroStart").transform.position;
        var front = bench.position + Vector3.back * 0.8f;
        Assert.IsTrue(NavMesh.SamplePosition(front, out var hit, 0.3f, NavMesh.AllAreas), "in front of the bench is walkable");
        var path = new NavMeshPath();
        Assert.IsTrue(NavMesh.CalculatePath(start, hit.position, NavMesh.AllAreas, path));
        Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, "path to the bench");

        var hero = Root("Hero");
        hero.transform.position = bench.position + Vector3.back * 2f;
        Physics.SyncTransforms();
        hero.GetComponent<CharacterController>().Move(Vector3.forward * 2f);
        Assert.AreSame(bench.GetComponent<CraftStation>(), hero.GetComponent<HeroInteract>().Nearest(), "E reaches the bench");
    }

    // Task 6: the two NPCs never blink together.
    [Test]
    public void NpcsIdleOutOfStep()
    {
        var shop = Find("Npc_Shop").GetComponent<Npc>();
        var quest = Find("Npc_Quest").GetComponent<Npc>();
        foreach (float t in Enumerable.Range(0, 20).Select(k => 0.05f + k * 0.1f)) // off the frame boundaries
            Assert.AreNotEqual(System.Array.IndexOf(shop.frames, shop.FrameAt(t)), System.Array.IndexOf(quest.frames, quest.FrameAt(t)), $"t = {t}");
    }

    // ---- fake players (Task 6) ----

    FakePlayer[] Crowd() => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FakePlayer>(true)).OrderBy(p => p.name).ToArray();

    static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

    [Test]
    public void EachLookHasIdleWalkAndSitFrames()
    {
        string[] views = { "down", "up", "side", "diagdown", "diagup" };
        for (int v = 0; v < 8; v++)
        {
            var set = AssetDatabase.LoadAssetAtPath<DirectionalSpriteSet>($"Assets/Game/Data/Players/Player{v}Sprites.asset");
            Assert.IsNotNull(set, $"look {v}: sprite set");
            Sprite[] Art(string view, string anim, int n) =>
                Enumerable.Range(0, n).Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Players/player{v}_{view}_{anim}_{i}.png")).ToArray();
            foreach (var (facing, view) in new[] { (Facing.Down, "down"), (Facing.Up, "up"), (Facing.Right, "side"), (Facing.DownRight, "diagdown"), (Facing.UpRight, "diagup") })
            {
                CollectionAssert.AreEqual(Art(view, "idle", 4), set.Get(facing, MoveAnim.Idle), $"look {v} {view} idle");
                CollectionAssert.AreEqual(Art(view, "walk", 6), set.Get(facing, MoveAnim.Walk), $"look {v} {view} walk");
                Assert.IsTrue(set.Get(facing, MoveAnim.Walk).All(s => s != null));
            }
            var clips = AssetDatabase.LoadAssetAtPath<DirectionalClips>($"Assets/Game/Data/Players/Player{v}Clips.asset");
            Assert.IsNotNull(clips, $"look {v}: clips");
            var sit = clips.Find("sit");
            Assert.IsNotNull(sit);
            Assert.IsTrue(sit.loop, "sits on its two frames for as long as it likes");
            CollectionAssert.AreEqual(Art("down", "sit", 2), sit.down);
            CollectionAssert.AreEqual(Art("side", "sit", 2), sit.side);
            Assert.IsTrue(sit.down.Concat(sit.side).All(s => s != null));
        }
    }

    [Test]
    public void EightFakePlayersOneOfEachLookApartAndNotSolid()
    {
        var crowd = Crowd();
        Assert.AreEqual(8, crowd.Length, "one per look");
        var start = Root("HeroStart").transform.position;
        var wander = Named("Wander_");
        var benches = Named("Bench_").Select(b => b.GetComponent<Bench>()).ToArray();
        for (int v = 0; v < crowd.Length; v++)
        {
            var p = crowd[v];
            var animator = p.GetComponent<HeroAnimator>();
            Assert.IsNotNull(animator, $"{p.name}: the hero's animator");
            var so = new SerializedObject(animator);
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<DirectionalSpriteSet>($"Assets/Game/Data/Players/Player{v}Sprites.asset"), so.FindProperty("set").objectReferenceValue, p.name);
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<DirectionalClips>($"Assets/Game/Data/Players/Player{v}Clips.asset"), so.FindProperty("clips").objectReferenceValue, p.name);
            var body = (SpriteRenderer)so.FindProperty("body").objectReferenceValue;
            Assert.IsNotNull(body);
            Assert.IsNotNull(body.GetComponent<Billboard>(), "stands up to the camera like the hero");
            Assert.IsNotNull(p.transform.Find("Shadow"), "the hero's contact shadow");
            Assert.AreEqual(0, p.GetComponentsInChildren<Collider>(true).Length, $"{p.name} is not solid: the hero walks through, the NavMesh never sees it");
            Assert.IsNull(p.GetComponent<CharacterController>());

            CollectionAssert.AreEquivalent(wander, p.points, $"{p.name} wanders between every wander point");
            CollectionAssert.AreEquivalent(benches, p.benches, $"{p.name} knows every bench");
            Assert.IsTrue(NavMesh.SamplePosition(p.transform.position, out _, 0.3f, NavMesh.AllAreas), $"{p.name} starts on the NavMesh");
            Assert.Greater(Flat(p.transform.position - start).magnitude, 2f, $"{p.name} keeps clear of HeroStart and the crystal's front");
            foreach (var q in crowd.Take(v)) Assert.Greater(Flat(p.transform.position - q.transform.position).magnitude, 1f, $"{p.name} and {q.name} start apart");
        }
    }

    [Test]
    public void BenchesFaceTheWayTheSitterLooks()
    {
        var crystal = Find("Crystal").position;
        var benches = Named("Bench_").Select(b => b.GetComponent<Bench>()).ToArray();
        Assert.IsTrue(benches.All(b => b != null), "every bench is a Bench");
        Assert.AreEqual(2, benches.Count(b => b.facing == Vector3.back), "two seen from the front: the sitter faces the camera");
        var side = benches.Where(b => b.facing != Vector3.back).ToArray();
        Assert.AreEqual(2, side.Length, "two seen end-on: the sitter shows its side");
        foreach (var b in side)
        {
            Assert.AreEqual(1f, Mathf.Abs(b.facing.x), 1e-4f, $"{b.name} faces east or west");
            Assert.AreEqual(Mathf.Sign(crystal.x - b.transform.position.x), Mathf.Sign(b.facing.x), $"{b.name}'s sitter looks at the crystal");
            Assert.AreEqual("spr_bench_end", b.GetComponent<SpriteRenderer>().sprite.name);
        }
        foreach (var b in benches)
        {
            Assert.IsTrue(NavMesh.SamplePosition(b.Seat, out var hit, 0.2f, NavMesh.AllAreas), $"{b.name}: the seat is walkable");
            Assert.Less(b.Seat.z, b.transform.position.z, $"{b.name}: the sitter sits in front of the bench sprite");
            Assert.IsTrue(b.GetComponents<Collider>().Any(c => !c.isTrigger), $"{b.name} is solid for the hero");
        }
    }

    // One minute of the whole crowd on fixed seeds, in 20 Hz steps: every mode change, the closest two ever came, bench claims.
    sealed class Run
    {
        public readonly System.Collections.Generic.List<(FakePlayer p, float t, FakePlayer.Mode mode, Vector3 target, Vector3 at)> changes = new();
        public float minGap = float.MaxValue;
        public string gapAt;
        public string doubleBench;
    }

    const float SimStep = 0.05f;

    Run Simulate(float seconds, int seedOffset = 0, float step = SimStep)
    {
        var crowd = Crowd();
        Assert.AreEqual(8, crowd.Length, "the town's crowd");
        foreach (var p in crowd) p.seed += seedOffset; // before the first tick: other walks than the built ones
        var run = new Run();
        var mode = crowd.ToDictionary(p => p, p => (FakePlayer.Mode)(-1));
        var target = crowd.ToDictionary(p => p, p => Vector3.positiveInfinity);
        for (float t = 0f; t < seconds; t += step)
        {
            foreach (var p in crowd) p.Tick(step);
            foreach (var p in crowd)
            {
                if (p.State == mode[p] && p.Target == target[p]) continue;
                run.changes.Add((p, t, p.State, p.Target, p.transform.position));
                mode[p] = p.State;
                target[p] = p.Target;
            }
            for (int i = 0; i < crowd.Length; i++)
                for (int j = i + 1; j < crowd.Length; j++)
                {
                    float d = Flat(crowd[i].transform.position - crowd[j].transform.position).magnitude;
                    if (d < run.minGap) { run.minGap = d; run.gapAt = $"{crowd[i].name} ({crowd[i].State}) / {crowd[j].name} ({crowd[j].State}) at t = {t:0.00}, {crowd[i].transform.position}"; }
                }
            var twice = crowd.Where(p => p.Bench != null).GroupBy(p => p.Bench).FirstOrDefault(g => g.Count() > 1);
            if (twice != null && run.doubleBench == null) run.doubleBench = $"{twice.Key.name} at t = {t:0.00}";
        }
        return run;
    }

    // A minute each of several crowds (the built seeds, then others), the scene reopened between them.
    System.Collections.Generic.IEnumerable<(Run, int)> Crowds(float step = SimStep)
    {
        foreach (int offset in new[] { 0, 100, 200, 300 })
        {
            yield return (Simulate(60f, offset, step), offset);
            CloseKasaba();
            OpenKasaba();
        }
    }

    [Test]
    public void FakePlayersArriveWaitAndPickANewPoint()
    {
        foreach (var (run, offset) in Crowds())
        foreach (var p in Crowd())
        {
            var mine = run.changes.Where(c => c.p == p).ToList();
            int arrivals = 0;
            for (int i = 1; i < mine.Count; i++)
            {
                var (_, t, mode, target, at) = mine[i];
                var prev = mine[i - 1];
                if (prev.mode == FakePlayer.Mode.Walk && mode != FakePlayer.Mode.Walk)
                {
                    arrivals++;
                    Assert.Less(Flat(at - prev.target).magnitude, 0.3f, $"{p.name} stops at its target (t = {t:0.00})");
                    Assert.Less(t - prev.t, 20f, $"{p.name} took too long to get there: stuck? (t = {t:0.00})");
                }
                if (prev.mode == FakePlayer.Mode.Wait && i > 1) // the first wait is the staggered start
                {
                    Assert.That(t - prev.t, Is.InRange(Tuning.FakeWaitMin - SimStep, Tuning.FakeWaitMax + SimStep), $"{p.name} idles 2-6 s (t = {t:0.00})");
                    Assert.AreEqual(FakePlayer.Mode.Walk, mode, $"{p.name} walks on after idling");
                    Assert.Greater(Flat(target - prev.target).magnitude, 0.5f, $"{p.name} (seeds +{offset}) picks a new point at t = {t:0.00}: " + string.Join("; ", mine.Skip(i - 3).Take(4).Select(c => $"{c.t:0.00} {c.mode} {c.target} at {c.at}")));
                }
            }
            Assert.GreaterOrEqual(arrivals, 1, $"{p.name} (seeds +{offset}) reached no target in 60 s: stuck");
        }
    }

    [Test]
    public void BenchSeatsOneAndTheSitterGetsUp()
    {
        foreach (var (run, offset) in Crowds())
            Seats(run, offset);
    }

    void Seats(Run run, int offset)
    {
        Assert.IsNull(run.doubleBench, $"seeds +{offset}: two fake players went for the same bench");
        var sits = run.changes.Where(c => c.mode == FakePlayer.Mode.Sit).ToList();
        Assert.GreaterOrEqual(sits.Count, 1, $"seeds +{offset}: somebody sat down in a minute");
        int stoodUp = 0;
        foreach (var sit in sits)
        {
            var bench = sit.p.benches.Single(b => Flat(b.Seat - sit.at).magnitude < 0.01f);
            Assert.AreEqual(bench.Seat.x, sit.at.x, 1e-4f, $"{sit.p.name} sits right on the seat");
            var next = run.changes.FirstOrDefault(c => c.p == sit.p && c.t > sit.t);
            if (next.p == null) continue; // still sitting when the minute ended
            stoodUp++;
            Assert.That(next.t - sit.t, Is.InRange(Tuning.FakeSitMin - SimStep, Tuning.FakeSitMax + SimStep), $"{sit.p.name} sits 6-15 s");
            Assert.AreEqual(FakePlayer.Mode.Walk, next.mode, $"{sit.p.name} gets up and walks off");
        }
        Assert.GreaterOrEqual(stoodUp, 1, $"seeds +{offset}: somebody got up again");
    }

    [Test]
    public void SittingFakePlayerShowsTheBenchSide()
    {
        var crowd = Crowd();
        foreach (var bench in Named("Bench_").Select(b => b.GetComponent<Bench>()))
        {
            var p = crowd[0];
            p.SitOn(bench);
            Assert.AreEqual(FakePlayer.Mode.Sit, p.State);
            Assert.AreEqual(bench.Seat, p.transform.position);
            Assert.AreEqual(bench.facing, p.GetComponent<HeroAnimator>().WorldFacing, $"{bench.name}: looks the bench's way");
        }
    }

    [Test]
    public void FakePlayersNeverStandOnEachOther()
    {
        foreach (var (run, offset) in Crowds(0.01f)) // at Play's frame time
            Assert.Greater(run.minGap, 0.6f, $"seeds +{offset}, closest: {run.gapAt}");
    }

    [Test]
    public void SunIsWarmerThanTheMeadows()
    {
        var sun = Root("Sun").GetComponent<Light>();
        Assert.AreEqual(LightType.Directional, sun.type);
        Assert.Greater(sun.color.r - sun.color.b, 1f - 0.85f, "warmer than the shared (Diorama, Kat1 meadow) sun");
    }

    // final review: a place missing from the build would leave Travel black for good (it has no time-out)
    [Test]
    public void EveryPlaceIsInTheBuild()
    {
        var built = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => Path.GetFileNameWithoutExtension(s.path)).ToArray();
        foreach (var place in Session.Places) CollectionAssert.Contains(built, place, "SceneManager.LoadScene(place) needs it listed and enabled");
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
