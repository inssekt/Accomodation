using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A damage zone that an enemy swings: a box in front of it, or a circle around it.
/// Put it on the enemy's root object. The enemy script calls ShowTelegraph() during the wind-up and Strike() for the swing.
/// During a strike it hurts every Health in Target Layers that is inside the shape, once each.
/// A strike is cancelled if the enemy dies, so a dead enemy never hurts anyone.
/// Everything about the zone is set in the Inspector, so any enemy can use any shape and size.
/// </summary>
public class AttackZone : MonoBehaviour
{
    public enum Shape { Box, Circle }

    [Header("Shape")]
    [Tooltip("Box = a rectangle pointing the way the enemy is facing. Circle = a round zone.")]
    [SerializeField] private Shape shape = Shape.Box;
    [Tooltip("How far in front of the enemy the middle of the shape sits. 0 centres it on the enemy, which is right for a circle all around it.")]
    [SerializeField] private float forwardOffset = 1f;
    [Tooltip("Box only. How far the box reaches along the way the enemy faces.")]
    [SerializeField, Min(0.1f)] private float boxLength = 1.2f;
    [Tooltip("Box only. How wide the box is, side to side.")]
    [SerializeField, Min(0.1f)] private float boxWidth = 1.4f;
    [Tooltip("Circle only. The radius of the zone.")]
    [SerializeField, Min(0.1f)] private float circleRadius = 1.8f;

    [Header("Damage")]
    [Tooltip("Set this to the Player layer.")]
    [SerializeField] private LayerMask targetLayers;
    [SerializeField, Min(0f)] private float damage = 15f;
    [Tooltip("How long the zone stays dangerous once the strike starts. Each target is hurt once per strike.")]
    [SerializeField, Min(0.02f)] private float activeTime = 0.25f;
    [Tooltip("Also stuns whatever it hits for this many seconds. 0 = no stun. The target needs a Stunnable.")]
    [SerializeField, Min(0f)] private float stunDuration = 0f;

    [Header("Placeholder warning shape (optional)")]
    [Tooltip("A Sprite Renderer on a child object. It shows the zone during the wind-up and the strike. Its sprite should be 1 unit across, like the Square and Circle placeholders. Leave empty for no warning shape.")]
    [SerializeField] private SpriteRenderer telegraph;
    [SerializeField] private Color windupColor = new Color(1f, 0.3f, 0.2f, 0.25f);
    [SerializeField] private Color strikeColor = new Color(1f, 0.2f, 0.1f, 0.6f);

    [Header("Events (hook up audio, VFX, animation)")]
    public UnityEvent onStrikeStarted = new UnityEvent();
    public UnityEvent onStrikeEnded = new UnityEvent();
    public UnityEvent<GameObject> onHit = new UnityEvent<GameObject>();

    private readonly HashSet<Health> _alreadyHit = new HashSet<Health>();
    private Health _ownHealth;
    private Vector2 _facing = Vector2.right;
    private float _strikeEndTime;

    /// <summary>True while the zone is dangerous.</summary>
    public bool IsStriking { get; private set; }

    private void Awake()
    {
        _ownHealth = GetComponentInParent<Health>();
        if (telegraph != null) telegraph.enabled = false;
    }

    private void OnEnable()
    {
        if (_ownHealth != null) _ownHealth.onDied.AddListener(Cancel);
    }

    private void OnDisable()
    {
        if (_ownHealth != null) _ownHealth.onDied.RemoveListener(Cancel);
    }

    /// <summary>Shows the warning shape in the wind-up colour. Call it again to turn the shape as the enemy turns.</summary>
    public void ShowTelegraph(Vector2 facing)
    {
        SetFacing(facing);
        DrawTelegraph(windupColor);
    }

    public void HideTelegraph()
    {
        if (telegraph != null) telegraph.enabled = false;
    }

