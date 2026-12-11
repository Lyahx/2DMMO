using System.Linq;
using Game.Rules;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class Kat2SceneBuilder
{
    public const string ScenePath = "Assets/Scenes/Kat2.unity";
    const string Art = "Assets/Art/Floor2/";
    const float WallHeight = 1.62f;
    static MapLayout Layout => MapLayout.ForScene(Session.Kat2);
    static readonly Vector3[] PackOffsets =
    {
        new(-1.14f, 0f, -.83f), new(1.12f, 0f, -.53f), new(.28f, 0f, 1.31f), new(-1.42f, 0f, 1.22f)
    };

    sealed class Assets
    {
        public readonly DioramaSceneBuilder.Inputs Shared = new();
        public readonly Material Sand = Material("Kat2_Sand", "tex_sand.png", Color.white);
        public readonly Material Trail = Material("Kat2_Trail", "tex_sand.png", new Color(.91f, .78f, .62f));
        public readonly Material Terrace = Material("Kat2_Terrace", "tex_sand.png", new Color(.91f, .74f, .62f));
        public readonly Material Stone = Material("Kat2_Stone", "tex_ruin.png", new Color(.9f, .83f, .77f));
        public readonly Material Silt = Material("Kat2_Silt", "tex_ruin.png", new Color(.69f, .79f, .76f));
        public readonly Material Wall = Material("Kat2_Wall", "tex_ruin.png", new Color(.89f, .70f, .53f));
        public readonly Material Ridge = Material("Kat2_Ridge", "tex_sand.png", new Color(.78f, .62f, .48f));
        public readonly Sprite Cactus = Sprite("spr_cactus.png");
        public readonly Sprite Obelisk = Sprite("spr_obelisk.png");
        public readonly Sprite Banner = Sprite("spr_banner.png");
        public readonly Sprite Dart = Sprite("spr_dart.png");
        public readonly Sprite Barrel = DioramaSceneBuilder.Load<Sprite>("Assets/Art/Town/spr_barrel.png");
        public readonly Sprite Crates = DioramaSceneBuilder.Load<Sprite>("Assets/Art/Town/spr_crates.png");
        public readonly Sprite Lantern = DioramaSceneBuilder.Load<Sprite>("Assets/Art/Town/spr_lantern.png");
        public readonly Sprite Crystal = DioramaSceneBuilder.Load<Sprite>("Assets/Art/Town/spr_crystal_0.png");
        public readonly DirectionalClips Scorpion = BuildClips("Scorpion", "scorpion", Art);
        public readonly DirectionalClips Weaver = BuildClips("MirageWeaver", "weaver", Art);
        public readonly DirectionalClips Sentinel = BuildClips("DesertGuardian", "sentinel", Art);

        public static Sprite Sprite(string file) => DioramaSceneBuilder.Load<Sprite>(Art + file);

        static Material Material(string name, string file, Color tint)
        {
            var m = DioramaSceneBuilder.LitMaterial(name, Art + file, Vector2.one);
            m.color = tint;
            return m;
        }
    }

    [MenuItem("Tools/HD2D/Build Kat2 Scene")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var assets = new Assets();
        DioramaSceneBuilder.BuildScene(ScenePath, () => Populate(assets));
        DioramaSceneBuilder.AddToBuildSettings(ScenePath);
    }

    internal static DirectionalClips BuildClips(string name, string prefix, string art)
    {
        var path = "Assets/Game/Data/" + name + "Clips.asset";
        var set = AssetDatabase.LoadAssetAtPath<DirectionalClips>(path);
        if (set == null)
        {
            set = ScriptableObject.CreateInstance<DirectionalClips>();
            AssetDatabase.CreateAsset(set, path);
        }
        set.clips = new[] { Make("idle", 4, 6f, true), Make("walk", 6, 10f, true),
            Make("windup", 2, 10f, false, "attack"), Make("strike", 3, 13f, false, "attack", 2),
            Make("hurt", 2, 12f, false), Make("dead", 4, 8f, false) };
        EditorUtility.SetDirty(set);
        return set;

        DirectionalClips.Clip Make(string move, int count, float fps, bool loop, string source = null, int first = 0)
        {
            Sprite[] Strip(string direction) => Enumerable.Range(first, count)
                .Select(i => DioramaSceneBuilder.Load<Sprite>($"{art.TrimEnd('/')}/{prefix}_{direction}_{source ?? move}_{i}.png")).ToArray();
            return new DirectionalClips.Clip
            {
                name = move, fps = fps, loop = loop,
                down = Strip("down"), side = Strip("side"), up = Strip("up")
            };
        }
    }

    static Vector3 Center(int row, int col) => new(Layout.WorldX(col), 0f, Layout.WorldZ(row));

    static void Populate(Assets a)
    {
        string[] rows = Layout.CopyRows();
        BuildTerrain(a, rows);
        var player = DioramaSceneBuilder.BuildHero(a.Shared);
        var hero = player.GetComponent<HeroCombat>();
        var objects = new GameObject("Kervan ve Harabeler").transform;
        var spawns = new GameObject("Kat2 Yaratıkları").transform;
        DesertGuardian boss = null;
        var rng = new System.Random(1231);

        for (int row = 0; row < rows.Length; row++)
        for (int col = 0; col < rows[row].Length; col++)
        {
            var at = Center(row, col);
            char tile = rows[row][col];
            switch (tile)
            {
                case 'X': Crystal("Kervan Kampı Kristali", at); break;
                case 'G': Crystal("Sarnıç Çıkış Kristali", at); break;
                case 'U':
                    Arch(at);
                    var threshold = new GameObject("Ayaz Yarığı Geçidi");
                    threshold.transform.position = at;
                    var passage = threshold.AddComponent<BoxCollider>();
                    passage.center = Vector3.up;
                    passage.size = new Vector3(2.75f, 2f, .85f);
                    threshold.AddComponent<Rigidbody>().isKinematic = true;
                    threshold.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                    var ascent = threshold.AddComponent<FloorAscent>();
                    ascent.destination = Session.Kat3;
                    var beacon = new GameObject("Buz Işığı").AddComponent<Light>();
                    beacon.transform.SetParent(threshold.transform, false);
                    beacon.transform.localPosition = Vector3.up * 1.45f;
                    beacon.type = LightType.Point;
                    beacon.color = new Color(.50f, .84f, 1f);
                    beacon.range = 5.5f;
                    beacon.intensity = 8f;
                    ascent.beacon = beacon;
                    ascent.barrier = Box("Ayaz Yarığı Taş Mührü", at + Vector3.up * 1.20f,
                        new Vector3(2.65f, 2.32f, .45f), a.Wall, false);
                    break;
                case 'P': Pool(at); break;
                case 'c': Prop("Kaktüs", a.Cactus, at, 1f, true); break;
                case 'o': Prop("Dikilitaş", a.Obelisk, at, 1.25f, true); break;
                case 'b':
                    Prop("Kervan Sancağı", a.Banner, at, 1.12f, false);
                    Prop("Kervan Sancağı", a.Banner, at + new Vector3(-5.4f, 0f, -.6f), .85f, false);
                    break;
                case 'D':
                    Arch(at);
                    break;
                case 'S' or 'W' or 'F' or 'A' or 'V': Pack(tile, at, row, col); break;
                case 'p': Pillar(at, rng.Next(3) == 0); break;
                case 'z': Fossils(at, rng.Next(180)); break;
                case 'l': Lantern(at, row <= 24); break;
                case 'r': Rubble(at); break;
                case 'm': Supplies(at); break;
                case 'j': Well(at); break;
                case 'K':
                    boss = Guardian(at);
                    break;
                case '.' or '~' when rng.NextDouble() < .075:
                    Detail("Yüzey Taşı", at + new Vector3(.35f, .1f, -.33f), new Vector3(.24f, .13f, .37f), a.Stone, false, rng.Next(180));
                    break;
            }
        }

        DioramaSceneBuilder.BuildLighting(a.Shared);
        RenderSettings.sun.color = new Color(1f, .88f, .73f);
        RenderSettings.sun.intensity = 1.12f;
        RenderSettings.ambientSkyColor = new Color(.59f, .61f, .70f);
        RenderSettings.ambientEquatorColor = new Color(.57f, .47f, .37f);
        RenderSettings.ambientGroundColor = new Color(.31f, .24f, .25f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(.65f, .44f, .32f);
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 23f;
        RenderSettings.fogEndDistance = 53f;
        DioramaSceneBuilder.BuildCameraRig(a.Shared, player).desertBoss = boss;
        DioramaSceneBuilder.BuildRespawnMark(a.Shared, FloorBoss.Desert, DesertGuardian.DisplayName, hero, boss.transform.position);
        var hud = DioramaSceneBuilder.BuildHud(a.Shared, hero);
        DioramaSceneBuilder.SetRef(hud.GetComponent<Hud>(), "desertBoss", boss);
        EliteSceneBuilder.Build(Session.Kat2, a.Shared, hero, a.Dart);
        MiniBossSceneBuilder.Build(Session.Kat2, a.Shared, hero,
            helper => helper == Foe.MirageWeaver ? (a.Weaver, a.Dart) : (a.Scorpion, null), a.Dart); // the floor's own pack art and dart
        GatherSceneBuilder.Build(Session.Kat2, a.Shared);
        DioramaSceneBuilder.BuildSfx();
        DioramaSceneBuilder.BakeNavMesh(new GameObject("NavMesh"), CollectObjects.All);

        void Pack(char tile, Vector3 at, int row, int col)
        {
            string title = tile switch
            {
                'S' => "Kızıl Kıskaçlar",
                'W' => "Serap Gözcüleri",
                'F' => "Kum Pususu",
                'A' => "Zırhlı Sarnıç Devriyesi",
                _ => "Altın İlmek Alayı"
            };
            var group = new GameObject($"{title} ({row}, {col})").transform;
            group.SetParent(spawns);
            group.position = at;
            int count = tile == 'V' ? 4 : 3;
            float turn = ((row + col * 3) % 8) * 45f;
            for (int i = 0; i < count; i++)
            {
                bool ranged = (tile == 'W' && i != 1) || (tile == 'V' && i < 2) || (tile == 'A' && i == 2);
                var variant = (tile, i) switch
                {
                    ('F', _) or ('V', 2) => EnemyVariant.Skirmisher,
                    ('A', 0) or ('V', 3) => EnemyVariant.Bulwark,
                    ('A', 1) => EnemyVariant.Captain,
                    ('V', 0) => EnemyVariant.Volley,
                    _ => EnemyVariant.Standard
                };
                string name = variant switch
                {
                    EnemyVariant.Skirmisher => "Kum Kıskaçlısı",
                    EnemyVariant.Bulwark => "Zırhlı Akrep",
                    EnemyVariant.Captain => "Sarnıç Muhafızbaşı",
                    EnemyVariant.Volley => "Altın İlmekçi",
                    _ => ranged ? "Serap Dokuyucu" : "Kızıl Akrep"
                };
                var point = new GameObject(name).transform;
                point.SetParent(group, false);
                point.localPosition = Quaternion.Euler(0f, turn, 0f) * PackOffsets[i];
                var spawn = point.gameObject.AddComponent<EnemySpawn>();
                spawn.group = group.name;
                spawn.alertRadius = 5.8f;
                spawn.enemy = DioramaSceneBuilder.BuildEnemy(a.Shared, point, hero,
                    ranged ? Enemy.Species.MirageWeaver : Enemy.Species.Scorpion,
                    ranged ? a.Weaver : a.Scorpion, ranged ? a.Dart : null, variant, name);
            }
        }

        GameObject Detail(string name, Vector3 at, Vector3 size, Material material, bool solid = false, float yaw = 0f)
        {
            var piece = Box(name, at, size, material, solid);
            piece.transform.SetParent(objects);
            piece.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return piece;
        }

        void Pillar(Vector3 at, bool broken)
        {
            float height = broken ? .77f : 1.62f;
            Detail("Sarnıç Sütun Kaidesi", at + Vector3.up * .12f, new Vector3(.76f, .24f, .72f), a.Stone, true);
            Detail("Sarnıç Yivli Sütunu", at + Vector3.up * (.24f + height * .5f), new Vector3(.5f, height, .48f), a.Wall, true);
            Detail("Sarnıç Sütun Başlığı", at + Vector3.up * (.34f + height), new Vector3(.68f, .2f, .65f), a.Stone);
        }

        void Fossils(Vector3 at, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            Detail("Gömülü Omurga", at + Vector3.up * .095f, new Vector3(1.27f, .19f, .16f), a.Stone, false, yaw);
            for (int i = -2; i <= 2; i++)
            {
                var rib = Detail("Kumul Kaburgası", at + new Vector3(0f, .16f, 0f) + turn * (Vector3.right * i * .27f),
                    new Vector3(.11f, .16f, .64f - .08f * Mathf.Abs(i)), a.Stone, false, yaw);
                rib.transform.rotation *= Quaternion.Euler(17f, 0f, i * 4f);
            }
        }

        void Lantern(Vector3 at, bool cistern)
        {
            Prop(cistern ? "Sarnıç Lambası" : "Kervan Feneri", a.Lantern, at, 1.05f, false);
            Detail("Fener Kaidesi", at + Vector3.up * .12f, new Vector3(.43f, .24f, .43f), a.Wall);
            var glow = new GameObject("Fener Işığı").AddComponent<Light>();
            glow.transform.SetParent(objects);
            glow.transform.position = at + Vector3.up * .69f;
            glow.type = LightType.Point;
            glow.color = cistern ? new Color(.43f, .79f, .86f) : new Color(1f, .64f, .3f);
            glow.range = 4f;
            glow.intensity = 2.4f;
        }

        void Rubble(Vector3 at)
        {
            for (int i = 0; i < 3; i++)
            {
                float length = .34f + (float)rng.NextDouble() * .31f;
                var offset = new Vector3((i - 1) * .42f, length * .27f, (float)rng.NextDouble() * .57f - .2f);
                var block = Detail("Yıkıntı Taşı", at + offset, new Vector3(length, length * .53f, .39f), a.Wall, false, rng.Next(180));
                block.transform.rotation *= Quaternion.Euler(9f, 0f, -8f);
            }
        }

        void Supplies(Vector3 at)
        {
            Prop("Kervan Sandıkları", a.Crates, at, .91f, false);
            Prop("Su Fıçısı", a.Barrel, at + new Vector3(.61f, 0f, -.15f), .84f, false);
        }

        void Well(Vector3 at)
        {
            Detail("Kurumuş Kuyu Dibi", at + Vector3.up * .02f, new Vector3(.95f, .04f, .91f), a.Ridge);
            for (int side = -1; side <= 1; side += 2)
            {
                Detail("Kurumuş Kuyu Kenarı", at + new Vector3(side * .53f, .21f, 0f), new Vector3(.28f, .42f, 1.16f), a.Stone, true);
                Detail("Kurumuş Kuyu Kenarı", at + new Vector3(0f, .21f, side * .49f), new Vector3(.8f, .42f, .25f), a.Stone, true);
            }
            Detail("Kuyu Makara Direği", at + new Vector3(.53f, .83f, .43f), new Vector3(.15f, 1.26f, .17f), a.Wall);
            Detail("Kuyu Makara Kolu", at + new Vector3(.12f, 1.47f, .43f), new Vector3(.99f, .14f, .16f), a.Wall);
        }

        GameObject Prop(string name, Sprite sprite, Vector3 at, float scale, bool solid)
        {
            var go = new GameObject(name);
            go.transform.SetParent(objects);
            go.transform.position = at;
            go.transform.localScale = Vector3.one * scale;
            DioramaSceneBuilder.AddSprite(go, sprite, a.Shared.SpriteMaterial);
            if (solid)
            {
                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(.46f, .82f, .53f);
                box.center = Vector3.up * .41f;
            }
            return go;
        }

        void Crystal(string name, Vector3 at)
        {
            var go = Prop(name, a.Crystal, at, 1f, true);
            DioramaSceneBuilder.AddCrystal(go);
        }

        void Pool(Vector3 at)
        {
            var go = new GameObject("Kervan Suyu");
            go.transform.SetParent(objects);
            go.transform.SetPositionAndRotation(at + Vector3.up * .025f, Quaternion.Euler(90f, 0f, 0f));
            var sprite = go.AddComponent<SpriteRenderer>();
            var so = new SerializedObject(go.AddComponent<HealingSpring>());
            var frames = so.FindProperty("frames");
            frames.arraySize = 3;
            for (int i = 0; i < frames.arraySize; i++) frames.GetArrayElementAtIndex(i).objectReferenceValue =
                DioramaSceneBuilder.Load<Sprite>($"Assets/Art/Floor1/spr_spring_{i}.png");
            sprite.sprite = (Sprite)frames.GetArrayElementAtIndex(0).objectReferenceValue;
            so.ApplyModifiedPropertiesWithoutUndo();
            go.GetComponent<HealingSpring>().hero = hero;
        }

        void Arch(Vector3 at)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 post = at + new Vector3(side * 1.75f, 1.2f, 0f);
                Box("Sarnıç Kemeri", post, new Vector3(.52f, 2.4f, .83f), a.Stone, true);
                Box("Oyma Başlık", post + Vector3.up * 1.22f, new Vector3(.84f, .35f, 1f), a.Wall, false);
                Prop("Sarnıç Flaması", a.Banner, post + new Vector3(side * -.15f, .4f, -.48f), .8f, false);
            }
            Box("Kemer Lentosu", at + Vector3.up * 2.62f, new Vector3(3.6f, .43f, .7f), a.Stone, false);
        }

        DesertGuardian Guardian(Vector3 at)
        {
            var go = new GameObject(DesertGuardian.DisplayName) { layer = HeroCombat.EnemyLayer };
            go.transform.position = at;
            var bossBody = new GameObject("Body");
            bossBody.transform.SetParent(go.transform, false);
            var renderer = DioramaSceneBuilder.AddSprite(bossBody, a.Sentinel.Find("idle").down[0], a.Shared.SpriteMaterial);
            DioramaSceneBuilder.AddContactShadow(go, a.Shared, 2.2f);
            var instance = go.AddComponent<DesertGuardian>();
            var box = instance.GetComponent<BoxCollider>();
            box.size = new Vector3(1.75f, 2.7f, 1.25f);
            box.center = Vector3.up * 1.35f;
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            var flash = go.AddComponent<SpriteFlash>();
            DioramaSceneBuilder.SetRef(flash, "body", renderer);
            DioramaSceneBuilder.SetRef(instance, "body", renderer);
            DioramaSceneBuilder.SetRef(instance, "hero", hero);
            DioramaSceneBuilder.SetRef(instance, "clips", a.Sentinel);
            DioramaSceneBuilder.SetRef(instance, "fx", a.Shared.Fx);
            return instance;
        }
    }

    static GameObject Box(string name, Vector3 at, Vector3 size, Material material, bool solid)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetPositionAndRotation(at, Quaternion.identity);
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!solid) Object.DestroyImmediate(go.GetComponent<BoxCollider>());
        return go;
    }

    static void BuildTerrain(Assets a, string[] rows)
    {
        var ground = new Kat1SceneBuilder.MeshBuilder(5);
        var walls = new Kat1SceneBuilder.MeshBuilder(2);
        float h = Layout.CellSize * .5f;
        bool Open(int r, int c) => r >= 0 && r < rows.Length && c >= 0 && c < rows[0].Length && rows[r][c] != '#';
        for (int r = -8; r < rows.Length + 8; r++)
        for (int c = -8; c < rows[0].Length + 8; c++)
        {
            var at = Center(r, c);
            var sw = at + new Vector3(-h, 0f, -h);
            var nw = at + new Vector3(-h, 0f, h);
            var ne = at + new Vector3(h, 0f, h);
            var se = at + new Vector3(h, 0f, -h);
            if (Open(r, c))
            {
                char cell = rows[r][c];
                int slot = cell switch
                {
                    _ when r >= 15 && r < 25 && (c < 16 || c > 30) => 4,
                    _ when r < 21 || cell == '~' => 2,
                    '=' => 1,
                    _ when r is >= 26 and <= 43 && (c < 14 || c > 34) => 3,
                    _ => 0
                };
                ground.Quad(slot, sw, nw, ne, se, Vector3.right, Vector3.forward);
                continue;
            }
            var climb = Vector3.up * WallHeight;
            walls.Quad(1, sw + climb, nw + climb, ne + climb, se + climb, Vector3.right, Vector3.forward);
            if (Open(r + 1, c)) Face(sw, se, Vector3.right);
            if (Open(r - 1, c)) Face(ne, nw, Vector3.left);
            if (Open(r, c - 1)) Face(nw, sw, Vector3.back);
            if (Open(r, c + 1)) Face(se, ne, Vector3.forward);
            void Face(Vector3 l, Vector3 rr, Vector3 right) =>
                walls.Quad(0, l, l + climb, rr + climb, rr, right, Vector3.up);
        }
        ground.Build("Kum ve Sarnıç Zemini", new[] { a.Sand, a.Trail, a.Stone, a.Terrace, a.Silt });
        var cliffs = walls.Build("Kumul Sırtları", new[] { a.Wall, a.Ridge });
        cliffs.AddComponent<NavMeshModifier>().overrideArea = true;
        cliffs.GetComponent<NavMeshModifier>().area = 1;
    }
}
