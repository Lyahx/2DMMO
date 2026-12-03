using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Renders HD2D/Sprite through every quality level's pipeline and checks real pixels: cutout, sun, shadows
// both ways, point light, that the sun lights the sprite equally at all four camera yaws, and the hit flash.
// Everything lives in a throw-away preview scene, so the open scene is neither changed nor dirtied.
// Menu: Tools/HD2D/Debug/Shader Render Check.
// CLI:  unity command ... script eval -- --code 'return HD2DShaderRenderCheck.Execute();'
public static class HD2DShaderRenderCheck
{
    const string MaterialPath = "Assets/Game/Materials/HD2DSprite.mat";
    const int Size = 64;
    const float ViewHalfHeight = 2.5f;
    const float Tolerance = 0.02f;                           // about 5/255 on an 8 bit target
    static readonly Color FlashColor = new Color(1f, 0.3f, 0.1f, 1f);
    static readonly Quaternion SunRotation = Quaternion.Euler(50f, -30f, 0f); // the diorama sun (Task 9)

    [MenuItem("Tools/HD2D/Debug/Shader Render Check")]
    static void Menu()
    {
        var report = Execute();
        if (report.Contains("RESULT: FAIL")) Debug.LogError(report);
        else Debug.Log(report);
    }

    public static string Execute()
    {
        var report = new StringBuilder();
        int failures = 0;
        void Check(string name, bool ok, string detail)
        {
            if (!ok) failures++;
            report.AppendLine($"  {(ok ? "ok  " : "FAIL")} {name}: {detail}");
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        var litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (material == null || litShader == null)
            return $"material {MaterialPath} or URP Lit not found\nRESULT: FAIL (setup)";

        var owned = new List<Object>();
        T Own<T>(T o) where T : Object { owned.Add(o); return o; }
        int previousQuality = QualitySettings.GetQualityLevel();
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject Make(string name)
            {
                var go = Own(new GameObject(name));
                SceneManager.MoveGameObjectToScene(go, scene);
                return go;
            }

            // 8x8 px, 1 unit sprite: left half opaque mid grey, right half fully transparent.
            var texture = Own(new Texture2D(8, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point });
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    texture.SetPixel(x, y, x < 4 ? new Color(0.5f, 0.5f, 0.5f, 1f) : new Color(0f, 0f, 0f, 0f));
            texture.Apply();

            var sprite = Make("Sprite");
            var spriteRenderer = sprite.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = Own(Sprite.Create(texture, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 8));
            spriteRenderer.sharedMaterial = material;
            spriteRenderer.shadowCastingMode = ShadowCastingMode.On;
            spriteRenderer.receiveShadows = true;

            var litMaterial = Own(new Material(litShader));
            var ground = Make("Ground");                      // behind the sprite, receives the sprite's shadow
            ground.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            ground.AddComponent<MeshRenderer>().sharedMaterial = litMaterial;
            ground.transform.position = new Vector3(0f, 0f, 1f);
            ground.transform.localScale = new Vector3(12f, 12f, 1f);

            var blocker = Make("Blocker");                    // between the sun and the sprite, out of view
            blocker.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            blocker.AddComponent<MeshRenderer>().sharedMaterial = litMaterial;
            var toSun = -(SunRotation * Vector3.forward);
            blocker.transform.position = toSun * 2f;

            var sunGO = Make("Sun");
            sunGO.transform.rotation = SunRotation;
            var sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;

            var pointGO = Make("Point");
            pointGO.transform.position = new Vector3(0f, 2f, -0.3f);
            var point = pointGO.AddComponent<Light>();
            point.type = LightType.Point;
            point.range = 10f;
            point.intensity = 5f;
            point.shadows = LightShadows.None;

            var cameraGO = Make("Camera");
            var camera = cameraGO.AddComponent<Camera>();
            camera.cameraType = CameraType.Preview;           // with camera.scene: draws only this scene
            camera.scene = scene;
            camera.orthographic = true;
            camera.orthographicSize = ViewHalfHeight;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 20f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.blue;
            var target = Own(new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32));
            camera.targetTexture = target;
            var pixels = Own(new Texture2D(Size, Size, TextureFormat.RGBA32, false));

            // Camera on a ring of radius 3 around the sprite; the billboard follows the camera yaw.
            void Frame(float yaw)
            {
                var rotation = Quaternion.Euler(0f, yaw, 0f);
                cameraGO.transform.SetPositionAndRotation(rotation * Vector3.back * 3f, rotation);
                sprite.transform.rotation = Billboard.BillboardRotation(cameraGO.transform.eulerAngles.y);
            }

            void Shot()
            {
                var request = new RenderPipeline.StandardRequest { destination = target };
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                pixels.Apply();
                RenderTexture.active = null;
            }

            Color At(Vector3 world)
            {
                var p = camera.WorldToScreenPoint(world);
                return pixels.GetPixel(Mathf.Clamp((int)p.x, 0, Size - 1), Mathf.Clamp((int)p.y, 0, Size - 1));
            }

            float Grey(Color c) => (c.r + c.g + c.b) / 3f;
            Vector3 LeftHalf() => sprite.transform.TransformPoint(-0.25f, 0f, 0f);   // opaque
            Vector3 RightHalf() => sprite.transform.TransformPoint(0.25f, 0f, 0f);   // cut out

            // The flash rides in a MaterialPropertyBlock, like SpriteFlash sends it.
            void Flash(float amount)
            {
                var block = new MaterialPropertyBlock();
                spriteRenderer.GetPropertyBlock(block);
                block.SetColor("_FlashColor", FlashColor);
                block.SetFloat("_FlashAmount", amount);
                spriteRenderer.SetPropertyBlock(block);
            }

            void Set(bool sunOn, bool pointOn, bool blockerOn, bool groundOn)
            {
                sun.enabled = sunOn;
                point.enabled = pointOn;
                blocker.SetActive(blockerOn);
                ground.SetActive(groundOn);
            }

            // Where the shadow of a sprite point lands on the ground plane (z = 1), seen from yaw 0.
            Vector3 OnGround(Vector3 p)
            {
                var f = SunRotation * Vector3.forward;
                return p + f * ((ground.transform.position.z - p.z) / f.z);
            }

            var yaws = new[] { 0f, 90f, 180f, 270f };
            for (int level = 0; level < QualitySettings.names.Length; level++)
            {
                QualitySettings.SetQualityLevel(level, false);
                report.AppendLine($"quality {level} {QualitySettings.names[level]}, pipeline {QualitySettings.renderPipeline?.name}");

                Frame(0f); Set(false, false, false, false); Shot();
                float ambient = Grey(At(LeftHalf()));
                Check("cutout shows the background", Vector4.Distance(At(RightHalf()), Color.blue) < Tolerance, $"{At(RightHalf())}");

                var sunByYaw = new float[yaws.Length];
                float min = float.MaxValue, max = float.MinValue;
                for (int i = 0; i < yaws.Length; i++)
                {
                    Frame(yaws[i]); Set(true, false, false, false); Shot();
                    sunByYaw[i] = Grey(At(LeftHalf()));
                    min = Mathf.Min(min, sunByYaw[i]);
                    max = Mathf.Max(max, sunByYaw[i]);
                }
                Check("sun lights the sprite", min > ambient + 0.05f, $"ambient {ambient:0.000}, sun at yaw 0/90/180/270 = {sunByYaw[0]:0.000} / {sunByYaw[1]:0.000} / {sunByYaw[2]:0.000} / {sunByYaw[3]:0.000}");
                Check("sun brightness is the same at all four yaws", max - min <= Tolerance, $"spread {max - min:0.000}");

                Frame(0f); Set(true, false, true, false); Shot();
                Check("sprite receives shadow", Mathf.Abs(Grey(At(LeftHalf())) - ambient) <= Tolerance, $"{Grey(At(LeftHalf())):0.000} vs ambient {ambient:0.000}");

                Frame(0f); Set(true, false, false, true); Shot();
                float shadowed = Grey(At(OnGround(LeftHalf())));
                float unshadowed = Grey(At(OnGround(RightHalf())));
                Check("sprite casts a cutout shadow", unshadowed - shadowed > 0.1f, $"ground under opaque half {shadowed:0.000}, under cut-out half {unshadowed:0.000}");

                Frame(0f); Set(false, true, false, false); Shot();
                Check("point light adds light", Grey(At(LeftHalf())) > ambient + 0.05f, $"{Grey(At(LeftHalf())):0.000} vs ambient {ambient:0.000}");

                // The flash is mixed in after the light, so it shows in the dark and under the sun alike, and the cutout stays.
                Frame(0f); Set(false, false, false, false); Flash(1f); Shot();
                Check("flash replaces the lit colour in the dark", Vector4.Distance(At(LeftHalf()), FlashColor) < Tolerance, $"{At(LeftHalf())} vs {FlashColor}");
                Check("flash keeps the cutout", Vector4.Distance(At(RightHalf()), Color.blue) < Tolerance, $"{At(RightHalf())}");
                Frame(0f); Set(true, true, false, false); Flash(1f); Shot();
                Check("flash replaces the lit colour under sun and point light", Vector4.Distance(At(LeftHalf()), FlashColor) < Tolerance, $"{At(LeftHalf())} vs {FlashColor}");
                Frame(0f); Set(false, false, false, false); Flash(0f); Shot();
                Check("flash amount 0 leaves the light alone", Mathf.Abs(Grey(At(LeftHalf())) - ambient) <= Tolerance, $"{Grey(At(LeftHalf())):0.000} vs ambient {ambient:0.000}");
                spriteRenderer.SetPropertyBlock(null);
            }
        }
        finally
        {
            QualitySettings.SetQualityLevel(previousQuality, false);
            foreach (var o in owned) if (o != null) Object.DestroyImmediate(o);
            EditorSceneManager.ClosePreviewScene(scene);
        }

        report.AppendLine(failures == 0 ? "RESULT: PASS" : $"RESULT: FAIL ({failures})");
        return report.ToString();
    }
}
