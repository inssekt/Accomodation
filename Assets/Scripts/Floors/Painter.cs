using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;
using static Room;

public static class Painter
{
    static readonly Matrix4x4 I = Matrix4x4.identity;
    static readonly Matrix4x4 FlipX = Matrix4x4.Scale(new Vector3(-1, 1, 1));
    static readonly Matrix4x4 FlipY = Matrix4x4.Scale(new Vector3(1, -1, 1));
    static Matrix4x4 Rot(float deg) => Matrix4x4.Rotate(Quaternion.Euler(0, 0, deg));
    static Matrix4x4 Fix(Turn t) => Rot(t == Turn.Left ? 90 : t == Turn.Half ? 180 : t == Turn.Right ? -90 : 0);

    static readonly Matrix4x4[] EdgeM = { I, FlipX * Rot(90), FlipY, Rot(90) };
    static readonly Matrix4x4[] CornerM = { I, FlipX, FlipX * FlipY, FlipY };
    static readonly Vector2Int[] Diag = { new Vector2Int(-1, 1), new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1) };
    static readonly Matrix4x4[] FaceM = { I, Rot(-90), Rot(180), Rot(90) };
    static readonly Matrix4x4[] DoorM = { Rot(-90), FlipX, Rot(90), I };

    public static RectInt Gap(int side, int thick, Vector2Int cell = default)
    {
        int x0 = cell.x * W, y0 = cell.y * H;
        int gx = x0 + W / 2 - DoorW / 2, gy = y0 + H / 2 - DoorW / 2;
        switch (side)
        {
            case 0: return new RectInt(gx, y0 + H - thick, DoorW, thick);
            case 1: return new RectInt(x0 + W - thick, gy, thick, DoorW);
            case 2: return new RectInt(gx, y0, DoorW, thick);
            default: return new RectInt(x0, gy, thick, DoorW);
        }
    }

    public static List<Vector2Int> Paint(Room room, RoomStyle st, List<(Vector2Int cell, int side)> exits, System.Random rng, bool keepCenter = false)
    {
        room.thickness = st.Thick;
        var job = new Job(room, st, st.Thick, exits, rng);
        if (keepCenter) job.Protect(new RectInt(room.TW / 2 - 3, room.TH / 2 - 3, 7, 7));
        // most single rooms are a smaller box in the middle, the full size ones are the treat
        bool small = room.cells.Count == 1 && rng.NextDouble() < 0.75 && job.Shrink(keepCenter ? 9 : 7);
        if (!small) job.Shape();
        job.Measure();
        job.Floor();
        job.Walls();
        job.Doors();
        job.Props();
        job.Obstacles();
        job.Posters();
        job.Rugs();
        job.Junk();
        room.SetFloor(job.floor);
        return job.Spawnable();
    }

    public static List<Vector2Int> Dress(Room room, RoomStyle st, List<(Vector2Int cell, int side)> exits, System.Random rng)
    {
        room.thickness = st.Thick;
        var job = new Job(room, st, st.Thick, exits, rng);
        job.Adopt();
        job.Measure();
        job.Floor(false);
        job.Walls();
        job.Doors();
        room.SetFloor(job.floor);
        return job.Spawnable();
    }

    public static void WallUp(Room room, RoomStyle st, Vector2Int cell, int side)
    {
        var gap = Gap(side, room.thickness, cell);
        if (side % 2 == 0) { gap.xMin--; gap.xMax++; }
        else { gap.yMin--; gap.yMax++; }
        foreach (var c in gap.allPositionsWithin)
        {
            if (room.decals) room.decals.SetTile((Vector3Int)c, null);
            if (room.ceiling) room.ceiling.SetTile((Vector3Int)c, null);
        }
        var job = new Job(room, st, room.thickness, new List<(Vector2Int, int)>(), new System.Random(0));
        job.Measure();
        job.Walls(gap.Contains);
    }

    public static bool[,] ScanFloor(Room room)
    {
        var f = new bool[room.TW, room.TH];
        for (int x = room.thickness; x < room.TW - room.thickness; x++)
            for (int y = room.thickness; y < room.TH - room.thickness; y++)
            {
                var p = new Vector3Int(x, y, 0);
                f[x, y] = (!room.floor || room.floor.HasTile(p)) && (!room.walls || !room.walls.HasTile(p));
            }
        return f;
    }

    public static List<Vector2Int> FreeCells(Room room, bool[,] floor, List<RectInt> gaps)
    {
        var res = new List<Vector2Int>();
        for (int x = 0; x < room.TW; x++)
            for (int y = 0; y < room.TH; y++)
                if (floor[x, y] && GapDist(new Vector2Int(x, y), gaps) >= 4) res.Add(new Vector2Int(x, y));
        return res;
    }

    static int GapDist(Vector2Int c, List<RectInt> gaps)
    {
        int best = 999;
        foreach (var g in gaps)
        {
            int dx = Mathf.Max(g.xMin - c.x, 0, c.x - (g.xMax - 1));
            int dy = Mathf.Max(g.yMin - c.y, 0, c.y - (g.yMax - 1));
            best = Mathf.Min(best, dx + dy);
        }
        return best;
    }

    static void Put(Tilemap map, Vector2Int c, TileBase tile, Matrix4x4 m)
    {
        if (!map || !tile) return;
        map.SetTile(new TileChangeData((Vector3Int)c, tile, Color.white, m), true);
    }

    class Job
    {
        readonly Room room;
        readonly RoomStyle st;
        readonly System.Random rng;
        readonly int t, tw, th;
        readonly List<RectInt> gaps = new List<RectInt>();
        readonly List<int> gapSides = new List<int>();
        readonly bool[,] foot, keep, used, solid, wallUsed;
        public bool[,] floor;
        int[,] dist, open;
        TileBase fill;
        bool gapFloor;
        readonly int sym;

        public Job(Room room, RoomStyle st, int thick, List<(Vector2Int cell, int side)> exits, System.Random rng)
        {
            this.room = room; this.st = st; this.rng = rng;
            t = thick;
            tw = room.TW; th = room.TH;
            foot = new bool[tw, th]; keep = new bool[tw, th]; used = new bool[tw, th]; solid = new bool[tw, th]; wallUsed = new bool[tw, th];
            foreach (var c in room.cells)
                for (int x = 0; x < W; x++)
                    for (int y = 0; y < H; y++)
                        foot[c.x * W + x, c.y * H + y] = true;

            floor = new bool[tw, th];
            for (int x = 0; x < tw; x++)
                for (int y = 0; y < th; y++)
                {
                    bool ok = true;
                    for (int dx = -t; dx <= t && ok; dx++)
                        for (int dy = -t; dy <= t && ok; dy++)
                            ok = Foot(x + dx, y + dy);
                    floor[x, y] = ok;
                }

            foreach (var (cell, side) in exits)
            {
                var g = Gap(side, t, cell);
                gaps.Add(g);
                gapSides.Add(side);
                Protect(Lane(g, side));
            }
            sym = rng.NextDouble() < st.symmetry ? (rng.NextDouble() < 0.5 ? 1 : 2) : 0;
        }

        static RectInt Lane(RectInt g, int side, int depth = 4)
        {
            switch (side)
            {
                case 0: return new RectInt(g.xMin - 1, g.yMin - depth, g.width + 2, depth);
                case 2: return new RectInt(g.xMin - 1, g.yMax, g.width + 2, depth);
                case 1: return new RectInt(g.xMin - depth, g.yMin - 1, depth, g.height + 2);
                default: return new RectInt(g.xMax, g.yMin - 1, depth, g.height + 2);
            }
        }

        bool Foot(int x, int y) => x >= 0 && y >= 0 && x < tw && y < th && foot[x, y];
        bool InRoom(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < tw && c.y < th;
        bool Floor(Vector2Int c) => InRoom(c) && floor[c.x, c.y];
        int Dist(Vector2Int c) => InRoom(c) ? dist[c.x, c.y] : 999;
        bool IsGap(Vector2Int c)
        {
            foreach (var g in gaps) if (g.Contains(c)) return true;
            return false;
        }
        bool IsWall(Vector2Int c) => InRoom(c) && !floor[c.x, c.y] && !IsGap(c);
        TileBase Pick(TileBase[] arr) => arr == null || arr.Length == 0 ? null : arr[rng.Next(arr.Length)];

        public void Protect(RectInt r)
        {
            foreach (var c in r.allPositionsWithin) if (InRoom(c)) keep[c.x, c.y] = true;
        }

        public void Adopt()
        {
            var inner = floor;
            floor = new bool[tw, th];
            var counts = new Dictionary<TileBase, int>();
            for (int x = 0; x < tw; x++)
                for (int y = 0; y < th; y++)
                {
                    var p = new Vector3Int(x, y, 0);
                    var tile = room.floor ? room.floor.GetTile(p) : null;
                    if (!inner[x, y] || !tile) continue;
                    floor[x, y] = true;
                    counts[tile] = counts.TryGetValue(tile, out var k) ? k + 1 : 1;
                    if (room.walls && room.walls.HasTile(p)) used[x, y] = solid[x, y] = true;
                }
            fill = counts.Count > 0 ? counts.OrderByDescending(kv => kv.Value).First().Key : st.floor.FirstOrDefault();
            for (int x = 0; x < tw; x++)
                for (int y = 0; y < th; y++)
                    if (keep[x, y] && solid[x, y])
                    {
                        room.walls.SetTile(new Vector3Int(x, y, 0), null);
                        used[x, y] = solid[x, y] = false;
                    }
            var painted = (bool[,])floor.Clone();

            for (int i = 0; i < gaps.Count; i++)
            {
                var g = gaps[i];
                var inward = -Layout.Dirs[gapSides[i]];
                var row = Lane(g, gapSides[i], 1);
                bool hit = false;
                for (int k = 0; k < Mathf.Max(tw, th) && !hit; k++, row.position += inward)
                    foreach (var c in row.allPositionsWithin)
                    {
                        if (!InRoom(c) || !inner[c.x, c.y]) continue;
                        hit |= painted[c.x, c.y];
                        floor[c.x, c.y] = true;
                    }
                if (!hit)
                {
                    var from = Vector2Int.FloorToInt(g.center);
                    Vector2Int to = from;
                    int best = int.MaxValue;
                    for (int x = 0; x < tw; x++)
                        for (int y = 0; y < th; y++)
                            if (painted[x, y] && (new Vector2Int(x, y) - from).sqrMagnitude < best) { best = (new Vector2Int(x, y) - from).sqrMagnitude; to = new Vector2Int(x, y); }
                    Join(from, new Vector2Int(to.x, from.y), DoorW + 2);
                    Join(new Vector2Int(to.x, from.y), to, DoorW + 2);
                    for (int x = 0; x < tw; x++)
                        for (int y = 0; y < th; y++)
                            floor[x, y] &= inner[x, y] || painted[x, y];
                }
            }

            for (int x = 0; x < tw; x++)
                for (int y = 0; y < th; y++)
                {
                    var c = new Vector2Int(x, y);
                    if (!painted[x, y]) { if (room.decals) room.decals.SetTile((Vector3Int)c, null); continue; }
                    bool joins = Layout.Dirs.Any(d => Floor(c + d) && !painted[c.x + d.x, c.y + d.y]);
                    if (joins && room.floor.GetTile((Vector3Int)c) != fill) Put(room.floor, c, fill, I);
                }
        }

        public bool Shrink(int minH)
        {
            var b = Box();
            int w = Mathf.Min(rng.Next(11, 18), b.width), h = Mathf.Min(rng.Next(minH, 12), b.height);
            if (w >= b.width - 1 && h >= b.height - 1) return false;
            var c = Vector2Int.FloorToInt(b.center);
            var r = new RectInt(c.x - w / 2, c.y - h / 2, w, h);
            var keepFloor = floor;
            floor = new bool[tw, th];
            Carve(r, true);
            foreach (var g in gaps)
            {
                var a = Vector2Int.FloorToInt(g.center);
                Join(a, new Vector2Int(Mathf.Clamp(a.x, r.xMin, r.xMax - 1), Mathf.Clamp(a.y, r.yMin, r.yMax - 1)), DoorW + 2);
            }
            for (int x = 0; x < tw; x++)
                for (int y = 0; y < th; y++)
                    floor[x, y] &= keepFloor[x, y];
            return true;
        }

        public void Shape()
        {
            if (st.shapes == Shapes.None || !st.CanTurn || rng.NextDouble() > st.shapeChance) return;
            var opts = new List<Action>();
            if ((st.shapes & Shapes.Cut) != 0) opts.Add(Cut);
            if ((st.shapes & Shapes.Holes) != 0) opts.Add(Holes);
            if ((st.shapes & Shapes.Corridor) != 0 && gaps.Count > 1) opts.Add(Corridor);
            if (opts.Count == 0) return;

            int baseArea = Count(floor);
            for (int tries = 0; tries < 8; tries++)
            {
                var backup = (bool[,])floor.Clone();
                var pick = opts[rng.Next(opts.Count)];
                pick();
                bool lanesOk = true;
                for (int x = 0; x < tw && lanesOk; x++)
                    for (int y = 0; y < th && lanesOk; y++)
                        if (keep[x, y] && !floor[x, y]) lanesOk = false;
                float min = pick == Corridor ? 0.2f : 0.4f;
                if (lanesOk && Count(floor) >= baseArea * min && Connected()) return;
                floor = backup;
            }
        }

        static int Count(bool[,] f)
        {
            int n = 0;
            foreach (var b in f) if (b) n++;
            return n;
        }

        RectInt Box(RectInt? area = null)
        {
            var r = area ?? new RectInt(0, 0, tw, th);
            int x0 = tw, y0 = th, x1 = 0, y1 = 0;
            foreach (var c in r.allPositionsWithin)
                if (floor[c.x, c.y]) { x0 = Mathf.Min(x0, c.x); y0 = Mathf.Min(y0, c.y); x1 = Mathf.Max(x1, c.x); y1 = Mathf.Max(y1, c.y); }
            return x1 < x0 ? new RectInt() : new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        }

        void Carve(RectInt r, bool to = false)
        {
            foreach (var c in r.allPositionsWithin) if (InRoom(c) && foot[c.x, c.y]) floor[c.x, c.y] = to;
        }

        void CarveSym(RectInt r, int mode, RectInt b)
        {
            Carve(r);
            RectInt Mx(RectInt q) => new RectInt(b.xMin + b.xMax - q.xMax, q.yMin, q.width, q.height);
            RectInt My(RectInt q) => new RectInt(q.xMin, b.yMin + b.yMax - q.yMax, q.width, q.height);
            if (mode >= 1) Carve(Mx(r));
            if (mode >= 2) { Carve(My(r)); Carve(My(Mx(r))); }
        }

        void Cut()
        {
            var b = Box();
            int corners = rng.Next(1, 5);
            var order = Enumerable.Range(0, 4).OrderBy(_ => rng.Next()).Take(corners);
            foreach (var q in order)
            {
                int w = rng.Next(3, Mathf.Max(4, b.width / 2 - 1)), h = rng.Next(3, Mathf.Max(4, b.height / 2));
                int x = q == 0 || q == 3 ? b.xMin : b.xMax - w;
                int y = q == 2 || q == 3 ? b.yMin : b.yMax - h;
                Carve(new RectInt(x, y, w, h));
            }
        }

        void Holes()
        {
            var b = Box();
            var c = Vector2Int.FloorToInt(b.center);
            int thick = t * 2;
            switch (rng.Next(4))
            {
                case 0:
                {
                    int w = rng.Next(thick, thick + 3), h = rng.Next(thick, thick + 2);
                    int ox = rng.Next(2, Mathf.Max(3, b.width / 4)), oy = rng.Next(1, Mathf.Max(2, b.height / 4));
                    CarveSym(new RectInt(c.x - ox - w, c.y + oy, w, h), rng.Next(1, 3), b);
                    break;
                }
                case 1:
                {
                    bool vert = rng.Next(2) == 0;
                    int len = (vert ? b.height : b.width) / 2 - 2, gap = rng.Next(2, 4);
                    var r = vert ? new RectInt(c.x - thick / 2, c.y + gap, thick, len - gap) : new RectInt(c.x + gap, c.y - thick / 2, len - gap, thick);
                    CarveSym(r, vert ? 2 : 1, b);
                    break;
                }
                case 2:
                {
                    int w = thick, len = rng.Next(2, Mathf.Max(3, b.height / 2 - 2));
                    int ox = rng.Next(3, Mathf.Max(4, b.width / 3));
                    CarveSym(new RectInt(c.x - ox, b.yMax - len, w, len), 2, b);
                    break;
                }
                default:
                {
                    int w = rng.Next(b.width / 4, b.width / 2), h = rng.Next(Mathf.Max(thick, b.height / 4), Mathf.Max(thick + 1, b.height / 2 - 1));
                    Carve(new RectInt(c.x - w / 2, c.y - h / 2, w, h));
                    break;
                }
            }
        }

        void Corridor()
        {
            var keepFloor = floor;
            floor = new bool[tw, th];
            int wide = rng.Next(5, 8);
            var mids = room.cells.Select(c => new Vector2Int(c.x * W + W / 2, c.y * H + H / 2)).ToList();
            foreach (var m in mids) Carve(new RectInt(m.x - wide / 2 - 1, m.y - wide / 2 - 1, wide + 2, wide + 2), true);
            foreach (var a in mids)
                foreach (var b in mids)
                    if ((a - b).sqrMagnitude == W * W || (a - b).sqrMagnitude == H * H) Join(a, b, wide);
            for (int i = 0; i < gaps.Count; i++)
            {
                var g = gaps[i];
                var m = mids.OrderBy(x => (x - Vector2Int.FloorToInt(g.center)).sqrMagnitude).First();
                Join(Vector2Int.FloorToInt(g.center), m, wide);
            }
            for (int x = 0; x < tw; x++)
                for (int y = 0; y < th; y++)
                    floor[x, y] &= keepFloor[x, y];
        }

        void Join(Vector2Int a, Vector2Int b, int wide)
        {
            var min = Vector2Int.Min(a, b) - Vector2Int.one * (wide / 2);
            var max = Vector2Int.Max(a, b) + Vector2Int.one * (wide / 2);
            if (a.x == b.x || Mathf.Abs(a.y - b.y) > Mathf.Abs(a.x - b.x)) { min.x = a.x - wide / 2; max.x = a.x + wide / 2; }
            else { min.y = a.y - wide / 2; max.y = a.y + wide / 2; }
            Carve(new RectInt(min.x, min.y, max.x - min.x + 1, max.y - min.y + 1), true);
        }

        public void Measure()
        {
            dist = Spread(floor, true);
            var notFloor = new bool[tw, th];
            for (int x = 0; x < tw; x++)
                for (int y = 0; y < th; y++)
                    notFloor[x, y] = !floor[x, y];
            open = Spread(notFloor, false);
        }

        int[,] Spread(bool[,] from, bool onlyFoot)
        {
            var d = new int[tw, th];
            var q = new Queue<Vector2Int>();
            for (int x = 0; x < tw; x++)
                for (int y = 0; y < th; y++)
                {
                    d[x, y] = from[x, y] ? 0 : 999;
                    if (from[x, y]) q.Enqueue(new Vector2Int(x, y));
                }
            if (!onlyFoot)
                for (int x = 0; x < tw; x++)
                    for (int y = 0; y < th; y++)
                        if ((x == 0 || y == 0 || x == tw - 1 || y == th - 1) && d[x, y] > 1) { d[x, y] = 1; q.Enqueue(new Vector2Int(x, y)); }
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        var n = new Vector2Int(c.x + dx, c.y + dy);
                        if (!InRoom(n) || (onlyFoot && !foot[n.x, n.y]) || d[n.x, n.y] <= d[c.x, c.y] + 1) continue;
                        d[n.x, n.y] = d[c.x, c.y] + 1;
                        q.Enqueue(n);
                    }
            }
            return d;
        }

        public void Floor(bool all = true)
        {
            if (!all)
            {
                for (int x = 0; x < tw; x++)
                    for (int y = 0; y < th; y++)
                        if (floor[x, y] && !room.floor.HasTile(new Vector3Int(x, y, 0))) Put(room.floor, new Vector2Int(x, y), fill, I);
                return;
            }
            if (st.floor.Length == 0) return;
            float ox = rng.Next(1000), oy = rng.Next(1000);
            for (int x = 0; x < tw; x++)
                for (int y = 0; y < th; y++)
                {
                    if (!floor[x, y]) continue;
                    var tile = st.floor[0];
                    if (st.floor.Length > 1 && Mathf.PerlinNoise(ox + x * 0.22f, oy + y * 0.22f) > 1f - st.floorMix)
                        tile = st.floor[1 + rng.Next(st.floor.Length - 1)];
                    Put(room.floor, new Vector2Int(x, y), tile, I);
                }
            if (!st.floorEdge.Has) return;
            for (int x = 0; x < tw; x++)
                for (int y = 0; y < th; y++)
                    if (floor[x, y]) Piece(room.floor, st.floorEdge, new Vector2Int(x, y), FloorKind, Floor, true);
        }

        public void Walls(Func<Vector2Int, bool> only = null)
        {
            gapFloor = st.doorOuter.Length < DoorW;
            for (int x = 0; x < tw; x++)
                for (int y = 0; y < th; y++)
                {
                    var c = new Vector2Int(x, y);
                    int d = dist[x, y];
                    if (d < 1 || d > t || IsGap(c) || (only != null && !only(c))) continue;
                    var ring = d == t || !st.innerWall.Has ? st.wall : st.innerWall;
                    Piece(room.walls, ring, c, WallKind, n => Dist(n) == d, false);
                }
        }

        (int kind, int k) FloorKind(Vector2Int c)
        {
            int m = Mask(c, n => !Floor(n));
            if (Bits(m) == 2 && Corner(m, out int q)) return (1, q);
            if (m == 0)
            {
                for (int k = 0; k < 4; k++) if (!Floor(c + Diag[k])) return (2, k);
                return (-1, 0);
            }
            return (0, Bits(m) == 3 ? (Low(~m & 15) + 2) % 4 : Low(m));
        }

        (int kind, int k) WallKind(Vector2Int c)
        {
            int d = Dist(c);
            bool In(Vector2Int n) => Dist(n) < d || gapFloor && IsGap(n);
            int m = Mask(c, In);
            int b = Bits(m);
            if (b == 0)
            {
                for (int k = 0; k < 4; k++) if (In(c + Diag[k])) return (1, (k + 2) % 4);
                return (-1, 0);
            }
            if (b == 2 && Corner(m, out int q)) return (2, (q + 2) % 4);
            if (b == 3) return (0, Low(~m & 15));
            return (0, (Low(m) + 2) % 4);
        }

        void Piece(Tilemap map, Ring r, Vector2Int c, Func<Vector2Int, (int kind, int k)> kindOf, Func<Vector2Int, bool> same, bool floorEdge)
        {
            if (!r.Has) return;
            var (kind, side) = kindOf(c);
            if (kind < 0) return;
            if (kind == 1)
            {
                Put(map, c, r.corner ? r.corner : r.side[0], CornerM[side] * Fix(r.cornerFix));
                return;
            }
            if (kind == 2)
            {
                if (r.inside) Put(map, c, r.inside, CornerM[side] * Fix(r.insideFix));
                else if (!floorEdge) Put(map, c, r.side[c.x % r.side.Length], EdgeM[side < 2 ? 0 : 2] * Fix(r.sideFix));
                return;
            }

            var along = side % 2 == 0 ? Vector2Int.right : Vector2Int.up;
            int i = side % 2 == 0 ? c.x : c.y;
            if (side % 2 == 1 && r.sideV.Length > 0)
            {
                Put(map, c, r.sideV[i % r.sideV.Length], (side == 1 ? FlipX : I) * Fix(r.sideFix));
                return;
            }

            bool CornerAt(Vector2Int n) => same(n) && kindOf(n).kind == 1;
            TileBase tile = r.side[i % r.side.Length];
            bool mirror = false;
            var fix = Fix(r.sideFix);
            if (r.nearCorner && (CornerAt(c + along) || CornerAt(c - along))) { tile = r.nearCorner; mirror = CornerAt(c + along); }
            Put(map, c, tile, EdgeM[side] * (mirror ? FlipX : I) * fix);
        }

        static int Mask(Vector2Int c, Func<Vector2Int, bool> isOut)
        {
            int m = 0;
            for (int i = 0; i < 4; i++) if (isOut(c + Layout.Dirs[i])) m |= 1 << i;
            return m;
        }

        static int Bits(int m) => (m & 1) + (m >> 1 & 1) + (m >> 2 & 1) + (m >> 3 & 1);
        static int Low(int m) { for (int i = 0; i < 4; i++) if ((m >> i & 1) != 0) return i; return 0; }

        static bool Corner(int m, out int q)
        {
            q = m == 0b1001 ? 0 : m == 0b0011 ? 1 : m == 0b0110 ? 2 : m == 0b1100 ? 3 : -1;
            return q >= 0;
        }

        public void Doors()
        {
            bool art = st.doorOuter.Length >= DoorW;
            for (int gi = 0; gi < gaps.Count; gi++)
            {
                var g = gaps[gi];
                int s = gapSides[gi];
                foreach (var c in g.allPositionsWithin) Put(room.floor, c, st.floor.FirstOrDefault(), I);

                for (int k = 0; k < DoorW; k++)
                {
                    int along = s == 0 ? g.xMax - 1 - k : s == 2 ? g.xMin + k : g.yMax - 1 - k;
                    for (int ring = 0; ring < t; ring++)
                    {
                        var c = s == 0 ? new Vector2Int(along, g.yMax - 1 - ring)
                            : s == 2 ? new Vector2Int(along, g.yMin + ring)
                            : s == 1 ? new Vector2Int(g.xMax - 1 - ring, along)
                            : new Vector2Int(g.xMin + ring, along);
                        var arr = ring == 0 ? st.doorOuter : st.doorInner;
                        if (art && arr.Length > k) Put(room.floor, c, arr[k], DoorM[s]);
                        if (ring == 0 && s < 2) Put(room.ceiling, c, st.doorCap, s == 0 ? Rot(90) : I);
                    }
                }
            }
        }

        public void Props()
        {
            foreach (var p in st.props)
            {
                if (p == null) continue;
                int n = rng.Next(p.count.x, p.count.y + 1);
                for (int k = 1; k < room.cells.Count; k++) n += rng.Next(0, p.count.y + 1);
                for (int i = 0; i < n; i++)
                {
                    bool ok = false;
                    for (int tries = 0; tries < 12 && !ok; tries++) ok = TryProp(p);
                }
            }
        }

        List<Vector2Int> Spots(Func<Vector2Int, bool> where)
        {
            var res = new List<Vector2Int>();
            for (int x = 0; x < tw; x++)
                for (int y = 0; y < th; y++)
                {
                    var c = new Vector2Int(x, y);
                    if (floor[x, y] && !keep[x, y] && !used[x, y] && where(c)) res.Add(c);
                }
            return res;
        }

        int Against(Vector2Int c)
        {
            int side = -1;
            for (int s = 0; s < 4; s++)
            {
                if (!IsWall(c + Layout.Dirs[s])) continue;
                if (side >= 0) return -1;
                side = s;
            }
            return side;
        }

        bool InCorner(Vector2Int c) => Corner(Mask(c, IsWall), out _);

        bool TryProp(Prop p)
        {
            if (p.spot == Spot.Row) return Row(p);
            if (p.spot == Spot.Island) return Island(p);

            var spots = p.spot == Spot.Wall ? Spots(c => Against(c) >= 0)
                : p.spot == Spot.Corner ? Spots(InCorner)
                : p.spot == Spot.Middle ? Spots(c => open[c.x, c.y] >= 3)
                : Spots(c => open[c.x, c.y] >= 2);
            if (spots.Count == 0) return false;
            var cell = spots[rng.Next(spots.Count)];
            return Place(p, new List<Vector2Int> { cell }, p.spot == Spot.Wall);
        }

        bool Place(Prop p, List<Vector2Int> cells, bool faceWall, bool mirror = true)
        {
            var all = new List<Vector2Int>(cells);
            if (mirror && !p.prefab && sym >= 1) all.AddRange(cells.Select(c => new Vector2Int(tw - 1 - c.x, c.y)));
            if (mirror && !p.prefab && sym >= 2) all.AddRange(all.ToList().Select(c => new Vector2Int(c.x, th - 1 - c.y)));
            all = all.Distinct().ToList();

            var stamps = new List<Stamp>();
            var tile = Pick(p.tiles);
            foreach (var c in all)
            {
                int face = faceWall ? Against(c) : 0;
                if (face < 0) return false;
                stamps.Add(new Stamp(c, tile, face, p));
            }
            return Commit(p, stamps) || (mirror && all.Count > cells.Count && Place(p, cells, faceWall, false));
        }

        bool Row(Prop p)
        {
            int face = rng.NextDouble() < 0.8 ? rng.Next(2) * 2 : 1 + rng.Next(2) * 2;
            var along = face % 2 == 0 ? Vector2Int.right : Vector2Int.up;
            var starts = Spots(c => IsWall(c + Layout.Dirs[face]) && (IsWall(c - along) || IsWall(c + along)));
            if (starts.Count == 0) return false;

            var s0 = starts[rng.Next(starts.Count)];
            var dir = IsWall(s0 - along) ? along : -along;
            int len = rng.Next(3, Mathf.Max(4, (face % 2 == 0 ? W : H) / 2 + 1));
            var stamps = new List<Stamp>();
            var c = s0;
            while (stamps.Count < len)
            {
                var tile = Pick(p.tiles);
                int wide = p.Block ? p.size.x : Dims(tile).x;
                var cell = dir.x + dir.y < 0 ? c - along * (wide - 1) : c;
                bool ok = true;
                for (int k = 0; k < wide && ok; k++)
                {
                    var f = cell + along * k;
                    ok = Floor(f) && !keep[f.x, f.y] && !used[f.x, f.y] && IsWall(f + Layout.Dirs[face]);
                }
                if (!ok) break;
                stamps.Add(new Stamp(cell, tile, face, p));
                c += dir * wide;
            }
            return stamps.Count >= 2 && Commit(p, stamps);
        }

        bool Island(Prop p)
        {
            var spots = Spots(c => open[c.x, c.y] >= 4);
            if (spots.Count == 0) return false;
            var mid = spots[rng.Next(spots.Count)];
            int len = rng.Next(3, 9);
            var stamps = new List<Stamp>();
            for (int i = 0; i < len; i += p.Block ? p.size.x : 1) stamps.Add(new Stamp(new Vector2Int(mid.x - len / 2 + i, mid.y), Pick(p.tiles), 0, p));
            return Commit(p, stamps, true);
        }

        public void Obstacles()
        {
            if (st.obstacles.Length == 0) return;
            var p = new Prop { tiles = new[] { Pick(st.obstacles) }, solid = true };
            foreach (var cell in room.cells)
                if (rng.NextDouble() < st.obstacleChance) Pattern(p, new RectInt(cell.x * W, cell.y * H, W, H));
        }

        void Pattern(Prop p, RectInt area)
        {
            var d = Dims(p.tiles[0]);
            var b = Box(area);
            if (b.width < 7 || b.height < 7) return;
            var c = Vector2Int.FloorToInt(b.center);
            var groups = new List<List<Vector2Int>>();

            switch (rng.Next(5))
            {
                case 0:
                {
                    int sx = Mathf.Max(d.x + 2, rng.Next(3, 6)), sy = Mathf.Max(d.y + 2, rng.Next(3, 5));
                    int x0 = c.x - (rng.Next(2) == 0 ? 0 : sx / 2), y0 = c.y - (rng.Next(2) == 0 ? 0 : sy / 2);
                    for (int x = x0; x >= b.xMin + 2; x -= sx)
                        for (int y = y0; y >= b.yMin + 2; y -= sy)
                            if (open[x, y] >= 3) groups.Add(new List<Vector2Int> { new Vector2Int(x, y) });
                    break;
                }
                case 1:
                {
                    bool vert = rng.Next(2) == 0;
                    int len = (vert ? b.height : b.width) / 2 - rng.Next(2, 4);
                    int off = rng.Next(2, Mathf.Max(3, (vert ? b.width : b.height) / 3));
                    var seg = new List<Vector2Int>();
                    for (int i = 2; i < len; i += vert ? d.y : d.x)
                        seg.Add(vert ? new Vector2Int(c.x - off, c.y + i) : new Vector2Int(c.x + i, c.y - off));
                    groups.Add(seg);
                    break;
                }
                case 2:
                {
                    int n = rng.Next(1, 4);
                    var spots = Spots(x => area.Contains(x) && open[x.x, x.y] >= 3);
                    for (int i = 0; i < n && spots.Count > 0; i++)
                    {
                        var blob = new List<Vector2Int> { spots[rng.Next(spots.Count)] };
                        int size = rng.Next(2, 5);
                        while (blob.Count < size) blob.Add(blob[rng.Next(blob.Count)] + Layout.Dirs[rng.Next(4)] * new Vector2Int(d.x, d.y));
                        groups.Add(blob.Distinct().ToList());
                    }
                    break;
                }
                case 3:
                {
                    int a = rng.Next(3, Mathf.Max(4, b.width / 2 - 3)), h = rng.Next(2, Mathf.Max(3, b.height / 2 - 2));
                    var corner = new List<Vector2Int>();
                    for (int i = 0; i < a - 1; i++) corner.Add(new Vector2Int(c.x - a + i, c.y + h));
                    for (int i = 1; i < h; i++) corner.Add(new Vector2Int(c.x - a, c.y + h - i));
                    groups.Add(corner);
                    break;
                }
                default:
                {
                    var corner = new Vector2Int(b.xMin + 2, b.yMax - 3);
                    groups.Add(new List<Vector2Int> { corner, corner + Vector2Int.right * d.x, corner + Vector2Int.down * d.y });
                    break;
                }
            }

            Vector2Int Mx(Vector2Int v) => new Vector2Int(b.xMin + b.xMax - 1 - v.x, v.y);
            Vector2Int My(Vector2Int v) => new Vector2Int(v.x, b.yMin + b.yMax - 1 - v.y);
            foreach (var g in groups)
            {
                if (g.Count == 0) continue;
                var all = new List<Vector2Int>(g);
                all.AddRange(g.Select(Mx));
                if (sym != 1) all.AddRange(all.ToList().Select(My));
                if (!Commit(p, all.Distinct().Select(x => new Stamp(x, p.tiles[0], 0)).ToList()))
                    Commit(p, g.Select(x => new Stamp(x, p.tiles[0], 0)).ToList());
            }
        }

        struct Stamp
        {
            public Vector2Int cell;
            public TileBase tile;
            public int face;
            public Prop block;
            public Stamp(Vector2Int c, TileBase t, int f, Prop p = null) { cell = c; tile = t; face = f; block = p != null && p.Block ? p : null; }
        }

        static Vector2Int Dims(TileBase tile)
        {
            if (!(tile is Tile tt) || !tt.sprite) return Vector2Int.one;
            var b = tt.sprite.bounds.size / Cell;
            return new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(b.x)), Mathf.Max(1, Mathf.RoundToInt(b.y)));
        }

        static Vector2Int Size(Stamp s) => s.block != null ? s.block.size : Dims(s.tile);

        IEnumerable<Vector2Int> Foot(Stamp s)
        {
            var d = Size(s);
            var along = s.face % 2 == 0 ? Vector2Int.right : Vector2Int.up;
            var deep = -Layout.Dirs[s.face];
            for (int a = 0; a < d.x; a++)
                for (int b = 0; b < d.y; b++)
                    yield return s.cell + along * a + deep * b;
        }

        Vector3 Nudge(Stamp s)
        {
            if (s.block != null) return Vector3.zero;
            var d = Dims(s.tile);
            Vector2 along = s.face % 2 == 0 ? Vector2.right : Vector2.up;
            Vector2 deep = -(Vector2)Layout.Dirs[s.face];
            return (along * (d.x - 1) * 0.5f + deep * (d.y - 1) * 0.5f) * Cell;
        }

        bool Commit(Prop p, List<Stamp> stamps, bool backAbove = false)
        {
            var foot = stamps.SelectMany(Foot).ToList();
            var backRow = backAbove && p.backs.Length > 0 ? stamps.Select(s => s.cell + Vector2Int.up).ToList() : new List<Vector2Int>();
            var all = foot.Concat(backRow).ToList();
            if (all.Count == 0 || all.Distinct().Count() != all.Count || all.Any(f => !Floor(f) || used[f.x, f.y] || keep[f.x, f.y])) return false;

            foreach (var f in foot) { used[f.x, f.y] = true; solid[f.x, f.y] = p.solid; }
            foreach (var f in backRow) used[f.x, f.y] = solid[f.x, f.y] = true;
            if ((p.solid || backRow.Count > 0) && !Connected())
            {
                foreach (var f in all) used[f.x, f.y] = solid[f.x, f.y] = false;
                return false;
            }

            foreach (var s in stamps)
            {
                if (s.block != null)
                {
                    var b = s.block;
                    var along = s.face % 2 == 0 ? Vector2Int.right : Vector2Int.up;
                    var deep = -Layout.Dirs[s.face];
                    for (int r = 0; r < b.size.y; r++)
                        for (int c = 0; c < b.size.x; c++)
                            if (r * b.size.x + c < b.tiles.Length)
                                Put(p.solid ? room.walls : room.decals, s.cell + along * c + deep * r, b.tiles[r * b.size.x + c], FaceM[s.face] * (b.mirrorEnd && c == b.size.x - 1 ? FlipX : I) * Fix(b.turn));
                    continue;
                }
                var nudge = Nudge(s);
                Put(p.solid ? room.walls : room.decals, s.cell, s.tile, Matrix4x4.Translate(nudge) * FaceM[s.face]);
                if (p.prefab)
                {
                    var go = UnityEngine.Object.Instantiate(p.prefab, room.transform);
                    go.transform.position = room.CellToWorld(s.cell) + (Vector2)nudge;
                }

                var back = Pick(p.backs);
                if (!back) continue;
                if (backAbove) { Put(room.walls, s.cell + Vector2Int.up, back, I); continue; }
                var bc = s.cell + Layout.Dirs[s.face];
                if (IsWall(bc))
                {
                    wallUsed[bc.x, bc.y] = true;
                    Put(room.walls, bc, back, FaceM[s.face]);
                }
            }
            return true;
        }

        bool Walk(int x, int y) => x >= 0 && y >= 0 && x < tw && y < th && (floor[x, y] || IsGap(new Vector2Int(x, y))) && !solid[x, y];
        bool Block(Vector2Int c) => Walk(c.x, c.y) && Walk(c.x + 1, c.y) && Walk(c.x, c.y + 1) && Walk(c.x + 1, c.y + 1);

        HashSet<Vector2Int> Flood()
        {
            var seen = new HashSet<Vector2Int>();
            if (gaps.Count == 0)
            {
                var any = Spots(c => Block(c));
                if (any.Count == 0) return seen;
                return FloodFrom(any[0]);
            }
            var start = GapBlock(0);
            return start.HasValue ? FloodFrom(start.Value) : seen;
        }

        HashSet<Vector2Int> FloodFrom(Vector2Int from)
        {
            var seen = new HashSet<Vector2Int> { from };
            var q = new Queue<Vector2Int>();
            q.Enqueue(from);
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                foreach (var d in Layout.Dirs)
                {
                    var n = c + d;
                    if (seen.Contains(n) || !Block(n)) continue;
                    seen.Add(n);
                    q.Enqueue(n);
                }
            }
            return seen;
        }

        Vector2Int? GapBlock(int i)
        {
            var g = gaps[i];
            foreach (var c in new RectInt(g.xMin - 1, g.yMin - 1, g.width + 1, g.height + 1).allPositionsWithin)
                if (Block(c) && (g.Contains(c) || g.Contains(c + Vector2Int.right) || g.Contains(c + Vector2Int.up) || g.Contains(c + Vector2Int.one)))
                    return c;
            return null;
        }

        bool Connected()
        {
            if (gaps.Count == 0) return Flood().Count > 0;
            var seen = Flood();
            if (seen.Count == 0) return false;
            for (int i = 1; i < gaps.Count; i++)
            {
                var b = GapBlock(i);
                if (!b.HasValue || !seen.Contains(b.Value)) return false;
            }
            return true;
        }

        public void Posters()
        {
            if (st.posters.Length == 0) return;
            int n = rng.Next(0, Mathf.RoundToInt(st.mess * 4) + 2 + room.cells.Count - 1);
            var spots = new List<(Vector2Int c, int side)>();
            for (int x = 0; x < tw; x++)
                for (int y = 0; y < th; y++)
                {
                    var c = new Vector2Int(x, y);
                    if (dist[x, y] != 1 || IsGap(c) || wallUsed[x, y]) continue;
                    int m = Mask(c, q => Dist(q) > 1);
                    if (Bits(m) != 1) continue;
                    int side = Low(m);
                    var along = side % 2 == 0 ? Vector2Int.right : Vector2Int.up;
                    bool straight = true;
                    for (int k = -2; k <= 2 && straight; k++)
                    {
                        var o = c + along * k;
                        straight = Dist(o) == 1 && !IsGap(o) && Mask(o, q => Dist(q) > 1) == m;
                    }
                    if (straight) spots.Add((c, side));
                }
            for (int i = 0, tries = 0; i < n && tries < 40 && spots.Count > 0; tries++)
            {
                var s = spots[rng.Next(spots.Count)];
                if (s.side != 0 && rng.NextDouble() < 0.5) continue;
                if (wallUsed[s.c.x, s.c.y]) continue;
                wallUsed[s.c.x, s.c.y] = true;
                Put(room.decals, s.c, Pick(st.posters), FaceM[s.side]);
                i++;
            }
        }

        public void Rugs()
        {
            if (st.rugs.Length == 0) return;
            var turns = new[] { (new Vector2Int(1, 0), 0f), (new Vector2Int(1, 1), 90f), (new Vector2Int(0, 1), 180f), (new Vector2Int(0, 0), 270f) };
            int n = rng.Next(0, 2) + (room.cells.Count > 1 ? rng.Next(0, 2) : 0);
            var spots = Spots(c => turns.All(q => Free(c + q.Item1)));
            for (int i = 0, tries = 0; i < n && tries < 20 && spots.Count > 0; tries++)
            {
                var c = spots[rng.Next(spots.Count)];
                if (!turns.All(q => Free(c + q.Item1))) continue;
                var tile = Pick(st.rugs);
                foreach (var q in turns) Put(room.decals, c + q.Item1, tile, Rot(q.Item2));
                i++;
            }

            bool Free(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < tw && c.y < th && floor[c.x, c.y] && !keep[c.x, c.y] && !used[c.x, c.y] && !room.decals.HasTile((Vector3Int)c);
        }

        public void Junk()
        {
            if (st.junk.Length == 0) return;
            int n = rng.Next(0, (Mathf.RoundToInt(st.mess * 8) + 2) * room.cells.Count);
            var spots = Spots(c => !room.decals.HasTile((Vector3Int)c));
            for (int i = 0; i < n && spots.Count > 0; i++)
            {
                var c = spots[rng.Next(spots.Count)];
                if (room.decals.HasTile((Vector3Int)c)) continue;
                Put(room.decals, c, Pick(st.junk), rng.Next(2) == 0 ? I : FlipX);
            }
        }

        public List<Vector2Int> Spawnable()
        {
            var reach = new HashSet<Vector2Int>();
            foreach (var b in Flood())
            {
                reach.Add(b); reach.Add(b + Vector2Int.right); reach.Add(b + Vector2Int.up); reach.Add(b + Vector2Int.one);
            }
            var res = new List<Vector2Int>();
            foreach (var c in reach)
            {
                if (!Floor(c) || solid[c.x, c.y] || keep[c.x, c.y] || GapDist(c, gaps) < 4) continue;
                bool hugging = Layout.Dirs.Any(d => InRoom(c + d) && solid[c.x + d.x, c.y + d.y]);
                if (!hugging) res.Add(c);
            }
            if (res.Count >= 12) return res;
            return reach.Where(c => Floor(c) && !solid[c.x, c.y] && GapDist(c, gaps) >= 3).ToList();
        }
    }
}
