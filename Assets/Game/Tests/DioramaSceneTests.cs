using System.IO;
using System.Linq;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Reads the built Assets/Scenes/Diorama.unity. If it is already open (Task 10 works with it as the only scene) the loaded
// scene is used and left open; otherwise it is opened additively and closed again. Nothing is ever saved.
public class DioramaSceneTests
{
    const string ScenePath = "Assets/Scenes/Diorama.unity";
    const string ArtPath = "Assets/Art/Diorama/";
    const float TilesPerUnit = 24f / 32f; // a 32 px tile is 32/24 units, so one texel is 1/24 unit

    Scene scene;
    bool openedByTest;

    [SetUp]
    public void OpenDiorama()
    {
        scene = default;
        openedByTest = false;
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath), $"{ScenePath} is missing: run Tools/HD2D/Build Diorama Scene");
        scene = SceneManager.GetSceneByPath(ScenePath);
        if (scene.isLoaded) return;
        scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        openedByTest = true;
    }

    [TearDown]
    public void CloseDiorama()
    {
        if (openedByTest && scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
    }

    GameObject Root(string name)
    {
        var go = scene.GetRootGameObjects().FirstOrDefault(r => r.name == name);
        Assert.IsNotNull(go, $"no root object '{name}' in {ScenePath}");
        return go;
    }

    // Private [SerializeField] values are read through SerializedObject.
    static Object Field(Component c, string name) => new SerializedObject(c).FindProperty(name).objectReferenceValue;
    static T Art<T>(string file) where T : Object => AssetDatabase.LoadAssetAtPath<T>(ArtPath + file);

    [Test]
    public void GroundAndRocksExist()
    {
        var grass = Art<Texture2D>("tex_grass.png");
        Assert.IsNotNull(grass);
        var ground = Root("Ground");
        var groundMaterial = ground.GetComponent<MeshRenderer>().sharedMaterial;
        Assert.AreSame(grass, groundMaterial.mainTexture);
        Assert.AreEqual(30f * TilesPerUnit, groundMaterial.mainTextureScale.x, 1e-3f);
        Assert.AreEqual(30f * TilesPerUnit, groundMaterial.mainTextureScale.y, 1e-3f);
        Assert.AreEqual(30f, ground.GetComponent<MeshFilter>().sharedMesh.bounds.size.x * ground.transform.lossyScale.x, 1e-3f);
        Assert.IsNotNull(ground.GetComponent<Collider>(), "the hero needs ground to stand on");

        // invisible walls on the four edges: a knockback must never push the hero off into the void (seen in Play)
        var walls = Root("Bounds").GetComponentsInChildren<BoxCollider>();
        Assert.AreEqual(4, walls.Length);
        Assert.IsEmpty(Root("Bounds").GetComponentsInChildren<Renderer>());
        foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            Assert.IsTrue(walls.Any(w => w.bounds.Contains(dir * 15.2f + Vector3.up * 0.5f) && !w.bounds.Contains(dir * 14.8f + Vector3.up * 0.5f)), $"wall at {dir * 15f}");

        var path = Root("Path");
        Assert.AreSame(Art<Texture2D>("tex_dirt.png"), path.GetComponent<MeshRenderer>().sharedMaterial.mainTexture);
        Assert.AreEqual(2f, path.transform.lossyScale.x, 1e-3f, "path is 2 units wide");
        Assert.Greater(path.transform.position.y, 0f, "path sits above the ground (no z-fighting)");

        var rocks = Root("Rocks").transform;
        Assert.AreEqual(10, rocks.childCount);
        foreach (Transform rock in rocks)
        {
            Assert.IsNotNull(rock.GetComponent<Collider>(), rock.name);
            float size = rock.localScale.x;
            Assert.That(size, Is.InRange(0.6f, 1.5f), rock.name);
            var material = rock.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.AreSame(Art<Texture2D>("tex_rock.png"), material.mainTexture, rock.name);
            Assert.AreEqual(size * TilesPerUnit, material.mainTextureScale.x, 1e-3f, rock.name + " texel density");
        }
    }

    [Test]
    public void PlantsAreShadowedBillboards()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/HD2DSprite.mat");
        var plants = Root("Plants").GetComponentsInChildren<SpriteRenderer>();
        Assert.AreEqual(100, plants.Length); // 12 trees, 16 bushes, 60 tufts, 12 flowers
        foreach (var plant in plants)
        {
            Assert.IsNotNull(plant.sprite, plant.name);
            Assert.AreSame(material, plant.sharedMaterial, plant.name);
            Assert.AreEqual(ShadowCastingMode.On, plant.shadowCastingMode, plant.name);
            Assert.IsTrue(plant.receiveShadows, plant.name);
            Assert.IsNotNull(plant.GetComponent<Billboard>(), plant.name);
            Assert.Greater(Mathf.Abs(plant.transform.position.x), 1f, plant.name + " is on the path");
        }

        int Count(string spritePrefix) => plants.Count(p => p.sprite.name.StartsWith(spritePrefix));
        Assert.AreEqual(12, Count("spr_tree"));
        Assert.AreEqual(16, Count("spr_bush"));
        Assert.AreEqual(60, Count("spr_grass_tuft"));
        Assert.AreEqual(12, Count("spr_flowers"));
        Assert.That(plants.Max(p => Mathf.Abs(p.transform.position.x)), Is.GreaterThan(11f), "spread over the 30 x 30 ground");
        Assert.That(plants.Max(p => Mathf.Abs(p.transform.position.z)), Is.GreaterThan(11f), "spread over the 30 x 30 ground");

        foreach (var tree in plants.Where(p => p.sprite.name == "spr_tree"))
            Assert.IsNotNull(tree.GetComponent<CapsuleCollider>(), tree.name + " trunk");
    }

    [Test]
    public void HeroIsWired()
    {
        var hero = Root("Hero");
        Assert.AreEqual(Vector3.zero, hero.transform.position);
        var controller = hero.GetComponent<CharacterController>();
        Assert.IsNotNull(controller);
        Assert.AreEqual(0.25f, controller.radius, 1e-4f);
        Assert.AreEqual(1.2f, controller.height, 1e-4f);
        Assert.AreEqual(0.6f + controller.skinWidth, controller.center.y, 1e-4f, "capsule lifted by skinWidth so the feet touch the ground");

        var mover = hero.GetComponent<HeroMover>();
        Assert.IsNotNull(mover);
        Assert.AreEqual("Move", ((InputActionReference)Field(mover, "move")).action.name);
        Assert.AreEqual("Run", ((InputActionReference)Field(mover, "run")).action.name);
        Assert.AreSame(Root("CameraRig").transform, Field(mover, "cameraPivot"));

        var animator = hero.GetComponent<HeroAnimator>();
        Assert.IsNotNull(animator);
        var set = AssetDatabase.LoadAssetAtPath<DirectionalSpriteSet>("Assets/Game/Data/HeroSprites.asset");
        Assert.AreSame(set, Field(animator, "set"));

        var body = hero.transform.Find("Body");
        Assert.IsNotNull(body, "Hero has no Body child");
        var renderer = body.GetComponent<SpriteRenderer>();
        Assert.AreSame(renderer, Field(animator, "body"));
        Assert.AreSame(set.downIdle[0], renderer.sprite);
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/HD2DSprite.mat"), renderer.sharedMaterial);
        Assert.IsNotNull(body.GetComponent<Billboard>());
        Assert.AreEqual(ShadowCastingMode.On, renderer.shadowCastingMode);
        Assert.IsTrue(renderer.receiveShadows);
        var shadow = hero.transform.Find("Shadow");
        Assert.IsNotNull(shadow, "Hero has no contact shadow (Karar #33)");
        var blob = shadow.GetComponent<SpriteRenderer>();
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Diorama/spr_shadow_blob.png"), blob.sprite);
        Assert.IsNull(shadow.GetComponent<Billboard>(), "the blob lies flat, it must not turn to the camera");
        Assert.AreEqual(ShadowCastingMode.Off, blob.shadowCastingMode);
        Assert.Less(blob.color.a, 1f);
        Assert.Less(Vector3.Distance(Vector3.up, -shadow.forward), 1e-4f, "sprite face points up"); // sprites face local -Z
        Assert.AreEqual(0f, blob.bounds.center.x, 1e-3f);
        Assert.AreEqual(0f, blob.bounds.center.z, 1e-3f, "centred under the feet");
    }

    [Test]
    public void HeroCanFight()
    {
        var hero = Root("Hero");
        var combat = hero.GetComponent<HeroCombat>();
        Assert.IsNotNull(combat);
        foreach (var (field, action) in new[] { ("attack", "Attack"), ("dodge", "Dodge"), ("skill1", "Skill1"), ("skill2", "Skill2"), ("skill3", "Skill3"), ("potion", "Potion") })
            Assert.AreEqual(action, ((InputActionReference)Field(combat, field)).action.name, field);
        Assert.IsNotNull(hero.GetComponent<SpriteFlash>());
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<FxSprites>("Assets/Game/Data/FxSprites.asset"), Field(hero.GetComponent<HitFx>(), "sprites"));
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<DirectionalClips>("Assets/Game/Data/HeroCombatClips.asset"), Field(hero.GetComponent<HeroAnimator>(), "clips"));
        foreach (var t in hero.GetComponentsInChildren<Transform>(true))
            Assert.AreEqual(HeroCombat.HeroLayer, t.gameObject.layer, t.name);
    }

    [Test]
    public void NavMeshIsBakedAndSavedWithTheScene()
    {
        var surface = Root("NavMesh").GetComponent<NavMeshSurface>();
        Assert.IsNotNull(surface.navMeshData);
        Assert.IsTrue(AssetDatabase.Contains(surface.navMeshData), "the baked data is an asset the scene keeps");
        Assert.AreEqual(0.35f, NavMesh.GetSettingsByID(surface.agentTypeID).agentRadius, 1e-3f, "fits the slime and the wolf");

        var path = new NavMeshPath();
        foreach (var spawn in Root("Enemies").GetComponentsInChildren<EnemySpawn>(true))
        {
            Assert.IsTrue(NavMesh.CalculatePath(Vector3.zero, spawn.transform.position, NavMesh.AllAreas, path), spawn.name);
            Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, $"the hero's start reaches {spawn.name}'s home");
        }
        foreach (Transform rock in Root("Rocks").transform)
            Assert.IsFalse(NavMesh.SamplePosition(new Vector3(rock.position.x, 0f, rock.position.z), out _, 0.2f, NavMesh.AllAreas), $"{rock.name} is a hole");
    }

    [Test]
    public void EnemiesSpawnAwayFromTheStartInTheClear()
    {
        var start = Root("HeroStart").transform;
        Assert.AreEqual(Vector3.zero, start.position);
        Assert.IsNotNull(Root("Hero").GetComponent<HeroRespawn>());

        var spawns = Root("Enemies").GetComponentsInChildren<EnemySpawn>(true);
        Assert.AreEqual(6, spawns.Length);
        Assert.IsTrue(spawns.All(s => s.enemy != null), "every spawn has its enemy");
        var slimes = spawns.Where(s => s.enemy.Profile == Game.Rules.EnemyProfile.Slime).ToArray();
        Assert.AreEqual(4, slimes.Length, "4 slimes");
        CollectionAssert.AreEquivalent(new[] { 2, 2 }, slimes.GroupBy(s => s.group).Select(g => g.Count()), "in two groups of two");
        var wolves = spawns.Where(s => s.enemy.Profile == Game.Rules.EnemyProfile.Wolf).ToArray();
        Assert.AreEqual(2, wolves.Length, "2 wolves");
        Assert.AreEqual(1, wolves.Select(s => s.group).Distinct().Count(), "the wolves stand together");
        Assert.IsFalse(wolves.Any(w => slimes.Any(s => s.group == w.group)));

        static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        var trees = Root("Plants").GetComponentsInChildren<CapsuleCollider>();
        foreach (var spawn in spawns)
        {
            var p = spawn.transform.position;
            // outside the notice radius (slime 5, wolf 7) with a unit to spare: a respawned hero is never jumped at once
            Assert.GreaterOrEqual(Flat(p, start.position), wolves.Contains(spawn) ? 8f : 6f, spawn.name);
            Assert.Less(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)), 14f, spawn.name + " on the ground");
            foreach (Transform rock in Root("Rocks").transform)
                Assert.Greater(Flat(p, rock.position), rock.localScale.x + 0.5f, $"{spawn.name} inside {rock.name}");
            foreach (var tree in trees) Assert.Greater(Flat(p, tree.transform.position), 1.2f, $"{spawn.name} inside {tree.name}");
        }
    }

    [Test]
    public void EnemiesAreWired()
    {
        var heroCombat = Root("Hero").GetComponent<HeroCombat>();
        var slimeClips = AssetDatabase.LoadAssetAtPath<DirectionalClips>("Assets/Game/Data/SlimeClips.asset");
        var wolfClips = AssetDatabase.LoadAssetAtPath<DirectionalClips>("Assets/Game/Data/WolfClips.asset");
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/HD2DSprite.mat");
        foreach (var spawn in Root("Enemies").GetComponentsInChildren<EnemySpawn>(true))
        {
            var enemy = spawn.enemy;
            Assert.IsNotNull(enemy, spawn.name);
            bool wolf = spawn.name.StartsWith("Wolf");
            Assert.AreSame(wolf ? Game.Rules.EnemyProfile.Wolf : Game.Rules.EnemyProfile.Slime, enemy.Profile, spawn.name);
            var clips = wolf ? wolfClips : slimeClips;
            var animator = enemy.GetComponent<EnemyAnimator>();
            foreach (Game.Rules.EnemyState state in System.Enum.GetValues(typeof(Game.Rules.EnemyState)))
                Assert.IsNotNull(clips.Find(animator.ClipFor(state)), $"{spawn.name}: no clip for {state}");
            Assert.AreSame(spawn.transform, enemy.transform.parent, spawn.name);
            Assert.AreEqual(Vector3.zero, enemy.transform.localPosition, spawn.name);
            Assert.AreSame(heroCombat, enemy.hero, spawn.name);
            Assert.AreEqual(1, enemy.GetComponentsInChildren<Collider>(true).Length, spawn.name + ": one collider, else a swing hits twice");
            Assert.AreEqual(0f, enemy.GetComponent<CharacterController>().stepOffset, spawn.name + " never steps up onto a body");
            foreach (var t in enemy.GetComponentsInChildren<Transform>(true)) Assert.AreEqual(HeroCombat.EnemyLayer, t.gameObject.layer, t.name);
            Assert.IsNotNull(enemy.GetComponent<SpriteFlash>(), spawn.name);
            Assert.AreSame(clips, Field(animator, "clips"), spawn.name);
            var body = enemy.Body;
            Assert.IsNotNull(body.sprite, spawn.name);
            Assert.AreSame(material, body.sharedMaterial, spawn.name);
            Assert.IsNotNull(body.GetComponent<Billboard>(), spawn.name);
            Assert.AreSame(body, Field(enemy.GetComponent<SpriteFlash>(), "body"), spawn.name);
            Assert.IsNotNull(enemy.transform.Find("Shadow"), spawn.name + " contact shadow");
        }
    }

    [Test]
    public void WolfTurnsWithTheCamera()
    {
        var wolf = Root("Enemies").GetComponentsInChildren<EnemySpawn>(true).First(s => s.name == "Wolf_0").enemy;
        var clips = AssetDatabase.LoadAssetAtPath<DirectionalClips>("Assets/Game/Data/WolfClips.asset").Find("idle");
        var animator = wolf.GetComponent<EnemyAnimator>();
        Assert.AreEqual(Vector3.back, wolf.Facing, "idle wolves look at the start camera");
        animator.Show(0f);
        CollectionAssert.Contains(clips.down, wolf.Body.sprite, "yaw 0: faces the camera");
        // the camera turned 90 (looking along +x): a wolf looking along -z is seen side on, heading screen right
        animator.Show(90f);
        CollectionAssert.Contains(clips.side, wolf.Body.sprite, "yaw 90: side view");
        Assert.IsFalse(wolf.Body.flipX, "yaw 90: heads right");
        animator.Show(270f);
        CollectionAssert.Contains(clips.side, wolf.Body.sprite, "yaw 270: side view");
        Assert.IsTrue(wolf.Body.flipX, "yaw 270: heads left");
    }

    [Test]
    public void CameraUsesHD2DRenderer()
    {
        var rigGo = Root("CameraRig");
        var rig = rigGo.GetComponent<CameraRig>();
        Assert.IsNotNull(rig);
        var camera = rigGo.GetComponentInChildren<Camera>();
        Assert.IsNotNull(camera, "rig has no child camera");
        Assert.AreEqual("Main Camera", camera.name);
        Assert.IsTrue(camera.CompareTag("MainCamera"), "Billboard finds the camera through Camera.main");
        Assert.IsFalse(camera.orthographic);
        Assert.AreEqual(25f, camera.fieldOfView, 1e-3f);

        var data = camera.GetComponent<UniversalAdditionalCameraData>();
        Assert.IsNotNull(data);
        Assert.IsTrue(data.renderPostProcessing);
        // The project has one renderer, so "default" and "the HD-2D renderer" are the same.
        Assert.AreSame(UniversalRenderPipeline.asset.GetRenderer(-1), data.scriptableRenderer);

        Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, rigGo.transform.rotation), 1e-3f, "fixed camera at yaw 0 (Karar #44)");

        var hero = Root("Hero");
        Assert.AreSame(hero.transform, rig.target);
        Assert.AreEqual(0f, Vector3.Distance(rigGo.transform.position, hero.transform.position), 1e-4f, "rig starts at the hero, no glide on frame 1");
    }

    [Test]
    public void SoundsPlayIn2DAndTheCameraHears()
    {
        var sfx = Root("Sfx");
        Assert.IsNotNull(sfx.GetComponent<SfxPlayer>());
        var source = sfx.GetComponent<AudioSource>();
        Assert.IsNotNull(source);
        Assert.AreEqual(0f, source.spatialBlend, "2D: the camera is 18 u away from the fight");
        Assert.IsFalse(source.playOnAwake);
        Assert.IsNotNull(Root("CameraRig").GetComponentInChildren<AudioListener>());
    }

    [Test]
    public void HudShowsTheHero()
    {
        var hudGo = Root("Hud");
        var doc = hudGo.GetComponent<UnityEngine.UIElements.UIDocument>();
        Assert.IsNotNull(doc);
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/Game/UI/Hud.uxml"), doc.visualTreeAsset);
        var panel = doc.panelSettings;
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Assets/Game/UI/HudPanel.asset"), panel);
        Assert.IsNotNull(panel.themeStyleSheet, "no theme = no font for the key labels");
        // constant pixel size: Hud sets a whole-number scale at runtime (Hud.ScaleFor), so the pixel art stays sharp
        Assert.AreEqual(UnityEngine.UIElements.PanelScaleMode.ConstantPixelSize, panel.scaleMode);
        Assert.AreSame(Root("Hero").GetComponent<HeroCombat>(), Field(hudGo.GetComponent<Hud>(), "hero"));
        Assert.IsNotNull(hudGo.GetComponent<DialogBox>(), "the shared HUD carries the dialog box");
        Assert.IsNotNull(hudGo.GetComponent<InventoryPanel>(), "and the inventory panel");
        var skillSo = new SerializedObject(hudGo.GetComponent<SkillPathPanel>());
        Assert.AreEqual("Skills", ((UnityEngine.InputSystem.InputActionReference)skillSo.FindProperty("toggle").objectReferenceValue).action.name, "and the Skill Path on P");
        Assert.AreSame(Root("Hero").GetComponent<HeroCombat>(), skillSo.FindProperty("hero").objectReferenceValue);
        Assert.IsNotNull(skillSo.FindProperty("sprites").objectReferenceValue);
    }

    [Test]
    public void SunCastsSoftShadows()
    {
        var lights = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Light>(true)).ToArray();
        Assert.AreEqual(1, lights.Length);
        var sun = lights[0];
        Assert.AreEqual(LightType.Directional, sun.type);
        Assert.AreEqual(LightShadows.Soft, sun.shadows);
        Assert.AreEqual(0f, Quaternion.Angle(Quaternion.Euler(50f, -30f, 0f), sun.transform.rotation), 1e-2f);
        Assert.AreEqual(0f, Vector4.Distance(new Color(1f, 0.95f, 0.85f), sun.color), 1e-4f);
    }

    [Test]
    public void AmbientIsTheBriefGradient()
    {
        var previous = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(scene); // RenderSettings belong to the active scene
        try
        {
            Assert.AreEqual(AmbientMode.Trilight, RenderSettings.ambientMode);
            Assert.AreEqual(0f, Vector4.Distance(new Color(0.55f, 0.6f, 0.75f), RenderSettings.ambientSkyColor), 1e-4f);
            Assert.AreEqual(0f, Vector4.Distance(new Color(0.45f, 0.45f, 0.4f), RenderSettings.ambientEquatorColor), 1e-4f);
            Assert.AreEqual(0f, Vector4.Distance(new Color(0.25f, 0.22f, 0.2f), RenderSettings.ambientGroundColor), 1e-4f);
        }
        finally { SceneManager.SetActiveScene(previous); }
    }

    [Test]
    public void GlobalVolumeUsesHD2DProfile()
    {
        var volume = Root("Global Volume").GetComponent<Volume>();
        Assert.IsNotNull(volume);
        Assert.IsTrue(volume.isGlobal);
        Assert.AreEqual(HD2DProjectSetup.VolumePath, AssetDatabase.GetAssetPath(volume.sharedProfile));
    }

    [Test]
    public void DioramaIsInBuildSettingsOnce() // the order (Kasaba, Kat1, Diorama) is KasabaSceneTests'
    {
        var scenes = EditorBuildSettings.scenes;
        Assert.AreEqual(1, scenes.Count(s => s.path == ScenePath && s.enabled));
    }
}

