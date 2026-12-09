using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Rigidbody2D))]
public class MeleeEnemy : EnemyBase
{
    [SerializeField] float aggroRange = 14f;
    [SerializeField] float runSpeed = 2.8f;
    [SerializeField] float strafeSpeed = 2.2f;
    [SerializeField] float lungeRange = 2.6f;
    [SerializeField] float lungeCooldown = 1.1f;
    [SerializeField] float windupTime = 0.3f;
    [SerializeField] Color windupColor = new(1f, 0.4f, 0.3f);
    [SerializeField] float lungeSpeed = 11f;
    [SerializeField] float lungeTime = 0.28f;
    [SerializeField] float hitRange = 0.55f;
    [SerializeField] float damage = 15f;
    [SerializeField] float recoverTime = 0.45f;

    public UnityEvent onWindup = new();
    public UnityEvent onAttack = new();

    enum State { Idle, Chase, WindUp, Lunge, Recover }

    Rigidbody2D body;
    State state;
    float until, nextLunge, strafe = 1, nextFlip;
    Vector2 dash, velocity;
    bool hit;

    protected override void Awake()
    {
        base.Awake();
        body = GetComponent<Rigidbody2D>();
        nextLunge = Time.time + Random.Range(0.4f, 1.2f);
    }

    protected override void Tick()
    {
        if (!HasTarget) { Go(State.Idle); return; }

        Vector2 to = target.position - transform.position;
        float distance = to.magnitude;
        Vector2 dir = to / Mathf.Max(distance, 0.001f);

        switch (state)
        {
            case State.Idle:
                velocity = Vector2.zero;
                if (distance < aggroRange) Go(State.Chase);
                break;

            case State.Chase:
                if (distance < lungeRange && Time.time >= nextLunge) { Go(State.WindUp); break; }
                if (Time.time >= nextFlip) { strafe = -strafe; nextFlip = Time.time + Random.Range(0.8f, 1.6f); }
                velocity = distance > lungeRange * 0.8f
                    ? (dir + new Vector2(-dir.y, dir.x) * strafe * 0.35f).normalized * runSpeed
                    : new Vector2(-dir.y, dir.x) * strafe * strafeSpeed;
                break;

            case State.WindUp:
                velocity = -dir * 0.6f;
                if (Time.time >= until) { dash = dir; Go(State.Lunge); }
                break;

            case State.Lunge:
                if (!hit && distance < hitRange)
                {
                    hit = true;
                    targetHealth.TakeDamage(damage, dash);
                }
                if (Time.time >= until) Go(State.Recover);
                break;

            case State.Recover:
                velocity = Vector2.MoveTowards(velocity, Vector2.zero, 30f * Time.deltaTime);
                if (Time.time >= until) Go(State.Chase);
                break;
        }
    }

    void FixedUpdate()
    {
        if (health.IsAlive) body.linearVelocity = velocity;
    }

    void OnCollisionEnter2D(Collision2D other)
    {
        if (state == State.Lunge && other.collider.GetComponentInParent<Health>() != targetHealth) until = Time.time;
    }

    void Go(State next)
    {
        if (state == next) return;
        state = next;
        ClearTint();
        switch (next)
        {
            case State.WindUp:
                until = Time.time + windupTime;
                SetTint(windupColor);
                onWindup.Invoke();
                break;
            case State.Lunge:
                velocity = dash * lungeSpeed;
                until = Time.time + lungeTime;
                hit = false;
                onAttack.Invoke();
                break;
            case State.Recover:
                until = Time.time + recoverTime;
                nextLunge = Time.time + recoverTime + lungeCooldown * Random.Range(0.8f, 1.3f);
                break;
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, aggroRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, lungeRange);
    }
}