    /// <summary>Starts the strike. facing is the direction the enemy is facing. A circle ignores it unless Forward Offset is above 0.</summary>
    public void Strike(Vector2 facing)
    {
        if (_ownHealth != null && !_ownHealth.IsAlive) return;

        SetFacing(facing);
        _alreadyHit.Clear();
        IsStriking = true;
        _strikeEndTime = Time.time + activeTime;

        DrawTelegraph(strikeColor);
        onStrikeStarted.Invoke();
        DealDamage();
    }

    /// <summary>Stops a strike or a wind-up at once, without the end event. Called automatically when the enemy dies.</summary>
    public void Cancel()
    {
        IsStriking = false;
        HideTelegraph();
    }

    private void Update()
    {
        if (!IsStriking) return;

        if (Time.time >= _strikeEndTime)
        {
            IsStriking = false;
            HideTelegraph();
            onStrikeEnded.Invoke();
            return;
        }

        DealDamage();
    }

    private void DealDamage()
    {
        Vector2 center = ShapeCenter();

        Collider2D[] hits = shape == Shape.Box
            ? Physics2D.OverlapBoxAll(center, new Vector2(boxLength, boxWidth), AngleOfFacing(), targetLayers)
            : Physics2D.OverlapCircleAll(center, circleRadius, targetLayers);

        foreach (Collider2D hit in hits)
        {
            Health victim = hit.GetComponentInParent<Health>();
            if (victim == null || victim == _ownHealth || !victim.IsAlive) continue;
            if (!_alreadyHit.Add(victim)) continue;   // each target is hurt once per strike

            // The blow travels from the enemy through the victim.
            Vector2 away = (Vector2)victim.transform.position - (Vector2)transform.position;
            Vector2 direction = away.sqrMagnitude > 0.0001f ? away.normalized : _facing;

            victim.TakeDamage(damage, direction);

            if (stunDuration > 0f)
            {
                Stunnable stunnable = victim.GetComponentInParent<Stunnable>();
                if (stunnable != null) stunnable.Stun(stunDuration);
            }

            onHit.Invoke(victim.gameObject);
        }
    }

    private void SetFacing(Vector2 facing)
    {
        if (facing.sqrMagnitude > 0.0001f) _facing = facing.normalized;
    }

    private Vector2 ShapeCenter()
    {
        return (Vector2)transform.position + _facing * forwardOffset;
    }

    private float AngleOfFacing()
    {
        return Mathf.Atan2(_facing.y, _facing.x) * Mathf.Rad2Deg;
    }

    private void DrawTelegraph(Color color)
    {
        if (telegraph == null) return;

        Transform t = telegraph.transform;
        Vector2 center = ShapeCenter();
        t.position = new Vector3(center.x, center.y, t.position.z);
        t.rotation = Quaternion.Euler(0f, 0f, shape == Shape.Box ? AngleOfFacing() : 0f);

        Vector2 size = shape == Shape.Box
            ? new Vector2(boxLength, boxWidth)
            : new Vector2(circleRadius * 2f, circleRadius * 2f);

        // A child's scale is multiplied by its parent's, so divide that out to get the size right in the world.
        Vector3 parentScale = t.parent != null ? t.parent.lossyScale : Vector3.one;
        float scaleX = Mathf.Max(Mathf.Abs(parentScale.x), 0.0001f);
        float scaleY = Mathf.Max(Mathf.Abs(parentScale.y), 0.0001f);
        t.localScale = new Vector3(size.x / scaleX, size.y / scaleY, 1f);

        telegraph.color = color;
        telegraph.enabled = true;
    }

    private void OnDrawGizmosSelected()
    {
        // In the editor the preview points to the right. In Play mode it follows the real facing.
        Vector2 facing = Application.isPlaying ? _facing : Vector2.right;
        Vector3 center = (Vector2)transform.position + facing * forwardOffset;

        Gizmos.color = Color.red;

        if (shape == Shape.Box)
        {
            float angle = Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg;
            Gizmos.matrix = Matrix4x4.TRS(center, Quaternion.Euler(0f, 0f, angle), Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(boxLength, boxWidth, 0.01f));
            Gizmos.matrix = Matrix4x4.identity;
        }
        else
        {
            Gizmos.DrawWireSphere(center, circleRadius);
        }
    }
}