using DeepCore.Geometry;
using DeepCore.Geometry.Terrain;
using DeepCore.Space;
using DeepMetaGame.Data.Misc;
using DeepMetaGame.Data.Template;
using DeepMetaGame.Data.ZoneEditor;
using DeepMetaGame.Data.ZoneGeometry.Terrain;

// Exercise the same ITerrainWorld.PathFinder used by InstanceZone. No MCP,
// editor checks or production game files are involved.
internal static class TerrainPaths
{
    private const int Walk = unchecked((int)0xffc08040);
    private const int Safe = unchecked((int)0xff4090e0);
    private const int Wall = unchecked((int)0xff303030);

    private static SceneTerrainWorld Create(Func<int, int, int> brush)
    {
        var data = new SceneData { OverrideTerrainDefinition = new TerrainDefinitionMap() };
        var colors = data.OverrideTerrainDefinition.Brushes;
        colors.Clear();
        colors.Add(new(Walk, MapBlockBrushFlag.Walkable, "Walk"));
        colors.Add(new(Safe, MapBlockBrushFlag.Safe, "Safe"));
        colors.Add(new(Wall, MapBlockBrushFlag.Block, "Wall"));
        var zone = new ZoneInfo(16, 14, 1, 1);
        for (int x = 0; x < zone.XCount; x++)
            for (int y = 0; y < zone.YCount; y++)
                zone[x, y] = brush(x, y);
        data.SetTerrain(zone, true);
        return new SceneTerrainWorld(data, null!);
    }

    private static Vector3 At(int x, int y) => new(x + .5f, y + .5f, 0);

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException("Runtime terrain path failed: " + name);
    }

    // Every step must follow an actual edge and the path must reach the requested
    // destination. A nonempty prefix is insufficient.
    private static List<SceneTerrainMapNode> Route(SceneTerrainWorld world, Vector3 a, Vector3 b)
    {
        var points = new List<SceneTerrainMapNode>();
        for (var p = world.PathFinder.FindPathByPos(a, b); p != null; p = p.Next)
        {
            var current = ((SceneTerrainWayPoint)p).Node;
            Check(!points.Contains(current), "route has a cycle");
            Check(!world.PathFinder.IsMapNodeBlock(current), "crossed a dynamic obstacle");
            if (points.Count != 0)
                Check(points[^1].ForEachNext(current, static (next, expected) => next == expected),
                    $"jumped from {points[^1].Position} to {p.Position}");
            points.Add(current);
        }
        Check(points.Count != 0 && points[0].Position == a && points[^1].Position == b,
            $"expected route from {a} to {b}");
        return points;
    }

    public static void Run()
    {
        var start = At(4, 5);
        var end = At(7, 5);
        // (4,5) + (7,5) is a walkable cell. Treating the goal as an offset
        // used to bypass the wall and return just the two endpoints.
        using var wall = Create((x, _) => x == 6 ? Wall : Walk);
        Check(wall.PathFinder.FindPathByPos(start, end) == null, "solid column");
        Check(wall.PathFinder.FindPathByPos(end, start) == null, "reverse solid column");
        var a = wall.Terrain.GetVoxelLayerByPos(start);
        var b = wall.Terrain.GetVoxelLayerByPos(end);
        Check(wall.PathFinder.FindPathByLayer(a, b) == null, "layer API");
        Check(wall.PathFinder.FindPathByLayerPos(a, start, end) == null, "start layer API");
        Check(wall.PathFinder.FindPathByLayerPos(a, start, b, end) == null, "both layers API");
        Check(wall.PathFinder.FindPathByPos(At(6, 5), end) == null, "blocked start");
        Check(wall.PathFinder.FindPathByPos(start, At(6, 5)) == null, "blocked end");
        Check(wall.PathFinder.FindPathByPos(At(-1, 5), start) == null, "negative start");
        Check(wall.PathFinder.FindPathByPos(end, At(16, 5)) == null, "out of bounds end");

        using var island = Create((x, y) => Math.Max(Math.Abs(x - 4), Math.Abs(y - 5)) == 1 ? Wall : Walk);
        Check(island.PathFinder.FindPathByPos(start, end) == null, "isolated start");
        Check(island.PathFinder.FindPathByPos(end, start) == null, "isolated destination");
        Check(Route(island, start, start).Count == 1, "same cell on isolated island");

        using var gap = Create((x, y) => x != 6 ? Walk : y == 2 ? Safe : Wall);
        var detour = Route(gap, start, end);
        Check(detour.Any(n => n.Position == At(6, 2)), "route through the only safe opening");
        Route(gap, end, start);

        using var open = Create((x, _) => x % 2 == 0 ? Walk : Safe);
        var finder = open.PathFinder;
        var adjacent = At(5, 5);
        Check(Route(open, start, adjacent).Count == 2, "adjacent walk and safe cells");
        Check(Route(open, start, At(3, 4)).Count == 2, "adjacent diagonal");
        Route(open, start, end);
        var block = new ShapeRect { x = 5, y = 5, w = 1, h = 1 };
        finder.FillMapBlockByShape(block, true);
        Check(finder.FindPathByPos(start, adjacent) == null, "temporarily blocked adjacent goal");
        Check(finder.FindPathByPos(adjacent, start) == null, "temporarily blocked adjacent start");
        Route(open, start, end);
        finder.FillMapBlockByShape(block, false);
        Check(Route(open, start, adjacent).Count == 2, "path restored after removing blocker");
        var dynamicWall = new ShapeRect { x = 6, y = 0, w = 1, h = 14 };
        finder.FillMapBlockByShape(dynamicWall, true);
        Check(finder.FindPathByPos(start, end) == null, "temporarily blocked column");
        finder.FillMapBlockByShape(dynamicWall, false);
        Route(open, start, end);

        var weighted = open.astar.graph.GetMapNode(5, 5);
        weighted.Weight = .01f;
        Check(!Route(open, start, end).Contains(weighted), "avoids high cost cell");
        weighted.Weight = 100;
        Check(Route(open, start, end).Contains(weighted), "uses low cost cell");
        Console.WriteLine("PASS runtime terrain paths (walls, islands, endpoints, detours, brush types, blockers, weights)");
    }
}
