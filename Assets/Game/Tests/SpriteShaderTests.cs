using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public class SpriteShaderTests
{
    const string ShaderName = "HD2D/Sprite";
    const string MaterialPath = "Assets/Game/Materials/HD2DSprite.mat";

    // URP only draws a pass whose LightMode tag it asks for, so a renamed tag silently drops the pass.
    // Unity reports the ShadowCaster tag upper-cased, hence the case-insensitive compare.
    static void AssertPassLightMode(Material material, string pass, string lightMode)
    {
        int index = material.FindPass(pass);
        Assert.GreaterOrEqual(index, 0, pass);
        StringAssert.AreEqualIgnoringCase(lightMode, material.shader.FindPassTagValue(index, new ShaderTagId("LightMode")).name, pass);
    }

    [Test]
    public void ShaderCompilesWithShadowPasses()
    {
        var shader = Shader.Find(ShaderName);
        Assert.IsNotNull(shader, ShaderName);
        Assert.IsFalse(ShaderUtil.ShaderHasError(shader));

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        Assert.IsNotNull(material, MaterialPath);
        Assert.GreaterOrEqual(material.FindPass("ShadowCaster"), 0);
        Assert.GreaterOrEqual(material.FindPass("DepthOnly"), 0);

        AssertPassLightMode(material, "ForwardLit", "UniversalForward");
        AssertPassLightMode(material, "ShadowCaster", "ShadowCaster");
        AssertPassLightMode(material, "DepthOnly", "DepthOnly");
        AssertPassLightMode(material, "DepthNormals", "DepthNormals"); // PC renderer's SSAO makes this the depth prepass
    }

    // Variants compile on demand, so the import-time message list is empty. Warm up the two light-loop
    // variants (plain per-pixel loop, Forward+ cluster loop) and the shadow pass, then read the messages.
    [Test]
    public void LightLoopVariantsCompileWithoutMessages()
    {
        var shader = Shader.Find(ShaderName);
        Assert.IsNotNull(shader, ShaderName);

        var variants = new ShaderVariantCollection();
        variants.Add(new ShaderVariantCollection.ShaderVariant(shader, PassType.ScriptableRenderPipeline,
            "_ADDITIONAL_LIGHTS", "_MAIN_LIGHT_SHADOWS_CASCADE"));
        variants.Add(new ShaderVariantCollection.ShaderVariant(shader, PassType.ScriptableRenderPipeline,
            "_CLUSTER_LIGHT_LOOP", "_ADDITIONAL_LIGHTS", "_MAIN_LIGHT_SHADOWS_CASCADE"));
        variants.Add(new ShaderVariantCollection.ShaderVariant(shader, PassType.ShadowCaster));
        variants.Add(new ShaderVariantCollection.ShaderVariant(shader, PassType.ShadowCaster, "_CASTING_PUNCTUAL_LIGHT_SHADOW"));
        variants.WarmUp();

        var messages = ShaderUtil.GetShaderMessages(shader);
        Assert.IsEmpty(messages,
            string.Join("\n", messages.Select(m => $"{m.severity} {m.platform} {Path.GetFileName(m.file)}:{m.line} {m.message}")));
    }

    [Test]
    public void MaterialCutsOutHalfAlpha()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        Assert.IsNotNull(material, MaterialPath);
        Assert.AreEqual(ShaderName, material.shader.name);
        Assert.AreEqual(0.5f, material.GetFloat("_Cutoff"));
    }

    [Test]
    public void ShaderHasFlashProperties()
    {
        var shader = Shader.Find(ShaderName);
        Assert.IsNotNull(shader, ShaderName);
        int color = shader.FindPropertyIndex("_FlashColor");
        int amount = shader.FindPropertyIndex("_FlashAmount");
        Assert.GreaterOrEqual(color, 0, "_FlashColor");
        Assert.GreaterOrEqual(amount, 0, "_FlashAmount");
        Assert.AreEqual(ShaderPropertyType.Color, shader.GetPropertyType(color));
        Assert.AreEqual(ShaderPropertyType.Range, shader.GetPropertyType(amount));
        Assert.AreEqual(new Vector2(0f, 1f), shader.GetPropertyRangeLimits(amount));
        Assert.AreEqual(0f, shader.GetPropertyDefaultFloatValue(amount)); // off unless a block turns it on
    }

    // Real pixels through every quality level: the flash is mixed in after the light, so it shows in the dark too.
    // Only the flash lines are asserted here; the other render checks are a separate (debug) tool.
    [Test]
    public void RenderCheckFlashChecksPassAtEveryQualityLevel()
    {
        var report = HD2DShaderRenderCheck.Execute();
        var flashLines = report.Split('\n').Where(l => l.Contains("flash")).ToArray();
        StringAssert.Contains("flash replaces the lit colour in the dark", report);
        Assert.AreEqual(4 * QualitySettings.names.Length, flashLines.Length, report);
        foreach (var line in flashLines) StringAssert.StartsWith("  ok", line, report);
    }
}
