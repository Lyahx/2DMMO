using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

// Both views read the same exploration. This HUD layer never takes focus or the gameplay lock.
internal sealed class HudMap
{
    const int RevealRadius = 4;
    readonly string scene;
    readonly MapLayout layout;
    readonly MapGraphic mini, large;
    readonly VisualElement overlay;
    bool opened, inWorld;
    MapExploration exploration;
    int previousRow = int.MinValue, previousColumn = int.MinValue;
    float miniTop = 8f;

    public HudMap(VisualElement layer, MapLayout layout, string scene)
    {
        this.layout = layout;
        this.scene = scene;
        layer.style.display = DisplayStyle.None;
        mini = new MapGraphic(scene, layout, false) { name = "minimap" };
        mini.AddToClassList("hud-minimap");
        layer.Add(mini);

        overlay = new VisualElement { name = "mapOverlay", pickingMode = PickingMode.Ignore };
        overlay.AddToClassList("hud-map-overlay");
        overlay.style.display = DisplayStyle.None;
        large = new MapGraphic(scene, layout, true);
        large.AddToClassList("hud-map-graphic");
        overlay.Add(large);
        var legend = new VisualElement { pickingMode = PickingMode.Ignore };
        legend.AddToClassList("hud-map-legend");
        LegendItem(legend, "Sen", "hero");
        LegendItem(legend, "Kristal", "crystal");
        LegendItem(legend, "Çıkış", "exit");
        if (scene != Session.Kasaba) LegendItem(legend, "Boss kapısı", "gate");
        overlay.Add(legend);
        layer.Add(overlay);
    }

    static void LegendItem(VisualElement legend, string text, string kind)
    {
        var item = new VisualElement { pickingMode = PickingMode.Ignore };
        item.AddToClassList("hud-map-legend-item");
        var swatch = new VisualElement { pickingMode = PickingMode.Ignore };
        swatch.AddToClassList("hud-map-swatch");
        swatch.AddToClassList("hud-map-swatch--" + kind);
        item.Add(swatch);
        item.Add(new Label(text) { pickingMode = PickingMode.Ignore });
        legend.Add(item);
    }

