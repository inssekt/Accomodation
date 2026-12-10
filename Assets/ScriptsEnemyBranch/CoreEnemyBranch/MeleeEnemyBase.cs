using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Shared code for enemies that walk about and attack with an AttackZone.
/// It gives a child class three things:
///   Movement:  MoveToward() walks to a spot, Wander() walks between random spots, Stop() stands still.
///   Attacking: BeginAttack() starts a wind-up, a strike and a recovery. RunAttack() carries it out.
///   Invulnerability: tickboxes choose which moments of the enemy's behaviour make it immune to damage.
/// A child class writes only its decisions in Tick(), and starts it with:  if (RunAttack()) return;
/// If a child class overrides Awake() or OnValidate(), it must call the base version first.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(AttackZone))]
public abstract class MeleeEnemyBase : EnemyBase
{
    [Header("Wandering")]
    [Tooltip("At the end of each walk it stands still for a random time between these two values.")]
    [SerializeField, Min(0f)] private float minPause = 0.3f;
    [SerializeField, Min(0f)] private float maxPause = 1f;
    [Tooltip("Set this to the Walls layer. The enemy only picks a spot when the walk to it is clear of walls.")]
    [SerializeField] private LayerMask wallLayers;
    [Tooltip("About the radius of this enemy's collider. Used to check that the walk is clear.")]
    [SerializeField, Min(0f)] private float bodyRadius = 0.4f;

    [Header("Attack")]
    [Tooltip("The zone that does the damage. Found on this object automatically if left empty.")]
    [SerializeField] private AttackZone attackZone;
    [Tooltip("Seconds it stands still showing the warning before the strike.")]
    [SerializeField, Min(0f)] private float windupTime = 0.6f;
    [Tooltip("Seconds it stands still after the strike.")]
    [SerializeField, Min(0f)] private float recoverTime = 0.3f;
    [Tooltip("Seconds after an attack before it is allowed to start another.")]
    [SerializeField, Min(0f)] private float attackCooldown = 1f;
    [Tooltip("Ticked = it keeps turning to face the player during the wind-up. Unticked = it locks its aim when the wind-up starts, so the player can sidestep.")]
    [SerializeField] private bool keepAimingDuringWindup = false;

    [Header("Invulnerability (ticked = hits do nothing at that moment)")]
    [Tooltip("While walking, wandering, charging or standing between walks. Everything except the attack itself.")]
    [SerializeField] private bool invulnerableWhileMoving = false;
    [SerializeField] private bool invulnerableDuringWindup = false;
    [SerializeField] private bool invulnerableDuringAttack = false;
    [SerializeField] private bool invulnerableDuringRecover = false;

    [Header("Placeholder colours (set both to white when real art is in)")]
    [Tooltip("The sprite's colour while it is invulnerable.")]
    [SerializeField] private Color invulnerableColor = new Color(0.45f, 0.65f, 1f);
    [Tooltip("The sprite's colour during the wind-up, when it is not invulnerable.")]
    [SerializeField] private Color windupColor = new Color(1f, 0.4f, 0.3f);

    [Header("Events (hook up audio, VFX, animation)")]
    public UnityEvent onWindup = new UnityEvent();
    [Tooltip("Fires when the strike starts.")]
    public UnityEvent onAttack = new UnityEvent();
    public UnityEvent onRecover = new UnityEvent();
    public UnityEvent onBecameInvulnerable = new UnityEvent();
    public UnityEvent onBecameVulnerable = new UnityEvent();

    protected enum AttackPhase { None, WindUp, Attack, Recover }

    private const float MinWalkDistance = 0.5f;
    private const int PickTries = 8;

    protected Rigidbody2D body;

    private AttackPhase _phase = AttackPhase.None;
    private float _phaseEndTime;
    private float _nextAttackTime;
    private Vector2 _facing = Vector2.right;
    private Vector2 _desiredVelocity;

    private bool _wanderPaused = true;
    private float _wanderPauseEnd;
    private float _wanderWalkEnd;
    private Vector2 _wanderPoint;

    /// <summary>Which part of an attack the enemy is in. None means it is not attacking.</summary>
    protected AttackPhase Phase => _phase;

    /// <summary>The direction the enemy last walked or aimed in.</summary>
    protected Vector2 Facing => _facing;

    /// <summary>True when the enemy is allowed to start an attack right now.</summary>
    protected bool CanAttack => attackZone != null && health.IsAlive && _phase == AttackPhase.None && Time.time >= _nextAttackTime;

    /// <summary>A child class returns true here to have Invulnerable While Moving ticked when the component is added.</summary>
    protected virtual bool InvulnerableWhileMovingByDefault => false;

    protected override void Awake()
    {
        base.Awake();

        body = GetComponent<Rigidbody2D>();

        if (attackZone == null) attackZone = GetComponent<AttackZone>();
        if (attackZone == null)
            Debug.LogError($"{name}: no Attack Zone found. Choose Add Component > Attack Zone on this object.", this);

        ApplyVulnerability(false);
        ApplyTint();
    }

    // Runs in the editor when the component is added, and from the three-dot menu > Reset.
    protected virtual void Reset()
    {
        invulnerableWhileMoving = InvulnerableWhileMovingByDefault;
    }

    protected virtual void OnValidate()
    {
        maxPause = Mathf.Max(maxPause, minPause);
    }

    private void FixedUpdate()
    {
        if (!health.IsAlive) return;
        body.linearVelocity = _desiredVelocity;
    }

    // ---------- Movement ----------

    protected void Stop()
    {
        _desiredVelocity = Vector2.zero;
    }

