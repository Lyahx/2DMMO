using System.Linq;
using Game.Rules;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

// v1.7.1 Task 5 (v1.7.2: per floor): the floor's mini bosses in its built scene (opened additively like Kat1SceneTests) and their tag root.
// Unity's runner does not discover parameterised fixtures: one subclass per floor.
public class Kat1MiniBossSceneTests : MiniBossSceneTests { protected override string floor => Session.Kat1; }
public class Kat2MiniBossSceneTests : MiniBossSceneTests { protected override string floor => Session.Kat2; }
public class Kat3MiniBossSceneTests : MiniBossSceneTests { protected override string floor => Session.Kat3; }

public abstract class MiniBossSceneTests
{
    protected abstract string floor { get; }
    string ScenePath => $"Assets/Scenes/{floor}.unity";

    Scene scene;
    bool openedByTest;
    NavMeshSurface[] othersOff = { };

    [SetUp]
    public void OpenScene()
    {
        scene = SceneManager.GetSceneByPath(ScenePath);
        openedByTest = false;
        if (!scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            openedByTest = true;
        }
        othersOff = Object.FindObjectsByType<NavMeshSurface>().Where(s => s.enabled && s.gameObject.scene != scene).ToArray();
        foreach (var s in othersOff) s.enabled = false;
    }

    [TearDown]
    public void CloseScene()
    {
        foreach (var s in othersOff) if (s != null) s.enabled = true;
        if (openedByTest && scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
    }

    MiniBossDesign[] Designs => MiniBossRoster.All.Where(d => d.Floor == floor).ToArray();

    Transform Home(MiniBossDesign design)
    {
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Where(t => t.name == design.Name + " Yuvası").ToArray();
        Assert.AreEqual(1, all.Length, $"one '{design.Name} Yuvası'");
        return all[0];
    }

    MiniBoss Boss(MiniBossDesign design)
    {
        var bosses = Home(design).GetComponentsInChildren<MiniBoss>(true);
        Assert.AreEqual(1, bosses.Length, design.Name);
        return bosses[0];
    }

    [Test]
    public void FiveMiniBossesEachOnAManualSpawn()
    {
        Assert.AreEqual(5, Designs.Length);
        Assert.AreEqual(5, scene.GetRootGameObjects().Sum(r => r.GetComponentsInChildren<MiniBoss>(true).Length));
        var hero = scene.GetRootGameObjects().First(r => r.name == "Hero").GetComponent<HeroCombat>();
        foreach (var design in Designs)
        {
            var boss = Boss(design);
            var enemy = boss.GetComponent<Enemy>();
            Assert.AreEqual(design.Id, boss.id, design.Name);
            Assert.AreSame(design.Moves[0].Profile, enemy.Profile, design.Name);
            Assert.AreSame(hero, enemy.hero, design.Name);
            var spawn = boss.transform.parent.GetComponent<EnemySpawn>();
            Assert.IsNotNull(spawn, design.Name + ": on a spawn");
            Assert.IsTrue(spawn.manual, design.Name + ": manual");
            Assert.AreSame(enemy, spawn.enemy, design.Name);
            Assert.IsNotNull(boss.GetComponent<EliteAttack>(), design.Name + ": a Summon or a pattern needs EliteAttack");
            Assert.IsNotNull(new SerializedObject(enemy).FindProperty("eliteAttack").objectReferenceValue, design.Name);
            Assert.IsNotNull(new SerializedObject(boss).FindProperty("fx").objectReferenceValue, design.Name + ": fx");
            Assert.AreEqual(.6f, boss.GetComponent<CharacterController>().radius, 1e-4f, design.Name);
            Assert.AreEqual(1, boss.GetComponentsInChildren<Collider>(true).Length, design.Name + ": one collider");
            Assert.IsNotNull(boss.GetComponent<MiniBossTag>(), design.Name + ": its tag");
        }
    }

    [Test]
    public void SummonersHaveThreeHiddenHelpers()
    {
        var summoners = Designs.Where(d => d.Summons != null).ToArray();
        CollectionAssert.AreEqual(floor == Session.Kat1 ? new[] { (Foe.GreyMane, Foe.Wolf), (Foe.BogWitch, Foe.Slime) }
            : floor == Session.Kat2 ? new[] { (Foe.ScorpionHerder, Foe.Scorpion), (Foe.SandPriestess, Foe.MirageWeaver) }
            : new[] { (Foe.FrozenKnight, Foe.Frostfang), (Foe.IceSeer, Foe.Shardkin) },
            summoners.Select(d => (d.Id, d.Summons.Value)).ToArray());
        foreach (var design in summoners) HasThreeHiddenHelpers(design, design.Summons.Value);
    }

    static Object ArrowOf(Enemy e) => new SerializedObject(e).FindProperty("arrow").objectReferenceValue;

    Enemy FloorShooter() => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Enemy>(true)).First(e => !e.summoned
        && e.Variant == EnemyVariant.Standard && e.FoeType == (floor == Session.Kat1 ? Foe.Archer : floor == Session.Kat2 ? Foe.MirageWeaver : Foe.Shardkin));

