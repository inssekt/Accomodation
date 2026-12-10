using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Rigidbody2D))]
public class ShootingEnemy : EnemyBase
{
    [SerializeField] float detectionRange = 16f;
    [SerializeField] LayerMask sightBlockers;

    [SerializeField] float fireInterval = 1.4f;
    [SerializeField] float windupTime = 0.35f;
    [SerializeField] Color windupColor = new(1f, 0.6f, 0.2f);

    [SerializeField] EnemyProjectile projectilePrefab;
    [SerializeField] float damage = 10f;
    [SerializeField] float projectileSpeed = 6.5f;
    [SerializeField] float projectileLifetime = 4f;

    [Tooltip("1 = single shot, 3 + spread = fan, 8 + 360 = ring")]
    [SerializeField, Min(1)] int projectilesPerShot = 1;
    [SerializeField, Range(0f, 360f)] float spreadAngle = 0f;
    [SerializeField] bool aimAtPlayer = true;
    [SerializeField] float fixedAngle = 0f;
    [SerializeField] float spinPerShot = 0f;
    [Tooltip("0 = aim where the player is, 1 = aim where they'll be")]
    [SerializeField, Range(0, 1)] float lead = 0.5f;

    [SerializeField] float moveSpeed = 1.8f;
    [SerializeField] float keepAway = 3.5f;
    [SerializeField] float pauseAfterShot = 0.25f;

    public UnityEvent onWindup = new();
    public UnityEvent onFire = new();

    Rigidbody2D body, targetBody;
    Vector2 velocity;
    float nextShot, fireAt = -1, holdUntil, strafe = 1, nextFlip, angle, stuckFor;

    protected override void Awake()
    {
        base.Awake();
        body = GetComponent<Rigidbody2D>();
        angle = fixedAngle;
        nextShot = Time.time + Random.Range(0.6f, 1.5f);
        if (sightBlockers == 0) sightBlockers = LayerMask.GetMask("Walls");
    }

    protected override void Tick()
    {
        if (!HasTarget) { velocity = Vector2.zero; return; }
        if (!targetBody) targetBody = target.GetComponent<Rigidbody2D>();

        Vector2 to = target.position - transform.position;
        float distance = to.magnitude;
        Vector2 dir = to / Mathf.Max(distance, 0.001f);
        bool sees = distance < detectionRange && !Physics2D.Linecast(transform.position, target.position, sightBlockers);

        if (fireAt >= 0)
        {
            velocity = Vector2.zero;
            if (!sees) { fireAt = -1; ClearTint(); }
            else if (Time.time >= fireAt) Fire();
            return;
        }
        if (sees && Time.time >= nextShot)
        {
            fireAt = Time.time + windupTime;
            SetTint(windupColor);
            onWindup.Invoke();
            return;
        }

        if (Time.time < holdUntil) { velocity = Vector2.zero; return; }
        if (!sees) { velocity = dir * moveSpeed; return; }

        if (Time.time >= nextFlip || stuckFor > 0.4f)
        {
            strafe = -strafe;
            stuckFor = 0;
            nextFlip = Time.time + Random.Range(1.2f, 2.6f);
        }
        float push = Mathf.Clamp(distance - keepAway, -1f, 1f);
        velocity = (dir * push + new Vector2(-dir.y, dir.x) * strafe * 0.8f).normalized * moveSpeed;
    }

    void FixedUpdate()
    {
        if (!health.IsAlive) return;
        stuckFor = velocity.sqrMagnitude > 0.1f && body.linearVelocity.sqrMagnitude < velocity.sqrMagnitude * 0.1f ? stuckFor + Time.fixedDeltaTime : 0;
        body.linearVelocity = velocity;
    }

    void Fire()
    {
        fireAt = -1;
        ClearTint();
        nextShot = Time.time + fireInterval * Random.Range(0.85f, 1.15f);
        holdUntil = Time.time + pauseAfterShot;
        if (!projectilePrefab) return;

        Vector2 origin = transform.position;
        float baseAngle = angle;
        if (aimAtPlayer)
        {
            Vector2 at = target.position;
            if (targetBody) at += targetBody.linearVelocity * (Vector2.Distance(origin, at) / projectileSpeed) * lead;
            Vector2 to = at - origin;
            baseAngle = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
        }
        else angle += spinPerShot;

        bool ring = spreadAngle >= 360f;
        float step = projectilesPerShot == 1 ? 0f : spreadAngle / (ring ? projectilesPerShot : projectilesPerShot - 1);
        float start = projectilesPerShot == 1 || ring ? 0f : -spreadAngle * 0.5f;

        for (int i = 0; i < projectilesPerShot; i++)
        {
            float r = (baseAngle + start + step * i) * Mathf.Deg2Rad;
            Instantiate(projectilePrefab, origin, Quaternion.identity).Launch(new Vector2(Mathf.Cos(r), Mathf.Sin(r)), projectileSpeed, damage, projectileLifetime);
        }
        Sfx.Play(s => s.shoot);
        onFire.Invoke();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, keepAway);
    }
}
