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
    const float BlockHeight = 3f;                  // the towers' solid cell
    const int Margin = 8;                          // wall-top fill around the map: the camera sees ~11 u sideways
    const string Art = "Assets/Art/Town/";
    static readonly Color TopColor = new(0.5f, 0.47f, 0.53f);   // the wall tops and the fill beyond: shaded stone
    static readonly Color SunColor = new(1f, 0.88f, 0.7f);      // warmer than the shared (1, 0.95, 0.85)

    // Row 0 is north (top of the screen). '#' stone wall, '.' cobble, '-' the low south railing (on cobble), '_' grass outside.
    // Compact (checkpoint B): the square's north side is a wall block with house fronts on it, cut by a street to the gate,
    // so from HeroStart the crystal, both NPCs and two houses are on screen. Nothing tall stands with open floor behind it.
    // On the cobble: 'H' HeroStart, 'X' crystal, 'G' gate and 'T' tower (against the north wall), 'h' house front (against
    // the wall to its north), 'S' stall + 's' shopkeeper, 'Q' quest board + 'q' quest giver (both solid back to that wall),
    // 'n' bench seen from the front, '>' '<' a bench seen end-on whose sitter looks east / west, 'w' wander point, 'W' well, 'b' barrel, 'c' crates, 'l' lantern, 'f' flag.
    public static readonly string[] Map =
    {
        "#################",
        "#######TGT#######",
        "#######.w.#######",
        "#######l.l#######",
        "#######.w.#######",
        "#######...#######",
        "#.hc.h.f.f.hWbh.#",
        "#.w..Ss.X.qQ..w.#",
        "#.......H.......#",
        "#..w.........w..#",
        "#...>.......<...#",
        "#.l.....w.....l.#",
        "#.....n...n.....#",
        "#.w.....w.....w.#",
        "#---------------#",
        "_________________",
        "_________________",
        "_________________",
        "_________________",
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
        BuildRailing(a);
        var hero = DioramaSceneBuilder.BuildHero(a.Shared); // HeroStart and the hero at the origin = the 'H' cell
        BuildMapObjects(a);
        BuildFakePlayers(a);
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

    // A crenel strip along the top of every wall face that looks into the town (south, east and west faces), one tiled
    // strip per straight run so the merlons keep their rhythm.
    static void BuildCrenels(Assets a)
    {
        int n = 0;
        foreach (var (dr, dc, yaw) in new[] { (1, 0, 0f), (0, 1, -90f), (0, -1, 90f) }) // open side: south, east, west
        {
            int ar = dc != 0 ? 1 : 0, ac = 1 - ar; // a run goes along the face
            bool Faces(int r, int c) => At(r, c) == '#' && Open(r + dr, c + dc) && At(r + dr, c + dc) != '_';
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    if (!Faces(r, c) || Faces(r - ar, c - ac)) continue; // not the first cell of a run
                    int k = 0;
                    while (Faces(r + (k + 1) * ar, c + (k + 1) * ac)) k++;
                    var at = (CellCenter(r, c) + CellCenter(r + k * ar, c + k * ac)) / 2f + new Vector3(dc, 0f, -dr) * (Cell / 2f) + Vector3.up * WallHeight;
                    Strip(a, $"Crenel_{++n}", "spr_wall_crenel.png", at, yaw, (k + 1) * Cell);
                }
        }
    }

    // The low railing across its row, solid.
    static void BuildRailing(Assets a)
    {
        int first = Map[RailRow].IndexOf('-'), last = Map[RailRow].LastIndexOf('-');
        float width = (last - first + 1) * Cell;
        var railing = Strip(a, "Railing", "spr_railing.png", (CellCenter(RailRow, first) + CellCenter(RailRow, last)) / 2f, 0f, width);
        var box = railing.AddComponent<BoxCollider>(); // taller than it looks: the hero never steps over it
        box.size = new Vector3(width, 1.5f, 0.5f);
        box.center = Vector3.up * 0.75f;
        NotWalkable(railing);
    }

    // A sprite tiled sideways to `length`, no billboard; yaw 0 faces the camera (south).
    static GameObject Strip(Assets a, string name, string sprite, Vector3 at, float yaw, float length)
    {
        var go = new GameObject(name) { isStatic = true };
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = a.Sprite(sprite);
        renderer.sharedMaterial = a.Shared.SpriteMaterial;
        renderer.drawMode = SpriteDrawMode.Tiled;
        renderer.size = new Vector2(length, renderer.sprite.bounds.size.y);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        renderer.receiveShadows = true;
        return go;
    }

    // What the NPCs say (4a: talk only; 4b adds the shop and the quests).
    static readonly string[] ShopLines =
    {
        "Hoş geldin, yolcu! Ben Bora, bu tezgâh benim.",
        "Mallarım hâlâ yolda, kervan gecikti.",
        "Dükkân yakında açılıyor. O zaman yine uğra!",
    };
    static readonly string[] QuestLines =
    {
        "Dikkat et, yolcu. Kulenin ilk katı ormana dönmüş.",
        "En üstte Ağaç Koruyucu bekliyor. Kimse geçemedi.",
        "Kristale dokunursan seni oraya götürür.",
    };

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
                    DioramaSceneBuilder.AddCrystal(crystal);
                    break;
                case 'G': // stands against the wall face
                    Prop("Gate", "spr_gate.png", 0.5f).transform.position = at + Vector3.forward * (h - 0.3f);
                    break;
                case 'T': // against the wall face, just in front of the gate's edges; the whole cell is solid
                    var tower = Prop(Next("Tower_"), "spr_tower.png", 0f);
                    tower.transform.position = at + Vector3.forward * (h - 0.4f);
                    var cell = tower.AddComponent<BoxCollider>();
                    cell.size = new Vector3(Cell, BlockHeight, Cell);
                    cell.center = new Vector3(0f, BlockHeight / 2f, -(h - 0.4f));
                    break;
                case 'h': // a house front against the wall block to its north: the wall is its body
                    var house = Prop(Next("House_"), houses[counts["House_"] % houses.Length], 0f);
                    house.transform.position = at + Vector3.forward * (h - 0.05f);
                    break;
                case 'S': SolidToWall(Prop("Stall", "spr_stall.png", 0f), r, c, at); break;
                case 'Q': SolidToWall(Prop("QuestBoard", "spr_quest_board.png", 0f), r, c, at); break;
                case 'W': Prop(Next("Well_"), "spr_well.png", 1.2f).transform.position = at + Vector3.forward * 0.35f; break; // its back on the wall
                case 'b': Prop(Next("Barrel_"), "spr_barrel.png", 0.6f).transform.position = at; break;
                case 'c': Prop(Next("Crates_"), "spr_crates.png", 0.9f).transform.position = at; break;
                case 'f': Prop(Next("Flag_"), "spr_flag_0.png", 0f).transform.position = at + Vector3.forward * (h - 0.4f); break;
                case 'l':
                    var lantern = Prop(Next("Lantern_"), "spr_lantern.png", 0f);
                    lantern.transform.position = at;
                    DioramaSceneBuilder.AddTrunk(lantern); // the thin pole
                    break;
                case 's': Npc("Npc_Shop", "npc_shop", at, "Tüccar Bora", ShopLines, 0f); break;
                case 'q': Npc("Npc_Quest", "npc_quest", at, "Muhafız Yaşar", QuestLines, 0.5f); break; // half its 1 s blink: out of step
                case 'n': AddBench(at, Vector3.back); break;
                case '>': AddBench(at, Vector3.right); break;
                case '<': AddBench(at, Vector3.left); break;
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

        // Solid from just in front of the sprite back to the wall to its north: the floor it hides is not walkable.
        void SolidToWall(GameObject go, int r, int c, Vector3 at)
        {
            go.transform.position = at;
            int k = 1;
            while (Open(r - k, c)) k++;
            float depth = (k - 1) * Cell + h + 0.5f; // to the wall face, plus 0.5 u in front
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(go.GetComponent<SpriteRenderer>().sprite.bounds.size.x * 0.9f, 1.5f, depth);
            box.center = new Vector3(0f, 0.75f, depth / 2f - 0.5f);
        }

        // Fake players sit right on the seat: the bench blocks the hero but stays on the NavMesh. A front bench faces the
        // camera; an end-on one (spr_bench_end) runs into the screen, its sitter shown from the side.
        void AddBench(Vector3 at, Vector3 facing)
        {
            bool front = facing == Vector3.back;
            var bench = Sprite(Next("Bench_"), front ? "spr_bench.png" : "spr_bench_end.png", Root("Benches").transform);
            bench.transform.position = at;
            bench.AddComponent<Bench>().facing = facing;
            var seat = bench.AddComponent<BoxCollider>();
            float depth = front ? 0.4f : 0.8f;
            seat.size = new Vector3(front ? bench.GetComponent<SpriteRenderer>().sprite.bounds.size.x : 0.5f, 0.6f, depth);
            seat.center = new Vector3(0f, 0.3f, depth / 2f);
            bench.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        }

        // E talks (Npc + the HUD's DialogBox). A solid box at the feet, 0.8 deep so the hero stops ~0.7 u in front (its
        // sprite no longer hides the NPC's lower half, E's 1.2 still reaches); the NavMesh goes round.
        void Npc(string name, string art, Vector3 at, string shown, string[] lines, float phase)
        {
            var go = Sprite(name, art + "_idle_0.png", null);
            go.transform.position = at;
            DioramaSceneBuilder.AddContactShadow(go, a.Shared, 1f);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(0.6f, 1.5f, 0.8f);
            box.center = Vector3.up * 0.75f;
            var npc = go.AddComponent<Npc>();
            npc.phase = phase;
            npc.displayName = shown;
            npc.lines = lines;
            npc.frames = new[] { a.Sprite(art + "_idle_0.png"), a.Sprite(art + "_idle_1.png") };
        }

        GameObject Sprite(string name, string sprite, Transform parent)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            DioramaSceneBuilder.AddSprite(go, a.Sprite(sprite), a.Shared.SpriteMaterial);
            return go;
        }
    }

    // ---- the crowd ----

    // One fake player per look, each starting on its own wander point (none is near HeroStart or the crystal), seeded by
    // its look: edit-mode runs (tests) repeat, Play differs every time (FakePlayer.seed).
    static void BuildFakePlayers(Assets a)
    {
        var parent = new GameObject("FakePlayers").transform;
        var points = Root("WanderPoints").GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Wander_")).ToArray();
        var benches = Root("Benches").GetComponentsInChildren<Bench>();
        for (int v = 0; v < HeroAssetsBuilder.Looks; v++)
        {
            var go = new GameObject($"FakePlayer_{v}");
            go.transform.SetParent(parent, false);
            go.transform.position = points[v].position;
            var set = DioramaSceneBuilder.Load<DirectionalSpriteSet>(HeroAssetsBuilder.PlayerSetPath(v));
            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            var animator = go.AddComponent<HeroAnimator>();
            DioramaSceneBuilder.SetRef(animator, "set", set);
            DioramaSceneBuilder.SetRef(animator, "clips", DioramaSceneBuilder.Load<DirectionalClips>(HeroAssetsBuilder.PlayerClipsPath(v)));
            DioramaSceneBuilder.SetRef(animator, "body", DioramaSceneBuilder.AddSprite(body, set.downIdle[0], a.Shared.SpriteMaterial));
            DioramaSceneBuilder.AddContactShadow(go, a.Shared, 1f);
            var player = go.AddComponent<FakePlayer>();
            player.points = points;
            player.benches = benches;
            player.seed = v;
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
