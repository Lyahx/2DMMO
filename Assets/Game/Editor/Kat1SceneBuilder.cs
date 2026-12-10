using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Game.Rules;
using Species = Enemy.Species;
using Object = UnityEngine.Object;

// Rebuilds Assets/Scenes/Kat1.unity (floor 1) from the shared ASCII MapLayout: edit the map, run Tools/HD2D/Build Kat1 Scene.
// Shares the scene plumbing, hero, camera, HUD and enemies with DioramaSceneBuilder. Safe to run any number of times.
public static class Kat1SceneBuilder
{
    public const string ScenePath = "Assets/Scenes/Kat1.unity";
    public const float Cell = MapLayout.TileSize;  // one map character is Cell x Cell units
    const float WallHeight = 32f / 24f;            // one hedge tile tall: low enough to see over (Karar #44)
    const int Margin = 8;                          // dark forest cells around the map: the camera sees ~11 u sideways
    const float TilesPerUnit = 24f / 32f;          // a 32 px tile per 32/24 units: one texel is 1/24 unit
    const string Art = "Assets/Art/Floor1/";
    const string DioramaArt = "Assets/Art/Diorama/";
    const string MaterialDir = "Assets/Game/Materials/";
    const string DungeonProfilePath = "Assets/Settings/Kat1_Dungeon_Volume.asset";
    static readonly Color CanopyColor = new(0.32f, 0.4f, 0.34f);
    static readonly Color DungeonTint = new(0.8f, 1f, 0.82f);
    const float DungeonExposure = -0.4f;

    static readonly MapLayout Layout = MapLayout.ForScene(Session.Kat1);
    public static readonly string[] Map = Layout.CopyRows();

    const string Ground = ".=,";
    static readonly int Rows = Map.Length, Cols = Map[0].Length;

    /// <summary>World centre of a map cell; HeroStart is the origin.</summary>
    public static Vector3 CellCenter(int row, int col) => new(Layout.WorldX(col), 0f, Layout.WorldZ(row));

    static char At(int r, int c) => r < 0 || c < 0 || r >= Rows || c >= Cols ? '#' : Map[r][c];
    static bool Open(int r, int c) => At(r, c) != '#';

    // A marker cell lies on the ground most of its neighbours have.
    static char GroundAt(int r, int c)
    {
        if (Ground.Contains(At(r, c))) return At(r, c);
        var around = new List<char>();
        for (int dr = -1; dr <= 1; dr++)
            for (int dc = -1; dc <= 1; dc++)
                if (Ground.Contains(At(r + dr, c + dc))) around.Add(At(r + dr, c + dc));
        return around.Count == 0 ? ',' : around.GroupBy(g => g).OrderByDescending(g => g.Count()).ThenBy(g => Ground.IndexOf(g.Key)).First().Key;
    }

    // Cells bottom row first, so numbered points follow the walking order.
    static IEnumerable<(int r, int c, char ch)> Cells()
    {
        for (int r = Rows - 1; r >= 0; r--)
            for (int c = 0; c < Cols; c++)
                yield return (r, c, Map[r][c]);
    }

    sealed class Assets
    {
        public readonly DioramaSceneBuilder.Inputs Shared = new();
        public readonly Material Grass = Tiled("Kat1_Grass", DioramaArt + "tex_grass.png");
        public readonly Material Dirt = Tiled("Kat1_Dirt", DioramaArt + "tex_dirt.png");
        public readonly Material Forest = Tiled("Kat1_ForestFloor", Art + "tex_forest_floor.png");
        public readonly Material Hedge = Tiled("Kat1_Hedge", Art + "tex_hedge.png");
        public readonly Material Canopy = Tiled("Kat1_Canopy", Art + "tex_hedge.png", CanopyColor);
        public readonly Material Rock = DioramaSceneBuilder.LitMaterial("Kat1_Rock", DioramaArt + "tex_rock.png", Vector2.one * 1.2f * TilesPerUnit);
        public readonly Material Ruins = Tiled("Kat1_Ruins", "Assets/Art/Town/tex_stone_wall.png", new Color(0.59f, 0.64f, 0.49f));
        public readonly Material Shaft = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat"); // unlit: a shaft glows in the dim
        public readonly VolumeProfile Dungeon = DungeonProfile();
        public readonly DirectionalClips BossClips = DioramaSceneBuilder.Load<DirectionalClips>("Assets/Game/Data/BossClips.asset");
        public Sprite Sprite(string file) => DioramaSceneBuilder.Load<Sprite>(file.StartsWith("Assets/") ? file : Art + file);

