using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Rules;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

// Rebuilds Assets/Scenes/Diorama.unity from scratch. The scene is made, saved and closed again as an additive
// scene, so whatever scene is open in the Editor is neither closed nor changed. Safe to run any number of times.
public static class DioramaSceneBuilder
{
    public const string ScenePath = "Assets/Scenes/Diorama.unity";

    const string ArtDir = "Assets/Art/Diorama/";
    const string MaterialDir = "Assets/Game/Materials/";
    const string SpriteMaterialPath = MaterialDir + "HD2DSprite.mat";
    const string HeroSetPath = "Assets/Game/Data/HeroSprites.asset";
    const string HeroClipsPath = "Assets/Game/Data/HeroCombatClips.asset";
    const string FxSpritesPath = "Assets/Game/Data/FxSprites.asset";
    const string SlimeClipsPath = "Assets/Game/Data/SlimeClips.asset";
    const string WolfClipsPath = "Assets/Game/Data/WolfClips.asset";
    const string BoarClipsPath = "Assets/Game/Data/BoarClips.asset";
    const string ArcherClipsPath = "Assets/Game/Data/ArcherClips.asset";
    const string ArrowPath = "Assets/Art/Enemies/arrow.png";
    const string ControlsPath = "Assets/Game/Input/Controls.inputactions";
    const string UiDir = "Assets/Game/UI/";
    const string HudPanelPath = UiDir + "HudPanel.asset";

    // A 32 px tile is 32/24 units (PPU 24), so one texel is 1/24 unit when a texture repeats this often per unit.
    const float TilesPerUnit = 24f / 32f;
    const float GroundSize = 30f;
    const float PathWidth = 2f;
    const float PathLift = 0.01f; // path floats above the ground so the two never z-fight
    const float StarsHeight = 1.05f; // the stun stars' centre: just over the boar's 24 px (1 unit) frame
    const float AlphaScale = 1.5f;   // the alpha wolf: the wolf, 1.5x and darker (spec)
    static readonly Color AlphaTint = new(0.72f, 0.66f, 0.78f); // 0.55 read as a black blob in shade

    // x, z, size (cubes), yaw. Hand placed: off the path and clear of the enemy homes. The first five are the 20 x 20 diorama's.
    static readonly (float x, float z, float size, float yaw)[] Rocks =
    {
        (-4.5f, 2.5f, 1.2f, 20f), (4f, -2f, 0.9f, 55f), (-6f, -3.5f, 1.45f, 80f), (3.5f, 5.5f, 0.65f, 10f), (7f, 3f, 1.1f, 35f),
        (-11f, -9f, 1.3f, 15f), (11.5f, 4f, 1f, 60f), (3f, -11f, 1.2f, 40f), (-10f, 1.5f, 0.8f, 25f), (-2.5f, 12f, 1.4f, 70f),
    };

    // Enemy homes outside their notice radius from HeroStart (the origin): slimes >= 6 units, in the start camera's view
    // (top corners) so the player sees them at once; wolves >= 8, off screen to the top right.
    static readonly (string name, float x, float z, string group, bool slime)[] Spawns =
    {
        ("Slime_A0", -6f, 4.8f, "SlimesA", true), ("Slime_A1", -3.2f, 5.6f, "SlimesA", true),
        ("Slime_B0", 5.5f, 4.5f, "SlimesB", true), ("Slime_B1", 6f, 5.9f, "SlimesB", true),
        ("Wolf_0", 6f, 10f, "Wolves", false), ("Wolf_1", 7.5f, 11f, "Wolves", false),
    };
    const float SpawnClearance = 1.5f; // no plant on an enemy's home

    // The smallest scene file Unity opens. EditorSceneManager.NewScene(Additive) refuses while an untitled scene is open
    // (the usual state of a fresh Editor), so every build starts from this file instead.
    const string EmptySceneFile = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!104 &1\nRenderSettings:\n  m_ObjectHideFlags: 0\n  serializedVersion: 10\n";

