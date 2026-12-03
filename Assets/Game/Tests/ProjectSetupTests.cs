using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class ProjectSetupTests
{
    // Every quality level's pipeline asset, so PC and Mobile are both checked.
    static UniversalRenderPipelineAsset[] Pipelines()
    {
        var list = new UniversalRenderPipelineAsset[QualitySettings.names.Length];
        for (int i = 0; i < list.Length; i++)
        {
            list[i] = QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset;
            Assert.IsNotNull(list[i], $"quality level {i} has no URP asset");
        }
        return list;
    }

    [Test]
    public void EveryQualityLevelUsesUniversalRenderer()
    {
        foreach (var asset in Pipelines())
            Assert.IsInstanceOf<UniversalRendererData>(asset.rendererDataList[0], asset.name);
    }

    [Test]
    public void MainLightShadowsAreSoftAndClose()
    {
        foreach (var asset in Pipelines())
        {
            Assert.IsTrue(asset.supportsMainLightShadows, asset.name);
            Assert.IsTrue(asset.supportsSoftShadows, asset.name);
            Assert.AreEqual(40f, asset.shadowDistance, asset.name);
            Assert.AreEqual(2, asset.shadowCascadeCount, asset.name);
        }
    }

    [Test]
    public void VolumeHasHD2DOverrides()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(HD2DProjectSetup.VolumePath);
        Assert.IsNotNull(profile);

        Assert.IsTrue(profile.TryGet(out DepthOfField dof) && dof.active);
        Assert.AreEqual(DepthOfFieldMode.Bokeh, dof.mode.value);
        Assert.IsTrue(profile.TryGet(out Bloom bloom) && bloom.active);
        Assert.Greater(bloom.intensity.value, 0f);
        Assert.IsTrue(profile.TryGet(out Tonemapping tone) && tone.active);
        Assert.AreEqual(TonemappingMode.ACES, tone.mode.value);
        Assert.IsTrue(profile.TryGet(out Vignette vignette) && vignette.active);
        Assert.IsTrue(profile.TryGet(out ColorAdjustments color) && color.active);
    }

    [Test]
    public void ApplyIsIdempotent()
    {
        HD2DProjectSetup.Apply();
        HD2DProjectSetup.Apply();
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(HD2DProjectSetup.VolumePath);
        Assert.IsNotNull(profile);
        Assert.AreEqual(5, profile.components.Count);
    }
}
