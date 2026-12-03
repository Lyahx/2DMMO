using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class HD2DProjectSetup
{
    public const string VolumePath = "Assets/Settings/HD2D_Volume.asset";

    [MenuItem("Tools/HD2D/Apply Project Setup")]
    public static void Apply()
    {
        // Every quality level's pipeline asset (PC and Mobile are separate assets).
        for (int i = 0; i < QualitySettings.names.Length; i++)
            if (QualitySettings.GetRenderPipelineAssetAt(i) is UniversalRenderPipelineAsset urp)
                ApplyShadows(urp);

        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumePath);
        }

        // Starting values; tuned later at the checkpoint, so existing components are left alone.
        AddOnce<DepthOfField>(profile, d =>
        {
            d.mode.value = DepthOfFieldMode.Bokeh;
            d.focusDistance.value = 18f;
            d.focalLength.value = 200f; // checkpoint B: mild tilt-shift, hero sharp at the follow distance
            d.aperture.value = 2f;
        });
        AddOnce<Bloom>(profile, b =>
        {
            b.threshold.value = 0.8f; // checkpoint B: slightly stronger glow
            b.intensity.value = 1f;
        });
        AddOnce<Tonemapping>(profile, t => t.mode.value = TonemappingMode.ACES);
        AddOnce<Vignette>(profile, v => v.intensity.value = 0.25f);
        AddOnce<ColorAdjustments>(profile, c =>
        {
            c.contrast.value = 10f;
            c.saturation.value = 10f;
        });

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
    }

    static void ApplyShadows(UniversalRenderPipelineAsset urp)
    {
        urp.shadowDistance = 40f;
        urp.shadowCascadeCount = 2;

        // The main light and soft shadow setters are internal, so go through the serialized fields.
        var so = new SerializedObject(urp);
        so.FindProperty("m_MainLightShadowsSupported").boolValue = true;
        so.FindProperty("m_AnyShadowsSupported").boolValue = true;
        so.FindProperty("m_SoftShadowsSupported").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(urp);
    }

    static void AddOnce<T>(VolumeProfile profile, Action<T> setValues) where T : VolumeComponent
    {
        if (profile.Has<T>()) return;
        var component = profile.Add<T>(true);
        setValues(component);
        // Components live inside the profile asset as hidden sub-assets.
        AssetDatabase.AddObjectToAsset(component, profile);
    }
}
