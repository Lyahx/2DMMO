using Game.Rules;
using Unity.AI.Navigation;
using UnityEngine;

// The floor's twelve gather nodes (Gathering.Spots), at their map cells like the elites. Each is a billboard sprite with a
// small trigger for HeroInteract; the rare ones glow with a small point light.
internal static class GatherSceneBuilder
{
    internal const string RootName = "Toplama Noktaları";
    const float TriggerRadius = 0.4f;
    const float NodeScale = 0.75f; // the 24 px art stood chest-high beside the hero; this brings it to about the waist

    internal static void Build(string scene, DioramaSceneBuilder.Inputs inputs)
    {
        var layout = MapLayout.ForScene(scene);
        var root = new GameObject(RootName).transform;
        var spots = Gathering.Spots(scene);
        for (int i = 0; i < spots.Count; i++)
        {
            var spot = spots[i];
            var art = "Assets/Art/Gather/gather_" + Items.Get(spot.Yield).Icon.Substring("ui_item_".Length); // R2: the icon's snake case
            var go = new GameObject($"{Items.Get(spot.Yield).Name} {i}");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(layout.WorldX(spot.Column), 0f, layout.WorldZ(spot.Row));
            go.transform.localScale = Vector3.one * NodeScale;
            var full = DioramaSceneBuilder.Load<Sprite>(art + "_full.png");
            DioramaSceneBuilder.AddSprite(go, full, inputs.SpriteMaterial);
            var trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = TriggerRadius;
            trigger.center = Vector3.up * TriggerRadius;
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true; // a trigger: no hole in the NavMesh
            var node = go.AddComponent<GatherNode>();
            node.spotId = scene + ":" + i;
            node.yield = spot.Yield;
            node.full = full;
            node.empty = DioramaSceneBuilder.Load<Sprite>(art + "_empty.png");
            if (Gathering.Node(spot.Yield).Rare) Glow(go.transform, spot.Yield);
        }
    }

    static void Glow(Transform node, ItemId yield)
    {
        var light = new GameObject("Glow").AddComponent<Light>();
        light.transform.SetParent(node, false);
        light.transform.localPosition = new Vector3(0f, 0.6f, -0.4f);
        light.type = LightType.Point;
        light.color = yield == ItemId.Sunstone ? new Color(1f, .72f, .38f) : yield == ItemId.FrostCrystal ? new Color(.55f, .85f, 1f) : new Color(.85f, .9f, 1f);
        light.range = 2.5f;
        light.intensity = .8f;
        light.shadows = LightShadows.None;
    }
}
