using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Game.Rules;

// Rebuilds Assets/Scenes/Kasaba.unity (the walled town) from the shared ASCII MapLayout: edit the map, run Tools/HD2D/Build Kasaba Scene.
// Built like Kat1 (Kat1SceneBuilder): shares the scene plumbing, hero, camera and HUD with DioramaSceneBuilder. Safe to rerun.
public static class KasabaSceneBuilder
{
    public const string ScenePath = "Assets/Scenes/" + Session.Kasaba + ".unity";
    public const float Cell = MapLayout.TileSize;  // one map character is Cell x Cell units
    const float WallHeight = 64f / 24f;            // two stone tiles; the crenel strip sits on top
    const float BlockHeight = 3f;                  // the towers' solid cell
    const int Margin = 8;                          // wall-top fill around the map: the camera sees ~11 u sideways
    const string Art = "Assets/Art/Town/";
    static readonly Color TopColor = new(0.5f, 0.47f, 0.53f);   // the wall tops and the fill beyond: shaded stone
    static readonly Color SunColor = new(1f, 0.88f, 0.7f);      // warmer than the shared (1, 0.95, 0.85)

    static readonly MapLayout Layout = MapLayout.ForScene(Session.Kasaba);
    public static readonly string[] Map = Layout.CopyRows();

    static readonly int Rows = Map.Length, Cols = Map[0].Length;
    static readonly int RailRow = Array.FindIndex(Map, r => r.Contains('-'));

    /// <summary>World centre of a map cell; HeroStart is the origin.</summary>
    public static Vector3 CellCenter(int row, int col) => new(Layout.WorldX(col), 0f, Layout.WorldZ(row));

    static char At(int r, int c) => r < 0 || c < 0 || r >= Rows || c >= Cols ? '#' : Map[r][c];
    static bool Open(int r, int c) => At(r, c) != '#';
    static bool IsHouse(char marker) => marker is >= 'A' and <= 'F';

