using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum RoomKind { Start, Fight, Boss, Stash, Lift }

public class Link
{
    public Vector2Int cell;
    public int side;
    public MapNode to;
}

public class MapNode
{
    public Vector2Int pos;
    public List<Vector2Int> cells = new List<Vector2Int>();
    public RoomKind kind = RoomKind.Fight;
    public int depth;
    public List<Link> links = new List<Link>();
    public Room room;
    public bool Seen;

    public Vector2Int Span => new Vector2Int(cells.Max(c => c.x) - pos.x + 1, cells.Max(c => c.y) - pos.y + 1);
    public int Doors => links.Count;
    public IEnumerable<MapNode> Neighbours => links.Select(l => l.to).Distinct();
}

public static class Layout
{
    public static readonly Vector2Int[] Dirs = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

    static Vector2Int V(int x, int y) => new Vector2Int(x, y);

    static readonly Vector2Int[][] Shapes =
    {
        new[] { V(0, 0) },
        new[] { V(0, 0), V(1, 0) },
        new[] { V(0, 0), V(0, 1) },
        new[] { V(0, 0), V(1, 0), V(0, 1), V(1, 1) },
        new[] { V(0, 0), V(1, 0), V(0, 1) },
        new[] { V(0, 0), V(1, 0), V(1, 1) },
        new[] { V(0, 0), V(0, 1), V(1, 1) },
        new[] { V(1, 0), V(0, 1), V(1, 1) },
    };

    public static List<MapNode> Make(int count, System.Random rng, float bigChance = 0.25f, int span = 11)
    {
        count = Mathf.Max(count, 3);
        for (int i = 0; i < 300; i++)
        {
            var res = Try(count, rng, bigChance, span);
            if (res != null) return res;
        }
        Debug.LogWarning("layout couldnt hit " + count + " rooms, going smaller");
        return Make(count - 1, rng, bigChance, span);
    }

    static List<MapNode> Try(int count, System.Random rng, float bigChance, int span)
    {
        var grid = new Dictionary<Vector2Int, MapNode>();
        var rooms = new List<MapNode>();
        var start = new MapNode { kind = RoomKind.Start };
        start.cells.Add(Vector2Int.zero);
        grid[Vector2Int.zero] = start;
        rooms.Add(start);
        var todo = new Queue<MapNode>();
        todo.Enqueue(start);

        while (todo.Count > 0 && rooms.Count < count)
        {
            var cur = todo.Dequeue();
            foreach (var c in cur.cells.ToList())
                foreach (var d in Dirs)
                {
                    var p = c + d;
                    if (rooms.Count >= count) break;
                    if (grid.ContainsKey(p) || Mathf.Abs(p.x) > span / 2 || Mathf.Abs(p.y) > span / 2) continue;
                    if (rng.NextDouble() < 0.5) continue;

                    var shape = rng.NextDouble() < bigChance ? Shapes[1 + rng.Next(Shapes.Length - 1)] : Shapes[0];
                    var cells = Fit(shape, p, cur, grid, rng, span) ?? Fit(Shapes[0], p, cur, grid, rng, span);
                    if (cells == null) continue;

                    var n = new MapNode { cells = cells, pos = new Vector2Int(cells.Min(x => x.x), cells.Min(x => x.y)), depth = cur.depth + 1 };
                    foreach (var cc in cells) grid[cc] = n;
                    rooms.Add(n);
                    todo.Enqueue(n);
                }
            if (todo.Count == 0 && rooms.Count < 3) todo.Enqueue(start);
        }
        if (rooms.Count < count) return null;

        foreach (var n in rooms)
            foreach (var c in n.cells)
                for (int s = 0; s < 4; s++)
                    if (grid.TryGetValue(c + Dirs[s], out var o) && o != n)
                        n.links.Add(new Link { cell = c, side = s, to = o });

        var boss = rooms.Where(n => n.kind == RoomKind.Fight && n.cells.Count == 1 && n.Doors == 1 && n.depth >= 2)
            .OrderByDescending(n => n.depth).FirstOrDefault(n => LiftSpot(n, grid, span) != null);
        if (boss == null) return null;
        boss.kind = RoomKind.Boss;

        var spot = LiftSpot(boss, grid, span).Value;
        var lift = new MapNode { kind = RoomKind.Lift, pos = boss.pos + Dirs[spot], depth = boss.depth + 1 };
        lift.cells.Add(lift.pos);
        grid[lift.pos] = lift;
        rooms.Add(lift);
        boss.links.Add(new Link { cell = boss.pos, side = spot, to = lift });
        lift.links.Add(new Link { cell = lift.pos, side = (spot + 2) % 4, to = boss });

        var stash = rooms.Where(n => n.kind == RoomKind.Fight && n.cells.Count == 1 && n.Doors == 1).OrderBy(_ => rng.Next()).FirstOrDefault();
        if (stash == null) return null;
        stash.kind = RoomKind.Stash;
        return rooms;
    }

    static int? LiftSpot(MapNode boss, Dictionary<Vector2Int, MapNode> grid, int span)
    {
        for (int s = 0; s < 4; s++)
        {
            var p = boss.pos + Dirs[s];
            if (grid.ContainsKey(p) || Mathf.Abs(p.x) > span / 2 + 1 || Mathf.Abs(p.y) > span / 2 + 1) continue;
            if (Dirs.All(d => p + d == boss.pos || !grid.ContainsKey(p + d))) return s;
        }
        return null;
    }

    static List<Vector2Int> Fit(Vector2Int[] shape, Vector2Int p, MapNode parent, Dictionary<Vector2Int, MapNode> grid, System.Random rng, int span)
    {
        foreach (var anchor in shape.OrderBy(_ => rng.Next()))
        {
            var cells = shape.Select(s => s - anchor + p).ToList();
            bool ok = cells.All(c => !grid.ContainsKey(c) && Mathf.Abs(c.x) <= span / 2 && Mathf.Abs(c.y) <= span / 2);
            if (ok)
                foreach (var c in cells)
                    foreach (var d in Dirs)
                        if (!cells.Contains(c + d) && grid.TryGetValue(c + d, out var o) && o != parent) ok = false;
            if (ok) return cells;
        }
        return null;
    }
}