    void HasThreeHiddenHelpers(MiniBossDesign design, Foe helper)
    {
        var boss = Boss(design);
        var profile = Enemy.BaseProfile((Enemy.Species)helper);
        var pack = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Enemy>(true))
            .First(e => !e.summoned && e.FoeType == helper && e.Variant == EnemyVariant.Standard); // one of the floor's own packs
        Object ClipsOf(Enemy e) => new SerializedObject(e.GetComponent<EnemyAnimator>()).FindProperty("clips").objectReferenceValue;
        Assert.AreEqual(3, boss.minions.Length);
        Assert.AreEqual(3, boss.minions.Distinct().Count());
        foreach (var m in boss.minions)
        {
            Assert.IsNotNull(m);
            Assert.AreSame(profile, m.Profile, m.name);
            Assert.IsTrue(m.summoned, m.name);
            Assert.AreSame(ClipsOf(pack), ClipsOf(m), m.name + ": the floor's own art");
            Assert.AreSame(ArrowOf(pack), ArrowOf(m), m.name + ": the floor's own projectile");
            Assert.IsFalse(m.gameObject.activeSelf, m.name + ": hidden until called");
            var spawn = m.transform.parent.GetComponent<EnemySpawn>();
            Assert.IsNotNull(spawn, m.name);
            Assert.IsTrue(spawn.manual, m.name);
            Assert.AreSame(m, spawn.enemy, m.name);
            Assert.IsTrue(spawn.transform.IsChildOf(Home(design)), m.name + ": under the mini boss's root");
            Assert.IsFalse(boss.transform.parent.IsChildOf(spawn.transform), "the boss's spawn moves alone");
        }
    }

    [Test]
    public void OthersHaveNoHelpers()
    {
        foreach (var design in Designs.Where(d => d.Summons == null))
            Assert.AreEqual(0, Boss(design).minions.Length, design.Name);
    }

    [Test]
    public void ClipsShowTheNewArt()
    {
        foreach (var design in Designs)
        {
            var animator = Boss(design).GetComponent<EnemyAnimator>();
            var clips = new SerializedObject(animator).FindProperty("clips").objectReferenceValue as DirectionalClips;
            Assert.IsNotNull(clips, design.Name);
            Assert.AreEqual($"Assets/Game/Data/MiniBoss_{design.ArtKey}Clips.asset", AssetDatabase.GetAssetPath(clips));
            bool shoots = design.Moves.Any(m => m.Profile.Kind == EnemyKind.Ranged);
            Assert.AreEqual(shoots ? "strike" : "idle", new SerializedObject(animator).FindProperty("recover").stringValue,
                design.Name + ": a design with a ranged move (Kum Yılanı too) shows its release pose");
            if (design.Moves.Any(m => m.Profile.Pattern == ElitePattern.Fan))
                Assert.AreSame(ArrowOf(FloorShooter()), ArrowOf(Boss(design).GetComponent<Enemy>()), design.Name + ": the floor's own projectile");
            var idle = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/MiniBosses/{floor}/{design.ArtKey}_down_idle_0.png");
            Assert.IsNotNull(idle, design.ArtKey);
            Assert.AreSame(idle, clips.Find("idle").down[0], design.Name);
            Assert.AreSame(idle, Boss(design).GetComponent<Enemy>().Body.sprite, design.Name);
            foreach (EnemyState state in System.Enum.GetValues(typeof(EnemyState)))
            {
                var clip = clips.Find(animator.ClipFor(state));
                Assert.IsNotNull(clip, $"{design.Name}: no clip for {state}");
                Assert.IsTrue(clip.down.Concat(clip.side).Concat(clip.up).All(s => s != null), $"{design.Name}: a missing frame in {clip.name}");
            }
        }
    }

    [Test]
    public void HudFindsTheTagRootAndATagShowsTheName()
    {
        var hudGo = new GameObject("MiniBossSceneTestHud");
        try
        {
            var hud = hudGo.AddComponent<Hud>();
            var root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Game/UI/Hud.uxml").Instantiate();
            hud.Attach(root);
            Assert.IsNotNull(hud.MiniBossTags);
            Assert.AreSame(root.Q("miniBossTags"), hud.MiniBossTags);

            var tag = Boss(Designs[0]).GetComponent<MiniBossTag>();
            tag.Attach(hud.MiniBossTags);
            tag.Refresh(null);
            Assert.AreEqual(1, hud.MiniBossTags.childCount);
            var element = hud.MiniBossTags[0];
            Assert.AreEqual(Designs[0].Name, element.Q<Label>(className: "hud-tag-name").text);
            Assert.IsNotNull(element.Q<Label>(className: "hud-tag-affixes"));
            Assert.IsNotNull(element.Q(className: "hud-tag-fill"));
            Assert.IsFalse(element.visible, "no panel or camera (a detached tree): hidden");
            tag.Detach();
            Assert.AreEqual(0, hud.MiniBossTags.childCount);
        }
        finally
        {
            Object.DestroyImmediate(hudGo);
        }
    }
}