    public static int Storeys(char marker) => marker switch
    {
        'A' or 'B' => 1,
        'C' or 'D' or 'E' => 2,
        'F' => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(marker)),
    };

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
        public readonly Material Grass = Tiled("Kasaba_Grass", Art + "tex_town_grass.png");
        public readonly Material Lane = Tiled("Kasaba_Lane", Art + "tex_town_lane.png");
        public readonly Material Plaster = Tiled("Kasaba_Plaster", Art + "tex_town_plaster.png");
        public readonly Material GreenRoof = Tiled("Kasaba_GreenRoof", Art + "tex_roof_green.png");
        public readonly Material RedRoof = Tiled("Kasaba_RedRoof", Art + "tex_roof_red.png");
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
        ValidateMap();
        DioramaSceneBuilder.BuildScene(scenePath, () => Populate(assets));
        if (addToBuildSettings) DioramaSceneBuilder.AddToBuildSettings(scenePath);
    }

    static void Populate(Assets a)
    {
        BuildGround(a);
        BuildWalls(a);
        BuildCrenels(a);
        BuildRailing(a);
        BuildHouses(a);
        var hero = DioramaSceneBuilder.BuildHero(a.Shared); // HeroStart and the hero at the origin = the 'H' cell
        BuildMapObjects(a);
        BuildFakePlayers(a);
        DioramaSceneBuilder.BuildLighting(a.Shared);
        RenderSettings.sun.color = SunColor;
        var rig = DioramaSceneBuilder.BuildCameraRig(a.Shared, hero);
        var hud = DioramaSceneBuilder.BuildHud(a.Shared, hero.GetComponent<HeroCombat>());
        var title = hud.AddComponent<TitleScreen>(); // the town opens on the title when no slot is loaded
        DioramaSceneBuilder.SetRef(title, "move", a.Shared.Move);
        DioramaSceneBuilder.SetRef(title, "interact", a.Shared.Interact);
        DioramaSceneBuilder.SetRef(title, "close", a.Shared.Pause);
        DioramaSceneBuilder.SetRef(title, "hero", hero.GetComponent<HeroCombat>());
        DioramaSceneBuilder.SetRef(title, "rig", rig);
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
        var town = new Kat1SceneBuilder.MeshBuilder(2);
        var outside = new Kat1SceneBuilder.MeshBuilder(1);
        foreach (var (r, c, ch) in Cells())
        {
            if (ch == '#' || ch == 'x' || IsHouse(ch)) continue;
            // The side streets and the south promenade keep their paving under props and waypoints.
            bool lane = ch == ':' || r >= 14 || (r >= 4 && (c <= 4 || c >= 18));
            FlatQuad(ch == '_' ? outside : town, ch == '_' || !lane ? 0 : 1, r, c, 0f);
        }
        town.Build("Ground", new[] { a.Cobble, a.Lane });
        NotWalkable(outside.Build("Outside", new[] { a.Grass }));
    }

    static void ValidateMap()
    {
        if (Map.Any(row => row.Length != Cols)) throw new InvalidOperationException("Kasaba map rows must have equal widths.");
        var occupied = new HashSet<(int, int)>();
        foreach (var (r, c, marker) in Cells())
        {
            if (!IsHouse(marker)) continue;
            foreach (var (dr, dc) in new[] { (0, 0), (0, 1), (-1, 0), (-1, 1) })
                if (((dr != 0 || dc != 0) && At(r + dr, c + dc) != 'x') || !occupied.Add((r + dr, c + dc)))
                    throw new InvalidOperationException($"Invalid building footprint for {marker} at {r}, {c}.");
        }
        if (occupied.Count != 48 || Cells().Any(cell => cell.ch == 'x' && !occupied.Contains((cell.r, cell.c))))
            throw new InvalidOperationException("Kasaba must have twelve complete building footprints.");
    }

    static void BuildHouses(Assets a)
    {
        var houses = new GameObject("Houses");
        NotWalkable(houses);
        var occurrences = new int[6];
        foreach (var (r, c, marker) in Cells())
        {
            if (marker == 'p')
            {
                var planter = GameObject.CreatePrimitive(PrimitiveType.Cube);
                planter.name = "RaisedGarden";
                planter.transform.SetParent(houses.transform, false);
                planter.transform.position = CellCenter(r, c) + Vector3.up * 0.25f;
                planter.transform.localScale = new Vector3(Cell, 0.5f, Cell);
                planter.GetComponent<MeshRenderer>().sharedMaterial = a.Grass;
                continue;
            }
            if (!IsHouse(marker)) continue;
            int type = marker - 'A';
            int variant = occurrences[type]++;
            float half = Cell;
            float storeyHeight = 2.4f + (Storeys(marker) - 1) * 1.65f;
            Vector3 front = CellCenter(r, c) + new Vector3(Cell / 2f, 0f, -Cell / 2f);
            var house = new GameObject($"House_{marker}_{variant + 1}") { isStatic = true };
            house.transform.SetParent(houses.transform, false);
            house.transform.position = front;

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "BuildingVolume";
            body.isStatic = true;
            body.transform.SetParent(house.transform, false);
            body.transform.localPosition = new Vector3(0f, storeyHeight / 2f, half);
            body.transform.localScale = new Vector3(half * 2f, storeyHeight, half * 2f);
            body.GetComponent<MeshRenderer>().sharedMaterial = type is 0 or 3 ? a.Stone : a.Plaster;

            var facade = new GameObject("Facade") { isStatic = true };
            facade.transform.SetParent(house.transform, false);
            facade.transform.localPosition = Vector3.back * 0.012f;
            var art = a.Sprite($"spr_town_facade_{type}.png");
            var renderer = facade.AddComponent<SpriteRenderer>();
            renderer.sprite = art;
            renderer.sharedMaterial = a.Shared.SpriteMaterial;
            renderer.receiveShadows = true;
            renderer.flipX = variant == 1;
            renderer.color = variant == 1 ? new Color(0.88f, 0.94f, 1f) : Color.white;
            facade.transform.localScale = new Vector3(half * 2f / art.bounds.size.x, storeyHeight / art.bounds.size.y, 1f);

            float x = half + 0.12f, south = -0.12f, north = half * 2f + 0.12f;
            Vector3 Corner(float xx, float yy, float zz) => front + new Vector3(xx, yy, zz);
            var sw = Corner(-x, storeyHeight, south);
            var se = Corner(x, storeyHeight, south);
            var nw = Corner(-x, storeyHeight, north);
            var ne = Corner(x, storeyHeight, north);
            var west = Corner(-x, storeyHeight + 0.95f, half);
            var east = Corner(x, storeyHeight + 0.95f, half);
            var roof = new Kat1SceneBuilder.MeshBuilder(2);
            roof.Quad(0, sw, west, east, se, Vector3.right, Vector3.forward);
            roof.Quad(0, west, nw, ne, east, Vector3.right, Vector3.forward);
            roof.Quad(1, sw, nw, west, west, Vector3.forward, Vector3.up);
            roof.Quad(1, ne, se, east, east, Vector3.back, Vector3.up);
            var roofObject = roof.Build("Roof", new[] { (type + variant) % 2 == 0 ? a.GreenRoof : a.RedRoof, a.Plaster });
            roofObject.transform.SetParent(house.transform, true);
            UnityEngine.Object.DestroyImmediate(roofObject.GetComponent<MeshCollider>());
        }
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

    // What Bora says before his choices (Dükkân / Hoşça kal). Yaşar's lines come from the quests (QuestText).
    static readonly string[] ShopLines =
    {
        "Hoş geldin, yolcu! Ben Bora, bu tezgâh benim.",
        "Kervan nihayet geldi, raflar dolu.",
        "Kılıç, zırh, iksir... Ganimetini de alırım.",
    };

    // What Tunç says before his choices (Demirciliği öğren or Tarifler / Hoşça kal).
    static readonly string[] SmithLines =
    {
        "Ateş, çekiç, sabır. Ben Tunç, kasabanın demircisiyim.",
        "Bakırı eritip külçe yapmadan iş başlamaz.",
    };

    // What Sırma says before hers (Terziliği öğren or Tarifler / Hoşça kal).
    static readonly string[] TailorLines =
    {
        "İğne, iplik, sabır. Ben Sırma, kasabanın terzisiyim.",
        "Postu tabaklamadan iş başlamaz.",
    };

    // ---- what the map characters stand for ----

    static void BuildMapObjects(Assets a)
    {
        var props = new GameObject("Props");
        NotWalkable(props); // no NavMesh islands on top of the solid props
        var counts = new Dictionary<string, int>();
        string Next(string prefix) => $"{prefix}{counts[prefix] = counts.GetValueOrDefault(prefix) + 1}";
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
                case 'S': Prop("Stall", "spr_stall.png", 0.8f).transform.position = at; break;
                case 't':
                    var stall = Prop("MarketStall", "spr_stall.png", 0.8f);
                    stall.transform.position = at;
                    var canopy = stall.GetComponent<SpriteRenderer>();
                    canopy.flipX = true;
                    canopy.color = new Color(0.82f, 0.96f, 0.94f);
                    break;
                case 'Q': Prop("QuestBoard", "spr_quest_board.png", 0.4f).transform.position = at; break;
                case 'W': Prop(Next("Well_"), "spr_well.png", 1.2f).transform.position = at + Vector3.forward * 0.35f; break; // its back on the wall
                case 'b': Prop(Next("Barrel_"), "spr_barrel.png", 0.6f).transform.position = at; break;
                case 'c': Prop(Next("Crates_"), "spr_crates.png", 0.9f).transform.position = at; break;
                case 'f': Prop(Next("Flag_"), "spr_flag_0.png", 0f).transform.position = at + Vector3.forward * (h - 0.4f); break;
                case 'l':
                    var lantern = Prop(Next("Lantern_"), "spr_lantern.png", 0f);
                    lantern.transform.position = at;
                    DioramaSceneBuilder.AddTrunk(lantern); // the thin pole
                    break;
                case 's': Npc("Npc_Shop", "npc_shop", at, "Tüccar Bora", NpcRole.Shopkeeper, ShopLines, 0f); break;
                case 'q': Npc("Npc_Quest", "npc_quest", at, "Muhafız Yaşar", NpcRole.QuestGiver, null, 0.5f); break; // half its 1 s blink: out of step
                case 'm': Npc("Npc_Smith", "npc_smith", at, "Demirci Tunç", NpcRole.Trainer, SmithLines, 0.25f).profession = Profession.Smithing; break;
                case 'y': Npc("Npc_Tailor", "npc_tailor", at, "Terzi Sırma", NpcRole.Trainer, TailorLines, 0.75f).profession = Profession.Tailoring; break; // out of step with Tunç
                case 'k': // in front of the smithy's forge
                    var anvil = Prop("Anvil", "spr_anvil.png", 0.6f);
                    anvil.transform.position = at;
                    anvil.AddComponent<CraftStation>().profession = Profession.Smithing;
                    break;
                case 'z': // the tailor's cutting bench, beside her
                    var cutting = Prop("CuttingBench", "spr_tailor_bench.png", 0.6f);
                    cutting.transform.position = at;
                    cutting.AddComponent<CraftStation>().profession = Profession.Tailoring;
                    break;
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
        Npc Npc(string name, string art, Vector3 at, string shown, NpcRole role, string[] lines, float phase)
        {
            var go = Sprite(name, art + "_idle_0.png", null);
            go.transform.position = at;
            DioramaSceneBuilder.AddContactShadow(go, a.Shared, 1f);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(0.6f, 1.5f, 0.8f);
            box.center = Vector3.up * 0.75f;
            var npc = go.AddComponent<Npc>();
            npc.phase = phase;
            npc.role = role;
            npc.displayName = shown;
            npc.lines = lines;
            npc.frames = new[] { a.Sprite(art + "_idle_0.png"), a.Sprite(art + "_idle_1.png") };
            return npc;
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