        // The meshes carry world-space UVs (TilesPerUnit), so the material tiles once.
        static Material Tiled(string name, string texture, Color? color = null)
        {
            var m = DioramaSceneBuilder.LitMaterial(name, texture, Vector2.one);
            m.color = color ?? Color.white;
            return m;
        }
    }

    [MenuItem("Tools/HD2D/Build Kat1 Scene")]
    public static void Build() => BuildAt(ScenePath, true);

    public static void BuildAt(string scenePath, bool addToBuildSettings)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("Build Kat1 Scene does not run in Play mode.");
            return;
        }
        var assets = new Assets(); // throws before anything is touched
        DioramaSceneBuilder.BuildScene(scenePath, () => Populate(assets));
        if (addToBuildSettings) DioramaSceneBuilder.AddToBuildSettings(scenePath);
    }

    static void Populate(Assets a)
    {
        var rng = new System.Random(11);
        BuildGround(a);
        BuildWalls(a);
        BuildForest(a, rng);
        BuildMapObjects(a, rng, out var hero, out var boss);
        DioramaSceneBuilder.BuildRespawnMark(a.Shared, FloorBoss.Grove, Boss.DisplayName, hero.GetComponent<HeroCombat>(), boss.transform.position);
        EliteSceneBuilder.Build(Session.Kat1, a.Shared, hero.GetComponent<HeroCombat>());
        MiniBossSceneBuilder.Build(Session.Kat1, a.Shared, hero.GetComponent<HeroCombat>());
        GatherSceneBuilder.Build(Session.Kat1, a.Shared);
        BuildDecor(a, rng);
        DioramaSceneBuilder.BuildLighting(a.Shared);
        BuildDungeonVolume(a);
        DioramaSceneBuilder.BuildCameraRig(a.Shared, hero);
        Root("CameraRig").GetComponent<CameraRig>().boss = boss; // frames the fight
        Root("CameraRig").GetComponentInChildren<UniversalAdditionalCameraData>().volumeTrigger = hero.transform; // blend by the hero, not the camera 18 u back
        DioramaSceneBuilder.BuildHud(a.Shared, hero.GetComponent<HeroCombat>());
        DioramaSceneBuilder.SetRef(Root("Hud").GetComponent<Hud>(), "boss", boss);
        DioramaSceneBuilder.BakeNavMesh(new GameObject("NavMesh"), CollectObjects.All); // after every collider
        DioramaSceneBuilder.BuildSfx();
    }

    // ---- meshes ----

    internal sealed class MeshBuilder // Kasaba builds its walls with it too
    {
        readonly List<Vector3> verts = new();
        readonly List<Vector2> uvs = new();
        readonly List<int>[] tris;
        public MeshBuilder(int submeshes) => tris = Enumerable.Range(0, submeshes).Select(_ => new List<int>()).ToArray();

        // a b c d clockwise as seen from the front; uv from the world position (u along `right`, v along `up`)
        public void Quad(int submesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 right, Vector3 up)
        {
            int i = verts.Count;
            foreach (var p in new[] { a, b, c, d })
            {
                verts.Add(p);
                uvs.Add(new Vector2(Vector3.Dot(p, right), Vector3.Dot(p, up)) * TilesPerUnit);
            }
            tris[submesh].AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        public GameObject Build(string name, Material[] materials)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32, subMeshCount = tris.Length };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            for (int s = 0; s < tris.Length; s++) mesh.SetTriangles(tris[s], s);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name) { isStatic = true };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }
    }

    static void FlatQuad(MeshBuilder mb, int submesh, int r, int c, float y)
    {
        var p = CellCenter(r, c) + Vector3.up * y;
        float h = Cell / 2f;
        mb.Quad(submesh, p + new Vector3(-h, 0, -h), p + new Vector3(-h, 0, h), p + new Vector3(h, 0, h), p + new Vector3(h, 0, -h), Vector3.right, Vector3.forward);
    }

    // One quad per open cell; submesh by ground type.
    static void BuildGround(Assets a)
    {
        var mb = new MeshBuilder(3);
        foreach (var (r, c, ch) in Cells())
            if (ch != '#') FlatQuad(mb, Ground.IndexOf(GroundAt(r, c)), r, c, 0f);
        mb.Build("Ground", new[] { a.Grass, a.Dirt, a.Forest });
    }

    // Hedge sides where a wall meets an open cell, a dark canopy on every wall top, margin included.
    static void BuildWalls(Assets a)
    {
        var mb = new MeshBuilder(2);
        float h = Cell / 2f;
        for (int r = -Margin; r < Rows + Margin; r++)
            for (int c = -Margin; c < Cols + Margin; c++)
            {
                if (Open(r, c)) continue;
                FlatQuad(mb, 1, r, c, WallHeight);
                var p = CellCenter(r, c);
                Vector3 up = Vector3.up * WallHeight;
                // each side: bottom-left and bottom-right corners as seen from the open cell, and that side's "right"
                if (Open(r + 1, c)) Side(p + new Vector3(-h, 0, -h), p + new Vector3(h, 0, -h), Vector3.right);   // south face
                if (Open(r - 1, c)) Side(p + new Vector3(h, 0, h), p + new Vector3(-h, 0, h), Vector3.left);      // north face
                if (Open(r, c + 1)) Side(p + new Vector3(h, 0, -h), p + new Vector3(h, 0, h), Vector3.forward);   // east face
                if (Open(r, c - 1)) Side(p + new Vector3(-h, 0, h), p + new Vector3(-h, 0, -h), Vector3.back);    // west face
                void Side(Vector3 left, Vector3 right, Vector3 dir) => mb.Quad(0, left, left + up, right + up, right, dir, Vector3.up);
            }
        var walls = mb.Build("Walls", new[] { a.Hedge, a.Canopy });
        var modifier = walls.AddComponent<NavMeshModifier>(); // the tops are not floor
        modifier.overrideArea = true;
        modifier.area = 1; // Not Walkable
    }

    // Trees on wall cells near the open floor, only where their 4 u crowns hide no floor behind them (camera looks north).
    static void BuildForest(Assets a, System.Random rng)
    {
        var parent = new GameObject("Forest").transform;
        var sprites = new[] { a.Sprite("spr_tree_dark.png"), a.Sprite("spr_tree_dark.png"), a.Sprite("spr_tree_thin.png") };
        int n = 0;
        for (int r = -2; r < Rows + 2; r++)
            for (int c = -2; c < Cols + 2; c++)
            {
                if (Open(r, c) || rng.NextDouble() > 0.75) continue;
                bool near = false, hidesFloor = false;
                for (int dr = -2; dr <= 2; dr++)
                    for (int dc = -2; dc <= 2; dc++)
                        near |= Open(r + dr, c + dc);
                for (int dr = 1; dr <= 3; dr++) hidesFloor |= Open(r - dr, c);
                if (!near || hidesFloor) continue;
                var go = new GameObject($"Tree_{n}");
                go.transform.SetParent(parent, false);
                go.transform.position = CellCenter(r, c) + new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * 0.6f;
                DioramaSceneBuilder.AddSprite(go, sprites[n++ % sprites.Length], a.Shared.SpriteMaterial);
            }
    }

    // ---- what the map characters stand for ----

    readonly struct PackMember
    {
        public readonly Species Species;
        public readonly EnemyVariant Variant;
        public readonly string Name;

        public PackMember(Species species, EnemyVariant variant = EnemyVariant.Standard, string name = null)
        {
            Species = species;
            Variant = variant;
            Name = name;
        }
    }

    static readonly PackMember Slime = new(Species.Slime), Wolf = new(Species.Wolf), Boar = new(Species.Boar), Archer = new(Species.Archer);
    static readonly PackMember Resin = new(Species.Slime, EnemyVariant.Bulwark, "Reçine Slime"),
        Swift = new(Species.Wolf, EnemyVariant.Skirmisher, "Gölge Kurdu"),
        Moss = new(Species.Boar, EnemyVariant.Bulwark, "Yosun Domuzu"),
        Ranger = new(Species.Archer, EnemyVariant.Volley, "Diken Nişancısı"),
        Captain = new(Species.Wolf, EnemyVariant.Captain, "Koru Öncüsü");

    static readonly Dictionary<char, PackMember[]> Packs = new()
    {
        ['1'] = new[] { Slime, Slime, Slime },             ['2'] = new[] { Slime, Slime, Resin, Slime },
        ['3'] = new[] { Slime, Resin, Slime, Wolf },       ['4'] = new[] { Wolf, Wolf, Swift, Wolf },
        ['5'] = new[] { Slime, Resin, Wolf, Wolf },        ['6'] = new[] { Wolf, Swift, Wolf, Slime },
        ['7'] = new[] { Slime, Slime, Slime, Resin },      ['g'] = new[] { Wolf, Swift, Wolf },
        ['h'] = new[] { Slime, Resin, Slime },             ['k'] = new[] { Wolf, Wolf, Slime },
        ['8'] = new[] { Boar, Boar, Archer, Wolf },       ['9'] = new[] { Wolf, Swift, Wolf, Archer },
        ['a'] = new[] { Boar, Moss, Boar, Wolf },         ['b'] = new[] { Archer, Ranger, Swift, Wolf },
        ['c'] = new[] { Archer, Archer, Ranger, Moss },   ['e'] = new[] { Ranger, Archer, Wolf },
        ['f'] = new[] { Captain, Swift, Archer, Wolf },   ['m'] = new[] { Boar, Moss, Archer },
        ['n'] = new[] { Moss, Archer, Ranger, Boar },     ['p'] = new[] { Captain, Archer, Wolf },
        ['q'] = new[] { Boar, Archer, Swift, Boar },
    };

    // Small formations always fit within a cleared 2 × 2 u cell, including next to a hedge.
    static readonly Vector3[] Formation =
    {
        new(-.62f, 0, -.62f), new(.62f, 0, .62f), new(-.62f, 0, .62f), new(.62f, 0, -.62f),
    };

    static void BuildMapObjects(Assets a, System.Random rng, out GameObject hero, out Boss boss)
    {
        boss = null;
        Transform Parent(string name) => Root(name).transform;
        var counts = new Dictionary<string, int>();
        string Next(string prefix) => $"{prefix}{counts[prefix] = counts.GetValueOrDefault(prefix) + 1}";
        GameObject Point(string prefix, Transform parent, bool numbered)
        {
            var go = new GameObject(numbered ? Next(prefix) : prefix);
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        hero = DioramaSceneBuilder.BuildHero(a.Shared); // HeroStart and the hero at the origin = the 'H' cell
        var combat = hero.GetComponent<HeroCombat>();
        BossArena arena = null;
        FloorGate gate = null;
        foreach (var (r, c, ch) in Cells())
        {
            var at = CellCenter(r, c);
            GameObject go = null;
            switch (ch)
            {
                case 'd':
                    go = Point("BossDoorStart", null, false); // just outside the arena's wall: the map tests measure from it
                    break;
                case 'K':
                    go = Point("Spawn_Boss", Parent("Spawns"), false);
                    go.transform.position = at; // before the boss: it is placed at its parent
                    boss = BuildBoss(a, go.transform, combat);
                    break;
                case 'A': case 'E':
                    bool alpha = ch == 'A';
                    go = Point(alpha ? "Spawn_AlphaWolf" : "Spawn_EliteWolf_", Parent("Spawns"), !alpha);
                    go.transform.position = at; // before the enemy: it is placed at its parent
                    var elite = go.AddComponent<EnemySpawn>();
                    elite.group = "Elite";
                    elite.alertRadius = Tuning.EliteAlertRadius; // the room is two rows apart across the path: 4 would miss the far corner
                    elite.enemy = DioramaSceneBuilder.BuildEnemy(a.Shared, go.transform, combat, alpha ? Enemy.Species.AlphaWolf : Enemy.Species.Wolf);
                    break;
                case 'P':
                    go = Prop("Spring", "spr_spring_0.png");
                    var spring = go.AddComponent<HealingSpring>();
                    spring.hero = combat;
                    var frames = new SerializedObject(spring);
                    var list = frames.FindProperty("frames");
                    list.arraySize = 3;
                    for (int i = 0; i < 3; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = a.Sprite($"spr_spring_{i}.png");
                    frames.ApplyModifiedPropertiesWithoutUndo();
                    break;
                case 'C':
                    go = Prop("Chest", "spr_chest_closed.png");
                    go.AddComponent<SphereCollider>().isTrigger = true; // HeroInteract finds it
                    var lid = go.AddComponent<BoxCollider>(); // solid: the hero walks round it (24 x 20 px sprite)
                    lid.size = new Vector3(1f, 0.8f, 0.6f);
                    lid.center = Vector3.up * 0.4f;
                    go.AddComponent<NavMeshModifier>().ignoreFromBuild = true; // keeps the NavMesh as it was (enemies rub past it)
                    DioramaSceneBuilder.SetRef(go.AddComponent<Chest>(), "open", a.Sprite("spr_chest_open.png"));
                    break;
                case 'D':
                    go = Prop("RootWall", "spr_root_wall_3.png"); // sunk: open until the hero walks in
                    var wall = go.AddComponent<BoxCollider>(); // fills the one-cell corridor while shut
                    wall.size = new Vector3(Cell, 2f, 1f);
                    wall.center = Vector3.up;
                    wall.enabled = false;
                    go.AddComponent<NavMeshModifier>().ignoreFromBuild = true; // open when baked
                    arena = go.AddComponent<BossArena>();
                    arena.hero = combat;
                    arena.frames = Enumerable.Range(0, 4).Select(k => a.Sprite($"spr_root_wall_{k}.png")).ToArray();
                    break;
                case 'G':
                    go = Prop("Gate", "spr_gate_closed.png");
                    var stone = go.AddComponent<BoxCollider>(); // solid until FloorGate opens it into a travel trigger
                    stone.size = new Vector3(3f, 3f, 1f);
                    stone.center = Vector3.up * 1.5f;
                    go.AddComponent<NavMeshModifier>().ignoreFromBuild = true; // enemies never come here; keeps the gate cell on the NavMesh
                    gate = go.AddComponent<FloorGate>();
                    gate.open = a.Sprite("spr_gate_open.png");
                    gate.glow = new GameObject("Glow").AddComponent<Light>();
                    gate.glow.transform.SetParent(go.transform, false);
                    gate.glow.transform.localPosition = new Vector3(0f, 1.5f, -1f);
                    gate.glow.type = LightType.Point;
                    gate.glow.color = new Color(0.85f, 1f, 0.7f);
                    gate.glow.range = 6f;
                    gate.glow.enabled = false;
                    gate.shaft = new GameObject("Shaft");
                    gate.shaft.transform.SetParent(go.transform, false);
                    gate.shaft.transform.localPosition = Vector3.back;
                    var beam = DioramaSceneBuilder.AddSprite(gate.shaft, a.Sprite("spr_light_shaft.png"), a.Shaft);
                    beam.shadowCastingMode = ShadowCastingMode.Off;
                    beam.receiveShadows = false;
                    gate.shaft.SetActive(false);
                    break;
                case 'X': // the way home, right by HeroStart: solid base as in the town
                    go = Prop("Crystal", "Assets/Art/Town/spr_crystal_0.png");
                    var plinth = go.AddComponent<BoxCollider>();
                    plinth.size = new Vector3(go.GetComponent<SpriteRenderer>().sprite.bounds.size.x * 0.9f, 1.5f, 0.6f);
                    plinth.center = Vector3.up * 0.75f;
                    DioramaSceneBuilder.AddCrystal(go);
                    break;
                case 'L':
                    go = Point("Shaft_", Parent("LightShafts"), true);
                    var shaft = DioramaSceneBuilder.AddSprite(go, a.Sprite("spr_light_shaft.png"), a.Shaft);
                    shaft.shadowCastingMode = ShadowCastingMode.Off;
                    shaft.receiveShadows = false;
                    break;
                case 't': go = Tree(a.Shared.Tree); break;
                case 'T': go = Tree(a.Sprite("spr_tree_dark.png")); break;
                case 'i': go = Tree(a.Sprite("spr_tree_thin.png")); break;
                case 'j':
                    go = Point("TrailLantern_", Parent("Landmarks"), true);
                    Stone(go.transform, new Vector3(.27f, 1.14f, .27f), Vector3.up * .55f);
                    var lantern = new GameObject("Lantern");
                    lantern.transform.SetParent(go.transform, false);
                    lantern.transform.localPosition = Vector3.up * 1.05f;
                    DioramaSceneBuilder.AddSprite(lantern, a.Sprite("Assets/Art/Town/spr_lantern.png"), a.Shared.SpriteMaterial);
                    var light = lantern.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.color = new Color(1f, .74f, .45f);
                    light.range = 3.5f;
                    light.intensity = .8f;
                    light.shadows = LightShadows.None;
                    break;
                case 's':
                    go = Point("MossyRuin_", Parent("Landmarks"), true);
                    Stone(go.transform, new Vector3(.5f, .65f, .48f), new Vector3(-.35f, .25f, 0));
                    Stone(go.transform, new Vector3(.6f, .33f, .48f), new Vector3(.23f, .14f, -.07f));
                    break;
                case 'F':
                    go = Point("OldBoundary_", Parent("Landmarks"), true);
                    Stone(go.transform, new Vector3(.28f, .65f, .28f), new Vector3(-.63f, .3f, 0));
                    Stone(go.transform, new Vector3(.28f, .49f, .28f), new Vector3(.63f, .23f, 0));
                    Stone(go.transform, new Vector3(1.1f, .19f, .26f), new Vector3(0, .23f, 0));
                    break;
                case 'o':
                    float size = 1f + (float)rng.NextDouble() * 0.4f;
                    go = DioramaSceneBuilder.Primitive(PrimitiveType.Cube, Next("Rock_"), a.Rock);
                    go.transform.SetParent(Parent("Rocks"), false);
                    go.transform.localScale = Vector3.one * size;
                    go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 90f, 0f);
                    at.y = size / 2f - 0.05f;
                    break;
                default:
                    if (Packs.TryGetValue(ch, out var composition)) BuildPack(ch, composition, at, GroundAt(r, c) != ',');
                    break;
            }
            if (go != null) go.transform.position = at;
        }
        arena.boss = boss; // cells run south to north: the wall ('D') is built before the boss ('K')
        gate.boss = boss;
        var rockTops = Parent("Rocks").gameObject.AddComponent<NavMeshModifier>(); // no NavMesh islands on the rocks
        rockTops.overrideArea = true;
        rockTops.area = 1; // Not Walkable

        void BuildPack(char marker, PackMember[] composition, Vector3 center, bool meadow)
        {
            var parent = Parent(meadow ? "Enemies" : "Spawns");
            var group = $"Kat1_{marker}";
            for (int i = 0; i < composition.Length; i++)
            {
                var member = composition[i];
                var label = member.Variant == EnemyVariant.Standard ? member.Species.ToString() : member.Species.ToString() + member.Variant;
                var point = Point($"Spawn_{label}_", parent, true);
                point.transform.position = center + Formation[i];
                var spawn = point.AddComponent<EnemySpawn>();
                spawn.group = group;
                spawn.enemy = DioramaSceneBuilder.BuildEnemy(a.Shared, point.transform, combat, member.Species,
                    variant: member.Variant, displayName: member.Name);
            }
        }

        void Stone(Transform parent, Vector3 size, Vector3 offset)
        {
            var stone = DioramaSceneBuilder.Primitive(PrimitiveType.Cube, "MossyStone", a.Ruins, collider: false);
            stone.transform.SetParent(parent, false);
            stone.transform.localPosition = offset;
            stone.transform.localScale = size;
            stone.transform.localRotation = Quaternion.Euler(0, (float)rng.NextDouble() * 13f - 6.5f, 0);
        }

        GameObject Prop(string name, string sprite)
        {
            var go = new GameObject(name);
            DioramaSceneBuilder.AddSprite(go, a.Sprite(sprite), a.Shared.SpriteMaterial);
            return go;
        }

        GameObject Tree(Sprite sprite)
        {
            var go = Point("Tree_", Parent("Trees"), true);
            DioramaSceneBuilder.AddSprite(go, sprite, a.Shared.SpriteMaterial);
            DioramaSceneBuilder.AddTrunk(go);
            return go;
        }
    }

    // The tree guardian (Boss), standing on its spawn point. The capsule on the Enemy layer takes the swings; the same capsule
    // on Default (Trunk) blocks the hero even while rolling or dashing (those only ignore Hero-Enemy contacts).
    // 64 x 96 px (4 u tall): the trunk is ~30 px wide at the roots. The capsules stop at the face: a hit's number shows
    // at the collider's top, and the camera cuts the crown off near the screen's top edge.
    const float BossTrunkRadius = 0.7f, BossHeight = 2.5f, BossShadow = 2.5f;

    static Boss BuildBoss(Assets a, Transform spawn, HeroCombat hero)
    {
        var go = new GameObject("TreeGuardian") { layer = HeroCombat.EnemyLayer };
        go.transform.SetParent(spawn, false);
        var trunk = new GameObject("Trunk");
        trunk.transform.SetParent(go.transform, false);
        foreach (var owner in new[] { go, trunk })
        {
            var capsule = owner.AddComponent<CapsuleCollider>();
            capsule.radius = BossTrunkRadius;
            capsule.height = BossHeight;
            capsule.center = Vector3.up * (BossHeight / 2f);
        }
        go.AddComponent<NavMeshModifier>().ignoreFromBuild = true; // enemies never come here; keeps the boss point on the NavMesh

        var body = new GameObject("Body");
        body.transform.SetParent(go.transform, false);
        var renderer = DioramaSceneBuilder.AddSprite(body, a.BossClips.Find("idle").down[0], a.Shared.SpriteMaterial);
        DioramaSceneBuilder.AddContactShadow(go, a.Shared, BossShadow);

        var boss = go.AddComponent<Boss>();
        boss.hero = hero;
        DioramaSceneBuilder.SetRef(boss, "body", renderer);
        DioramaSceneBuilder.SetRef(boss, "fx", a.Shared.Fx);
        DioramaSceneBuilder.SetRef(go.AddComponent<SpriteFlash>(), "body", renderer);
        DioramaSceneBuilder.SetRef(go.AddComponent<BossAnimator>(), "clips", a.BossClips);
        return boss;
    }

    // Grass tufts and flowers on the meadow, stumps on the forest floor. Bare cells only, no colliders.
    static void BuildDecor(Assets a, System.Random rng)
    {
        var parent = new GameObject("Decor").transform;
        var flowers = a.Shared.Flowers;
        var stump = a.Sprite("spr_stump.png");
        int n = 0;
        foreach (var (r, c, ch) in Cells())
        {
            double roll = rng.NextDouble();
            bool inArena = r < 15;
            bool nearHedge = !Open(r - 1, c) || !Open(r + 1, c) || !Open(r, c - 1) || !Open(r, c + 1);
            Sprite sprite = ch switch
            {
                '.' when roll < .24 => a.Shared.Tufts[n % 3],
                '.' when roll < .30 => flowers,
                '.' when nearHedge && roll < .48 => a.Shared.Bush,
                ',' when !inArena && roll < .08 => stump,
                ',' when !inArena && nearHedge && roll < .28 => a.Shared.Bush,
                ',' when !inArena && roll < .12 => a.Shared.Tufts[n % 3],
                _ => null
            };
            if (sprite == null) continue;
            var go = new GameObject($"Decor_{n++}");
            go.transform.SetParent(parent, false);
            go.transform.position = CellCenter(r, c) + new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * (Cell * 0.8f);
            DioramaSceneBuilder.AddSprite(go, sprite, a.Shared.SpriteMaterial);
        }
    }

    // A root object of the scene being built (the active one), made when missing. GameObject.Find would also see other open scenes.
    static GameObject Root(string name) =>
        SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == name) ?? new GameObject(name);

    // ---- light ----

    // Dim green over the forest-floor part (dungeon and boss area), blending in at its edge. Fog stays off.
    static void BuildDungeonVolume(Assets a)
    {
        var forest = Cells().Where(x => x.ch != '#' && GroundAt(x.r, x.c) == ',').Select(x => CellCenter(x.r, x.c)).ToArray();
        var go = new GameObject("Dungeon Volume");
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        go.AddComponent<NavMeshModifier>().ignoreFromBuild = true; // the bake would read the box as a solid block
        var min = new Vector3(forest.Min(p => p.x), 0f, forest.Min(p => p.z));
        var max = new Vector3(forest.Max(p => p.x), 0f, forest.Max(p => p.z));
        go.transform.position = (min + max) / 2f + Vector3.up * 2f;
        box.size = max - min + new Vector3(Cell, 6f, Cell);
        var volume = go.AddComponent<Volume>();
        volume.isGlobal = false;
        volume.priority = 1f;
        volume.blendDistance = 4f;
        volume.sharedProfile = a.Dungeon;
    }

    static VolumeProfile DungeonProfile()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DungeonProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, DungeonProfilePath);
        }
        if (!profile.TryGet(out ColorAdjustments color))
        {
            color = profile.Add<ColorAdjustments>();
            AssetDatabase.AddObjectToAsset(color, profile); // components are hidden sub-assets of the profile
        }
        color.postExposure.Override(DungeonExposure);
        color.colorFilter.Override(DungeonTint);
        EditorUtility.SetDirty(color);
        EditorUtility.SetDirty(profile);
        return profile;
    }
}