    // Everything the scene needs from the project. Loaded (and materials created) BEFORE the scene file is touched,
    // so a missing asset fails the build while the last good scene is still on disk.
    internal sealed class Inputs
    {
        public readonly Material SpriteMaterial = Load<Material>(SpriteMaterialPath);
        public readonly DirectionalSpriteSet HeroSet = Load<DirectionalSpriteSet>(HeroSetPath);
        public readonly DirectionalClips HeroClips = Load<DirectionalClips>(HeroClipsPath);
        public readonly FxSprites Fx = Load<FxSprites>(FxSpritesPath);
        public readonly DirectionalClips SlimeClips = Load<DirectionalClips>(SlimeClipsPath);
        public readonly DirectionalClips WolfClips = Load<DirectionalClips>(WolfClipsPath);
        public readonly DirectionalClips BoarClips = Load<DirectionalClips>(BoarClipsPath);
        public readonly DirectionalClips ArcherClips = Load<DirectionalClips>(ArcherClipsPath);
        public readonly Sprite Arrow = Load<Sprite>(ArrowPath);
        public readonly VolumeProfile Volume = Load<VolumeProfile>(HD2DProjectSetup.VolumePath);
        public readonly Sprite Tree = Load<Sprite>(ArtDir + "spr_tree.png");
        public readonly Sprite Bush = Load<Sprite>(ArtDir + "spr_bush.png");
        public readonly Sprite Flowers = Load<Sprite>(ArtDir + "spr_flowers.png");
        public readonly Sprite ShadowBlob = Load<Sprite>(ArtDir + "spr_shadow_blob.png");
        public readonly Sprite[] Tufts =
        {
            Load<Sprite>(ArtDir + "spr_grass_tuft_0.png"), Load<Sprite>(ArtDir + "spr_grass_tuft_1.png"), Load<Sprite>(ArtDir + "spr_grass_tuft_2.png"),
        };
        public readonly InputActionReference Move = ActionReference("Player/Move"), Run = ActionReference("Player/Run");
        public readonly InputActionReference Attack = ActionReference("Player/Attack"), Dodge = ActionReference("Player/Dodge");
        public readonly InputActionReference Skill1 = ActionReference("Player/Skill1"), Skill2 = ActionReference("Player/Skill2"), Skill3 = ActionReference("Player/Skill3");
        public readonly InputActionReference Interact = ActionReference("Player/Interact"), Pause = ActionReference("Player/Pause"), Potion = ActionReference("Player/Potion");
        public readonly InputActionReference Inventory = ActionReference("Player/Inventory"), Skills = ActionReference("Player/Skills");
        public readonly InputActionReference Professions = ActionReference("Player/Professions");
        public readonly Material Grass = LitMaterial("Ground_Grass", ArtDir + "tex_grass.png", Vector2.one * GroundSize * TilesPerUnit);
        public readonly Material Dirt = LitMaterial("Ground_Dirt", ArtDir + "tex_dirt.png", new Vector2(PathWidth, GroundSize) * TilesPerUnit);
        public readonly VisualTreeAsset HudTree = Load<VisualTreeAsset>(UiDir + "Hud.uxml");
        public readonly PanelSettings HudPanel = HudPanelSettings();
        public readonly Material[] RockMaterials = Rocks.Select((r, i) => LitMaterial($"Rock_{i}", ArtDir + "tex_rock.png", Vector2.one * r.size * TilesPerUnit)).ToArray();

        public Inputs()
        {
            if (HeroSet.downIdle == null || HeroSet.downIdle.Length == 0 || HeroSet.downIdle[0] == null)
                throw new InvalidOperationException($"{HeroSetPath} has no down-idle sprite (run Tools/HD2D/Build Hero Assets)");
        }
    }

    // The NavMesh agent (Humanoid, id 0) is sized for the enemies: the slime is 0.35 wide, the wolf 0.45. They never step up
    // (stepOffset 0), so a low climb keeps the mesh off the rocks.
    const float AgentRadius = 0.35f, AgentHeight = 1f, AgentClimb = 0.2f;

    [MenuItem("Tools/HD2D/Build Diorama Scene")]
    public static void Build() => BuildAt(ScenePath, true);

