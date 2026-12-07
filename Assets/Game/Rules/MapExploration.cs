using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace Game.Rules
{
    [DataContract]
    public sealed class MapExplorationData
    {
        [DataMember(IsRequired = true)] public string Scene;
        [DataMember(IsRequired = true)] public int[] Revealed;
        [DataMember(EmitDefaultValue = false)] public int LayoutRevision;
    }

    /// <summary>Discovered row-major grid cells for the current run, independently for each scene.</summary>
    public sealed class MapExploration
    {
        const int ExpandedLayout = 1;
        readonly Dictionary<string, HashSet<int>> _floors = new(StringComparer.Ordinal);

        public bool IsRevealed(string scene, int index) =>
            scene != null && _floors.TryGetValue(scene, out var cells) && cells.Contains(index);

        /// <summary>Returns true when this call discovers a valid cell for the first time.</summary>
        public bool Reveal(string scene, int index)
        {
            int count = CellCount(scene);
            if (index < 0 || index >= count) return false;
            if (!_floors.TryGetValue(scene, out var cells))
            {
                cells = new HashSet<int>();
                _floors.Add(scene, cells);
            }
            return cells.Add(index);
        }

        internal MapExplorationData[] Snapshot()
        {
            if (_floors.Count == 0) return null;
            var result = new List<MapExplorationData>(_floors.Count);
            foreach (string scene in Session.Places)
            {
                if (!_floors.TryGetValue(scene, out var cells)) continue;
                int[] revealed = cells.ToArray();
                Array.Sort(revealed);
                result.Add(new MapExplorationData
                {
                    Scene = scene, Revealed = revealed,
                    LayoutRevision = scene == Session.Kasaba ? 0 : ExpandedLayout,
                });
            }
            return result.ToArray();
        }

        internal static bool IsValid(MapExplorationData[] floors)
        {
            if (floors == null) return true; // Saves made before fog had no exploration field.
            if (floors.Length > Session.Places.Count) return false;
            var scenes = new HashSet<string>(StringComparer.Ordinal);
            foreach (var floor in floors)
            {
                if (floor?.Revealed == null) return false;
                int count = floor.LayoutRevision switch
                {
                    0 => LegacyGrid(floor.Scene).Count,
                    ExpandedLayout when floor.Scene != Session.Kasaba => CellCount(floor.Scene),
                    _ => 0,
                };
                if (count == 0 || floor.Revealed.Length > count || !scenes.Add(floor.Scene)) return false;
                int previous = -1;
                foreach (int index in floor.Revealed)
                {
                    if (index <= previous || index >= count) return false;
                    previous = index;
                }
            }
            return true;
        }

        internal static MapExploration Restore(MapExplorationData[] floors)
        {
            if (!IsValid(floors)) throw new ArgumentException("Invalid map exploration.", nameof(floors));
            var exploration = new MapExploration();
            if (floors != null)
                foreach (var floor in floors)
                    exploration._floors.Add(floor.Scene, RestoreCells(floor));
            return exploration;
        }

        static HashSet<int> RestoreCells(MapExplorationData floor)
        {
            if (floor.LayoutRevision != 0 || floor.Scene == Session.Kasaba)
                return new HashSet<int>(floor.Revealed);

            var old = LegacyGrid(floor.Scene);
            var layout = MapLayout.ForScene(floor.Scene);
            int rowOffset = (int)layout.Row(0) - old.StartRow;
            int columnOffset = (int)layout.Column(0) - old.StartColumn;
            var cells = new HashSet<int>();
            foreach (int index in floor.Revealed)
            {
                int row = index / old.Width + rowOffset;
                int column = index % old.Width + columnOffset;
                if (layout.Tile(row, column) != MapTile.Outside)
                    cells.Add(row * layout.Width + column);
            }
            return cells;
        }

        // Layouts shipped before the expansion. Origin coordinates keep discoveries at the same world position.
        static (int Width, int Count, int StartRow, int StartColumn) LegacyGrid(string scene) => scene switch
        {
            Session.Kasaba => (23, 23 * 22, 10, 11),
            Session.Kat1 => (32, 32 * 60, 55, 12),
            Session.Kat2 => (29, 29 * 43, 39, 12),
            Session.Kat3 => (35, 35 * 48, 44, 16),
            _ => default,
        };

        static int CellCount(string scene)
        {
            var layout = MapLayout.ForScene(scene);
            return layout == null ? 0 : layout.Width * layout.Height;
        }
    }
}
