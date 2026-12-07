using System;
using System.Collections.Generic;

namespace Game.Rules
{
    public enum MapTile { Outside, Floor, Path, Wall }
    public enum MapMarkerKind { Crystal, Exit, BossGate }

    public readonly struct MapMarker
    {
        public int Row { get; }
        public int Column { get; }
        public MapMarkerKind Kind { get; }

        public MapMarker(int row, int column, MapMarkerKind kind)
        {
            Row = row;
            Column = column;
            Kind = kind;
        }
    }

    /// <summary>Shared ASCII plan for building a scene and displaying its map. Row zero is north.</summary>
    public sealed class MapLayout
    {
        public const float TileSize = 2f;

        // North is row zero. A–F are the south-west cells of two-by-two building footprints.
        // x is solid building ground, : is residential paving. All other markers retain their town roles.
        static readonly MapLayout Kasaba = new(true, new[]
        {
            "#######################",
            "##########TGT##########",
            "#.xx.xx.xx.w.xx.xx.xx.#",
            "#.Ax.Bx.Fx...Fx.Cx.Dx.#",
            "#:::l.b....w.....l::::#",
            "#::w:.............:w::#",
            "#:xx:..xx..f..xx..:xx:#",
            "#:Ex:..Cx..qQ.Dx..:Ex:#",
            "#:::wtc..........W::w:#",
            "#::::...Ss.X..f...::::#",
            "#::pp......H....w.pp::#",
            "#::pp.w...l..l....pp::#",
            "#::xx.b.n.....n.c.xx::#",
            "#::Ax.w.........w.Bx::#",
            "#:::l::::w::::::::l:::#",
            "#::::::>:::::::<::::::#",
            "#::::::::::w::::::::::#",
            "#:::::::::::::::::::::#",
            "#---------------------#",
            "_______________________",
            "_______________________",
            "_______________________",
        });

        static readonly MapLayout Kat1 = new(false, Kat1Map.Rows);

        readonly string[] rows;
        readonly MapTile[,] tiles;
        readonly int startRow, startColumn;

        public int Width => tiles.GetLength(1);
        public int Height => tiles.GetLength(0);
        public float CellSize => TileSize;
        public IReadOnlyList<MapMarker> Markers { get; }

        MapLayout(bool town, string[] rows)
        {
            this.rows = rows;
            startRow = Array.FindIndex(rows, row => row.Contains('H'));
            startColumn = rows[startRow].IndexOf('H');
            tiles = new MapTile[rows.Length, rows[0].Length];

            var markers = new List<MapMarker>();
            for (int row = 0; row < Height; row++)
                for (int column = 0; column < Width; column++)
                {
                    char cell = rows[row][column];
                    tiles[row, column] = town ? TownTile(cell, row, column) : FloorTile(cell);
                    MapMarkerKind? kind = cell switch
                    {
                        'X' => MapMarkerKind.Crystal,
                        'G' or 'U' => MapMarkerKind.Exit,
                        'D' when !town => MapMarkerKind.BossGate,
                        _ => null
                    };
                    if (kind.HasValue) markers.Add(new MapMarker(row, column, kind.Value));
                }
            Markers = markers.AsReadOnly();
        }

        static readonly MapLayout Kat2 = new(false, Kat2Map.Rows);
        static readonly MapLayout Kat3 = new(false, Kat3Map.Rows);

        public static MapLayout ForScene(string scene) => scene switch
        {
            Session.Kasaba => Kasaba,
            Session.Kat1 => Kat1,
            Session.Kat2 => Kat2,
            Session.Kat3 => Kat3,
            _ => null
        };

        // The scene builders keep exposing ASCII rows for their geometry diagnostics.
        public string[] CopyRows() => (string[])rows.Clone();

        public float WorldX(int column) => (column - startColumn) * CellSize;
        public float WorldZ(int row) => (startRow - row) * CellSize;
        public float Column(float worldX) => startColumn + worldX / CellSize;
        public float Row(float worldZ) => startRow - worldZ / CellSize;

        public MapTile Tile(int row, int column) => row < 0 || row >= Height || column < 0 || column >= Width
            ? MapTile.Outside
            : tiles[row, column];

        static MapTile TownTile(char cell, int row, int column) => cell switch
        {
            '_' => MapTile.Outside,
            '#' or 'x' or '-' or 'T' or >= 'A' and <= 'F' => MapTile.Wall,
            ':' => MapTile.Path,
            _ when row >= 14 || (row >= 4 && (column <= 4 || column >= 18)) => MapTile.Path,
            _ => MapTile.Floor
        };

        static MapTile FloorTile(char cell) => cell switch
        {
            '#' => MapTile.Wall,
            '=' => MapTile.Path,
            _ => MapTile.Floor
        };
    }
}
