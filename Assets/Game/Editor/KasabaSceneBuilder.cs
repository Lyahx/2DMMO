using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Game.Rules;

// Rebuilds Assets/Scenes/Kasaba.unity (the walled town) from the ASCII Map below: edit the map, run Tools/HD2D/Build Kasaba Scene.
// Built like Kat1 (Kat1SceneBuilder): shares the scene plumbing, hero, camera and HUD with DioramaSceneBuilder. Safe to rerun.
public static class KasabaSceneBuilder
{
    public const string ScenePath = "Assets/Scenes/" + Session.Kasaba + ".unity";
    public const float Cell = 2f;                  // one map character is Cell x Cell units
    const float WallHeight = 64f / 24f;            // two stone tiles; the crenel strip sits on top
    const float BlockHeight = 3f;                  // invisible blocks behind tall sprites, houses, towers
    const int Margin = 8;                          // wall-top fill around the map: the camera sees ~11 u sideways
    const string Art = "Assets/Art/Town/";
    static readonly Color TopColor = new(0.36f, 0.34f, 0.4f);   // the wall tops and the fill beyond: dark stone
    static readonly Color SunColor = new(1f, 0.88f, 0.7f);      // warmer than the shared (1, 0.95, 0.85)

    // Row 0 is north (top of the screen). '#' stone wall, '.' cobble, '-' the low south railing (on cobble), '_' grass outside.
    // On the cobble: 'H' HeroStart, 'X' crystal, 'G' gate (in the north wall), 'T' corner tower, 'h' house, 'x' an invisible
    // block (behind a house: the hero would vanish there), 'S' stall + 's' shopkeeper, 'Q' quest board + 'q' quest giver,
    // 'n' bench, 'w' wander point, 'W' well, 'b' barrel, 'c' crates, 'l' lantern, 'f' flag.
    public static readonly string[] Map =
    {
        "#######################",
        "#Tx..h.b.f.G.f.c.h..xT#",
        "#xh.....w.....w.....hx#",
        "#...l.............l...#",
        "#.....................#",
        "#..........w..........#",
        "#..w...............w..#",
        "#.......n.....n.......#",
        "#.c...................#",
        "#...S.s.........q.Q...#",
        "#.b........X..........#",
        "#.....w....H....w.....#",
        "#..l..................#",
        "#.......n.....n.......#",
        "#..........w..........#",
        "#..b.W............c...#",
        "#..................b..#",
        "#...w..l.......l..w...#",
        "#..........w..........#",
        "#.....................#",
        "#---------------------#",
        "_______________________",
        "_______________________",
        "_______________________",
        "_______________________",
    };

    static readonly int Rows = Map.Length, Cols = Map[0].Length;
    static readonly int StartRow = Array.FindIndex(Map, r => r.Contains('H')), StartCol = Map[StartRow].IndexOf('H');
    static readonly int RailRow = Array.FindIndex(Map, r => r.Contains('-'));

    /// <summary>World centre of a map cell; HeroStart is the origin.</summary>
    public static Vector3 CellCenter(int row, int col) => new((col - StartCol) * Cell, 0f, (StartRow - row) * Cell);

    static char At(int r, int c) => r < 0 || c < 0 || r >= Rows || c >= Cols ? '#' : Map[r][c];
    static bool Open(int r, int c) => At(r, c) != '#';

    // Cells bottom row first, so numbered points run south to north.
    static IEnumerable<(int r, int c, char ch)> Cells()
    {
        for (int r = Rows - 1; r >= 0; r--)
            for (int c = 0; c < Cols; c++)
                yield return (r, c, Map[r][c]);
    }

    sealed class Assets
    {
        public readonly DioramaSceneBuilder.Inputs Shared = new();
        public readonly Material Cobble = Tiled("Kasaba_Cobble", Art + "tex_cobble.png");
        public readonly Material Grass = Tiled("Kasaba_Grass", "Assets/Art/Diorama/tex_grass.png");
        public readonly Material Stone = Tiled("Kasaba_Wall", Art + "tex_stone_wall.png");
        public readonly Material Top = Tiled("Kasaba_WallTop", Art + "tex_stone_wall.png", TopColor);
        public Sprite Sprite(string file) => DioramaSceneBuilder.Load<Sprite>(Art + file);

        // The meshes carry world-space UVs, so the material tiles once.
        static Material Tiled(string name, string texture, Color? color = null)
        {
            var m = DioramaSceneBuilder.LitMaterial(name, texture, Vector2.one);
            m.color = color ?? Color.white;
            return m;
        }
    }

    [MenuItem("Tools/HD2D/Build Kasaba Scene")]
    public static void Build() => BuildAt(ScenePath, true);

