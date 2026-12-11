using Game.Rules;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class Kat3SceneBuilder
{
    public const string ScenePath = "Assets/Scenes/Kat3.unity";
    const string Art = "Assets/Art/Floor3/";
    const float LedgeHeight = 1.38f;
    const int Rim = 7;
    const int ArenaGateRow = 16;
    const int CavernMouthRow = 30;
    const int CampShoreRow = 43;

    static MapLayout Layout => MapLayout.ForScene(Session.Kat3);

    sealed class Assets
    {
        public readonly DioramaSceneBuilder.Inputs Shared = new();
        public readonly Material Snow = Surface("Snow", "tex_snow.png", new Color(.89f, .96f, 1f), .02f);
        public readonly Material Trail = Surface("Trail", "tex_snow.png", new Color(.68f, .79f, .87f), .03f);
        public readonly Material Lake = Surface("Lake", "tex_ice.png", new Color(.73f, .92f, 1f), .35f);
        public readonly Material Cavern = Surface("Cavern", "tex_ice.png", new Color(.56f, .74f, .92f), .28f);
        public readonly Material Cliff = Surface("Cliff", "tex_ice.png", new Color(.38f, .58f, .79f), .13f);
        public readonly Material RimSnow = Surface("Rim", "tex_snow.png", new Color(.7f, .81f, .95f), .02f);
        public readonly Sprite Spire = Sprite("spr_ice_spire.png");
        public readonly Sprite Pine = Sprite("spr_pine.png");
        public readonly Sprite Brazier = Sprite("spr_brazier.png");
        public readonly Sprite Shard = Sprite("spr_shard.png");
        public readonly Sprite Crates = TownSprite("spr_crates.png");
        public readonly Sprite Barrel = TownSprite("spr_barrel.png");
        public readonly Sprite Lantern = TownSprite("spr_lantern.png");
        public readonly Sprite Crystal = DioramaSceneBuilder.Load<Sprite>("Assets/Art/Town/spr_crystal_0.png");
        public readonly DirectionalClips Frostfang = Kat2SceneBuilder.BuildClips("Frostfang", "frostfang", Art);
        public readonly DirectionalClips Shardkin = Kat2SceneBuilder.BuildClips("Shardkin", "shardkin", Art);
        public readonly DirectionalClips Crown = Kat2SceneBuilder.BuildClips("FrostGuardian", "crown", Art);

        static Sprite Sprite(string path) => DioramaSceneBuilder.Load<Sprite>(Art + path);
        static Sprite TownSprite(string path) => DioramaSceneBuilder.Load<Sprite>("Assets/Art/Town/" + path);

        static Material Surface(string name, string path, Color tint, float smoothness)
        {
            var material = DioramaSceneBuilder.LitMaterial("Kat3_" + name, Art + path, Vector2.one);
            material.color = tint;
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }
    }

    [MenuItem("Tools/HD2D/Build Kat3 Scene")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("Ayaz Yarığı sahnesini oluşturmadan önce Play modundan çıkın.");
            return;
        }

        var assets = new Assets();
        DioramaSceneBuilder.BuildScene(ScenePath, () => Populate(assets));
        DioramaSceneBuilder.AddToBuildSettings(ScenePath);
    }

    static Vector3 Center(int row, int column) => new(Layout.WorldX(column), 0f, Layout.WorldZ(row));

    static void Populate(Assets assets)
    {
        var rows = Layout.CopyRows();
        BuildTerrain(assets, rows);
        var player = DioramaSceneBuilder.BuildHero(assets.Shared);
        var hero = player.GetComponent<HeroCombat>();
        var decor = new GameObject("Ayaz Yarığı Süslemeleri").transform;
        var enemies = new GameObject("Ayaz Yarığı Yaratıkları").transform;
        FrostGuardian boss = null;

        for (int row = 0; row < rows.Length; row++)
        for (int col = 0; col < rows[row].Length; col++)
        {
            Vector3 at = Center(row, col);
            char cell = rows[row][col];
            switch (cell)
            {
                case 'X':
                    TravelCrystal("Isınma Kampı Kristali", at);
                    break;
                case 'G':
                    TravelCrystal("Yarık Çıkış Kristali", at);
                    break;
                case 'P':
                    CampSpring(decor, at, hero);
                    break;
                case 't':
                    Prop(assets, decor, "Karlı Çam", assets.Pine, at, 1.05f + .12f * (col % 3), true);
                    Prop(assets, decor, "Çam Fidanı", assets.Pine, at + new Vector3(.7f, 0f, -.3f), .55f, false);
                    break;
                case 's':
                    float scale = row < CavernMouthRow ? 1.42f : 1.04f;
                    Prop(assets, decor, "Buz Dikiti", assets.Spire, at, scale, row > ArenaGateRow);
                    Prop(assets, decor, "Buz Kümesi", assets.Spire, at + new Vector3(.58f, 0f, .36f), .52f, false);
                    if (row < CavernMouthRow && (row + col) % 3 == 0)
                        Point(decor, "Buz Yankısı", at + Vector3.up * .95f, new Color(.38f, .71f, 1f), 2.2f, 4.4f);
                    break;
                case 'q':
                    ShardField(assets, decor, at, row + col);
                    break;
                case 'n':
                    Prop(assets, decor, "Kırağı İşareti", assets.Spire, at, .65f, false);
                    Prop(assets, decor, "İşaret Taşı", assets.Spire, at + new Vector3(-.39f, 0f, .26f), .35f, false);
                    Prop(assets, decor, "İşaret Feneri", assets.Lantern, at + new Vector3(.36f, 0f, -.23f), .55f, false);
                    break;
                case 'p':
                    Prop(assets, decor, "Sefer Feneri", assets.Lantern, at, .82f, false);
                    Point(decor, "Sefer Işığı", at + Vector3.up, new Color(1f, .62f, .34f), 1.9f, 4.6f);
                    break;
                case 'b':
                    Prop(assets, decor, "Kamp Erzakları", assets.Crates, at, .86f, true);
                    Prop(assets, decor, "Kar Tutan Fıçı", assets.Barrel, at + new Vector3(.76f, 0f, -.32f), .72f, false);
                    break;
                case 'Y':
                    Prop(assets, decor, "Kamp Mangalısı", assets.Brazier, at, 1.12f, false);
                    Point(decor, "Kor Işığı", at + Vector3.up * 1.07f, new Color(1f, .53f, .25f), 3f, 5.5f);
                    break;
                case 'D':
                    foreach (int side in new[] { -1, 1 })
                        Prop(assets, decor, "Taç Eşiği", assets.Spire, at + new Vector3(side * 2.05f, 0f, 0f), 1.55f, false);
                    break;
                case 'F':
                case 'W':
                case 'A':
                case 'B':
                case 'C':
                    BuildPack(assets, enemies, hero, at, cell, $"ayaz-{row}-{col}");
                    break;
                case 'K':
                    boss = BuildGuardian(assets, hero, at);
                    Point(decor, "Taç Arenası Işığı", at + new Vector3(0f, 3.3f, 2.1f), new Color(.49f, .85f, 1f), 4.1f, 12f);
                    break;
            }
        }

        BuildLighting(assets);
        DioramaSceneBuilder.BuildCameraRig(assets.Shared, player).frostBoss = boss;
        DioramaSceneBuilder.BuildRespawnMark(assets.Shared, FloorBoss.Frost, FrostGuardian.DisplayName, hero, boss.transform.position);
        var hud = DioramaSceneBuilder.BuildHud(assets.Shared, hero);
        DioramaSceneBuilder.SetRef(hud.GetComponent<Hud>(), "frostBoss", boss);
        EliteSceneBuilder.Build(Session.Kat3, assets.Shared, hero, assets.Shard);
        MiniBossSceneBuilder.Build(Session.Kat3, assets.Shared, hero,
            helper => helper == Foe.Shardkin ? (assets.Shardkin, assets.Shard) : (assets.Frostfang, null), assets.Shard); // the floor's own pack art and shard
        GatherSceneBuilder.Build(Session.Kat3, assets.Shared);
        DioramaSceneBuilder.BuildSfx();
        DioramaSceneBuilder.BakeNavMesh(new GameObject("NavMesh"), CollectObjects.All);

        void TravelCrystal(string name, Vector3 at)
        {
            var go = Prop(assets, decor, name, assets.Crystal, at, 1f, true);
            DioramaSceneBuilder.AddCrystal(go);
        }
    }

    static void BuildPack(Assets assets, Transform parent, HeroCombat hero, Vector3 center, char kind, string id)
    {
        bool sentries = kind == 'W';
        var group = new GameObject(kind switch
        {
            'F' => "Buz Dişi Av Sürüsü",
            'W' => "Kırağı Nöbeti",
            'A' => "Ayaz İz Sürücüleri",
            'B' => "Buzkalkan Devriyesi",
            _ => "Taç Muhafız Alayı",
        }).transform;
        group.SetParent(parent);
        group.position = center;

        Spawn(Vector3.zero, kind switch
        {
            'A' => EnemyVariant.Skirmisher,
            'B' => EnemyVariant.Bulwark,
            'C' => EnemyVariant.Captain,
            'W' => EnemyVariant.Volley,
            _ => EnemyVariant.Standard,
        }, sentries);
        Spawn(new Vector3(-1.24f, 0f, -.94f), EnemyVariant.Standard, false);
        Spawn(new Vector3(1.24f, 0f, -.94f), kind == 'A' ? EnemyVariant.Skirmisher : EnemyVariant.Standard, false);
        if (kind != 'F') Spawn(new Vector3(-1.26f, 0f, 1.09f), EnemyVariant.Standard, kind != 'A');
        if (kind is 'B' or 'C') Spawn(new Vector3(1.26f, 0f, 1.09f), EnemyVariant.Volley, true);

        void Spawn(Vector3 offset, EnemyVariant variant, bool ranged)
        {
            string name = variant switch
            {
                EnemyVariant.Skirmisher => "Ayaz İz Sürücüsü",
                EnemyVariant.Bulwark => "Buzkalkan",
                EnemyVariant.Captain => "Taç Muhafızbaşı",
                EnemyVariant.Volley => "Kırağı Nişancısı",
                _ => ranged ? "Kırağı Muhafızı" : "Buz Dişi",
            };
            var point = new GameObject(name + " Yuvası").transform;
            point.SetParent(group, false);
            point.localPosition = offset;
            var spawn = point.gameObject.AddComponent<EnemySpawn>();
            spawn.group = id;
            spawn.enemy = DioramaSceneBuilder.BuildEnemy(assets.Shared, point, hero,
                ranged ? Enemy.Species.Shardkin : Enemy.Species.Frostfang,
                ranged ? assets.Shardkin : assets.Frostfang, ranged ? assets.Shard : null, variant, name);
        }
    }

    static void ShardField(Assets assets, Transform parent, Vector3 at, int seed)
    {
        int side = seed % 2 == 0 ? -1 : 1;
        Prop(assets, parent, "Göl Buzu Çatlağı", assets.Spire, at, .5f + .07f * (seed % 3), false);
        Prop(assets, parent, "Buz Kırığı", assets.Shard, at + new Vector3(side * .53f, .04f, -.24f), .62f, false);
        Prop(assets, parent, "Buz Yontusu", assets.Spire, at + new Vector3(side * -.52f, 0f, .44f), .33f, false);
    }

    static GameObject Prop(Assets assets, Transform parent, string name, Sprite sprite, Vector3 at, float scale, bool solid)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = at;
        go.transform.localScale = Vector3.one * scale;
        DioramaSceneBuilder.AddSprite(go, sprite, assets.Shared.SpriteMaterial);
        if (solid)
        {
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(.52f, .86f, .55f);
            box.center = Vector3.up * .43f;
        }
        return go;
    }

    static void Point(Transform parent, string name, Vector3 at, Color color, float intensity, float reach)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = at;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = reach;
    }

    static void CampSpring(Transform parent, Vector3 at, HeroCombat hero)
    {
        var go = new GameObject("Çözülmüş Kaynak");
        go.transform.SetParent(parent);
        go.transform.SetPositionAndRotation(at + Vector3.up * .025f, Quaternion.Euler(90f, 0f, 0f));
        var renderer = go.AddComponent<SpriteRenderer>();
        var spring = go.AddComponent<HealingSpring>();
        spring.hero = hero;
        var props = new SerializedObject(spring);
        var frames = props.FindProperty("frames");
        frames.arraySize = 3;
        for (int i = 0; i < frames.arraySize; i++)
        {
            var frame = DioramaSceneBuilder.Load<Sprite>($"Assets/Art/Floor1/spr_spring_{i}.png");
            frames.GetArrayElementAtIndex(i).objectReferenceValue = frame;
            if (i == 0) renderer.sprite = frame;
        }
        props.ApplyModifiedPropertiesWithoutUndo();
    }

    static FrostGuardian BuildGuardian(Assets assets, HeroCombat hero, Vector3 at)
    {
        var go = new GameObject(FrostGuardian.DisplayName) { layer = HeroCombat.EnemyLayer };
        go.transform.position = at;
        var body = new GameObject("Body");
        body.transform.SetParent(go.transform, false);
        var renderer = DioramaSceneBuilder.AddSprite(body, assets.Crown.Find("idle").down[0], assets.Shared.SpriteMaterial);
        DioramaSceneBuilder.AddContactShadow(go, assets.Shared, 2.4f);
        var boss = go.AddComponent<FrostGuardian>();
        var box = go.GetComponent<BoxCollider>();
        box.size = new Vector3(1.75f, 2.35f, 1.52f);
        box.center = Vector3.up * 1.175f;
        go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        DioramaSceneBuilder.SetRef(go.AddComponent<SpriteFlash>(), "body", renderer);
        DioramaSceneBuilder.SetRef(boss, "body", renderer);
        DioramaSceneBuilder.SetRef(boss, "hero", hero);
        DioramaSceneBuilder.SetRef(boss, "clips", assets.Crown);
        DioramaSceneBuilder.SetRef(boss, "fx", assets.Shared.Fx);
        DioramaSceneBuilder.SetRef(boss, "fallingShard", assets.Shard);
        var data = new SerializedObject(boss);
        data.FindProperty("arenaSide").floatValue = 11.5f;
        data.FindProperty("arenaSouth").floatValue = 12f;
        data.FindProperty("arenaNorth").floatValue = 9f;
        data.ApplyModifiedPropertiesWithoutUndo();
        return boss;
    }

    static void BuildLighting(Assets assets)
    {
        DioramaSceneBuilder.BuildLighting(assets.Shared);
        RenderSettings.sun.transform.rotation = Quaternion.Euler(38f, -122f, 0f);
        RenderSettings.sun.color = new Color(.83f, .93f, 1f);
        RenderSettings.sun.intensity = 1.2f;
        RenderSettings.ambientSkyColor = new Color(.66f, .81f, .98f);
        RenderSettings.ambientEquatorColor = new Color(.39f, .55f, .73f);
        RenderSettings.ambientGroundColor = new Color(.22f, .33f, .53f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(.58f, .71f, .87f);
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 21f;
        RenderSettings.fogEndDistance = 45f;
    }

    static void BuildTerrain(Assets assets, string[] rows)
    {
        var ground = new Kat1SceneBuilder.MeshBuilder(4);
        var rocks = new Kat1SceneBuilder.MeshBuilder(2);
        float radius = Layout.CellSize * .5f;
        bool Open(int row, int col) => row >= 0 && row < rows.Length && col >= 0 && col < rows[0].Length &&
            rows[row][col] != '#';

        for (int row = -Rim; row < rows.Length + Rim; row++)
        for (int col = -Rim; col < rows[0].Length + Rim; col++)
        {
            var at = Center(row, col);
            var sw = at + new Vector3(-radius, 0f, -radius);
            var nw = at + new Vector3(-radius, 0f, radius);
            var ne = at + new Vector3(radius, 0f, radius);
            var se = at + new Vector3(radius, 0f, -radius);
            if (Open(row, col))
            {
                char cell = rows[row][col];
                int surface = cell == '=' ? 1 : row < CavernMouthRow || cell == ':' ? 3 :
                    row < CampShoreRow && cell != '.' ? 2 : 0;
                ground.Quad(surface, sw, nw, ne, se, Vector3.right, Vector3.forward);
                continue;
            }

            var top = Vector3.up * LedgeHeight;
            rocks.Quad(1, sw + top, nw + top, ne + top, se + top, Vector3.right, Vector3.forward);
            if (Open(row + 1, col)) Side(sw, se, Vector3.right);
            if (Open(row - 1, col)) Side(ne, nw, Vector3.left);
            if (Open(row, col - 1)) Side(nw, sw, Vector3.back);
            if (Open(row, col + 1)) Side(se, ne, Vector3.forward);
            void Side(Vector3 left, Vector3 right, Vector3 across) =>
                rocks.Quad(0, left, left + top, right + top, right, across, Vector3.up);
        }

        ground.Build("Kar ve Buz Zeminleri", new[] { assets.Snow, assets.Trail, assets.Lake, assets.Cavern });
        var walls = rocks.Build("Ayaz Yarığı Buz Duvarları", new[] { assets.Cliff, assets.RimSnow });
        var modifier = walls.AddComponent<NavMeshModifier>();
        modifier.overrideArea = true;
        modifier.area = 1;
    }
}
