using UnityEngine;

public class Door : MonoBehaviour
{
    static Sprite px;

    BoxCollider2D box;
    SpriteRenderer look;
    bool shut;

    public bool IsShut => shut;

    public static Door Make(Room room, RectInt gap, int side, RoomStyle st)
    {
        var go = new GameObject("door " + "NESW"[side]);
        go.transform.SetParent(room.transform, false);
        go.transform.localPosition = gap.center * Room.Cell;
        int layer = LayerMask.NameToLayer("Walls");
        if (layer >= 0) go.layer = layer;

        var d = go.AddComponent<Door>();
        d.box = go.AddComponent<BoxCollider2D>();
        d.box.size = (Vector2)gap.size * Room.Cell;

        var vis = new GameObject("look");
        vis.transform.SetParent(go.transform, false);
        d.look = vis.AddComponent<SpriteRenderer>();
        d.look.sortingOrder = 21;

        if (st && st.doorShut)
        {
            d.look.sprite = st.doorShut;
            var b = st.doorShut.bounds.size;
            bool sideways = side % 2 == 1;
            var want = sideways ? new Vector2(gap.size.y, gap.size.x) : (Vector2)gap.size;
            vis.transform.localScale = new Vector3(want.x * Room.Cell / b.x, want.y * Room.Cell / b.y, 1);
            if (sideways) vis.transform.localRotation = Quaternion.Euler(0, 0, 90);
        }
        else
        {
            if (!px) px = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f, 4);
            d.look.sprite = px;
            d.look.color = st ? st.doorTint : new Color(0.35f, 0.22f, 0.15f);
            vis.transform.localScale = d.box.size;
        }

        d.Shut(false);
        return d;
    }

    public void Shut(bool on)
    {
        shut = on;
        box.enabled = on;
        Refresh();
    }

    public void Refresh() => look.enabled = shut;
}
