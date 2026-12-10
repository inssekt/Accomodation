using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Put this on the player. Press the deflect key to open a short window in which
/// EnemyProjectiles inside a cone in front of the aim direction get knocked back.
/// </summary>
public class ParryProjectiles : MonoBehaviour
{
    public enum DeflectMode { NearestEnemy, TowardMouse, Reflect }

    [Header("Input")]
    public KeyCode deflectKey = KeyCode.F;

    [Header("Timing")]
    public float activeWindow = 0.15f;   // how long the deflect is "live" (parry window)
    public float cooldown = 0.4f;

    [Header("Shape")]
    public float radius = 1.5f;
    [Range(10f, 360f)] public float arcAngle = 120f;   // cone in front of the mouse aim direction
    [Tooltip("Layer(s) your enemy projectiles are on.")]
    public LayerMask projectileLayer;

    [Header("Result")]
    public DeflectMode mode = DeflectMode.NearestEnemy;
    public float speedMultiplier = 1.5f;
    [Tooltip("Deflected bullets deal this much times their normal damage.")]
    public float damageMultiplier = 1.5f;

    [Header("Lock-on (NearestEnemy mode)")]
    [Tooltip("Layer(s) your enemies are on.")]
    public LayerMask enemyLayer;
    public float lockOnRange = 15f;
    [Tooltip("The bullet keeps steering towards the locked enemy so it can't miss.")]
    public bool homing = true;

    float activeTimer;
    float cooldownTimer;
    readonly HashSet<EnemyProjectile> alreadyChecked = new HashSet<EnemyProjectile>();
    Camera cam;

    void Awake() => cam = Camera.main;

    void Update()
    {
        cooldownTimer -= Time.deltaTime;

        if (Input.GetKeyDown(deflectKey) && cooldownTimer <= 0f)
        {
            activeTimer = activeWindow;
            cooldownTimer = cooldown;
            alreadyChecked.Clear();
            // TODO: play swing animation / sound here
        }

        if (activeTimer > 0f)
        {
            activeTimer -= Time.deltaTime;
            TryDeflect();
        }
    }

    void TryDeflect()
    {
        Vector2 aimDir = GetAimDirection();
        var hits = Physics2D.OverlapCircleAll(transform.position, radius, projectileLayer);

        foreach (var hit in hits)
        {
            var proj = hit.GetComponentInParent<EnemyProjectile>();
            if (proj == null || proj.IsDeflected || proj.HasHit || alreadyChecked.Contains(proj)) continue;

            Vector2 toProj = (Vector2)proj.transform.position - (Vector2)transform.position;

            // The mouse cone only limits the other two modes. In NearestEnemy mode any bullet
            // in the circle can be parried, because the aim comes from the lock-on, not the mouse.
            if (mode != DeflectMode.NearestEnemy && Vector2.Angle(aimDir, toProj) > arcAngle * 0.5f) continue;

            Vector2 newDir = aimDir;
            Transform target = null;

            switch (mode)
            {
                case DeflectMode.NearestEnemy:
                    target = FindNearestEnemy();
                    if (target != null)
                        newDir = (Vector2)target.position - (Vector2)proj.transform.position;
                    // no enemy in range -> falls back to mouse aim
                    break;

                case DeflectMode.Reflect:
                    newDir = Vector2.Reflect(proj.Velocity, -aimDir);
                    break;
            }

            if (proj.Deflect(newDir, speedMultiplier, damageMultiplier, homing ? target : null))
            {
                alreadyChecked.Add(proj);
                Sfx.Play(s => s.parry);
                // TODO: hit-stop, screen shake, spark VFX
            }
        }
    }

    Transform FindNearestEnemy()
    {
        var enemies = Physics2D.OverlapCircleAll(transform.position, lockOnRange, enemyLayer);
        Transform nearest = null;
        float bestDist = float.MaxValue;

        foreach (var col in enemies)
        {
            if (col.transform.IsChildOf(transform)) continue;   // never lock onto ourselves

            float d = ((Vector2)col.transform.position - (Vector2)transform.position).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                nearest = col.transform;
            }
        }
        return nearest;
    }

    Vector2 GetAimDirection()
    {
        Vector3 mouse = cam.ScreenToWorldPoint(Input.mousePosition);
        return ((Vector2)mouse - (Vector2)transform.position).normalized;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, radius);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, lockOnRange);
    }
}