
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
 
/// <summary>
/// A bare-bones top-down player for testing enemies and hazards.
/// Controls: WASD or arrow keys to move, left click to swing at the mouse.
/// Replace it with the team's real controller later. That controller needs a Health, a Stunnable,
/// and one rule: ignore input while Stunnable.IsStunned is true.
/// To make enemies fly away from a hit, the real attack must call TakeDamage(damage, direction)
/// with the direction from the player towards the enemy.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Health), typeof(Stunnable))]
public class TestPlayer : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Min(0f)] private float moveSpeed = 5f;
    [Tooltip("How fast the player slides to a stop while stunned. Lower = a longer slide.")]
    [SerializeField, Min(0f)] private float stunnedDeceleration = 15f;
 
    [Header("Attack (so you can kill enemies)")]
    [SerializeField, Min(0f)] private float attackDamage = 25f;
    [SerializeField, Min(0f)] private float attackReach = 0.9f;
    [SerializeField, Min(0.05f)] private float attackRadius = 0.7f;
    [SerializeField, Min(0f)] private float attackCooldown = 0.35f;
    [Tooltip("Set this to the Enemy layer.")]
    [SerializeField] private LayerMask enemyLayers;
 
    private Rigidbody2D _body;
    private Health _health;
    private Stunnable _stunnable;
    private Vector2 _moveInput;
    private Vector2 _facing = Vector2.down;
    private float _nextAttackTime;
    private GUIStyle _hudStyle;
    private PlayerLook _look;
    private PlayerStats _stats;
    private ParryProjectiles _parry;

    private void Awake()
    {
        _body = GetComponent<Rigidbody2D>();
        _health = GetComponent<Health>();
        _stunnable = GetComponent<Stunnable>();
        _look = GetComponent<PlayerLook>();
        _parry = GetComponent<ParryProjectiles>();

        _stats = GetComponent<PlayerStats>();
    }
 
    private void Update()
    {
        bool canAct = _health.IsAlive && !_stunnable.IsStunned;

        _moveInput = canAct ? Vector2.ClampMagnitude(ReadMove(), 1f) : Vector2.zero;
        if (_moveInput.sqrMagnitude > 0.01f) _facing = _moveInput.normalized;
        if (_look) _look.Move(_moveInput);
 
        if (canAct && AttackPressed() && Time.time >= _nextAttackTime) Attack();
    }
 
    private void FixedUpdate()
    {
        if (_health.IsAlive && !_stunnable.IsStunned)
            _body.linearVelocity = _moveInput * moveSpeed * (_stats ? _stats.speedMult : 1f);
        else
            _body.linearVelocity = Vector2.MoveTowards(_body.linearVelocity, Vector2.zero, stunnedDeceleration * Time.fixedDeltaTime);
    }
 
    private void Attack()
    {
        _nextAttackTime = Time.time + attackCooldown;
        Vector2 aim = Aim();
        if (_look) _look.Swing(aim);
        if (_parry) _parry.Swing(aim, attackReach, attackRadius + 0.2f);
        Sfx.Play(s => s.swing);
 
        Vector2 center = (Vector2)transform.position + aim * attackReach;
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(center, attackRadius, enemyLayers))
        {
            Health victim = hit.GetComponentInParent<Health>();
            if (victim == null) continue;
 
            // The blow travels from the player through the enemy. A dying enemy is flung this way.
            Vector2 away = (Vector2)victim.transform.position - (Vector2)transform.position;
            Vector2 direction = away.sqrMagnitude > 0.0001f ? away.normalized : aim;
 
            victim.TakeDamage(attackDamage, direction);
        }
    }
 
    private static Vector2 ReadMove()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return Vector2.zero;
 
        float x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f)
                - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
        float y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f)
                - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
        return new Vector2(x, y);
#else
        return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
    }
 
    private Vector2 Aim()
    {
        Camera cam = Camera.main;
        if (cam == null) return _facing;
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current == null) return _facing;
        Vector2 screen = Mouse.current.position.ReadValue();
#else
        Vector2 screen = Input.mousePosition;
#endif
        Vector2 away = (Vector2)cam.ScreenToWorldPoint(screen) - (Vector2)transform.position;
        return away.sqrMagnitude > 0.0001f ? away.normalized : _facing;
    }

    private static bool AttackPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }
 
    private void OnGUI()
    {
        _hudStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white }
        };
 
        string status = !_health.IsAlive ? "DEAD"
            : _stunnable.IsStunned ? $"STUNNED {_stunnable.TimeRemaining:0.0}s"
            : "OK";
 
        GUI.Label(new Rect(12f, 10f, 500f, 30f), $"HP {_health.Current:0} / {_health.Max:0}    {status}", _hudStyle);
    }
 
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere((Vector2)transform.position + _facing * attackReach, attackRadius);
    }
}
 