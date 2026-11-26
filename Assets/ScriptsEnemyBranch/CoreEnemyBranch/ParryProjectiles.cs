using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Put this on the player. Press the deflect key to open a short window in which
/// EnemyProjectiles inside a cone in front of the aim direction get knocked back.
public class ParryProjectiles : MonoBehaviour
{
    public enum DeflectMode { TowardMouse, Reflect }

    [Header("Input")]
    public KeyCode deflectKey = KeyCode.F;

    [Header("Timing")]
    public float activeWindow = 0.15f;   // how long the deflect is "live" (parry window)
    public float cooldown = 0.4f;

    [Header("Shape")]
    public float radius = 1.5f;
    [Range(10f, 360f)] public float arcAngle = 120f;   // cone in front of the aim direction
    [Tooltip("Layer(s) your enemy projectiles are on.")]
    public LayerMask projectileLayer;

    [Header("Result")]
    public DeflectMode mode = DeflectMode.TowardMouse;
    public float speedMultiplier = 1.5f;
    public float damageMultiplier = 1f;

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

            // Only projectiles inside the swing arc
            Vector2 toProj = (Vector2)proj.transform.position - (Vector2)transform.position;
            if (Vector2.Angle(aimDir, toProj) > arcAngle * 0.5f) continue;

            Vector2 newDir = mode == DeflectMode.TowardMouse
                ? aimDir
                : Vector2.Reflect(proj.Velocity, -aimDir);

            if (proj.Deflect(newDir, speedMultiplier, damageMultiplier))
            {
                alreadyChecked.Add(proj);
                // TODO: hit-stop, screen shake, spark VFX
            }
        }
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
    }
}