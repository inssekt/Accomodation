using UnityEngine;
using UnityEngine.Events;
 
/// <summary>
/// A bullet. The shooter calls Launch() right after spawning it.
/// It flies in a straight line and damages the first thing with a Health it touches.
/// It flies straight through living enemies (Hurt Enemies is off), so enemies never shoot each other.
/// On a hit it stops, plays its "Hit" animation if it has an Animator, then removes itself.
/// The hit animation keeps playing while the game is frozen by Hit Stop (Play During Freeze).
/// /// Can be deflected by ParryProjectiles: after that it flies the new way (optionally homing
/// on a target) and no longer hurts the deflector.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class EnemyProjectile : MonoBehaviour
{
    [Header("Targets")]
    [Tooltip("Off = the bullet flies straight through living enemies, including the one that fired it. Tick it only if you want friendly fire. The player, walls and bodies in flight stop it either way.")]
    [SerializeField] private bool hurtEnemies = false;
 
    [Header("Hit")]
    [Tooltip("Seconds the hit animation plays before the bullet is removed. Set it to the length of the hit clip. 0 = removed straight away.")]
    [SerializeField, Min(0f)] private float hitAnimationTime = 0f;
    [Tooltip("Ticked = the hit animation keeps playing while the game is frozen by Hit Stop. Unticked = it freezes with everything else.")]
    [SerializeField] private bool playDuringFreeze = true;
 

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
    private Vector2 _direction;
    private float _damage;
    private float _expireTime;
    private float _removeTime;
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
        _direction = direction;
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
        _direction = direction;
        transform.right = direction;                // turn the sprite to face where it is going
        _body.linearVelocity = direction * _speed;
    }
 
    private void Update()
    {
        if (_hasHit)
        {
            // Uses the same clock as the animation, so the bullet is removed when its animation has finished.
            // Update still runs while the game is frozen.
            float now = playDuringFreeze ? Time.unscaledTime : Time.time;
            if (now >= _removeTime) Destroy(gameObject);
            return;
        }
 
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

        Health victim = other.GetComponentInParent<Health>();

        // Fly straight through living enemies. A dead body in flight is not counted, so it still blocks the bullet.
        // A deflected bullet is meant to hit them.
        if (!IsDeflected && !hurtEnemies && victim != null && victim.IsAlive && victim.GetComponent<EnemyBase>() != null) return;

        _hasHit = true;

        // Stop and start the hit animation first, so nothing that happens when the damage lands can skip it.
        _body.linearVelocity = Vector2.zero;
        _collider.enabled = false;
 
        if (_animator != null)
        {
            // An Animator normally follows game time, so a freeze frame would pause the splat.
            // Unscaled Time makes it follow real time instead, so it plays straight through the freeze.
            if (playDuringFreeze) _animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            _animator.SetTrigger(HitHash);
        }
 
        onHit.Invoke();
 
        _removeTime = (playDuringFreeze ? Time.unscaledTime : Time.time) + hitAnimationTime;
 
        if (victim != null) victim.TakeDamage(_damage, _direction);
        Debug.Log($"{name} deflected:{IsDeflected} hit '{other.name}' (layer {LayerMask.LayerToName(other.gameObject.layer)}), Health found: {victim != null}, damage: {_damage}");
    }
}
