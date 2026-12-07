using Game.Rules;
using NUnit.Framework;

public class MapLayoutTests
{
    [TestCase(Session.Kasaba, 22, 23, 10, 11)]
    [TestCase(Session.Kat1, 72, 58, 67, 27)]
    public void GridMatchesTheSceneBuilderAndUsesItsHeroStart(string scene, int height, int width, int startRow, int startColumn)
    {
        var map = MapLayout.ForScene(scene);
        Assert.AreEqual(height, map.Height);
        Assert.AreEqual(width, map.Width);
        Assert.AreEqual(startRow, map.Row(0f));
        Assert.AreEqual(startColumn, map.Column(0f));
        Assert.AreEqual(startRow - 0.5f, map.Row(1f), "north is up");
        Assert.AreEqual(startColumn + 0.5f, map.Column(1f), "east is right");

        for (int row = 0; row < height; row++)
            for (int column = 0; column < width; column++)
            {
                var position = scene == Session.Kasaba
                    ? KasabaSceneBuilder.CellCenter(row, column)
                    : Kat1SceneBuilder.CellCenter(row, column);
                Assert.AreEqual(row, map.Row(position.z));
                Assert.AreEqual(column, map.Column(position.x));
            }
    }

    [TestCase(Session.Kasaba, 2, 2, MapTile.Wall)]
    [TestCase(Session.Kasaba, 3, 2, MapTile.Wall)]
    [TestCase(Session.Kasaba, 4, 1, MapTile.Path)]
    [TestCase(Session.Kasaba, 18, 1, MapTile.Wall)]
    [TestCase(Session.Kasaba, 19, 1, MapTile.Outside)]
    [TestCase(Session.Kat1, 47, 10, MapTile.Path)]
    [TestCase(Session.Kat1, 44, 7, MapTile.Floor)]
    [TestCase(Session.Kat1, 43, 4, MapTile.Wall)]
    [TestCase(Session.Kat1, -1, 10, MapTile.Outside)]
    [TestCase(Session.Kat1, 39, 58, MapTile.Outside)]
    public void DecodesWalkableGroundAndBoundaries(string scene, int row, int column, MapTile expected)
    {
        Assert.AreEqual(expected, MapLayout.ForScene(scene).Tile(row, column));
    }

    [Test]
    public void EachMapShowsOnlyItsNavigationLandmarks()
    {
        var town = MapLayout.ForScene(Session.Kasaba).Markers;
        Assert.AreEqual(2, town.Count);
        AssertMarker(town[0], MapMarkerKind.Exit, 1, 11);
        AssertMarker(town[1], MapMarkerKind.Crystal, 9, 11);

        var firstFloor = MapLayout.ForScene(Session.Kat1).Markers;
        Assert.AreEqual(3, firstFloor.Count);
        AssertMarker(firstFloor[0], MapMarkerKind.Exit, 2, 28);
        AssertMarker(firstFloor[1], MapMarkerKind.BossGate, 14, 28);
        AssertMarker(firstFloor[2], MapMarkerKind.Crystal, 67, 26);
        Assert.IsNull(MapLayout.ForScene("Diorama"));
    }

    static void AssertMarker(MapMarker marker, MapMarkerKind kind, int row, int column)
    {
        Assert.AreEqual(kind, marker.Kind);
        Assert.AreEqual(row, marker.Row);
        Assert.AreEqual(column, marker.Column);
    }
}
