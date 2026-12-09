using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A bullet. The shooter calls Launch() right after spawning it.
/// It flies in a straight line and damages the first thing with a Health it touches.
/// On a hit it stops, plays its "Hit" animation if it has an Animator, then removes itself.
/// /// Can be deflected by ParryProjectiles: after that it flies the new way (optionally homing
/// on a target) and no longer hurts the deflector.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class EnemyProjectile : MonoBehaviour
{
    [Header("Hit")]
    [Tooltip("Seconds the hit animation plays before the bullet is removed. Set it to the length of the hit clip. 0 = removed straight away.")]
    [SerializeField, Min(0f)] private float hitAnimationTime = 0f;

    [Header("Deflect")]
    [SerializeField] private bool tintWhenDeflected = true;
    [SerializeField] private Color deflectedColor = Color.cyan;
    [Tooltip("How fast a deflected bullet turns towards its lock-on target, in degrees per second. Higher = tighter homing.")]
    [SerializeField, Min(0f)] private float homingTurnSpeed = 720f;

    [Header("Events (hook up audio, VFX)")]
    public UnityEvent onHit = new UnityEvent();

    private static readonly int HitHash = Animator.StringToHash("Hit");
    public UnityEvent onDeflected = new UnityEvent();

    private Rigidbody2D _body;
    private Collider2D _collider;
    private Animator _animator;
    private float _damage;
    private float _expireTime;
    private bool _hasHit;
    private float _speed;
    private float _lifetime;
    private Transform _homingTarget;

    public bool IsDeflected { get; private set; }
    public bool HasHit => _hasHit;
    public Vector2 Velocity => _body.linearVelocity;

    private void Awake()
    {
        _body = GetComponent<Rigidbody2D>();
        _collider = GetComponent<Collider2D>();
        _animator = GetComponentInChildren<Animator>();

        _body.bodyType = RigidbodyType2D.Kinematic;
        _body.gravityScale = 0f;
        _collider.isTrigger = true;
    }

    //old code bottom ignore
    //public void Launch(Vector2 direction, float speed, float damage, float lifetime)
    //{
    //    _damage = damage;
    //    _expireTime = Time.time + lifetime;
    //    transform.right = direction;                // turn the sprite to face where it is going
    //    _body.linearVelocity = direction * speed;
    //}

    public void Launch(Vector2 direction, float speed, float damage, float lifetime)
    {
        _damage = damage;
        _speed = speed;
        _lifetime = lifetime;
        _expireTime = Time.time + lifetime;
        SetVelocity(direction);
    }

    /// <summary>
    /// Sends the bullet off in a new direction. If homingTarget is given, it keeps steering
    /// towards it. Returns false if it can't be deflected (already hit something, or already deflected).
    /// </summary>
    public bool Deflect(Vector2 newDirection, float speedMultiplier = 1.5f, float damageMultiplier = 1f, Transform homingTarget = null)
    {
        if (_hasHit || IsDeflected) return false;

        IsDeflected = true;
        _speed *= speedMultiplier;
        _damage *= damageMultiplier;
        _expireTime = Time.time + _lifetime;        // fresh lifetime so it can cross the room
        _homingTarget = homingTarget;
        SetVelocity(newDirection);

        if (tintWhenDeflected)
        {
            var sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.color = deflectedColor;
        }

        onDeflected.Invoke();
        return true;
    }

    private void SetVelocity(Vector2 direction)
    {
        direction.Normalize();
        transform.right = direction;                // turn the sprite to face where it is going
        _body.linearVelocity = direction * _speed;
    }

    private void Update()
    {
        if (_hasHit) return;

        if (Time.time >= _expireTime)
        {
            Destroy(gameObject);
            return;
        }

        // Steer towards the lock-on target. If it was destroyed, the bullet just keeps going straight.
        if (IsDeflected && _homingTarget != null) SteerTowardsTarget();
    }

    private void SteerTowardsTarget()
    {
        Vector2 current = _body.linearVelocity.normalized;
        Vector2 wanted = ((Vector2)_homingTarget.position - (Vector2)transform.position).normalized;
        float maxRadians = homingTurnSpeed * Mathf.Deg2Rad * Time.deltaTime;
        Vector3 steered = Vector3.RotateTowards(current, wanted, maxRadians, 0f);
        SetVelocity(steered);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (_hasHit) return;

        // A deflected bullet passes straight through whoever deflected it.
        if (IsDeflected && other.GetComponentInParent<ParryProjectiles>() != null) return;

        _hasHit = true;

        Health victim = other.GetComponentInParent<Health>();
        if (victim != null) victim.TakeDamage(_damage);
        Debug.Log($"{name} deflected:{IsDeflected} hit '{other.name}' (layer {LayerMask.LayerToName(other.gameObject.layer)}), Health found: {victim != null}, damage: {_damage}");

        _body.linearVelocity = Vector2.zero;
        _collider.enabled = false;

        if (_animator != null) _animator.SetTrigger(HitHash);
        onHit.Invoke();

        Destroy(gameObject, hitAnimationTime);
    }
}