    public static void BuildAt(string scenePath, bool addToBuildSettings)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("Build Kasaba Scene does not run in Play mode.");
            return;
        }
        var assets = new Assets(); // throws before anything is touched
        DioramaSceneBuilder.BuildScene(scenePath, () => Populate(assets));
        if (addToBuildSettings) DioramaSceneBuilder.AddToBuildSettings(scenePath);
    }

    static void Populate(Assets a)
    {
        BuildGround(a);
        BuildWalls(a);
        BuildCrenels(a);
        var hero = DioramaSceneBuilder.BuildHero(a.Shared); // HeroStart and the hero at the origin = the 'H' cell
        BuildMapObjects(a);
        DioramaSceneBuilder.BuildLighting(a.Shared);
        RenderSettings.sun.color = SunColor;
        DioramaSceneBuilder.BuildCameraRig(a.Shared, hero);
        DioramaSceneBuilder.BuildHud(a.Shared, hero.GetComponent<HeroCombat>());
        DioramaSceneBuilder.BakeNavMesh(new GameObject("NavMesh"), CollectObjects.All); // after every collider
        DioramaSceneBuilder.BuildSfx();
    }

    // ---- ground and walls ----

    static void FlatQuad(Kat1SceneBuilder.MeshBuilder mb, int submesh, int r, int c, float y)
    {
        var p = CellCenter(r, c) + Vector3.up * y;
        float h = Cell / 2f;
        mb.Quad(submesh, p + new Vector3(-h, 0, -h), p + new Vector3(-h, 0, h), p + new Vector3(h, 0, h), p + new Vector3(h, 0, -h), Vector3.right, Vector3.forward);
    }

    // Cobble inside the walls; the grass outside the railing is its own mesh, kept off the NavMesh.
    static void BuildGround(Assets a)
    {
        var town = new Kat1SceneBuilder.MeshBuilder(1);
        var outside = new Kat1SceneBuilder.MeshBuilder(1);
        foreach (var (r, c, ch) in Cells())
            if (ch != '#') FlatQuad(ch == '_' ? outside : town, 0, r, c, 0f);
        town.Build("Ground", new[] { a.Cobble });
        NotWalkable(outside.Build("Outside", new[] { a.Grass }));
    }

    // Stone sides where a wall meets an open cell, a dark top on every wall cell, margin included (as Kat1's hedges).
    static void BuildWalls(Assets a)
    {
        var mb = new Kat1SceneBuilder.MeshBuilder(2);
        float h = Cell / 2f;
        for (int r = -Margin; r < Rows + Margin; r++)
            for (int c = -Margin; c < Cols + Margin; c++)
            {
                if (Open(r, c)) continue;
                FlatQuad(mb, 1, r, c, WallHeight);
                var p = CellCenter(r, c);
                Vector3 up = Vector3.up * WallHeight;
                if (Open(r + 1, c)) Side(p + new Vector3(-h, 0, -h), p + new Vector3(h, 0, -h), Vector3.right);   // south face
                if (Open(r - 1, c)) Side(p + new Vector3(h, 0, h), p + new Vector3(-h, 0, h), Vector3.left);      // north face
                if (Open(r, c + 1)) Side(p + new Vector3(h, 0, -h), p + new Vector3(h, 0, h), Vector3.forward);   // east face
                if (Open(r, c - 1)) Side(p + new Vector3(-h, 0, h), p + new Vector3(-h, 0, -h), Vector3.back);    // west face
                void Side(Vector3 left, Vector3 right, Vector3 dir) => mb.Quad(0, left, left + up, right + up, right, dir, Vector3.up);
            }
        NotWalkable(mb.Build("Walls", new[] { a.Stone, a.Top }));
    }

    // The crenel strip along the top of the three inner wall faces, and the railing along its row: tiled sprites, no billboard.
    static void BuildCrenels(Assets a)
    {
        float h = Cell / 2f;
        var nw = CellCenter(1, 1) + new Vector3(-h, 0f, h);                 // inner north-west corner
        var se = CellCenter(RailRow, Cols - 2) + new Vector3(h, 0f, -h);    // inner south-east corner of the railing row
        float width = se.x - nw.x, depth = nw.z - se.z;
        Strip("Crenel_N", "spr_wall_crenel.png", new Vector3((nw.x + se.x) / 2f, WallHeight, nw.z), 0f, width);
        Strip("Crenel_W", "spr_wall_crenel.png", new Vector3(nw.x, WallHeight, (nw.z + se.z) / 2f), -90f, depth);
        Strip("Crenel_E", "spr_wall_crenel.png", new Vector3(se.x, WallHeight, (nw.z + se.z) / 2f), 90f, depth);

        var railing = Strip("Railing", "spr_railing.png", new Vector3((nw.x + se.x) / 2f, 0f, CellCenter(RailRow, 1).z), 0f, width);
        var box = railing.AddComponent<BoxCollider>(); // taller than it looks: the hero never steps over it
        box.size = new Vector3(width, 1.5f, 0.5f);
        box.center = Vector3.up * 0.75f;
        NotWalkable(railing);

        GameObject Strip(string name, string sprite, Vector3 at, float yaw, float length)
        {
            var go = new GameObject(name) { isStatic = true };
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f)); // yaw 0 faces the camera (south)
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = a.Sprite(sprite);
            renderer.sharedMaterial = a.Shared.SpriteMaterial;
            renderer.drawMode = SpriteDrawMode.Tiled;
            renderer.size = new Vector2(length, renderer.sprite.bounds.size.y);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            return go;
        }
    }

    // ---- what the map characters stand for ----

    static void BuildMapObjects(Assets a)
    {
        var props = new GameObject("Props");
        NotWalkable(props); // no NavMesh islands on top of the solid props
        var counts = new Dictionary<string, int>();
        string Next(string prefix) => $"{prefix}{counts[prefix] = counts.GetValueOrDefault(prefix) + 1}";
        var houses = new[] { "spr_house_0.png", "spr_house_1.png", "spr_house_2.png" };
        float h = Cell / 2f;

        foreach (var (r, c, ch) in Cells())
        {
            var at = CellCenter(r, c);
            switch (ch)
            {
                case 'X':
                    var crystal = Prop("Crystal", "spr_crystal_0.png", 0.6f);
                    crystal.transform.position = at;
                    break;
                case 'G': // stands against the wall face
                    Prop("Gate", "spr_gate.png", 0.5f).transform.position = at + Vector3.forward * (h - 0.3f);
                    break;
                case 'T': // against the wall face; the whole cell is solid
                    Block(Prop(Next("Tower_"), "spr_tower.png", 0f), at, h - 0.05f);
                    break;
                case 'h': // the facade at the front of its cell, the house fills the cell behind it
                    var house = Prop(Next("House_"), houses[(counts.GetValueOrDefault("House_")) % houses.Length], 0f);
                    Block(house, at, -h + 0.1f, house.GetComponent<SpriteRenderer>().sprite.bounds.size.x);
                    break;
                case 'x':
                    Block(new GameObject(Next("Block_")), at, 0f);
                    break;
                case 'S': Prop("Stall", "spr_stall.png", 1f).transform.position = at; break;
                case 'Q': Prop("QuestBoard", "spr_quest_board.png", 0.4f).transform.position = at; break;
                case 'W': Prop(Next("Well_"), "spr_well.png", 1.2f).transform.position = at; break;
                case 'b': Prop(Next("Barrel_"), "spr_barrel.png", 0.6f).transform.position = at; break;
                case 'c': Prop(Next("Crates_"), "spr_crates.png", 0.9f).transform.position = at; break;
                case 'f': Prop(Next("Flag_"), "spr_flag_0.png", 0f).transform.position = at + Vector3.forward * (h - 0.4f); break;
                case 'l':
                    var lantern = Prop(Next("Lantern_"), "spr_lantern.png", 0f);
                    lantern.transform.position = at;
                    DioramaSceneBuilder.AddTrunk(lantern); // the thin pole
                    break;
                case 's': Npc("Npc_Shop", "npc_shop_idle_0.png", at); break;
                case 'q': Npc("Npc_Quest", "npc_quest_idle_0.png", at); break;
                case 'n': // fake players sit right here: the bench blocks the hero but stays on the NavMesh
                    var bench = Sprite(Next("Bench_"), "spr_bench.png", Root("Benches").transform);
                    bench.transform.position = at;
                    var seat = bench.AddComponent<BoxCollider>();
                    seat.size = new Vector3(bench.GetComponent<SpriteRenderer>().sprite.bounds.size.x, 0.6f, 0.4f);
                    seat.center = new Vector3(0f, 0.3f, 0.2f);
                    bench.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                    break;
                case 'w':
                    var point = new GameObject(Next("Wander_"));
                    point.transform.SetParent(Root("WanderPoints").transform, false);
                    point.transform.position = at;
                    break;
            }
        }

        // A sprite under Props; depth > 0 adds a solid box that wide (90% of the sprite) and that deep around its feet.
        GameObject Prop(string name, string sprite, float depth)
        {
            var go = Sprite(name, sprite, props.transform);
            if (depth <= 0f) return go;
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(go.GetComponent<SpriteRenderer>().sprite.bounds.size.x * 0.9f, 1.5f, depth);
            box.center = Vector3.up * 0.75f;
            return go;
        }

        // A solid box filling the cell at `at`; the object itself stands `front` u north of the cell centre.
        void Block(GameObject go, Vector3 at, float front, float width = Cell)
        {
            go.transform.SetParent(props.transform, true);
            go.transform.position = at + Vector3.forward * front;
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(width, BlockHeight, Cell);
            box.center = new Vector3(0f, BlockHeight / 2f, -front);
        }

        // Stage 4a task 5 makes them talk; for now they stand there (frame 0, no animation, not solid).
        void Npc(string name, string sprite, Vector3 at)
        {
            var go = Sprite(name, sprite, null);
            go.transform.position = at;
            DioramaSceneBuilder.AddContactShadow(go, a.Shared, 1f);
        }

        GameObject Sprite(string name, string sprite, Transform parent)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            DioramaSceneBuilder.AddSprite(go, a.Sprite(sprite), a.Shared.SpriteMaterial);
            return go;
        }
    }

    static void NotWalkable(GameObject go)
    {
        var modifier = go.AddComponent<NavMeshModifier>();
        modifier.overrideArea = true;
        modifier.area = 1; // Not Walkable
    }

    // A root object of the scene being built (the active one), made when missing.
    static GameObject Root(string name) =>
        SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == name) ?? new GameObject(name);
}
