using System;
using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;

public class Kat3MapTests
{
    [Test]
    public void RouteConnectsCampDungeonAndArena()
    {
        var map = MapLayout.ForScene(Session.Kat3);
        var rows = map.CopyRows();
        Assert.That(map.Width, Is.EqualTo(59));
        Assert.That(map.Height, Is.EqualTo(55));
        Assert.That(rows.Sum(row => row.Count(c => c != '#')), Is.EqualTo(1731));
        Assert.That(Reachable(map).Count, Is.EqualTo(1731));
        Assert.That(rows.Sum(row => row.Count(c => "FWABC".Contains(c))), Is.EqualTo(18));
        Assert.That(rows.Sum(row => row.Count(c => c == 'K')), Is.EqualTo(1));
        CollectionAssert.AreEquivalent(new[] { MapMarkerKind.Crystal, MapMarkerKind.Exit, MapMarkerKind.BossGate },
            map.Markers.Select(marker => marker.Kind));
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(Kat3SceneBuilder.ScenePath));
    }

    [TestCase(0, 16)]
    [TestCase(19, 30)]
    [TestCase(39, 58)]
    public void EitherShoreAndCentralLakeCrossingReachTheArena(int first, int last)
    {
        var map = MapLayout.ForScene(Session.Kat3);
        var gate = map.Markers.Single(marker => marker.Kind == MapMarkerKind.BossGate);
        const int crossing = 34;
        var visited = Reachable(map, (row, col) => row != crossing || (col >= first && col <= last));
        Assert.That(visited, Does.Contain((gate.Row, gate.Column)));
    }

    static HashSet<(int row, int col)> Reachable(MapLayout map, Func<int, int, bool> allow = null)
    {
        var start = ((int)map.Row(0f), (int)map.Column(0f));
        var open = new Queue<(int row, int col)>();
        var visited = new HashSet<(int, int)> { start };
        open.Enqueue(start);
        while (open.Count > 0)
        {
            var (r, c) = open.Dequeue();
            Try(r + 1, c);
            Try(r - 1, c);
            Try(r, c + 1);
            Try(r, c - 1);
        }
        return visited;

        void Try(int row, int col)
        {
            if (map.Tile(row, col) is MapTile.Outside or MapTile.Wall || (allow != null && !allow(row, col)) ||
                !visited.Add((row, col))) return;
            open.Enqueue((row, col));
        }
    }
}
