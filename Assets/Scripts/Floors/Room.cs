using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

public class Room : MonoBehaviour
{
    public const int W = 23, H = 15, DoorW = 3;
    public const float Cell = 0.64f;
    public static Vector2 Size => new Vector2(W * Cell, H * Cell);

    public Tilemap floor, walls, decals, ceiling;

    [Header("preset stuff")]
    [Tooltip("used to wall up doorways that lead nowhere. empty = whatever the floor uses")]
    public RoomStyle style;
    [Range(1, 2)] public int thickness = 2;
    [Tooltip("just paint the floor and furniture, the walls and doorways get drawn round it for whatever doors this room ends up with")]
    public bool autoWalls;
    [Tooltip("map cells this covers, 2x1 is a long room. presets have to be full rectangles")]
    public Vector2Int span = Vector2Int.one;
    [Tooltip("random enemies from the floor list spawn here. leave empty to just use free floor")]
    public Transform[] spawnPoints = new Transform[0];
    [Tooltip("where the player lands if the floor starts in this room")]
    public Transform playerStart;
    [Tooltip("1.5 fits the whole room on screen, camera stops following the player")]
    public float camZoom = 1;

    [NonSerialized] public List<Vector2Int> cells = new List<Vector2Int>();

    public MapNode Node { get; private set; }
    public bool Visited { get; private set; }
    public bool Cleared { get; private set; }
    public bool Fighting { get; private set; }
    public int TW => span.x * W;
    public int TH => span.y * H;
    public Rect Bounds => new Rect(transform.position, new Vector2(TW, TH) * Cell);
    public Vector2 Center => Bounds.center;
    public IReadOnlyList<Vector2Int> FreeCells => freeCells;

    public event Action<Room> OnCleared;

    readonly List<Door> doors = new List<Door>();
    readonly List<RectInt> gaps = new List<RectInt>();
    readonly List<Health> alive = new List<Health>();
    List<EnemyBase> fixedEnemies = new List<EnemyBase>();
    List<Vector2Int> freeCells;
    bool[,] walkable;
    FloorData fd;
    int budget, waves;
    System.Random rng;