// Runs the builder into a throw-away scene file, never the real Diorama.unity.
public class DioramaBuilderTests
{
    const string TempDir = "Assets/Game/Tests/_Tmp";
    const string TempScene = TempDir + "/DioramaTest.unity";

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
        var active = SceneManager.GetActiveScene();
        var buildScenes = EditorBuildSettings.scenes.Select(s => (s.path, s.enabled)).ToArray();
        var realBytes = File.Exists(DioramaSceneBuilder.ScenePath) ? File.ReadAllBytes(DioramaSceneBuilder.ScenePath) : null;

        DioramaSceneBuilder.BuildAt(TempScene, false);
        DioramaSceneBuilder.BuildAt(TempScene, false);

        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(TempScene));
        Assert.IsFalse(SceneManager.GetSceneByPath(TempScene).isLoaded, "builder must close the scene it opens");
        Assert.AreEqual(open.Length, SceneManager.sceneCount);
        Assert.AreEqual(active, SceneManager.GetActiveScene());
        CollectionAssert.AreEqual(state, open.Select(s => (s.path, s.isDirty, s.rootCount)).ToArray(), "open scenes must not change or get dirty");
        CollectionAssert.AreEqual(buildScenes, EditorBuildSettings.scenes.Select(s => (s.path, s.enabled)).ToArray());
        if (realBytes != null) CollectionAssert.AreEqual(realBytes, File.ReadAllBytes(DioramaSceneBuilder.ScenePath), "the real Diorama.unity was touched");
    }

    [Test]
    public void BuildAtRegistersTheSceneOnce()
    {
        var before = EditorBuildSettings.scenes;
        try
        {
            DioramaSceneBuilder.BuildAt(TempScene, true);
            DioramaSceneBuilder.BuildAt(TempScene, true);
            var scenes = EditorBuildSettings.scenes;
            Assert.AreEqual(1, scenes.Count(s => s.path == TempScene));
            CollectionAssert.AreEqual(before.Select(s => s.path).ToArray(), scenes.Where(s => s.path != TempScene).Select(s => s.path).ToArray(), "the others keep their order");
            Assert.AreEqual(before.Length + 1, scenes.Length, "other entries are kept");
        }
        finally { EditorBuildSettings.scenes = before; }
    }

    // OpenScene throws on a file that is not a scene; the builder must put the old bytes back.
    [Test]
    public void FailedBuildRestoresTheExistingFile()
    {
        const string bad = TempDir + "/NotAScene.txt";
        var sentinel = new byte[] { 1, 2, 3, 4 };
        File.WriteAllBytes(bad, sentinel);
        AssetDatabase.ImportAsset(bad);

        Assert.Catch(() => DioramaSceneBuilder.BuildAt(bad, false));

        CollectionAssert.AreEqual(sentinel, File.ReadAllBytes(bad));
    }

    // The scene save fails after the new NavMesh replaced the old one: the old scene comes back from its bytes, and so must
    // the NavMesh it was baked with (final review). Unity gives the re-made asset the same GUID, so only the content differs.
    [Test]
    public void FailedSaveKeepsTheNavMeshTheOldSceneUses()
    {
        DioramaSceneBuilder.BuildAt(TempScene, false);
        var navMesh = TempDir + "/DioramaTest_NavMesh.asset";
        var guid = AssetDatabase.AssetPathToGUID(navMesh);
        Assert.IsNotEmpty(guid);
        var oldBake = AssetDatabase.LoadAssetAtPath<NavMeshData>(navMesh);
        oldBake.name = "OldBake"; // marks the old bytes: a rebuild bakes the same layout into the same bytes
        EditorUtility.SetDirty(oldBake);
        AssetDatabase.SaveAssets();
        var navBytes = File.ReadAllBytes(navMesh);
        var sceneBytes = File.ReadAllBytes(TempScene);

        SceneSaveBlocker.Path = TempScene;
        try { StringAssert.Contains("could not save", Assert.Catch(() => DioramaSceneBuilder.BuildAt(TempScene, false)).Message); }
        finally { SceneSaveBlocker.Path = null; }

        CollectionAssert.AreEqual(sceneBytes, File.ReadAllBytes(TempScene), "the old scene is back");
        Assert.AreEqual(guid, AssetDatabase.AssetPathToGUID(navMesh), "the NavMesh the old scene points at is gone");
        CollectionAssert.AreEqual(navBytes, File.ReadAllBytes(navMesh), "the old scene's own bake is back, not the new one");
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<NavMeshData>(navMesh));
        CollectionAssert.AreEquivalent(new[] { TempScene, navMesh }, AssetDatabase.FindAssets("", new[] { TempDir }).Select(AssetDatabase.GUIDToAssetPath),
            "nothing half-made is left");
    }
}

// Unity skips saving any path OnWillSaveAssets leaves out, so SaveScene fails for Path. Test-only.
public class SceneSaveBlocker : AssetModificationProcessor
{
    public static string Path;
    static string[] OnWillSaveAssets(string[] paths) => Path == null ? paths : paths.Where(p => p != Path).ToArray();
}
