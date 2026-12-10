using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// An enemy that roams about, safe from damage. At a random moment it marks where the player is standing,
/// walks to that spot, stops, winds up, and hits the AttackZone in front of it. Then it goes back to roaming.
/// It never keeps following the player: the spot is marked once, so the player can dodge.
/// Which moments are safe from damage is set by the Invulnerability tickboxes (by default only the roaming and the walk to the spot).
/// Every value below can be tweaked in the Inspector.
/// </summary>
public class ConeEnemy : MeleeEnemyBase
{
    [Header("Roaming")]
    [SerializeField, Min(0f)] private float roamSpeed = 2f;
    [Tooltip("Each walk of the roam goes to a random spot up to this far from where the enemy stands.")]
    [SerializeField, Min(0.5f)] private float roamRadius = 4f;

    [Header("Picking the moment")]
    [Tooltip("It roams for a random time between these two values, then marks where the player is.")]
    [SerializeField, Min(0f)] private float minRoamTime = 2.5f;
    [SerializeField, Min(0f)] private float maxRoamTime = 5f;
    [Tooltip("It only marks the player if they are closer than this. Otherwise it roams for another random time.")]
    [SerializeField, Min(0f)] private float lockOnRange = 12f;

    [Header("Walk to the marked spot")]
    [SerializeField, Min(0f)] private float chargeSpeed = 5f;
    [Tooltip("It counts as arrived when it is this close to the marked spot.")]
    [SerializeField, Min(0.05f)] private float arriveDistance = 0.4f;
    [Tooltip("If the player is this close while it walks (centre to centre), it starts the wind-up at once. Keep it inside the reach of the Attack Zone.")]
    [SerializeField, Min(0.1f)] private float attackTriggerRange = 1.5f;
    [Tooltip("It gives up the walk after this many seconds, for example if something blocks the way.")]
    [SerializeField, Min(0.1f)] private float maxChargeTime = 3f;

    [Header("Events (hook up audio, VFX, animation)")]
    [Tooltip("Fires at the moment it marks the player and starts to walk to the spot.")]
    public UnityEvent onLockOn = new UnityEvent();

    private enum State { Roam, Charge }

    private State _state = State.Roam;
    private float _lockOnTime;
    private float _chargeEndTime;
    private Vector2 _chargePoint;
    private bool _wasAttacking;

    protected override bool InvulnerableWhileMovingByDefault => true;

    protected override void Awake()
    {
        base.Awake();
        EnterRoam();
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        maxRoamTime = Mathf.Max(maxRoamTime, minRoamTime);
    }

    protected override void Tick()
    {
        // While winding up, hitting or recovering, the attack code is in charge.
        if (RunAttack())
        {
            _wasAttacking = true;
            return;
        }

        // The attack has just finished: start a fresh roam with a new random time.
        if (_wasAttacking)
        {
            _wasAttacking = false;
            EnterRoam();
        }

        if (_state == State.Roam) TickRoam();
        else TickCharge();
    }

    private void TickRoam()
    {
        if (Time.time >= _lockOnTime)
        {
            if (HasTarget && DistanceToTarget() <= lockOnRange)
            {
                StartCharge();
                return;
            }

            ScheduleLockOn();   // nobody close enough, so roam for another random time
        }

        Wander(transform.position, roamRadius, roamSpeed);
    }

    private void StartCharge()
    {
        _state = State.Charge;
        _chargePoint = target.position;   // marked now, and never updated, so the player can dodge
        _chargeEndTime = Time.time + maxChargeTime;
        Sfx.Play(s => s.charge);
        onLockOn.Invoke();
    }

    private void TickCharge()
    {
        bool playerClose = HasTarget && DistanceToTarget() <= attackTriggerRange;
        bool arrived = MoveToward(_chargePoint, chargeSpeed, arriveDistance);

        if (playerClose || arrived)
        {
            // Face the player if they are still around, otherwise carry on the way it was running.
            Vector2 facing = HasTarget ? DirectionToTarget() : Facing;

            if (CanAttack) BeginAttack(facing);
            else EnterRoam();
            return;
        }

        if (Time.time >= _chargeEndTime) EnterRoam();   // gave up
    }

    private void EnterRoam()
    {
        _state = State.Roam;
        ScheduleLockOn();
        RestartWander();
    }

    private void ScheduleLockOn()
    {
        _lockOnTime = Time.time + Random.Range(minRoamTime, maxRoamTime);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, roamRadius);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, lockOnRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackTriggerRange);

        if (Application.isPlaying && _state == State.Charge)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(_chargePoint, arriveDistance);
        }
    }
}