    public static Room Blank(string name, Transform parent, Vector2Int span, IEnumerable<Vector2Int> cells)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<Grid>().cellSize = new Vector3(Cell, Cell, 0);
        var r = go.AddComponent<Room>();
        r.span = span;
        r.cells = cells.ToList();
        r.floor = Map(go, "floor");
        r.walls = Map(go, "walls");
        r.decals = Map(go, "decals");
        r.ceiling = Map(go, "Ceiling/over player");
        r.Prep();
        return r;
    }

    static Tilemap Map(GameObject parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var tm = go.AddComponent<Tilemap>();
        go.AddComponent<TilemapRenderer>();
        return tm;
    }

    void Awake()
    {
        Prep();
        fixedEnemies = GetComponentsInChildren<EnemyBase>(true).ToList();
        foreach (var e in fixedEnemies) e.gameObject.SetActive(false);
    }

    public void Prep()
    {
        if (cells.Count == 0)
            for (int x = 0; x < span.x; x++)
                for (int y = 0; y < span.y; y++)
                    cells.Add(new Vector2Int(x, y));

        foreach (var tm in GetComponentsInChildren<Tilemap>(true))
        {
            string n = tm.name.ToLower();
            if (!floor && n.StartsWith("floor")) floor = tm;
            else if (!walls && n.StartsWith("wall")) walls = tm;
            else if (!decals && n.StartsWith("decal")) decals = tm;
            else if (!ceiling && n.StartsWith("ceil")) ceiling = tm;
        }
        Sort(floor, -20);
        Sort(walls, -12);
        Sort(decals, -10);
        Sort(ceiling, 20);

        if (walls && !walls.GetComponent<TilemapCollider2D>())
        {
            int layer = LayerMask.NameToLayer("Walls");
            if (layer >= 0) walls.gameObject.layer = layer;
            var body = walls.gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            walls.gameObject.AddComponent<TilemapCollider2D>().compositeOperation = Collider2D.CompositeOperation.Merge;
            walls.gameObject.AddComponent<CompositeCollider2D>();
        }
    }

    static void Sort(Tilemap tm, int order)
    {
        if (tm && tm.TryGetComponent(out TilemapRenderer r)) r.sortingOrder = order;
    }

    public void SetFloor(bool[,] f) => walkable = f;

    public void Setup(MapNode node, FloorData floorData, int enemyBudget, System.Random random, List<Vector2Int> spawnCells = null)
    {
        Node = node;
        node.room = this;
        fd = floorData;
        budget = node.kind == RoomKind.Fight || node.kind == RoomKind.Boss ? enemyBudget : 0;
        waves = node.kind == RoomKind.Boss && fixedEnemies.Count == 0 ? Mathf.Max(1, fd.bossWaves) : 1;
        rng = random;

        bool preset = spawnCells == null;
        var st = style ? style : fd.startStyle ? fd.startStyle : fd.styles.FirstOrDefault(s => s);
        foreach (var l in node.links)
        {
            var g = Painter.Gap(l.side, thickness, l.cell - node.pos);
            gaps.Add(g);
            doors.Add(Door.Make(this, g, l.side, st));
        }

        if (preset)
        {
            if (st)
                foreach (var c in cells)
                    for (int s = 0; s < 4; s++)
                        if (!cells.Contains(c + Layout.Dirs[s]) && !node.links.Any(l => l.cell - node.pos == c && l.side == s) && Open(c, s))
                            Painter.WallUp(this, st, c, s);
            walkable = Painter.ScanFloor(this);
            freeCells = Painter.FreeCells(this, walkable, gaps);
        }
        else freeCells = spawnCells;
        Show(node.kind == RoomKind.Start);
    }

    bool Open(Vector2Int c, int side)
    {
        if (!walls) return true;
        foreach (var p in Painter.Gap(side, thickness, c).allPositionsWithin)
            if (!walls.HasTile((Vector3Int)p)) return true;
        return false;
    }

    public bool Inside(Vector2 p)
    {
        var c = Vector2Int.FloorToInt((p - (Vector2)transform.position) / Cell);
        if (walkable == null || c.x < 0 || c.y < 0 || c.x >= TW || c.y >= TH || !walkable[c.x, c.y]) return false;
        foreach (var g in gaps)
            if (new RectInt(g.xMin - 2, g.yMin - 2, g.width + 4, g.height + 4).Contains(c)) return false;
        return true;
    }

    public bool OnFloor(Vector2 p)
    {
        var c = Vector2Int.FloorToInt((p - (Vector2)transform.position) / Cell);
        if (gaps.Exists(g => g.Contains(c))) return true;
        return walkable != null && c.x >= 0 && c.y >= 0 && c.x < TW && c.y < TH && walkable[c.x, c.y];
    }

    public Vector2 NearestFree(Vector2 p)
    {
        if (freeCells == null || freeCells.Count == 0) return Center;
        return freeCells.Select(CellToWorld).OrderBy(w => (w - p).sqrMagnitude).First();
    }

    public void Show(bool on)
    {
        foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = on;
        foreach (var d in doors) d.Refresh();
    }

    public void Enter()
    {
        if (Visited) return;
        Visited = true;
        Show(true);
        if (budget <= 0 && fixedEnemies.Count == 0) { Clear(); return; }
        StartCoroutine(Fight());
    }

    IEnumerator Fight()
    {
        Fighting = true;
        Lock(true);
        Sfx.Play(s => s.doorShut);
        if (CameraShake.Instance) CameraShake.Instance.Play(0.12f, 0.08f, 30f);
        yield return new WaitForSeconds(0.4f);

        while (waves-- > 0)
        {
            SpawnWave();
            if (alive.Count == 0) break;
            yield return new WaitUntil(() => alive.TrueForAll(h => !h || !h.IsAlive));
            alive.Clear();
            if (waves > 0) yield return new WaitForSeconds(0.8f);
        }
        Clear();
    }

    void SpawnWave()
    {
        if (fixedEnemies.Count > 0)
        {
            foreach (var e in fixedEnemies)
            {
                e.gameObject.SetActive(true);
                alive.Add(e.GetComponent<Health>());
            }
            fixedEnemies.Clear();
            return;
        }

        var spots = spawnPoints.Where(t => t).Select(t => (Vector2)t.position).ToList();
        if (spots.Count == 0 && freeCells != null)
            spots = freeCells.Select(CellToWorld).ToList();
        if (spots.Count == 0) return;

        var player = GameObject.FindWithTag("Player");
        Vector2 pp = player ? (Vector2)player.transform.position : Center;
        var far = spots.Where(s => (s - pp).sqrMagnitude > 16f).ToList();
        if (far.Count >= 4) spots = far;
        spots = spots.OrderBy(_ => rng.Next()).ToList();

        int money = budget + (Node.kind == RoomKind.Boss ? 2 : 0);
        var taken = new List<Vector2>();
        while (money > 0 && fd.enemies.Length > 0)
        {
            var pick = PickEnemy(money);
            if (pick == null) break;
            money -= pick.cost;
            var pos = spots.FirstOrDefault(s => taken.TrueForAll(o => (o - s).sqrMagnitude > 4f));
            if (pos == default) pos = spots[rng.Next(spots.Count)];
            taken.Add(pos);
            var e = Instantiate(pick.prefab, pos, Quaternion.identity, transform);
            alive.Add(e.GetComponent<Health>());
            StartCoroutine(Pop(e.transform));
        }
    }

    EnemyPick PickEnemy(int money)
    {
        var ok = fd.enemies.Where(e => e.prefab && e.cost <= money && e.weight > 0).ToList();
        if (ok.Count == 0) return null;
        int roll = rng.Next(ok.Sum(e => e.weight));
        foreach (var e in ok)
        {
            roll -= e.weight;
            if (roll < 0) return e;
        }
        return ok[0];
    }

    static IEnumerator Pop(Transform t)
    {
        var to = t.localScale;
        for (float k = 0; k < 1 && t; k += Time.deltaTime * 5f)
        {
            t.localScale = to * Mathf.SmoothStep(0.2f, 1f, k);
            yield return null;
        }
        if (t) t.localScale = to;
    }

    void Clear()
    {
        if (Fighting)
        {
            Sfx.Play(s => s.roomClear);
            Sfx.Play(s => s.doorOpen);
        }
        Fighting = false;
        Cleared = true;
        Lock(false);
        OnCleared?.Invoke(this);
    }

    void Lock(bool on)
    {
        foreach (var d in doors) d.Shut(on);
        if (!on) return;
        var player = GameObject.FindWithTag("Player");
        if (!player || !player.TryGetComponent(out Rigidbody2D body)) return;
        foreach (var d in doors)
            if (d.GetComponent<Collider2D>().Distance(player.GetComponent<Collider2D>()).distance < 0.05f)
            {
                body.position = NearestFree(body.position);
                break;
            }
    }

    // world rect round the walkable floor
    public Rect FloorRect
    {
        get
        {
            if (walkable == null) return Bounds;
            int x0 = TW, y0 = TH, x1 = -1, y1 = -1;
            for (int x = 0; x < TW; x++)
                for (int y = 0; y < TH; y++)
                    if (walkable[x, y]) { x0 = Mathf.Min(x0, x); y0 = Mathf.Min(y0, y); x1 = Mathf.Max(x1, x); y1 = Mathf.Max(y1, y); }
            if (x1 < 0) return Bounds;
            return new Rect((Vector2)transform.position + new Vector2(x0, y0) * Cell, new Vector2(x1 - x0 + 1, y1 - y0 + 1) * Cell);
        }
    }

    public Vector2 CellToWorld(Vector2Int c) => (Vector2)transform.position + ((Vector2)c + Vector2.one * 0.5f) * Cell;

    void OnDrawGizmos()
    {
        var o = (Vector2)transform.position;
        var size = new Vector2(TW, TH) * Cell;
        Gizmos.color = new Color(1, 1, 1, 0.4f);
        Gizmos.DrawWireCube(o + size * 0.5f, size);
        Gizmos.color = new Color(1, 0.9f, 0.2f, 0.5f);
        Gizmos.DrawWireCube(o + size * 0.5f, size - Vector2.one * thickness * Cell * 2);
        Gizmos.color = new Color(0.2f, 1, 0.3f, 0.8f);
        for (int x = 0; x < span.x; x++)
            for (int y = 0; y < span.y; y++)
                for (int s = 0; s < 4; s++)
                {
                    var c = new Vector2Int(x, y);
                    if (c.x + Layout.Dirs[s].x < 0 || c.y + Layout.Dirs[s].y < 0 || c.x + Layout.Dirs[s].x >= span.x || c.y + Layout.Dirs[s].y >= span.y)
                    {
                        var r = Painter.Gap(s, thickness, c);
                        Gizmos.DrawCube(o + r.center * Cell, (Vector2)r.size * Cell);
                    }
                }
    }
}
