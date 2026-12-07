using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Reads the built Assets/Scenes/Kat1.unity (opened additively and closed again, or used as is when already open).
public class Kat1SceneTests
{
    const string ScenePath = "Assets/Scenes/Kat1.unity";

    Scene scene;
    bool openedByTest;
    NavMeshSurface[] othersOff = { };

    [SetUp]
    public void OpenKat1()
    {
        scene = default;
        openedByTest = false;
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath), $"{ScenePath} is missing: run Tools/HD2D/Build Kat1 Scene");
        scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            openedByTest = true;
        }
        // The Diorama also sits at the origin: with both loaded, paths would cross into its NavMesh. Never loaded together in game.
        othersOff = Object.FindObjectsByType<NavMeshSurface>().Where(s => s.enabled && s.gameObject.scene != scene).ToArray();
        foreach (var s in othersOff) s.enabled = false;
    }

    [TearDown]
    public void CloseKat1()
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

    // Any object in the scene by name (exactly one).
    Transform Find(string name)
    {
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name == name).ToArray();
        Assert.AreEqual(1, all.Length, $"expected one '{name}'");
        return all[0];
    }

    Transform[] Named(string prefix) =>
        scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name.StartsWith(prefix)).ToArray();

    static float PathLength(Vector3 from, Vector3 to, out Vector3[] corners)
    {
        var path = new NavMeshPath();
        Assert.IsTrue(NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path), $"no path {from} -> {to}");
        Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, $"path {from} -> {to} is not complete");
        corners = path.corners;
        float length = 0f;
        for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
        return length;
    }

    static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

    static float DistanceToPolyline(Vector3 p, Vector3[] line)
    {
        float best = float.MaxValue;
        for (int i = 1; i < line.Length; i++)
        {
            Vector2 a = new(line[i - 1].x, line[i - 1].z), b = new(line[i].x, line[i].z), q = new(p.x, p.z);
            float t = Mathf.Clamp01(Vector2.Dot(q - a, b - a) / Mathf.Max((b - a).sqrMagnitude, 1e-6f));
            best = Mathf.Min(best, Vector2.Distance(q, a + t * (b - a)));
        }
        return best;
    }

    [Test]
    public void MapIsClosedAndHasEveryMarker()
    {
        var map = Kat1SceneBuilder.Map;
        int width = map[0].Length;
        Assert.IsTrue(map.All(r => r.Length == width), "every row is as wide as the first");
        Assert.IsTrue(map[0].All(ch => ch == '#') && map[^1].All(ch => ch == '#'), "top and bottom rows are wall");
        Assert.IsTrue(map.All(r => r[0] == '#' && r[^1] == '#'), "left and right columns are wall");
        int Count(char ch) => map.Sum(r => r.Count(c => c == ch));
        foreach (var single in "HdDKGPCAX") Assert.AreEqual(1, Count(single), $"one '{single}'");
        Assert.AreEqual(3, Count('E'), "three elite wolves");
        Assert.GreaterOrEqual(Count('L'), 8, "light shafts");
        Assert.GreaterOrEqual(map.Sum(r => r.Count(ch => ch != '#')), 2200, "expanded walkable footprint");
    }

    [Test]
    public void NavMeshPathFromStartToBossFitsTheExpandedRoute()
    {
        var start = Root("HeroStart").transform.position;
        Assert.AreEqual(Vector3.zero, start);
        float length = PathLength(start, Find("Spawn_Boss").position, out _);
        Debug.Log($"Kat1 HeroStart -> Spawn_Boss NavMesh path: {length:F1} units");
        Assert.That(length, Is.InRange(108f, 160f), "the main route is continuous through both combat zones");
    }

    [Test]
    public void EachWoodlandWingCanBeBypassed()
    {
        var map = Kat1SceneBuilder.Map;
        var start = Marker('H');
        var boss = Marker('K');
        var directions = new[] { (-1, 0), (1, 0), (0, -1), (0, 1) };
        foreach (var (left, right) in new[] { (0, 19), (19, 36), (37, 57) })
        {
            var seen = new HashSet<(int, int)> { start };
            var pending = new Queue<(int r, int c)>();
            pending.Enqueue(start);
            while (pending.Count > 0)
            {
                var (r, c) = pending.Dequeue();
                foreach (var (dr, dc) in directions)
                {
                    var (row, col) = (r + dr, c + dc);
                    if (row is >= 23 and <= 37 && col >= left && col <= right) continue;
                    if (map[row][col] != '#' && seen.Add((row, col))) pending.Enqueue((row, col));
                }
            }
            Assert.IsTrue(seen.Contains(boss), $"columns {left} through {right} have an alternate route");
        }

        (int, int) Marker(char marker)
        {
            int row = System.Array.FindIndex(map, s => s.Contains(marker));
            return (row, map[row].IndexOf(marker));
        }
    }

    [Test]
    public void FloorRunsMeadowDungeonBoss()
    {
        var start = Root("HeroStart").transform.position;
        var spawns = Root("Enemies").GetComponentsInChildren<EnemySpawn>(true);
        var woods = Root("Spawns").GetComponentsInChildren<EnemySpawn>(true);
        var packs = spawns.Concat(woods).GroupBy(s => s.group).ToArray();
        Assert.GreaterOrEqual(packs.Length, 21, "meadow, woodland and chest-guard packs");
        Assert.IsTrue(packs.All(p => !string.IsNullOrEmpty(p.Key) && p.Count() is >= 3 and <= 4));
        Assert.GreaterOrEqual(spawns.Length + woods.Length, 75);
        Assert.GreaterOrEqual(spawns.Concat(woods).Select(s => s.enemy.Variant).Distinct().Count(), 5);
        Assert.GreaterOrEqual(packs.Count(p => p.Select(s => s.enemy.Profile).Distinct().Count() > 1), 15, "mixed roles");
        foreach (var pack in packs)
            foreach (var member in pack)
                foreach (var other in pack)
                    Assert.LessOrEqual(Flat(member.transform.position, other.transform.position), member.alertRadius);

        var boars = Named("Spawn_Boar_");
        var archers = Named("Spawn_Archer_");
        Assert.GreaterOrEqual(boars.Length, 3);
        Assert.GreaterOrEqual(archers.Length, 3);
        var boss = Find("Spawn_Boss").position;
        float meadowTop = spawns.Max(s => s.transform.position.z);
        foreach (var t in boars.Concat(archers))
        {
            Assert.Greater(t.position.z, meadowTop, $"{t.name} is north of the meadow");
            Assert.Less(t.position.z, boss.z, $"{t.name} is south of the boss");
            PathLength(start, t.position, out _);
        }

        foreach (var s in spawns.Concat(woods))
        {
            Assert.Greater(Flat(s.transform.position, start), s.enemy.Profile.Notice, $"{s.name} outside notice range of the start");
            PathLength(start, s.transform.position, out _);
        }
    }

    [Test]
    public void BossAreaIsOpenWithOneEntranceAndTheGateBehind()
    {
        var boss = Find("Spawn_Boss").position;
        Assert.IsTrue(NavMesh.SamplePosition(boss, out var hit, 0.3f, NavMesh.AllAreas));
        for (int i = 0; i < 8; i++)
        {
            var p = boss + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 7f;
            Assert.IsFalse(NavMesh.Raycast(hit.position, p, out _, NavMesh.AllAreas), $"open floor 7 u from the boss at {i * 45} deg (about 18 u across)");
        }

        var door = Root("BossDoorStart").transform.position;
        var rootWall = Find("RootWall").position;
        Assert.Less(door.z, rootWall.z);
        Assert.Less(rootWall.z, boss.z);
        PathLength(boss, door, out var corners);
        Assert.Less(DistanceToPolyline(rootWall, new[] { boss }.Concat(corners).ToArray()), 1.5f, "the only way out passes the root wall");
        Assert.Less(PathLength(door, boss, out _), 20f, "the door is right outside the area");

        var gate = Find("Gate").position;
        Assert.Greater(gate.z, boss.z, "the second floor's gate stands behind the boss");
        PathLength(boss, gate, out _); // the wall and the gate's colliders stay out of the bake (BossArenaWallDoorAndGateAreWired)
    }

    [Test]
    public void SpringAndChestEndTheSidePaths()
    {
        var start = Root("HeroStart").transform.position;
        PathLength(start, Find("Spawn_Boss").position, out var main);
        foreach (var name in new[] { "Spring", "Chest" })
        {
            var p = Find(name).position;
            PathLength(start, p, out _);
            Assert.GreaterOrEqual(DistanceToPolyline(p, main), 10f, $"{name} is off the main route");
        }
        var map = Kat1SceneBuilder.Map;
        foreach (var ch in "PC")
        {
            int r = System.Array.FindIndex(map, row => row.Contains(ch)), c = map[r].IndexOf(ch);
            Assert.IsTrue(map[r][c - 1] == '=' || map[r][c + 1] == '=' || map[r - 1][c] == '=' || map[r + 1][c] == '=', $"a dirt path leads to '{ch}'");
        }
        var chest = Find("Chest").position;
        Assert.AreEqual(4, Named("Spawn_AlphaWolf").Concat(Named("Spawn_EliteWolf_")).Count(t => Flat(t.position, chest) < 9f), "the elite group guards the chest");
    }

    [Test]
    public void EdgeIsClosed()
    {
        var map = Kat1SceneBuilder.Map;
        var open = Enumerable.Range(0, map.Length).SelectMany(r => Enumerable.Range(0, map[r].Length).Where(c => map[r][c] != '#')
            .Select(c => Kat1SceneBuilder.CellCenter(r, c))).ToArray();
        float h = Kat1SceneBuilder.Cell / 2f;
        float minX = open.Min(p => p.x) - h, maxX = open.Max(p => p.x) + h, minZ = open.Min(p => p.z) - h, maxZ = open.Max(p => p.z) + h;

        // no NavMesh outside the open cells and none on the hedge tops
        var tri = NavMesh.CalculateTriangulation();
        Assert.Greater(tri.vertices.Length, 0);
        foreach (var v in tri.vertices)
        {
            Assert.Less(v.y, 0.3f, $"NavMesh on top of a wall at {v}");
            Assert.That(v.x, Is.InRange(minX, maxX));
            Assert.That(v.z, Is.InRange(minZ, maxZ));
        }

        // the camera sees about 11 u to the sides and ahead, 6 u behind: ground or dark fill everywhere
        var walls = Root("Walls").GetComponent<MeshRenderer>().bounds;
        Assert.LessOrEqual(walls.min.x, minX - 12f);
        Assert.GreaterOrEqual(walls.max.x, maxX + 12f);
        Assert.GreaterOrEqual(walls.max.z, maxZ + 12f);
        Assert.LessOrEqual(walls.min.z, minZ - 7f);
        // every cell of that rectangle is either a ground quad or a wall top: no holes in between
        var ground = Root("Ground").GetComponent<MeshFilter>().sharedMesh;
        var wallMesh = Root("Walls").GetComponent<MeshFilter>().sharedMesh;
        float cellArea = Kat1SceneBuilder.Cell * Kat1SceneBuilder.Cell;
        int groundCells = Mathf.RoundToInt(ground.triangles.Length / 6f), openCells = open.Length;
        Assert.AreEqual(openCells, groundCells, "one ground quad per open cell");
        int topCells = Mathf.RoundToInt(wallMesh.GetTriangles(1).Length / 6f);
        float coveredArea = (topCells + groundCells) * cellArea;
        Assert.AreEqual(walls.size.x * walls.size.z, coveredArea, cellArea * 0.5f, "ground + wall tops tile the whole rectangle");
    }

    [Test]
    public void WallsAreHedgesWithCanopyAndTrees()
    {
        var walls = Root("Walls");
        var materials = walls.GetComponent<MeshRenderer>().sharedMaterials;
        Assert.AreEqual(2, materials.Length, "hedge sides, dark canopy top");
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Floor1/tex_hedge.png"), materials[0].mainTexture);
        Assert.Less(materials[1].color.maxColorComponent, 0.6f, "the top is dark");
        Assert.IsNotNull(walls.GetComponent<MeshCollider>());
        var modifier = walls.GetComponent<NavMeshModifier>();
        Assert.IsTrue(modifier != null && modifier.overrideArea && modifier.area == 1, "wall tops are Not Walkable");

        var trees = Root("Forest").GetComponentsInChildren<SpriteRenderer>();
        Assert.Greater(trees.Length, 60, "trees dress the walls");
        Assert.IsTrue(trees.All(t => t.GetComponent<Billboard>() != null));
        int sprites = scene.GetRootGameObjects().Sum(r => r.GetComponentsInChildren<SpriteRenderer>(true).Length);
        Assert.Less(sprites, 1500, "billboards stay bounded for the larger floor");
        Assert.GreaterOrEqual(Named("TrailLantern_").Length, 10);
        Assert.GreaterOrEqual(Named("MossyRuin_").Length, 10);
        Assert.GreaterOrEqual(Named("OldBoundary_").Length, 10);
    }

    [Test]
    public void DungeonIsDimAndGreen()
    {
        var volume = Root("Dungeon Volume").GetComponent<Volume>();
        Assert.IsFalse(volume.isGlobal);
        Assert.Greater(volume.priority, 0f);
        var box = volume.GetComponent<BoxCollider>();
        Assert.IsTrue(box.isTrigger, "the hero walks through it");
        Assert.IsTrue(volume.sharedProfile.TryGet(out ColorAdjustments color));
        Assert.IsTrue(color.postExposure.overrideState && color.postExposure.value < 0f, "dimmer");
        var tint = color.colorFilter.value;
        Assert.IsTrue(color.colorFilter.overrideState && tint.g > tint.r && tint.g > tint.b, "greener");

        var bounds = box.bounds;
        bool Inside(Vector3 p) => bounds.Contains(new Vector3(p.x, bounds.center.y, p.z));
        foreach (var t in Named("Spawn_Boar_").Concat(Named("Spawn_Archer_")).Append(Find("Spawn_Boss")))
            Assert.IsTrue(Inside(t.position), $"{t.name} is in the dim part");
        Assert.IsFalse(Inside(Root("HeroStart").transform.position));
        foreach (var s in Root("Enemies").GetComponentsInChildren<EnemySpawn>()) Assert.IsFalse(Inside(s.transform.position), s.name);

        var shafts = Root("LightShafts").GetComponentsInChildren<SpriteRenderer>();
        Assert.GreaterOrEqual(shafts.Length, 4);
        Assert.IsTrue(shafts.All(s => Inside(s.transform.position) && s.shadowCastingMode == ShadowCastingMode.Off));

        // the volume blends by where the hero stands, not the camera 18 u behind
        var data = Root("CameraRig").GetComponentInChildren<UniversalAdditionalCameraData>();
        Assert.AreSame(Root("Hero").transform, data.volumeTrigger);
    }

    [Test]
    public void BoarsAreWired()
    {
        var clips = AssetDatabase.LoadAssetAtPath<DirectionalClips>("Assets/Game/Data/BoarClips.asset");
        foreach (var t in Named("Spawn_Boar_"))
        {
            var boar = t.GetComponent<EnemySpawn>().enemy;
            Assert.AreSame(Game.Rules.EnemyProfile.Boar, boar.Profile, t.name);
            Assert.AreSame(Root("Hero").GetComponent<HeroCombat>(), boar.hero, t.name);
            Assert.AreSame(t, boar.transform.parent, t.name);
            var animator = boar.GetComponent<EnemyAnimator>();
            foreach (Game.Rules.EnemyState state in System.Enum.GetValues(typeof(Game.Rules.EnemyState)))
                Assert.IsNotNull(clips.Find(animator.ClipFor(state)), $"{t.name}: no clip for {state}");
            Assert.AreEqual("charge", animator.ClipFor(Game.Rules.EnemyState.Charge));
            Assert.AreEqual("stun", animator.ClipFor(Game.Rules.EnemyState.Stunned));
            var stars = boar.transform.Find("Body/Stars").GetComponent<SpriteRenderer>();
            Assert.IsFalse(stars.enabled, "the stars show only while stunned");
            Assert.AreEqual(1, boar.GetComponentsInChildren<Collider>(true).Length, t.name + ": one collider, else a swing hits twice");
        }
    }

    [Test]
    public void ArchersAreWired()
    {
        var clips = AssetDatabase.LoadAssetAtPath<DirectionalClips>("Assets/Game/Data/ArcherClips.asset");
        var arrow = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Enemies/arrow.png");
        Assert.IsNotNull(arrow);
        Assert.GreaterOrEqual(Named("Spawn_Archer_").Length, 3);
        foreach (var t in Named("Spawn_Archer_"))
        {
            var archer = t.GetComponent<EnemySpawn>().enemy;
            Assert.AreSame(Game.Rules.EnemyProfile.Archer, archer.Profile, t.name);
            Assert.AreSame(Root("Hero").GetComponent<HeroCombat>(), archer.hero, t.name);
            Assert.AreSame(t, archer.transform.parent, t.name);
            Assert.AreSame(arrow, new SerializedObject(archer).FindProperty("arrow").objectReferenceValue, t.name);
            var animator = archer.GetComponent<EnemyAnimator>();
            foreach (Game.Rules.EnemyState state in System.Enum.GetValues(typeof(Game.Rules.EnemyState)))
                Assert.IsNotNull(clips.Find(animator.ClipFor(state)), $"{t.name}: no clip for {state}");
            Assert.AreEqual("draw", animator.ClipFor(Game.Rules.EnemyState.Draw));
            Assert.AreEqual("shoot", animator.ClipFor(Game.Rules.EnemyState.Recover), "holds the release after the shot");
            Assert.AreEqual(1, archer.GetComponentsInChildren<Collider>(true).Length, t.name + ": one collider, else a swing hits twice");
        }
    }

    [Test]
    public void HeroCameraHudAndSoundAreWired()
    {
        var hero = Root("Hero");
        var start = Root("HeroStart").transform;
        Assert.AreEqual(start.position, hero.transform.position);
        Assert.IsNotNull(hero.GetComponent<HeroRespawn>(), "dying goes to town");
        Assert.IsNotNull(hero.GetComponent<HeroCombat>());
        var rig = Root("CameraRig").GetComponent<CameraRig>();
        Assert.AreSame(hero.transform, rig.target);
        Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, rig.transform.rotation), 1e-3f, "fixed yaw 0 (Karar #44)");
        Assert.IsTrue(rig.GetComponentInChildren<Camera>().CompareTag("MainCamera"));
        Assert.IsNotNull(Root("Hud").GetComponent<Hud>());
        Assert.IsNotNull(Root("Hud").GetComponent<DialogBox>(), "the shared HUD carries the dialog box");
        Assert.IsNotNull(Root("Hud").GetComponent<InventoryPanel>(), "and the inventory panel");
        var skillPath = Root("Hud").GetComponent<SkillPathPanel>();
        Assert.IsNotNull(skillPath, "and the Skill Path");
        var skillSo = new SerializedObject(skillPath);
        Assert.AreEqual("Skills", ((UnityEngine.InputSystem.InputActionReference)skillSo.FindProperty("toggle").objectReferenceValue).action.name);
        Assert.AreSame(hero.GetComponent<HeroCombat>(), skillSo.FindProperty("hero").objectReferenceValue);
        Assert.IsNotNull(skillSo.FindProperty("sprites").objectReferenceValue);
        Assert.IsNotNull(Root("Hud").GetComponent<PauseMenu>(), "and the Esc menu");
        Assert.IsNotNull(Root("Hud").GetComponent<SettingsPanel>(), "with its settings");
        Assert.IsNull(Root("Hud").GetComponent<TitleScreen>(), "the title is the town's");
        Assert.IsNotNull(Root("Sfx").GetComponent<SfxPlayer>());
        Assert.IsTrue(Root("Global Volume").GetComponent<Volume>().isGlobal);
        Assert.AreEqual(LightType.Directional, Root("Sun").GetComponent<Light>().type);
        Assert.IsNotNull(Root("NavMesh").GetComponent<NavMeshSurface>().navMeshData);

        foreach (var spawn in Root("Enemies").GetComponentsInChildren<EnemySpawn>(true))
        {
            Assert.IsNotNull(spawn.enemy, spawn.name);
            Assert.AreSame(hero.GetComponent<HeroCombat>(), spawn.enemy.hero, spawn.name);
        }
    }

    [Test]
    public void EliteGroupIsOneAlphaAndThreeWolvesThatWakeTogether()
    {
        var alpha = Find("Spawn_AlphaWolf").GetComponent<EnemySpawn>();
        var elites = Named("Spawn_EliteWolf_").Select(t => t.GetComponent<EnemySpawn>()).ToArray();
        Assert.AreEqual(3, elites.Length);
        var group = elites.Append(alpha).ToArray();
        Assert.IsFalse(string.IsNullOrEmpty(alpha.group));
        Assert.IsTrue(group.All(s => s.group == alpha.group), "one group");
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EnemySpawn>(true));
        Assert.AreEqual(4, all.Count(s => s.group == alpha.group), "nobody else in it");
        foreach (var a in group)
            foreach (var b in group)
                Assert.LessOrEqual(Flat(a.transform.position, b.transform.position), a.alertRadius, $"{a.name} wakes {b.name}: whoever notices, all four come");

        var clips = AssetDatabase.LoadAssetAtPath<DirectionalClips>("Assets/Game/Data/WolfClips.asset");
        var hero = Root("Hero").GetComponent<HeroCombat>();
        foreach (var s in group)
        {
            Assert.AreSame(s == alpha ? Game.Rules.EnemyProfile.AlphaWolf : Game.Rules.EnemyProfile.Wolf, s.enemy.Profile, s.name);
            Assert.AreSame(hero, s.enemy.hero, s.name);
            Assert.AreSame(s.transform, s.enemy.transform.parent, s.name);
            Assert.AreEqual(1, s.enemy.GetComponentsInChildren<Collider>(true).Length, s.name + ": one collider");
            var animator = s.enemy.GetComponent<EnemyAnimator>();
            foreach (Game.Rules.EnemyState state in System.Enum.GetValues(typeof(Game.Rules.EnemyState)))
                Assert.IsNotNull(clips.Find(animator.ClipFor(state)), $"{s.name}: no clip for {state}");
        }
        var big = alpha.enemy;
        Assert.AreEqual(Vector3.one * 1.5f, big.transform.localScale, "the alpha is 1.5x the wolf");
        Assert.Less(big.Body.color.maxColorComponent, 0.8f, "and darker");
        Assert.AreEqual(1f, big.Body.color.a);
        Assert.AreEqual(Color.white, elites[0].enemy.Body.color);
    }

    [Test]
    public void ChestSpringAndEAreWired()
    {
        var art = "Assets/Art/Floor1/";
        var hero = Root("Hero");
        var interact = hero.GetComponent<HeroInteract>();
        Assert.IsNotNull(interact);
        var action = (UnityEngine.InputSystem.InputActionReference)new SerializedObject(interact).FindProperty("interact").objectReferenceValue;
        Assert.AreEqual("Interact", action.action.name);

        var chest = Find("Chest").GetComponent<Chest>();
        Assert.IsNotNull(chest);
        Assert.IsFalse(chest.Opened);
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<Sprite>($"{art}spr_chest_closed.png"), chest.GetComponent<SpriteRenderer>().sprite);
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<Sprite>($"{art}spr_chest_open.png"), new SerializedObject(chest).FindProperty("open").objectReferenceValue);
        var colliders = chest.GetComponents<Collider>();
        Assert.IsTrue(colliders.Any(c => c.isTrigger), "HeroInteract finds it");
        var solid = colliders.SingleOrDefault(c => !c.isTrigger);
        Assert.IsNotNull(solid, "the hero cannot walk through it");
        Assert.That(solid.bounds.size.x, Is.InRange(0.8f, 1.05f), "as wide as the 24 px sprite");
        Assert.LessOrEqual(solid.bounds.min.y, chest.transform.position.y + 0.01f, "stands on the ground");
        var modifier = chest.GetComponent<NavMeshModifier>();
        Assert.IsTrue(modifier != null && modifier.ignoreFromBuild, "the NavMesh stays as it was");

        var spring = Find("Spring").GetComponent<HealingSpring>();
        Assert.IsNotNull(spring);
        Assert.AreSame(hero.GetComponent<HeroCombat>(), spring.hero);
        var frames = new SerializedObject(spring).FindProperty("frames");
        Assert.AreEqual(3, frames.arraySize);
        for (int i = 0; i < 3; i++)
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<Sprite>($"{art}spr_spring_{i}.png"), frames.GetArrayElementAtIndex(i).objectReferenceValue);
        Assert.IsEmpty(spring.GetComponentsInChildren<Collider>(), "no collider: it checks the hero's distance");
    }

    // The way home: a crystal right by HeroStart, solid, on screen, clear of the path north.
    [Test]
    public void CrystalStandsByHeroStart()
    {
        var start = Root("HeroStart").transform.position;
        var crystal = Find("Crystal");
        Assert.IsNotNull(crystal.GetComponent<Crystal>());
        Assert.AreEqual(4, crystal.GetComponent<Crystal>().frames.Length);
        Assert.IsTrue(crystal.GetComponents<Collider>().Any(c => !c.isTrigger && c.enabled), "its base is solid");
        Assert.That(Flat(start, crystal.position), Is.InRange(1.5f, 3f), "right by HeroStart");
        Assert.Less(crystal.position.x, start.x, "beside the path north, not on it");
        Assert.IsTrue(NavMesh.SamplePosition(crystal.position, out var hit, 1.5f, NavMesh.AllAreas), "walkable next to it");
        PathLength(start, hit.position, out _);
    }

    [Test]
    public void BossArenaWallDoorAndGateAreWired()
    {
        var art = "Assets/Art/Floor1/";
        var hero = Root("Hero");
        var boss = Find("Spawn_Boss").GetComponentInChildren<Boss>(true);

        var wall = Find("RootWall");
        var arena = wall.GetComponent<BossArena>();
        Assert.IsNotNull(arena);
        Assert.AreSame(boss, arena.boss);
        Assert.AreSame(hero.GetComponent<HeroCombat>(), arena.hero);
        CollectionAssert.AreEqual(Enumerable.Range(0, 4).Select(k => AssetDatabase.LoadAssetAtPath<Sprite>($"{art}spr_root_wall_{k}.png")).ToArray(), arena.frames);
        Assert.AreSame(arena.frames[3], wall.GetComponent<SpriteRenderer>().sprite, "sunk: the way in is open");
        var box = wall.GetComponent<BoxCollider>();
        Assert.IsFalse(box.enabled, "open until the fight");
        Assert.IsFalse(box.isTrigger);
        Assert.AreEqual(0, wall.gameObject.layer, "Default: holds the rolling hero too");
        Assert.GreaterOrEqual(box.size.x, Kat1SceneBuilder.Cell, "fills the one-cell corridor");

        var door = Find("BossDoorStart");
        Assert.Less(door.position.z + 0.25f, wall.position.z - box.size.z / 2f, "the door point is outside the shut wall");
        Assert.Greater(boss.transform.position.z, wall.position.z, "the arena is north of its wall");

        var gate = Find("Gate").GetComponent<FloorGate>();
        Assert.IsNotNull(gate);
        Assert.AreSame(boss, gate.boss);
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<Sprite>($"{art}spr_gate_closed.png"), gate.GetComponent<SpriteRenderer>().sprite);
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<Sprite>($"{art}spr_gate_open.png"), gate.open);
        Assert.IsTrue(gate.glow != null && !gate.glow.enabled, "the light comes on when it opens");
        Assert.IsTrue(gate.shaft != null && !gate.shaft.activeSelf);
        var solid = gate.GetComponent<Collider>();
        Assert.IsTrue(solid != null && solid.enabled && !solid.isTrigger, "solid, shut or open (floor 2 is stage 4)");

        Assert.AreSame(boss, Root("CameraRig").GetComponent<CameraRig>().boss, "frames the fight");
    }

    [Test]
    public void BossIsWired()
    {
        var spawn = Find("Spawn_Boss");
        Assert.AreEqual(1, spawn.GetComponents<Component>().Length, "Spawn_Boss stays a plain point");
        var boss = spawn.GetComponentInChildren<Boss>(true);
        Assert.IsNotNull(boss);
        Assert.AreSame(spawn, boss.transform.parent);
        Assert.AreEqual(spawn.position, boss.transform.position);
        Assert.AreSame(Root("Hero").GetComponent<HeroCombat>(), boss.hero);
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset"), new SerializedObject(boss).FindProperty("fx").objectReferenceValue);
        Assert.AreSame(boss.Body, new SerializedObject(boss.GetComponent<SpriteFlash>()).FindProperty("body").objectReferenceValue);
        Assert.AreEqual("boss_idle_0", boss.Body.sprite.name);
        var clips = AssetDatabase.LoadAssetAtPath<DirectionalClips>("Assets/Game/Data/BossClips.asset");
        Assert.AreSame(clips, new SerializedObject(boss.GetComponent<BossAnimator>()).FindProperty("clips").objectReferenceValue);

        // one hittable collider on the Enemy layer (else a swing hits twice), one solid trunk the rolling hero cannot pass
        var colliders = boss.GetComponentsInChildren<Collider>(true);
        Assert.AreEqual(1, colliders.Count(c => c.gameObject.layer == HeroCombat.EnemyLayer), "one hittable collider");
        Assert.IsTrue(colliders.Any(c => c.gameObject.layer == 0 && !c.isTrigger), "a solid trunk on Default");
        Assert.IsTrue(colliders.All(c => !c.isTrigger));
        Assert.AreSame(boss, new SerializedObject(Root("Hud").GetComponent<Hud>()).FindProperty("boss").objectReferenceValue, "the HUD shows its bar");
    }

    [Test]
    public void Kat1IsInBuildSettingsOnce() // the order (Kasaba, Kat1, Diorama) is KasabaSceneTests'
    {
        var scenes = EditorBuildSettings.scenes;
        Assert.AreEqual(1, scenes.Count(s => s.path == ScenePath && s.enabled));
    }
}

