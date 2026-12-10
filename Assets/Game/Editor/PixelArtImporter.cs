using System.IO;
using UnityEditor;
using UnityEngine;

// Forces crisp pixel import on every PNG under Assets/Art: Point filter, no mipmaps, no compression.
// "tex_" files are tiling textures; "fx_" files are sprites with their pivot in the middle (the digit strip is also
// cut into ten 7x9 cells); everything else is a sprite with its pivot at the feet.
public class PixelArtImporter : AssetPostprocessor
{
    public const float PixelsPerUnit = 24f;
    const float HdPixelsPerUnit = 48f;
    const string HeroArtPath = "Assets/Art/Hero/hero_";
    const string SlimeArtPath = "Assets/Art/Enemies/slime_";
    const string WolfArtPath = "Assets/Art/Enemies/wolf_";
    const string BoarArtPath = "Assets/Art/Enemies/boar_";
    const string ArcherArtPath = "Assets/Art/Enemies/archer_";
    const string BossArtPath = "Assets/Art/Boss/boss_";
    const string TownArtPath = "Assets/Art/Town/";
    const string EquipmentIconPath = "Assets/Game/Resources/Equipment/Icons/";
    const string DigitStrip = "fx_digits.png";
    const int DigitW = 7, DigitH = 9, DigitCount = 10;

    // Bump when the settings below change, so Unity reimports existing art.
    public override uint GetVersion() => 8;

    void OnPreprocessTexture()
    {
        bool equipmentIcon = assetPath.StartsWith(EquipmentIconPath, System.StringComparison.Ordinal);
        if ((!assetPath.StartsWith("Assets/Art/") && !equipmentIcon) || !assetPath.EndsWith(".png")) return;
        var ti = (TextureImporter)assetImporter;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;

        if (Path.GetFileName(assetPath).StartsWith("tex_"))
        {
            ti.textureType = TextureImporterType.Default;
            ti.wrapMode = TextureWrapMode.Repeat;
            return;
        }

        ti.textureType = TextureImporterType.Sprite;
        var file = Path.GetFileName(assetPath);
        bool fx = file.StartsWith("fx_");
        ti.spriteImportMode = file == DigitStrip ? SpriteImportMode.Multiple : SpriteImportMode.Single;
        ti.spritePixelsPerUnit = equipmentIcon ? 64f : assetPath.StartsWith("Assets/Art/EliteMobs/") ||
            assetPath.StartsWith("Assets/Art/MiniBosses/") ? 36f :
            IsHdSprite(assetPath) ? HdPixelsPerUnit : PixelsPerUnit;
        ti.alphaIsTransparency = true;
        ti.wrapMode = TextureWrapMode.Clamp;

        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        bool centered = fx || equipmentIcon;
        settings.spriteAlignment = centered ? (int)SpriteAlignment.Center : (int)SpriteAlignment.Custom;
        settings.spritePivot = new Vector2(0.5f, centered ? 0.5f : 0f);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        ti.SetTextureSettings(settings);

        if (file == DigitStrip)
        {
            var cells = new SpriteMetaData[DigitCount];
            for (int d = 0; d < DigitCount; d++)
                cells[d] = new SpriteMetaData
                {
                    name = $"fx_digits_{d}",
                    rect = new Rect(d * DigitW, 0, DigitW, DigitH),
                    alignment = (int)SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                };
#pragma warning disable CS0618 // spritesheet is obsolete but the shortest way to slice from a postprocessor
            ti.spritesheet = cells;
#pragma warning restore CS0618
        }
    }

    static bool IsHdSprite(string path) =>
        path.StartsWith(HeroArtPath, System.StringComparison.Ordinal) ||
        path.StartsWith(SlimeArtPath, System.StringComparison.Ordinal) ||
        path.StartsWith(WolfArtPath, System.StringComparison.Ordinal) ||
        path.StartsWith(BoarArtPath, System.StringComparison.Ordinal) ||
        path.StartsWith(ArcherArtPath, System.StringComparison.Ordinal) ||
        path.StartsWith(BossArtPath, System.StringComparison.Ordinal) ||
        path.StartsWith(TownArtPath, System.StringComparison.Ordinal);
}
