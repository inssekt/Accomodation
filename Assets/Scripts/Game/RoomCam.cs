using UnityEngine;

public class RoomCam : MonoBehaviour
{
    [SerializeField] Camera cam;
    [SerializeField] float slide = 0.12f;
    [SerializeField] float pad = 0.1f;
    [Tooltip("pixels of screen height, and how many of them make one world unit")]
    [SerializeField] float screenHeight = 360, pixelsPerUnit = 64;

    Rect bounds;
    Transform follow;
    Vector2 vel;
    float zoom = 1;

    public Camera Cam => cam;

    void Awake()
    {
        if (!cam) cam = GetComponentInChildren<Camera>();
        cam.orthographic = true;
        bounds = new Rect(transform.position, Vector2.zero);
    }

    public void Frame(Rect room, Transform player, bool snap = false, float zoom = 1)
    {
        bounds = room;
        this.zoom = zoom;
        follow = player;
        if (!snap) return;
        vel = Vector2.zero;
        Fit();
        var p = Target();
        transform.position = new Vector3(p.x, p.y, transform.position.z);
    }

    void Fit()
    {
        var size = Room.Size;
        cam.orthographicSize = Mathf.Min(screenHeight * 0.5f / pixelsPerUnit * zoom, Mathf.Max(size.y * 0.5f, size.x * 0.5f / cam.aspect) + pad);
    }

    Vector2 Target()
    {
        var half = new Vector2(cam.orthographicSize * cam.aspect, cam.orthographicSize);
        var p = follow && zoom <= 1 ? (Vector2)follow.position : bounds.center;
        float x = bounds.width <= half.x * 2 ? bounds.center.x : Mathf.Clamp(p.x, bounds.xMin + half.x, bounds.xMax - half.x);
        float y = bounds.height <= half.y * 2 ? bounds.center.y : Mathf.Clamp(p.y, bounds.yMin + half.y, bounds.yMax - half.y);
        return new Vector2(x, y);
    }

    void LateUpdate()
    {
        Fit();
        var p = Vector2.SmoothDamp(transform.position, Target(), ref vel, slide, Mathf.Infinity, Time.unscaledDeltaTime);
        transform.position = new Vector3(p.x, p.y, transform.position.z);
    }
}