// Runs the builder into a throw-away scene file, never the real Kat1.unity.
public class Kat1BuilderTests
{
    const string TempDir = "Assets/Game/Tests/_Tmp";
    const string TempScene = TempDir + "/Kat1Test.unity";

    [SetUp]
    public void MakeTempDir()
    {
        if (!AssetDatabase.IsValidFolder(TempDir)) AssetDatabase.CreateFolder("Assets/Game/Tests", "_Tmp");
    }

    [TearDown]
    public void DeleteTempDir()
    {
        var loaded = SceneManager.GetSceneByPath(TempScene);
        if (loaded.isLoaded) EditorSceneManager.CloseScene(loaded, true);
        AssetDatabase.DeleteAsset(TempDir);
    }

    [Test]
    public void BuildAtIsRerunnableAndLeavesOpenScenesAlone()
    {
        var open = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToArray();
        var state = open.Select(s => (s.path, s.isDirty, s.rootCount)).ToArray();
        var buildScenes = EditorBuildSettings.scenes.Select(s => (s.path, s.enabled)).ToArray();
        var realBytes = File.Exists(Kat1SceneBuilder.ScenePath) ? File.ReadAllBytes(Kat1SceneBuilder.ScenePath) : null;

        Kat1SceneBuilder.BuildAt(TempScene, false);
        Kat1SceneBuilder.BuildAt(TempScene, false);

        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(TempScene));
        Assert.IsFalse(SceneManager.GetSceneByPath(TempScene).isLoaded, "builder must close the scene it opens");
        CollectionAssert.AreEqual(state, open.Select(s => (s.path, s.isDirty, s.rootCount)).ToArray(), "open scenes must not change or get dirty");
        CollectionAssert.AreEqual(buildScenes, EditorBuildSettings.scenes.Select(s => (s.path, s.enabled)).ToArray());
        if (realBytes != null) CollectionAssert.AreEqual(realBytes, File.ReadAllBytes(Kat1SceneBuilder.ScenePath), "the real Kat1.unity was touched");
    }

    // The bake reads its own scene only: the package's "All" reads every loaded scene, and an open Diorama (also at the
    // origin) put its ground into Kat1's NavMesh (task 3). South of HeroStart Kat1 is hedge and forest; the Diorama is grass.
    [Test]
    public void BakeIgnoresAnOpenDiorama()
    {
        var diorama = SceneManager.GetSceneByPath(DioramaSceneBuilder.ScenePath);
        bool opened = !diorama.isLoaded;
        if (opened) diorama = EditorSceneManager.OpenScene(DioramaSceneBuilder.ScenePath, OpenSceneMode.Additive);
        var off = Object.FindObjectsByType<NavMeshSurface>().Where(s => s.enabled).ToArray();
        NavMeshDataInstance built = default;
        try
        {
            Kat1SceneBuilder.BuildAt(TempScene, false);
            foreach (var s in off) s.enabled = false; // only the built NavMesh answers
            built = NavMesh.AddNavMeshData(AssetDatabase.LoadAssetAtPath<NavMeshData>(TempDir + "/Kat1Test_NavMesh.asset"));
            Assert.IsTrue(NavMesh.SamplePosition(Vector3.zero, out _, 0.5f, NavMesh.AllAreas), "Kat1's own floor at HeroStart");
            foreach (var p in new[] { new Vector3(0f, 0f, -12f), new Vector3(-10f, 0f, -12f), new Vector3(10f, 0f, -12f) })
                Assert.IsFalse(NavMesh.SamplePosition(p, out _, 1f, NavMesh.AllAreas), $"Diorama ground in Kat1's NavMesh at {p}");
        }
        finally
        {
            if (built.valid) built.Remove();
            foreach (var s in off) if (s != null) s.enabled = true;
            if (opened) EditorSceneManager.CloseScene(diorama, true);
        }
    }
}
