using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class Minimap : MonoBehaviour
{
    [SerializeField] Dungeon dungeon;
    [SerializeField] RectTransform content;
    [SerializeField] Vector2 cell = new Vector2(32, 20);
    [SerializeField] float gap = 4;
    [SerializeField] float bigScale = 2.5f;
    [SerializeField] Color here = Color.white;
    [SerializeField] Color been = new Color(0.55f, 0.55f, 0.6f);
    [SerializeField] Color unknown = new Color(0.2f, 0.2f, 0.25f, 0.85f);
    [SerializeField] Color boss = new Color(0.9f, 0.15f, 0.15f);
    [SerializeField] Color lift = new Color(0.3f, 0.85f, 1f);
    [SerializeField] Color stash = new Color(1f, 0.8f, 0.2f);

    RectTransform frame;
    Vector2 smallAnchor, smallPivot, smallPos, smallSize;
    bool big;
    Vector2Int lastCell;

    void Awake()
    {
        frame = (RectTransform)transform;
        smallAnchor = frame.anchorMin;
        smallPivot = frame.pivot;
        smallPos = frame.anchoredPosition;
        smallSize = frame.sizeDelta;
    }

    void OnEnable() => dungeon.Changed += Redraw;
    void OnDisable() => dungeon.Changed -= Redraw;

    void Update()
    {
        var cur = dungeon.Current ? dungeon.Current.Node : null;
        if (cur != null && PlayerCell(cur) != lastCell)
        {
            lastCell = PlayerCell(cur);
            Redraw();
        }

        var kb = Keyboard.current;
        bool want = (kb != null && kb.tabKey.isPressed) || (Gamepad.current != null && Gamepad.current.selectButton.isPressed);
        if (want == big) return;
        big = want;

        frame.anchorMin = frame.anchorMax = big ? Vector2.one * 0.5f : smallAnchor;
        frame.pivot = big ? Vector2.one * 0.5f : smallPivot;
        frame.anchoredPosition = big ? Vector2.zero : smallPos;
        frame.sizeDelta = big ? smallSize * bigScale : smallSize;
        content.localScale = Vector3.one * (big ? bigScale * 0.8f : 1f);
        Redraw();
    }

    void Redraw()
    {
        for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);

        var cur = dungeon.Current ? dungeon.Current.Node : null;
        foreach (var n in dungeon.rooms)
        {
            bool went = n.room && n.room.Visited;
            if (!went && !n.Seen) continue;
            var col = n == cur ? here : went ? been : unknown;
            foreach (var c in n.cells)
            {
                bool r = n.cells.Contains(c + Vector2Int.right), u = n.cells.Contains(c + Vector2Int.up);
                var size = cell + new Vector2(r ? gap : 0, u ? gap : 0);
                Box(Pos(c) + new Vector2(r ? gap : 0, u ? gap : 0) * 0.5f, size, col);
            }
            if (n.kind == RoomKind.Boss) Box(Pos(n.pos), cell * 0.45f, boss);
            if (n.kind == RoomKind.Lift) Box(Pos(n.pos), cell * 0.45f, lift);
            if (n.kind == RoomKind.Stash) Box(Pos(n.pos), cell * 0.45f, stash);
        }
        if (cur != null) content.anchoredPosition = -Pos(PlayerCell(cur)) * content.localScale.x;
    }

    Vector2Int PlayerCell(MapNode n)
    {
        if (!dungeon.player) return n.pos;
        var p = dungeon.player.position;
        var g = new Vector2Int(Mathf.FloorToInt(p.x / Room.Size.x), Mathf.FloorToInt(p.y / Room.Size.y));
        return n.cells.Contains(g) ? g : n.pos;
    }

    Vector2 Pos(Vector2Int p) => new Vector2(p.x * (cell.x + gap), p.y * (cell.y + gap));

    void Box(Vector2 at, Vector2 size, Color c)
    {
        var go = new GameObject("room", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(content, false);
        var r = (RectTransform)go.transform;
        r.sizeDelta = size;
        r.anchoredPosition = at;
        var img = go.GetComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
    }
}