    /// <summary>Walks towards a spot. Returns true once it is within arriveDistance, and stands still.</summary>
    protected bool MoveToward(Vector2 point, float speed, float arriveDistance)
    {
        Vector2 toPoint = point - (Vector2)transform.position;
        float distance = toPoint.magnitude;

        if (distance <= arriveDistance)
        {
            _desiredVelocity = Vector2.zero;
            return true;
        }

        Vector2 direction = toPoint / distance;
        _desiredVelocity = direction * speed;
        _facing = direction;
        return false;
    }

    /// <summary>
    /// Walks to a random spot within radius of center, stands still for a moment, then picks another.
    /// Call it every frame while the enemy should be wandering.
    /// </summary>
    protected void Wander(Vector2 center, float radius, float speed)
    {
        if (_wanderPaused)
        {
            Stop();
            if (Time.time < _wanderPauseEnd) return;

            if (TryPickPoint(center, radius, out _wanderPoint))
            {
                _wanderPaused = false;

                // If a wall or another body holds it up, it gives up this walk after a while.
                float walkTime = Vector2.Distance(transform.position, _wanderPoint) / Mathf.Max(speed, 0.01f);
                _wanderWalkEnd = Time.time + walkTime * 1.5f + 0.5f;
            }
            else
            {
                _wanderPauseEnd = Time.time + 0.3f;   // nowhere clear to go, so try again shortly
            }

            return;
        }

        bool arrived = MoveToward(_wanderPoint, speed, 0.2f);
        if (arrived || Time.time >= _wanderWalkEnd)
        {
            Stop();
            _wanderPaused = true;
            _wanderPauseEnd = Time.time + Random.Range(minPause, maxPause);
        }
    }

    /// <summary>Makes the next call to Wander pick a fresh spot straight away.</summary>
    protected void RestartWander()
    {
        _wanderPaused = true;
        _wanderPauseEnd = Time.time;
    }

    private bool TryPickPoint(Vector2 center, float radius, out Vector2 point)
    {
        Vector2 from = transform.position;

        for (int i = 0; i < PickTries; i++)
        {
            Vector2 candidate = center + Random.insideUnitCircle * radius;
            Vector2 path = candidate - from;
            float distance = path.magnitude;
            if (distance < MinWalkDistance) continue;

            bool blocked = wallLayers.value != 0
                && Physics2D.CircleCast(from, bodyRadius, path / distance, distance, wallLayers).collider != null;
            if (blocked) continue;

            point = candidate;
            return true;
        }

        point = from;
        return false;
    }

    protected float DistanceToTarget()
    {
        return Vector2.Distance(transform.position, target.position);
    }

    protected Vector2 DirectionToTarget()
    {
        if (target == null) return _facing;

        Vector2 toTarget = (Vector2)target.position - (Vector2)transform.position;
        return toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : _facing;
    }

    // ---------- Attacking ----------

    protected virtual System.Func<SoundBank, Sound> StrikeSound => s => s.strike;

    /// <summary>Stops walking and starts the wind-up. facing is the way the attack will point.</summary>
    protected void BeginAttack(Vector2 facing)
    {
        if (!CanAttack) return;

        if (facing.sqrMagnitude > 0.0001f) _facing = facing.normalized;

        Stop();
        _phaseEndTime = Time.time + windupTime;
        SetPhase(AttackPhase.WindUp);
        attackZone.ShowTelegraph(_facing);
        Sfx.Play(s => s.windup);
        onWindup.Invoke();
    }

    /// <summary>
    /// Carries out the wind-up, the strike and the recovery. Call it at the top of Tick().
    /// It returns true while an attack is going on, so Tick() should return straight away.
    /// </summary>
    protected bool RunAttack()
    {
        switch (_phase)
        {
            case AttackPhase.WindUp:
                if (keepAimingDuringWindup && HasTarget)
                {
                    _facing = DirectionToTarget();
                    attackZone.ShowTelegraph(_facing);
                }

                if (Time.time >= _phaseEndTime)
                {
                    SetPhase(AttackPhase.Attack);
                    attackZone.Strike(_facing);
                    Sfx.Play(StrikeSound);
                    onAttack.Invoke();
                }
                return true;

            case AttackPhase.Attack:
                if (!attackZone.IsStriking)
                {
                    _phaseEndTime = Time.time + recoverTime;
                    SetPhase(AttackPhase.Recover);
                    onRecover.Invoke();
                }
                return true;

            case AttackPhase.Recover:
                if (Time.time < _phaseEndTime) return true;

                _nextAttackTime = Time.time + attackCooldown;
                SetPhase(AttackPhase.None);
                return false;

            default:
                return false;
        }
    }

    // ---------- Invulnerability and colour ----------

    private void SetPhase(AttackPhase next)
    {
        _phase = next;
        ApplyVulnerability(true);
        ApplyTint();
    }

    private bool WantsInvulnerable()
    {
        switch (_phase)
        {
            case AttackPhase.WindUp: return invulnerableDuringWindup;
            case AttackPhase.Attack: return invulnerableDuringAttack;
            case AttackPhase.Recover: return invulnerableDuringRecover;
            default: return invulnerableWhileMoving;
        }
    }

    private void ApplyVulnerability(bool announce)
    {
        bool wanted = WantsInvulnerable();
        if (health.Invulnerable == wanted) return;

        health.Invulnerable = wanted;
        if (!announce) return;

        if (wanted) onBecameInvulnerable.Invoke();
        else onBecameVulnerable.Invoke();
    }

    private void ApplyTint()
    {
        if (health.Invulnerable) SetTint(invulnerableColor);
        else if (_phase == AttackPhase.WindUp) SetTint(windupColor);
        else ClearTint();
    }
}