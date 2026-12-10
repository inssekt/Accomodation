using UnityEngine;

/// <summary>
/// A slow enemy that patrols an area. When the player comes close it stops, winds up, and hits its AttackZone.
/// Set the AttackZone to a Circle with Forward Offset 0 for a stomp all around it.
/// It can also be set to chase the player when it spots them, but only inside its own area.
/// Every value below can be tweaked in the Inspector.
/// </summary>
public class StompEnemy : MeleeEnemyBase
{
    [Header("Patrol area")]
    [Tooltip("The middle of the patrol area. Leave empty to patrol around the spot where this enemy starts.")]
    [SerializeField] private Transform patrolCenter;
    [Tooltip("It walks to random spots within this distance of the middle.")]
    [SerializeField, Min(0.5f)] private float patrolRadius = 5f;
    [SerializeField, Min(0f)] private float patrolSpeed = 1.2f;

    [Header("Attack trigger")]
    [Tooltip("It starts the wind-up when the player is closer than this (centre to centre). Keep it a little under the radius of the Attack Zone, so the player is inside it.")]
    [SerializeField, Min(0.1f)] private float attackTriggerRange = 1.6f;

    [Header("Chasing (optional)")]
    [Tooltip("Ticked = it walks towards the player when it spots them. Unticked = it only ever patrols and attacks what comes close.")]
    [SerializeField] private bool chaseWhenSpotted = false;
    [SerializeField, Min(0f)] private float spotRange = 6f;
    [SerializeField, Min(0f)] private float chaseSpeed = 1.8f;
    [Tooltip("It only chases while the player is within this distance of the middle of its area, so it never leaves for good.")]
    [SerializeField, Min(0.5f)] private float leashRadius = 7f;

    private Vector2 _startPosition;

    private Vector2 Home => patrolCenter != null ? (Vector2)patrolCenter.position : _startPosition;

    private void Start()
    {
        _startPosition = transform.position;
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        leashRadius = Mathf.Max(leashRadius, patrolRadius);
    }

    protected override System.Func<SoundBank, Sound> StrikeSound => s => s.stomp;

    protected override void Tick()
    {
        // While winding up, hitting or recovering, the attack code is in charge.
        if (RunAttack()) return;

        if (HasTarget)
        {
            float distance = DistanceToTarget();

            if (CanAttack && distance <= attackTriggerRange)
            {
                BeginAttack(DirectionToTarget());
                return;
            }

            bool spotted = chaseWhenSpotted
                && distance <= spotRange
                && Vector2.Distance(Home, target.position) <= leashRadius;

            if (spotted)
            {
                // Stops just inside attack range instead of pushing into the player.
                MoveToward(target.position, chaseSpeed, attackTriggerRange * 0.9f);
                return;
            }
        }

        Wander(Home, patrolRadius, patrolSpeed);
    }

    private void OnDrawGizmosSelected()
    {
        Vector2 home = Application.isPlaying
            ? Home
            : (patrolCenter != null ? (Vector2)patrolCenter.position : (Vector2)transform.position);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(home, patrolRadius);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackTriggerRange);

        if (chaseWhenSpotted)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, spotRange);

            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(home, leashRadius);
        }
    }
}