    public void Refresh(Vector3 position, bool visible, bool toggle, float questBottom)
    {
        if (visible != inWorld)
        {
            inWorld = visible;
            mini.parent.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
        bool showOverlay = visible && (toggle ? !opened : opened);
        bool changedView = showOverlay != opened;
        if (changedView)
        {
            opened = showOverlay;
            overlay.style.display = opened ? DisplayStyle.Flex : DisplayStyle.None;
            mini.style.display = opened ? DisplayStyle.None : DisplayStyle.Flex;
        }
        if (!visible) return;

        float top = questBottom > 0f ? Mathf.Ceil(questBottom) + 5f : 8f;
        if (!Mathf.Approximately(miniTop, top))
        {
            miniTop = top;
            mini.style.top = top;
        }

        float column = layout.Column(position.x), row = layout.Row(position.z);
        int cellColumn = Mathf.FloorToInt(column + 0.5f), cellRow = Mathf.FloorToInt(row + 0.5f);
        bool newExploration = exploration != Session.Exploration;
        exploration = Session.Exploration;
        bool dirty = newExploration || changedView;
        if (newExploration || cellRow != previousRow || cellColumn != previousColumn)
        {
            previousRow = cellRow;
            previousColumn = cellColumn;
            for (int r = cellRow - RevealRadius; r <= cellRow + RevealRadius; r++)
            for (int c = cellColumn - RevealRadius; c <= cellColumn + RevealRadius; c++)
            {
                int dx = c - cellColumn, dy = r - cellRow;
                if (dx * dx + dy * dy <= RevealRadius * RevealRadius && layout.Tile(r, c) != MapTile.Outside)
                    dirty |= exploration.Reveal(scene, r * layout.Width + c);
            }
        }

        var viewport = opened ? large : mini;
        viewport.SetHero(new Vector2(column, row), dirty, exploration);
    }

    sealed class MapGraphic : VisualElement
    {
        static readonly Color Floor = new Color32(114, 153, 172, 104);
        static readonly Color Path = new Color32(180, 168, 128, 139);
        static readonly Color Edge = new Color32(181, 213, 221, 192);
        static readonly Color Dark = new Color32(12, 22, 32, 218);
        static readonly Color HeroColor = new Color32(255, 226, 142, 255);
        static readonly Color Crystal = new Color32(115, 225, 244, 255);
        static readonly Color Exit = new Color32(156, 228, 168, 255);
        static readonly Color Gate = new Color32(242, 165, 126, 255);
        readonly string scene;
        readonly MapLayout layout;
        readonly bool largeView;
        Vector2 hero;
        MapExploration exploration;

        public MapGraphic(string scene, MapLayout layout, bool largeView)
        {
            this.scene = scene;
            this.layout = layout;
            this.largeView = largeView;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
        }

        public void SetHero(Vector2 cell, bool changed, MapExploration state)
        {
            // Subpixel camera motion smaller than 1/64 cell never needs another mesh.
            cell = new Vector2(Mathf.Round(cell.x * 64f) / 64f, Mathf.Round(cell.y * 64f) / 64f);
            if (!changed && hero == cell && exploration == state) return;
            hero = cell;
            exploration = state;
            MarkDirtyRepaint();
        }

        MapTile VisibleTile(int row, int col)
        {
            if (row < 0 || col < 0 || row >= layout.Height || col >= layout.Width ||
                !exploration.IsRevealed(scene, row * layout.Width + col)) return MapTile.Outside;
            return layout.Tile(row, col);
        }

        void Paint(MeshGenerationContext context)
        {
            var rect = contentRect;
            if (exploration == null || rect.width < 1f || rect.height < 1f) return;
            float scale = largeView ? Mathf.Clamp(rect.height / 32f, 7f, 12f) : 7f;
            var origin = rect.center - (hero + new Vector2(0.5f, 0.5f)) * scale;
            int firstRow = Mathf.Max(0, Mathf.FloorToInt((rect.yMin - origin.y) / scale));
            int lastRow = Mathf.Min(layout.Height, Mathf.CeilToInt((rect.yMax - origin.y) / scale));
            int firstCol = Mathf.Max(0, Mathf.FloorToInt((rect.xMin - origin.x) / scale));
            int lastCol = Mathf.Min(layout.Width, Mathf.CeilToInt((rect.xMax - origin.x) / scale));
            var painter = context.painter2D;

            // One fill per continuous run. Wall lines are drawn only where a revealed floor meets a revealed wall.
            for (int row = firstRow; row < lastRow; row++)
            {
                int col = firstCol;
                while (col < lastCol)
                {
                    var tile = VisibleTile(row, col);
                    int first = col++;
                    while (col < lastCol && VisibleTile(row, col) == tile) col++;
                    if (tile == MapTile.Floor || tile == MapTile.Path)
                        FillRect(painter, origin + new Vector2(first, row) * scale,
                            new Vector2((col - first) * scale, scale), tile == MapTile.Path ? Path : Floor);
                }
            }

            painter.BeginPath();
            painter.strokeColor = Edge;
            painter.lineWidth = 1f;
            for (int row = firstRow; row < lastRow; row++)
            for (int col = firstCol; col < lastCol; col++)
            {
                var tile = VisibleTile(row, col);
                if (tile != MapTile.Floor && tile != MapTile.Path) continue;
                var a = origin + new Vector2(col, row) * scale;
                var right = a + Vector2.right * scale;
                var bottom = a + Vector2.up * scale;
                var corner = right + Vector2.up * scale;
                if (VisibleTile(row - 1, col) == MapTile.Wall) Segment(painter, a, right);
                if (VisibleTile(row + 1, col) == MapTile.Wall) Segment(painter, bottom, corner);
                if (VisibleTile(row, col - 1) == MapTile.Wall) Segment(painter, a, bottom);
                if (VisibleTile(row, col + 1) == MapTile.Wall) Segment(painter, right, corner);
            }
            painter.Stroke();

            foreach (var marker in layout.Markers)
            {
                if (VisibleTile(marker.Row, marker.Column) == MapTile.Outside) continue;
                var at = origin + new Vector2(marker.Column + 0.5f, marker.Row + 0.5f) * scale;
                if (!rect.Contains(at)) continue;
                if (marker.Kind == MapMarkerKind.Crystal)
                    Diamond(painter, at, 3.4f, 4.6f, Crystal);
                else if (marker.Kind == MapMarkerKind.Exit)
                    Diamond(painter, at, 4.1f, 3.1f, Exit);
                else
                {
                    FillRect(painter, at - new Vector2(4f, 2.8f), new Vector2(8f, 5.6f), Dark);
                    FillRect(painter, at - new Vector2(3f, 1.8f), new Vector2(6f, 3.6f), Gate);
                }
            }
            var heroAt = origin + (hero + new Vector2(0.5f, 0.5f)) * scale;
            Diamond(painter, heroAt, 4f, 4f, HeroColor);
        }

        static void Segment(Painter2D painter, Vector2 a, Vector2 b)
        {
            painter.MoveTo(a);
            painter.LineTo(b);
        }

        static void FillRect(Painter2D painter, Vector2 at, Vector2 size, Color color)
        {
            painter.BeginPath();
            painter.MoveTo(at);
            painter.LineTo(at + new Vector2(size.x, 0f));
            painter.LineTo(at + size);
            painter.LineTo(at + new Vector2(0f, size.y));
            painter.ClosePath();
            painter.fillColor = color;
            painter.Fill();
        }

        static void Diamond(Painter2D painter, Vector2 at, float w, float h, Color color)
        {
            painter.BeginPath();
            painter.MoveTo(at - Vector2.up * h);
            painter.LineTo(at + Vector2.right * w);
            painter.LineTo(at + Vector2.up * h);
            painter.LineTo(at - Vector2.right * w);
            painter.ClosePath();
            painter.fillColor = color;
            painter.Fill();
            painter.strokeColor = Dark;
            painter.lineWidth = 1.3f;
            painter.Stroke();
        }
    }
}
