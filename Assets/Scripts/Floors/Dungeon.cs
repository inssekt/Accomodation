using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class Dungeon : MonoBehaviour
{
    [SerializeField] RoomCam cam;
    [SerializeField] Room liftRoom;
    [SerializeField] Lift liftPrefab;

    public Transform player;
    public readonly List<MapNode> rooms = new List<MapNode>();
    public readonly Dictionary<Vector2Int, MapNode> grid = new Dictionary<Vector2Int, MapNode>();
    public Room Current { get; private set; }
    public int ClearedRooms { get; private set; }
    public event Action Changed;

    Transform root;
    FloorData fd;
    Rigidbody2D playerBody;
    float stuckFor;

    public void Build(FloorData fd, int seed)
    {
        if (root)
        {
            if (Application.isPlaying) Destroy(root.gameObject);
            else DestroyImmediate(root.gameObject);
        }
        rooms.Clear();
        grid.Clear();
        Current = null;
        this.fd = fd;
        root = new GameObject(fd.title).transform;
        root.SetParent(transform, false);

        var rng = new System.Random(seed);
        var layout = fd.bossOnly ? BossOnly() : Layout.Make(rng.Next(fd.roomCount.x, fd.roomCount.y + 1), rng, fd.bigRooms);
        var presets = fd.presets.Where(p => p).ToList();

        foreach (var n in layout)
        {
            rooms.Add(n);
            foreach (var c in n.cells) grid[c] = n;
            var pos = new Vector3(n.pos.x * Room.Size.x, n.pos.y * Room.Size.y, 0);
            var span = n.Span;

            Room prefab = null;
            if (n.kind == RoomKind.Boss) prefab = fd.bossRoom;
            else if (n.kind == RoomKind.Lift) prefab = liftRoom;
            else if (n.kind == RoomKind.Fight && rng.NextDouble() < fd.presetChance)
            {
                bool Fits(Room p) => p && p.span == span && n.cells.Count == span.x * span.y && (!p.style || p.style.Fits(n.Doors));
                var fits = presets.Where(Fits).ToList();
                // used them all up, let them come round again
                if (fits.Count == 0) fits = fd.presets.Where(Fits).ToList();
                if (fits.Count > 0)
                {
                    prefab = fits[rng.Next(fits.Count)];
                    presets.Remove(prefab);
                }
            }

            Room r;
            RoomStyle st = null;
            List<Vector2Int> cells = null;
            var exits = n.links.Select(l => (l.cell - n.pos, l.side)).ToList();
            if (prefab)
            {
                r = Instantiate(prefab, pos, Quaternion.identity, root);
                if (r.autoWalls)
                {
                    st = r.style ? r.style : fd.PickStyle(n.Doors, rng, false);
                    cells = Painter.Dress(r, st, exits, rng);
                }
            }
            else
            {
                r = Room.Blank("room", root, span, n.cells.Select(c => c - n.pos));
                r.transform.position = pos;
                bool rect = n.cells.Count == span.x * span.y;
                st = n.kind == RoomKind.Start && fd.startStyle ? fd.startStyle : fd.PickStyle(n.Doors, rng, rect);
                if (!st)
                {
                    Debug.LogError(fd.name + " has no room styles", fd);
                    return;
                }
                cells = Painter.Paint(r, st, exits, rng, keepCenter: n.kind != RoomKind.Fight);
            }

            if (n.kind == RoomKind.Lift && !r.GetComponentInChildren<Lift>() && liftPrefab)
                Instantiate(liftPrefab, r.Center, Quaternion.identity, r.transform);
            r.name = $"{n.kind} {n.pos} {span.x}x{span.y} {(prefab ? prefab.name : st.name)}";
            int budget = Mathf.RoundToInt(fd.BudgetFor(n.depth) * (1 + 0.5f * (n.cells.Count - 1)));
            // small rooms get fewer enemies so they're not wall to wall
            if (n.cells.Count == 1 && cells != null) budget = Mathf.Max(1, Mathf.RoundToInt(budget * Mathf.Clamp(cells.Count / 180f, 0.5f, 1f)));
            r.Setup(n, fd, budget, new System.Random(rng.Next()), cells);
            r.OnCleared += Cleared;
            if (n.kind == RoomKind.Stash)
                for (int i = 0; i < fd.stashCount; i++) Drop(r);
        }

        var start = layout.First(n => n.kind == RoomKind.Start || fd.bossOnly).room;
        if (player)
        {
            player.position = start.playerStart ? start.playerStart.position : (Vector3)start.Center;
            if (player.TryGetComponent(out Rigidbody2D body)) body.linearVelocity = Vector2.zero;
        }
        Enter(start, true);
    }

    static List<MapNode> BossOnly()
    {
        var n = new MapNode { kind = RoomKind.Boss, Seen = true };
        n.cells.Add(Vector2Int.zero);
        return new List<MapNode> { n };
    }

    void Update()
    {
        if (!player || rooms.Count == 0) return;

        var g = new Vector2Int(Mathf.FloorToInt(player.position.x / Room.Size.x), Mathf.FloorToInt(player.position.y / Room.Size.y));
        if (grid.TryGetValue(g, out var n) && n.room && n.room != Current) Enter(n.room, false);

        if (Current && !Current.Visited && Current.Inside(player.position))
        {
            Current.Enter();
            Changed?.Invoke();
        }
        Unstick();
    }

    void Unstick()
    {
        if (!playerBody) playerBody = player.GetComponent<Rigidbody2D>();
        if (!Current || !playerBody || !playerBody.simulated) { stuckFor = 0; return; }
        bool ok = grid.ContainsKey(new Vector2Int(Mathf.FloorToInt(player.position.x / Room.Size.x), Mathf.FloorToInt(player.position.y / Room.Size.y)))
            && Current.OnFloor(player.position) && !Physics2D.OverlapCircle(player.position, 0.15f, LayerMask.GetMask("Walls"));
        stuckFor = ok ? 0 : stuckFor + Time.deltaTime;
        if (stuckFor < 0.3f) return;
        stuckFor = 0;
        playerBody.position = Current.NearestFree(player.position);
        playerBody.linearVelocity = Vector2.zero;
    }

    void Enter(Room r, bool snap)
    {
        if (Current) StartCoroutine(HideLater(Current));
        Current = r;
        r.Show(true);
        r.Node.Seen = true;
        foreach (var nb in r.Node.Neighbours) nb.Seen = true;
        if (cam) cam.Frame(r.Bounds, player, snap, r.camZoom);
        Changed?.Invoke();
    }

    IEnumerator HideLater(Room r)
    {
        yield return new WaitForSecondsRealtime(0.5f);
        if (r && r != Current) r.Show(false);
    }

    void Cleared(Room r)
    {
        var kind = r.Node.kind;
        if (kind == RoomKind.Fight || kind == RoomKind.Boss) ClearedRooms++;
        if (kind == RoomKind.Fight && UnityEngine.Random.value < fd.dropChance) Drop(r);
        if (kind == RoomKind.Boss && fd.bossOnly) StartCoroutine(Win());
        else if (kind == RoomKind.Boss)
        {
            Drop(r);
            Drop(r);
        }
        Changed?.Invoke();
    }

    IEnumerator Win()
    {
        // long enough for the boss to finish blowing up
        yield return new WaitForSeconds(5f);
        if (GameManager.I) GameManager.I.NextFloor();
    }

    void Drop(Room r)
    {
        var pick = fd.drops.Where(d => d).ToArray();
        if (pick.Length == 0) return;
        var taken = r.GetComponentsInChildren<Pickup>().Select(p => (Vector2)p.transform.position)
            .Concat(r.GetComponentsInChildren<Lift>().Select(l => (Vector2)l.transform.position)).ToList();
        var at = r.FreeCells.Select(r.CellToWorld).OrderBy(w => (w - r.Center).sqrMagnitude)
            .FirstOrDefault(w => taken.TrueForAll(o => (o - w).sqrMagnitude > 1.6f));
        if (at == default) at = r.Center;
        Instantiate(pick[UnityEngine.Random.Range(0, pick.Length)], at, Quaternion.identity, r.transform);
    }
}
