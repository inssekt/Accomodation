using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class Dungeon : MonoBehaviour
{
    [SerializeField] RoomCam cam;
    [SerializeField] Lift liftPrefab;

    public Transform player;
    public readonly List<MapNode> rooms = new List<MapNode>();
    public readonly Dictionary<Vector2Int, MapNode> grid = new Dictionary<Vector2Int, MapNode>();
    public Room Current { get; private set; }
    public event Action Changed;

    Transform root;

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
        root = new GameObject(fd.title).transform;
        root.SetParent(transform, false);

        var rng = new System.Random(seed);
        var layout = Layout.Make(rng.Next(fd.roomCount.x, fd.roomCount.y + 1), rng, fd.bigRooms);
        var presets = fd.presets.Where(p => p).ToList();

        foreach (var n in layout)
        {
            rooms.Add(n);
            foreach (var c in n.cells) grid[c] = n;
            var pos = new Vector3(n.pos.x * Room.Size.x, n.pos.y * Room.Size.y, 0);
            var span = n.Span;

            Room prefab = null;
            if (n.kind == RoomKind.Boss) prefab = fd.bossRoom;
            else if (n.kind == RoomKind.Fight && rng.NextDouble() < fd.presetChance)
            {
                var fits = presets.Where(p => p.span == span && n.cells.Count == span.x * span.y).ToList();
                if (fits.Count > 0)
                {
                    prefab = fits[rng.Next(fits.Count)];
                    presets.Remove(prefab);
                }
            }

            Room r;
            RoomStyle st = null;
            List<Vector2Int> cells = null;
            if (prefab)
            {
                r = Instantiate(prefab, pos, Quaternion.identity, root);
            }
            else
            {
                r = Room.Blank("room", root, span, n.cells.Select(c => c - n.pos));
                r.transform.position = pos;
                st = n.kind == RoomKind.Start && fd.startStyle ? fd.startStyle : fd.PickStyle(n.Doors, rng);
                if (!st)
                {
                    Debug.LogError(fd.name + " has no room styles", fd);
                    return;
                }
                var exits = n.links.Select(l => (l.cell - n.pos, l.side)).ToList();
                cells = Painter.Paint(r, st, exits, rng, keepCenter: n.kind != RoomKind.Fight);
            }

            r.name = $"{n.kind} {n.pos} {span.x}x{span.y} {(prefab ? prefab.name : st.name)}";
            int budget = Mathf.RoundToInt(fd.BudgetFor(n.depth) * (1 + 0.5f * (n.cells.Count - 1)));
            r.Setup(n, fd, budget, new System.Random(rng.Next()), cells);
            r.OnCleared += Cleared;
        }

        var start = layout.First(n => n.kind == RoomKind.Start).room;
        if (player)
        {
            player.position = start.Center;
            if (player.TryGetComponent(out Rigidbody2D body)) body.linearVelocity = Vector2.zero;
        }
        Enter(start, true);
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
    }

    void Enter(Room r, bool snap)
    {
        if (Current) StartCoroutine(HideLater(Current));
        Current = r;
        r.Show(true);
        r.Node.Seen = true;
        foreach (var nb in r.Node.Neighbours) nb.Seen = true;
        if (cam) cam.Frame(r.Bounds, player, snap);
        Changed?.Invoke();
    }

    IEnumerator HideLater(Room r)
    {
        yield return new WaitForSecondsRealtime(0.5f);
        if (r && r != Current) r.Show(false);
    }

    void Cleared(Room r)
    {
        if (r.Node.kind == RoomKind.Boss && liftPrefab)
        {
            var at = r.liftPoint ? (Vector2)r.liftPoint.position : r.Center;
            Instantiate(liftPrefab, at, Quaternion.identity, r.transform);
        }
        Changed?.Invoke();
    }
}
