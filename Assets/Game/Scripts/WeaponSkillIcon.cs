using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

/// <summary>Each style's three active skills get pixel silhouettes that are readable in the 16-pixel hotbar.</summary>
static class WeaponSkillIcon
{
    const int Size = 16;

    // Each row is a palette and three strokes in unlock order. Each stroke starts at the first point in its line.
    static readonly (Color32 shade, Color32 blade, Vector2Int[][][] glyphs)[] Art =
    {
        (new(54, 88, 120, 255), new(140, 211, 242, 255), new[]
        {
            Glyph(Path(3, 4, 5, 8, 7, 10, 12, 12), Path(5, 3, 9, 7, 13, 10)),
            Glyph(Path(2, 11, 5, 13, 10, 12, 13, 8, 12, 4), Path(6, 9, 7, 5, 10, 5, 10, 8, 6, 9)),
            Glyph(Path(2, 5, 10, 10, 13, 10), Path(10, 7, 13, 10, 11, 12), Path(2, 8, 7, 10))
        }),
        (new(123, 58, 41, 255), new(251, 157, 94, 255), new[]
        {
            Glyph(Path(8, 13, 8, 4), Path(4, 6, 12, 6), Path(2, 3, 6, 3, 8, 5, 10, 3, 13, 3)),
            Glyph(Path(2, 3, 5, 5, 7, 4, 9, 8, 13, 13), Path(7, 4, 11, 5, 13, 3)),
            Glyph(Path(2, 10, 5, 13, 10, 12, 13, 8, 13, 6), Path(3, 4, 7, 3, 11, 6))
        }),
        (new(38, 98, 110, 255), new(135, 249, 241, 255), new[]
        {
            Glyph(Path(2, 6, 6, 7, 10, 9, 13, 12), Path(4, 4, 7, 5)),
            Glyph(Path(3, 10, 5, 12, 9, 11, 13, 8), Path(3, 6, 6, 5, 11, 6)),
            Glyph(Path(2, 5, 8, 8, 13, 12), Path(3, 12, 7, 10, 13, 4), Path(5, 2, 11, 2))
        }),
        (new(111, 69, 120, 255), new(233, 169, 254, 255), new[]
        {
            Glyph(Path(3, 4, 12, 12), Path(3, 7, 6, 4), Path(9, 12, 12, 12, 12, 9)),
            Glyph(Path(3, 4, 12, 10), Path(10, 10, 12, 10, 11, 7), Path(3, 12, 5, 13, 7, 12)),
            Glyph(Path(2, 6, 9, 11), Path(4, 5, 11, 10), Path(6, 4, 13, 9))
        }),
        (new(59, 98, 65, 255), new(151, 237, 148, 255), new[]
        {
            Glyph(Path(2, 5, 4, 4, 7, 7, 7, 10), Path(7, 10, 9, 8), Path(10, 11, 13, 13)),
            Glyph(Path(2, 12, 9, 9, 12, 6), Path(3, 7, 7, 6, 10, 3), Path(11, 11, 13, 12)),
            Glyph(Path(4, 3, 7, 5, 11, 12), Path(3, 12, 7, 9, 12, 4), Path(11, 12, 13, 11))
        }),
        (new(46, 83, 148, 255), new(157, 196, 255, 255), new[]
        {
            Glyph(Path(3, 12, 8, 13, 12, 11, 12, 7, 8, 3, 4, 5, 3, 12), Path(8, 10, 8, 5)),
            Glyph(Path(3, 6, 7, 4, 11, 6, 12, 11, 8, 12, 4, 11, 3, 6), Path(2, 3, 13, 3)),
            Glyph(Path(5, 8, 8, 6, 11, 8, 11, 11, 8, 13, 5, 11, 5, 8), Path(2, 6, 5, 3, 11, 3, 13, 6))
        }),
        (new(118, 50, 63, 255), new(251, 147, 166, 255), new[]
        {
            Glyph(Path(3, 4, 9, 11, 12, 13), Path(3, 12, 8, 7, 11, 5)),
            Glyph(Path(2, 9, 5, 12, 10, 12, 13, 9), Path(2, 6, 5, 3, 10, 3, 13, 6)),
            Glyph(Path(2, 7, 10, 12, 13, 12), Path(2, 11, 10, 6, 13, 6), Path(4, 3, 11, 3))
        }),
    };
    static readonly Dictionary<(WeaponStyle, int), Texture2D> Icons = new();

    internal static Texture2D Get(WeaponStyle style, int rank)
    {
        if (Icons.TryGetValue((style, rank), out var icon) && icon != null) return icon;
        var (shade, blade, glyphs) = Art[(int)style];
        var picture = new Color32[Size * Size];
        for (int y = 1; y < Size - 1; y++)
            for (int x = 1; x < Size - 1; x++)
            {
                bool edge = x == 1 || x == Size - 2 || y == 1 || y == Size - 2;
                picture[y * Size + x] = edge ? shade : new Color32(24, 28, 44, 255);
            }
        foreach (var stroke in glyphs[rank - 1])
            for (int i = 1; i < stroke.Length; i++)
                Draw(stroke[i - 1], stroke[i], shade, -1);
        foreach (var stroke in glyphs[rank - 1])
            for (int i = 1; i < stroke.Length; i++)
                Draw(stroke[i - 1], stroke[i], blade, 0);
        for (int dot = 0; dot < rank; dot++) picture[2 * Size + 2 + dot] = blade;

        icon = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            name = $"{style} skill {rank}", filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
        };
        icon.SetPixels32(picture);
        icon.Apply(false, true);
        Icons[(style, rank)] = icon;
        return icon;

        void Draw(Vector2Int start, Vector2Int end, Color32 color, int yOffset)
        {
            int steps = Mathf.Max(Mathf.Abs(end.x - start.x), Mathf.Abs(end.y - start.y));
            for (int step = 0; step <= steps; step++)
            {
                float t = step / (float)steps;
                int x = Mathf.RoundToInt(Mathf.Lerp(start.x, end.x, t));
                int y = Mathf.RoundToInt(Mathf.Lerp(start.y, end.y, t)) + yOffset;
                picture[y * Size + x] = color;
            }
        }
    }

    static Vector2Int[][] Glyph(params Vector2Int[][] strokes) => strokes;

    static Vector2Int[] Path(params int[] coordinates)
    {
        var points = new Vector2Int[coordinates.Length / 2];
        for (int i = 0; i < points.Length; i++) points[i] = new Vector2Int(coordinates[2 * i], coordinates[2 * i + 1]);
        return points;
    }
}