    // scenePath is a parameter so tests can build into a throw-away file instead of the real scene.
    public static void BuildAt(string scenePath, bool addToBuildSettings)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("Build Diorama Scene does not run in Play mode.");
            return;
        }

        var inputs = new Inputs(); // throws before anything is touched
        BuildScene(scenePath, () => Populate(inputs));

        if (addToBuildSettings) AddToBuildSettings(scenePath);
    }

    // The game's scenes in build order: the game starts in Kasaba. Any other scene comes after them.
    static readonly string[] BuildOrder = { KasabaSceneBuilder.ScenePath, Kat1SceneBuilder.ScenePath, ScenePath,
        Kat2SceneBuilder.ScenePath, Kat3SceneBuilder.ScenePath };

    /// <summary>Adds (or re-enables) scenePath in Build Settings and keeps BuildOrder; every scene builder calls this.</summary>
    public static void AddToBuildSettings(string scenePath)
    {
        int Rank(EditorBuildSettingsScene s) => Array.IndexOf(BuildOrder, s.path) is var i and >= 0 ? i : BuildOrder.Length;
        var scenes = EditorBuildSettings.scenes.Select(s => s.path == scenePath ? new EditorBuildSettingsScene(scenePath, true) : s).ToList();
        if (scenes.All(s => s.path != scenePath)) scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.OrderBy(Rank).ToArray(); // stable: the others keep their order
    }

    /// <summary>Writes a fresh scene at scenePath, fills it with populate (it ends by baking the NavMesh) and saves it,
    /// without touching the scenes open in the Editor. On any error the previous file is put back. Shared with Kat1.</summary>
    internal static void BuildScene(string scenePath, Action populate)
    {
        var stale = SceneManager.GetSceneByPath(scenePath);
        // A loaded copy would clash with the file about to be overwritten. It cannot be closed when it is the only scene.
        if (stale.isLoaded && SceneManager.sceneCount == 1) throw new InvalidOperationException($"{Path.GetFileNameWithoutExtension(scenePath)} is the only open scene: open another scene, then build");
        if (stale.isLoaded) EditorSceneManager.CloseScene(stale, true);

        var backup = File.Exists(scenePath) ? File.ReadAllBytes(scenePath) : null; // the last good scene, put back on any error
        var navMesh = Path.ChangeExtension(scenePath, null) + "_NavMesh.asset"; // the data goes next to the scene file
        var navBackup = File.Exists(navMesh) ? File.ReadAllBytes(navMesh) : null; // ...and the bake that scene was saved with
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(scenePath)); // fresh checkout may lack Assets/Scenes
            File.WriteAllText(scenePath, EmptySceneFile);
            AssetDatabase.ImportAsset(scenePath);
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive); // additive: the open scene stays as it is
            var previousActive = SceneManager.GetActiveScene();
            try
            {
                SceneManager.SetActiveScene(scene); // new objects and RenderSettings go to the active scene
                populate();
                SaveNavMesh(navMesh);
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException($"could not save {scenePath}");
            }
            finally
            {
                SceneManager.SetActiveScene(previousActive);
                EditorSceneManager.CloseScene(scene, true);
            }
        }
        catch
        {
            if (backup != null)
            {
                File.WriteAllBytes(scenePath, backup);
                AssetDatabase.ImportAsset(scenePath);
            }
            else AssetDatabase.DeleteAsset(scenePath); // there was no scene before: do not leave the empty stub
            if (navBackup != null)
            {
                File.WriteAllBytes(navMesh, navBackup); // the re-made asset keeps the path's GUID: the old scene finds it
                AssetDatabase.ImportAsset(navMesh, ImportAssetOptions.ForceUpdate);
            }
            else AssetDatabase.DeleteAsset(navMesh);
            throw;
        }
    }

    static void Populate(Inputs inputs)
    {
        BuildGround(inputs);
        BuildBounds();
        BuildRocks(inputs);
        BuildPlants(inputs);
        BuildLighting(inputs);
        var hero = BuildHero(inputs);
        BuildEnemies(inputs, hero.GetComponent<HeroCombat>());
        BuildCameraRig(inputs, hero);
        BuildHud(inputs, hero.GetComponent<HeroCombat>());
        BakeNavMesh(new GameObject("NavMesh"), CollectObjects.All); // last: every collider is in place
        BuildSfx();
    }

    internal static void BuildSfx()
    {
        var sfx = new GameObject("Sfx").AddComponent<SfxPlayer>().GetComponent<AudioSource>(); // RequireComponent adds it
        sfx.playOnAwake = false;
        sfx.spatialBlend = 0f;
    }

    // ---- terrain ----

    static void BuildGround(Inputs inputs)
    {
        var ground = Primitive(PrimitiveType.Plane, "Ground", inputs.Grass);
        ground.transform.localScale = new Vector3(GroundSize / 10f, 1f, GroundSize / 10f); // the plane mesh is 10 x 10

        var path = Primitive(PrimitiveType.Quad, "Path", inputs.Dirt, collider: false);
        path.transform.SetPositionAndRotation(new Vector3(0f, PathLift, 0f), Quaternion.Euler(90f, 0f, 0f)); // quad faces up, its y runs along +z
        path.transform.localScale = new Vector3(PathWidth, GroundSize, 1f);
    }

    // Invisible walls just outside the four edges: knockback pushed a standing hero off the ground into the void.
    static void BuildBounds()
    {
        const float thickness = 1f, height = 3f;
        var parent = new GameObject("Bounds").transform;
        foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
        {
            var wall = new GameObject($"Wall_{dir}").AddComponent<BoxCollider>();
            wall.transform.SetParent(parent, false);
            wall.transform.position = dir * (GroundSize + thickness) / 2f + Vector3.up * height / 2f;
            var across = new Vector3(Mathf.Abs(dir.z), 0f, Mathf.Abs(dir.x)) * (GroundSize + 2f * thickness);
            wall.size = across + new Vector3(Mathf.Abs(dir.x), 0f, Mathf.Abs(dir.z)) * thickness + Vector3.up * height;
        }
    }

    static void BuildRocks(Inputs inputs)
    {
        var parent = new GameObject("Rocks").transform;
        for (int i = 0; i < Rocks.Length; i++)
        {
            var (x, z, size, yaw) = Rocks[i];
            // One material per rock: tiling is per material and rocks differ in size, but every texel must be 1/24 unit.
            var rock = Primitive(PrimitiveType.Cube, $"Rock_{i}", inputs.RockMaterials[i]);
            rock.transform.SetParent(parent, false);
            rock.transform.SetLocalPositionAndRotation(new Vector3(x, size / 2f - 0.05f, z), Quaternion.Euler(0f, yaw, 0f));
            rock.transform.localScale = Vector3.one * size;
        }
    }

    static void BuildPlants(Inputs inputs)
    {
        var parent = new GameObject("Plants").transform;
        var rng = new System.Random(7);
        var big = new List<Vector3>(); // trees and bushes keep their distance from each other

        Vector3 Spot(float spacing)
        {
            for (int attempt = 0; attempt < 1000; attempt++)
            {
                var p = new Vector3((float)(rng.NextDouble() * 28.0 - 14.0), 0f, (float)(rng.NextDouble() * 28.0 - 14.0));
                if (Mathf.Abs(p.x) < PathWidth / 2f + 0.25f) continue; // nothing on (or hugging) the path
                if (Spawns.Any(s => Vector2.Distance(new Vector2(p.x, p.z), new Vector2(s.x, s.z)) < SpawnClearance)) continue;
                if (Rocks.Any(r => Vector2.Distance(new Vector2(p.x, p.z), new Vector2(r.x, r.z)) < r.size * 0.9f + 0.4f)) continue;
                if (big.Any(b => (b - p).sqrMagnitude < spacing * spacing)) continue;
                return p;
            }
            throw new InvalidOperationException("no free spot for a plant");
        }

        void Scatter(string name, Sprite[] sprites, int count, float spacing, bool trunk)
        {
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject($"{name}_{i}");
                go.transform.SetParent(parent, false);
                go.transform.position = Spot(spacing);
                if (spacing > 0f) big.Add(go.transform.position);
                AddSprite(go, sprites[i % sprites.Length], inputs.SpriteMaterial);
                if (trunk) AddTrunk(go);
            }
        }

        Scatter("Tree", new[] { inputs.Tree }, 12, 3f, true);
        Scatter("Bush", new[] { inputs.Bush }, 16, 2f, false);
        Scatter("Tuft", inputs.Tufts, 60, 0f, false);
        Scatter("Flowers", new[] { inputs.Flowers }, 12, 0f, false);
    }

    /// <summary>The 8 px trunk, about 1 unit tall: blocks the hero, stops a charging boar and breaks arrows. Kat1's trees too.</summary>
    internal static void AddTrunk(GameObject tree)
    {
        var capsule = tree.AddComponent<CapsuleCollider>();
        capsule.radius = 0.17f;
        capsule.height = 1f;
        capsule.center = new Vector3(0f, 0.5f, 0f);
    }

    // ---- navigation ----

    /// <summary>Bakes a NavMesh over the physics colliders (not the hero's or the enemies' own) on the project's enemy agent.
    /// Tests bake their own floors with it.</summary>
    public static NavMeshSurface BakeNavMesh(GameObject owner, CollectObjects collect)
    {
        var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0]);
        var agent = settings.FindProperty("m_Settings.Array.data[0]");
        agent.FindPropertyRelative("agentRadius").floatValue = AgentRadius;
        agent.FindPropertyRelative("agentHeight").floatValue = AgentHeight;
        agent.FindPropertyRelative("agentClimb").floatValue = AgentClimb;
        settings.ApplyModifiedPropertiesWithoutUndo();

        var surface = owner.AddComponent<NavMeshSurface>();
        surface.agentTypeID = 0;
        surface.collectObjects = collect;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = ~((1 << HeroCombat.HeroLayer) | (1 << HeroCombat.EnemyLayer));
        surface.overrideVoxelSize = true;
        surface.voxelSize = AgentRadius / 3f; // the default (radius 0.5 / 3) would round the erosion up to 0.5
        if (collect != CollectObjects.All)
        {
            surface.BuildNavMesh();
            return surface;
        }

        // In the Editor the package's "All" reads every loaded scene: an open Diorama leaked its ground and walls into Kat1.
        // So collect from the owner's scene only, with its NavMeshModifiers, and build the data the way the surface would.
        var roots = owner.scene.GetRootGameObjects();
        var markups = roots.SelectMany(r => r.GetComponentsInChildren<NavMeshModifier>()).Select(m => new NavMeshBuildMarkup
        {
            root = m.transform, overrideArea = m.overrideArea, area = m.area, ignoreFromBuild = m.ignoreFromBuild, applyToChildren = m.applyToChildren,
        }).ToList();
        var sources = new List<NavMeshBuildSource>();
        foreach (var root in roots)
        {
            var part = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(root.transform, surface.layerMask, surface.useGeometry, surface.defaultArea, false, markups, false, part);
            sources.AddRange(part);
        }
        var bounds = new Bounds(owner.transform.position, Vector3.zero);
        foreach (var s in sources) bounds.Encapsulate(((Collider)s.component).bounds);
        bounds.Expand(1f);
        surface.navMeshData = NavMeshBuilder.BuildNavMeshData(surface.GetBuildSettings(), sources, bounds, Vector3.zero, Quaternion.identity);
        surface.navMeshData.name = owner.scene.name + "_NavMesh";
        surface.AddData();
        return surface;
    }

    // Replaced on every build.
    static void SaveNavMesh(string path)
    {
        // the scene being built is the active one; FindAnyObjectByType could return another open scene's surface
        var surface = SceneManager.GetActiveScene().GetRootGameObjects().Select(g => g.GetComponentInChildren<NavMeshSurface>()).First(s => s != null);
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(surface.navMeshData, path);
    }

    // ---- light ----

    internal static void BuildLighting(Inputs inputs)
    {
        var go = new GameObject("Sun");
        go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        var sun = go.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.95f, 0.85f);
        sun.shadows = LightShadows.Soft;
        go.AddComponent<UniversalAdditionalLightData>();

        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.75f);
        RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.4f);
        RenderSettings.ambientGroundColor = new Color(0.25f, 0.22f, 0.2f);

        var volume = new GameObject("Global Volume").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = inputs.Volume;
    }

    // ---- hero and camera ----

    internal static GameObject BuildHero(Inputs inputs)
    {
        var set = inputs.HeroSet;
        var start = new GameObject("HeroStart").transform; // the hero starts here
        var hero = new GameObject("Hero");
        hero.transform.position = start.position;
        var controller = hero.AddComponent<CharacterController>(); // HeroMover requires it
        controller.radius = 0.25f;
        controller.height = 1.2f;
        // the controller rests skinWidth above the ground: lift the capsule by that much so the feet (transform origin) touch it
        controller.center = new Vector3(0f, 0.6f + controller.skinWidth, 0f);
        hero.AddComponent<HeroMover>();
        var animator = hero.AddComponent<HeroAnimator>();

        var body = new GameObject("Body");
        body.transform.SetParent(hero.transform, false);
        var renderer = AddSprite(body, set.downIdle[0], inputs.SpriteMaterial);

        AddContactShadow(hero, inputs, 1f);

        SetRef(animator, "set", set);
        SetRef(animator, "body", renderer);
        SetRef(animator, "clips", inputs.HeroClips);

        hero.AddComponent<SpriteFlash>();
        SetRef(hero.AddComponent<HitFx>(), "sprites", inputs.Fx);
        var combat = hero.AddComponent<HeroCombat>();
        SetRef(combat, "attack", inputs.Attack);
        SetRef(combat, "dodge", inputs.Dodge);
        SetRef(combat, "skill1", inputs.Skill1);
        SetRef(combat, "skill2", inputs.Skill2);
        SetRef(combat, "skill3", inputs.Skill3);
        SetRef(combat, "potion", inputs.Potion);
        SetRef(hero.AddComponent<HeroInteract>(), "interact", inputs.Interact);
        hero.AddComponent<HeroGather>(); // holds E on a GatherNode
        hero.AddComponent<HeroCraft>(); // works at a CraftStation (anvil or cutting bench) after the CraftPanel's "Üret"
        hero.AddComponent<HeroRespawn>();
        foreach (var t in hero.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = HeroCombat.HeroLayer; // enemies find the hero here
        return hero;
    }

    // Contact shadow (Karar #33): backlit, the thin legs' real shadow fades and the body looks detached.
    // Flat on the ground, unlit, casts nothing. The sprite pivot is its bottom edge, so shift back half its height to centre it.
    internal static void AddContactShadow(GameObject owner, Inputs inputs, float scale)
    {
        var shadow = new GameObject("Shadow");
        shadow.transform.SetParent(owner.transform, false);
        shadow.transform.localPosition = new Vector3(0f, PathLift * 2f, -inputs.ShadowBlob.bounds.size.y * scale / 2f);
        shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        shadow.transform.localScale = Vector3.one * scale;
        var blob = shadow.AddComponent<SpriteRenderer>();
        blob.sprite = inputs.ShadowBlob;
        blob.color = new Color(1f, 1f, 1f, 0.45f);
        blob.shadowCastingMode = ShadowCastingMode.Off;
    }

    // ---- enemies ----

    static void BuildEnemies(Inputs inputs, HeroCombat hero)
    {
        var parent = new GameObject("Enemies").transform;
        foreach (var (name, x, z, group, slime) in Spawns)
        {
            var spawnGo = new GameObject(name);
            spawnGo.transform.SetParent(parent, false);
            spawnGo.transform.position = new Vector3(x, 0f, z);
            var spawn = spawnGo.AddComponent<EnemySpawn>();
            spawn.group = group;
            spawn.enemy = BuildEnemy(inputs, spawnGo.transform, hero, slime ? Enemy.Species.Slime : Enemy.Species.Wolf);
        }
    }

    // One collider only (the CharacterController): a second one would take every swing twice.
    // The slime's jelly is 20 px (0.83 units) wide and 14 px tall; the wolf is 23 px (0.96 units) wide face on, 31 px long;
    // the boar is about as big as the wolf (32x24 px frames) and gets the wolf's body; the archer, a person, the slime's.
// The alpha wolf is the wolf with the whole object scaled by AlphaScale (body, shadow and controller grow together) and
// its sprite tinted through SpriteRenderer.color (SpriteFlash only touches the alpha and its own property block).
    public const float SmallBodyRadius = 0.35f, BigBodyRadius = 0.45f; // slime and archer; wolf, boar and (scaled) alpha
    public const float MiniBossBodyRadius = 0.6f;
    internal static Enemy BuildEnemy(Inputs inputs, Transform spawn, HeroCombat hero, Enemy.Species species,
        DirectionalClips customClips = null, Sprite customProjectile = null,
        EnemyVariant variant = EnemyVariant.Standard, string displayName = null)
    {
        bool slime = species == Enemy.Species.Slime;
        var profile = Enemy.BaseProfile(species);
        bool archer = profile.Kind == EnemyKind.Ranged;
        bool small = slime || archer;
        var mini = MiniBossRoster.Find((Foe)(int)species);
        if (mini != null) archer = mini.Moves.Any(m => m.Profile.Kind == EnemyKind.Ranged); // a mixed design (Kum Yılanı) still shows its release pose
        var clips = customClips ?? (species switch
        {
            Enemy.Species.Wolf or Enemy.Species.AlphaWolf => inputs.WolfClips, Enemy.Species.Boar => inputs.BoarClips, Enemy.Species.Archer => inputs.ArcherClips,
            _ => inputs.SlimeClips,
        });
        var go = new GameObject(displayName ?? species.ToString());
        go.transform.SetParent(spawn, false);
        var controller = go.AddComponent<CharacterController>();
        controller.radius = mini != null ? MiniBossBodyRadius : profile.Pattern != ElitePattern.None ? (small ? .44f : .52f) :
            small ? SmallBodyRadius : BigBodyRadius;
        controller.height = controller.radius * 2f;
        controller.center = new Vector3(0f, controller.radius + controller.skinWidth, 0f);
        controller.stepOffset = 0f; // never step up onto a mate or the hero

        var body = new GameObject("Body");
        body.transform.SetParent(go.transform, false);
        var renderer = AddSprite(body, clips.Find("idle").down[0], inputs.SpriteMaterial);
        AddContactShadow(go, inputs, small ? 0.8f : 1.1f);

        var enemy = go.AddComponent<Enemy>();
        SetRef(enemy, "body", renderer);
        enemy.hero = hero;
        SetRef(go.AddComponent<SpriteFlash>(), "body", renderer);
        var animator = go.AddComponent<EnemyAnimator>();
        SetRef(animator, "clips", clips);
        if (variant != EnemyVariant.Standard)
        {
            var config = new SerializedObject(enemy);
            config.FindProperty("variant").intValue = (int)variant;
            config.ApplyModifiedPropertiesWithoutUndo();
        }
        if (!slime)
        {
            var so = new SerializedObject(enemy);
            so.FindProperty("species").intValue = (int)species;
            if (archer) so.FindProperty("arrow").objectReferenceValue = customProjectile ?? inputs.Arrow;
            so.ApplyModifiedPropertiesWithoutUndo();
            bool boar = species == Enemy.Species.Boar;
            so = new SerializedObject(animator); // idle, hurt and stun keep their names
            so.FindProperty("move").stringValue = archer ? "walk" : "run";
            so.FindProperty("windup").stringValue = boar ? "paw" : archer ? "draw" : "crouch";
            so.FindProperty("lunge").stringValue = boar ? "charge" : archer ? "shoot" : "bite";
            if (archer) so.FindProperty("recover").stringValue = "shoot";
            if (customClips != null)
            {
                so.FindProperty("move").stringValue = "walk";
                so.FindProperty("windup").stringValue = "windup";
                so.FindProperty("lunge").stringValue = "strike";
                so.FindProperty("recover").stringValue = archer ? "strike" : "idle";
                so.FindProperty("death").stringValue = "dead";
            }
            if (boar)
            {
                so.FindProperty("stun").stringValue = "stun";
                var stars = new GameObject("Stars");
                stars.transform.SetParent(body.transform, false);
                stars.transform.localPosition = Vector3.up * StarsHeight;
                var starsRenderer = stars.AddComponent<SpriteRenderer>();
                starsRenderer.sharedMaterial = inputs.SpriteMaterial;
                starsRenderer.shadowCastingMode = ShadowCastingMode.Off;
                starsRenderer.enabled = false;
                so.FindProperty("stars").objectReferenceValue = starsRenderer;
                var frames = so.FindProperty("starFrames");
                frames.arraySize = inputs.Fx.stun.Length;
                for (int i = 0; i < frames.arraySize; i++) frames.GetArrayElementAtIndex(i).objectReferenceValue = inputs.Fx.stun[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        if (profile.Pattern != ElitePattern.None)
        {
            var attack = go.AddComponent<EliteAttack>();
            SetRef(attack, "fx", inputs.Fx);
            SetRef(enemy, "eliteAttack", attack);
        }
        if (mini != null) // its pool (MiniBoss.minions) is MiniBossSceneBuilder's
        {
            var boss = go.AddComponent<MiniBoss>();
            boss.id = mini.Id;
            SetRef(boss, "fx", inputs.Fx);
            go.AddComponent<MiniBossTag>();
        }
        float variantScale = variant switch
        {
            EnemyVariant.Skirmisher => .87f,
            EnemyVariant.Bulwark => 1.18f,
            EnemyVariant.Captain => 1.15f,
            _ => 1f,
        };
        var variantTint = variant switch
        {
            EnemyVariant.Skirmisher => new Color(.65f, 1f, .83f),
            EnemyVariant.Bulwark => new Color(.87f, .74f, .60f),
            EnemyVariant.Captain => new Color(1f, .66f, .57f),
            EnemyVariant.Volley => new Color(.83f, .73f, 1f),
            _ => Color.white,
        };
        if (species == Enemy.Species.AlphaWolf)
        {
            variantScale *= AlphaScale;
            variantTint *= AlphaTint;
        }
        go.transform.localScale = Vector3.one * variantScale;
        renderer.color = variantTint;
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = HeroCombat.EnemyLayer;
        return enemy;
    }

    internal static CameraRig BuildCameraRig(Inputs inputs, GameObject hero)
    {
        // Rig root starts at the hero so the first frame does not glide; HeroMover steers by this root's yaw.
        var rigGo = new GameObject("CameraRig");
        rigGo.transform.position = hero.transform.position;
        var rig = rigGo.AddComponent<CameraRig>();
        rig.target = hero.transform;

        var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" }; // Billboard and HeroAnimator use Camera.main
        cameraGo.transform.SetParent(rigGo.transform, false);
        var camera = cameraGo.AddComponent<Camera>();
        camera.orthographic = false;
        camera.fieldOfView = 25f;
        cameraGo.AddComponent<AudioListener>();
        cameraGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true; // default renderer: the project has one
        rig.Tick(0f); // places the camera child exactly as at runtime (dt 0: the rig does not move)

        var mover = hero.GetComponent<HeroMover>();
        SetRef(mover, "move", inputs.Move);
        SetRef(mover, "run", inputs.Run);
        SetRef(mover, "cameraPivot", rigGo.transform);
        return rig;
    }

    internal static GameObject BuildHud(Inputs inputs, HeroCombat hero)
    {
        var go = new GameObject("Hud");
        var doc = go.AddComponent<UIDocument>(); // before Hud: its OnEnable makes the tree Hud.OnEnable queries
        doc.panelSettings = inputs.HudPanel;
        doc.visualTreeAsset = inputs.HudTree;
        SetRef(go.AddComponent<Hud>(), "hero", hero);
        var menu = go.AddComponent<TravelMenu>(); // after the UIDocument too; never opens where there is no crystal
        SetRef(menu, "move", inputs.Move);
        SetRef(menu, "interact", inputs.Interact);
        SetRef(menu, "close", inputs.Pause);
        var dialog = go.AddComponent<DialogBox>(); // the NPCs' talk; a click is the Attack button, W/S steer its choices
        SetRef(dialog, "move", inputs.Move);
        SetRef(dialog, "interact", inputs.Interact);
        SetRef(dialog, "click", inputs.Attack);
        SetRef(dialog, "close", inputs.Pause);
        var inventory = go.AddComponent<InventoryPanel>(); // I; the bag's icons are the drops' (FxSprites.items)
        SetRef(inventory, "toggle", inputs.Inventory);
        SetRef(inventory, "close", inputs.Pause);
        SetRef(inventory, "hero", hero);
        SetRef(inventory, "sprites", inputs.Fx);
        var skillPath = go.AddComponent<SkillPathPanel>(); // P; the style page, the trees, the four slots
        SetRef(skillPath, "toggle", inputs.Skills);
        SetRef(skillPath, "close", inputs.Pause);
        SetRef(skillPath, "hero", hero);
        SetRef(skillPath, "sprites", inputs.Fx);
        var professions = go.AddComponent<ProfessionsPanel>(); // K; the main slots, gathering, the known recipes
        SetRef(professions, "toggle", inputs.Professions);
        SetRef(professions, "close", inputs.Pause);
        SetRef(professions, "hero", hero);
        var shop = go.AddComponent<ShopPanel>(); // Bora's "Dükkân"; never opens where he is not
        SetRef(shop, "close", inputs.Pause);
        SetRef(shop, "sprites", inputs.Fx);
        var craft = go.AddComponent<CraftPanel>(); // a CraftStation's E and a trainer's "Tarifler"; never opens where they are not
        SetRef(craft, "close", inputs.Pause);
        SetRef(craft, "hero", hero);
        SetRef(craft, "sprites", inputs.Fx);
        SetRef(go.AddComponent<SettingsPanel>(), "move", inputs.Move); // the Esc menu's "Ayarlar"
        var pause = go.AddComponent<PauseMenu>(); // Esc / Start when no other panel is open
        SetRef(pause, "move", inputs.Move);
        SetRef(pause, "interact", inputs.Interact);
        SetRef(pause, "close", inputs.Pause);
        return go;
    }

    // The travel crystal (town square, Kat1's start): its shimmer frames and the E that opens the travel menu. The caller
    // gives it its sprite and solid base.
    internal static void AddCrystal(GameObject go) =>
        go.AddComponent<Crystal>().frames = Enumerable.Range(0, 4).Select(i => Load<Sprite>($"Assets/Art/Town/spr_crystal_{i}.png")).ToArray();

    // ---- helpers ----

    // Constant pixel size; Hud picks a whole-number scale from the screen height at runtime. Reuses the asset when it exists.
    static PanelSettings HudPanelSettings()
    {
        var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(HudPanelPath);
        if (panel == null)
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            AssetDatabase.CreateAsset(panel, HudPanelPath);
        }
        panel.themeStyleSheet = Load<ThemeStyleSheet>(UiDir + "HudTheme.tss"); // the default runtime theme: the labels' font
        panel.scaleMode = PanelScaleMode.ConstantPixelSize;
        panel.scale = 1f;
        panel.referenceSpritePixelsPerUnit = 24f; // PPU of the art
        EditorUtility.SetDirty(panel);
        return panel;
    }

    internal static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) throw new FileNotFoundException($"scene builder needs {path}");
        return asset;
    }

    // CreatePrimitive puts the object in the active scene, which is the Diorama while it is built.
    internal static GameObject Primitive(PrimitiveType type, string name, Material material, bool collider = true)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // Matte URP Lit material with a crisp (Point, set by the importer) texture; reuses the asset when it exists.
    internal static Material LitMaterial(string name, string texturePath, Vector2 tiling)
    {
        var texture = Load<Texture2D>(texturePath);
        var path = $"{MaterialDir}{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.mainTexture = texture;
        material.mainTextureScale = tiling;
        material.SetFloat("_Smoothness", 0f);
        EditorUtility.SetDirty(material);
        return material;
    }

    internal static SpriteRenderer AddSprite(GameObject go, Sprite sprite, Material material)
    {
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.On;
        renderer.receiveShadows = true;
        go.AddComponent<Billboard>();
        return renderer;
    }

    // The importer makes two sets of references per action; the hidden ones are legacy, the visible ones are current.
    static InputActionReference ActionReference(string actionPath)
    {
        var reference = AssetDatabase.LoadAllAssetsAtPath(ControlsPath).OfType<InputActionReference>()
            .FirstOrDefault(r => r.name == actionPath && (r.hideFlags & HideFlags.HideInHierarchy) == 0);
        if (reference == null) throw new InvalidOperationException($"{ControlsPath} has no action reference '{actionPath}'");
        return reference;
    }

    /// <summary>v1.5.1: the pale ring at a floor boss's home, hidden until the beaten boss waits to come back.</summary>
    internal static BossRespawnMark BuildRespawnMark(Inputs inputs, FloorBoss boss, string name, HeroCombat hero, Vector3 at)
    {
        var mark = new GameObject("BossRespawnMark").AddComponent<BossRespawnMark>();
        mark.transform.position = at;
        mark.boss = boss;
        mark.displayName = name;
        mark.hero = hero;
        var ring = new GameObject("Ring").AddComponent<SpriteRenderer>();
        ring.transform.SetParent(mark.transform, false);
        ring.transform.SetLocalPositionAndRotation(Vector3.up * .02f, HitFx.SlashRotation(Vector3.right)); // flat, as GroundMarker
        ring.transform.localScale = Vector3.one * (mark.radius / GroundMarker.ArtRadius);
        ring.sprite = inputs.Fx.markLine[(int)BossPattern.Rain];
        ring.color = new Color(1f, 1f, 1f, .35f);
        ring.shadowCastingMode = ShadowCastingMode.Off;
        ring.receiveShadows = false;
        ring.enabled = false;
        return mark;
    }

    // Private [SerializeField]s are set through SerializedObject.
    internal static void SetRef(Component component, string field, Object value)
    {
        var so = new SerializedObject(component);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
