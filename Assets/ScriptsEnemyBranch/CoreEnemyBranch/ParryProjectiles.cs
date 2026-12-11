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

    [Header("Cooldown ring")]
    public bool showRing = true;
    public float ringRadius = 0.32f;
    [Tooltip("nudge from the middle of the player's collider")]
    public Vector2 ringOffset = new Vector2(0f, -0.25f);
    public Color ringCharging = new Color(1f, 1f, 1f, 0.45f);
    public Color ringReady = new Color(0.5f, 1f, 1f, 1f);

    public float Charge => cooldown <= 0f ? 1f : Mathf.Clamp01(1f - cooldownTimer / cooldown);
    public bool Ready => cooldownTimer <= 0f;
    public bool Active => activeTimer > 0f;

    LineRenderer ring;
    Collider2D feet;
    float readyFlash;
    bool charging;
    const int RingPoints = 40;

    float activeTimer;
    float cooldownTimer;
    float swingTimer, swingReach, swingSize;
    Vector2 swingAim;
    readonly HashSet<EnemyProjectile> alreadyChecked = new HashSet<EnemyProjectile>();
    Camera cam;

    void Awake()
    {
        cam = Camera.main;
        if (showRing) MakeRing();
    }

    void MakeRing()
    {
        var go = new GameObject("parry ring");
        go.transform.SetParent(transform, false);
        ring = go.AddComponent<LineRenderer>();
        ring.useWorldSpace = false;
        ring.widthMultiplier = 0.06f;
        ring.numCapVertices = 2;
        feet = GetComponent<Collider2D>();
        // borrow the sprite material, Shader.Find can come back empty in a build
        var body = GetComponentInChildren<SpriteRenderer>();
        if (body) { ring.sharedMaterial = body.sharedMaterial; ring.sortingLayerID = body.sortingLayerID; ring.sortingOrder = body.sortingOrder - 1; }
        ring.enabled = false;
    }

    void DrawRing()
    {
        if (!ring) return;
        float fill;
        Color col;
        if (activeTimer > 0f) { fill = 1f; col = ringReady; }
        else if (!Ready) { fill = Charge; col = ringCharging; charging = true; }
        else
        {
            if (charging) { charging = false; readyFlash = 0.3f; }
            if (readyFlash <= 0f) { ring.enabled = false; return; }
            readyFlash -= Time.deltaTime;
            fill = 1f;
            col = ringReady;
            col.a *= Mathf.Clamp01(readyFlash / 0.3f);
        }
        ring.enabled = true;
        var c = feet ? (Vector3)(Vector2)feet.bounds.center : transform.position;
        ring.transform.position = new Vector3(c.x, c.y, transform.position.z) + (Vector3)ringOffset;
        ring.startColor = ring.endColor = col;
        int n = Mathf.Max(2, Mathf.CeilToInt(RingPoints * fill) + 1);
        ring.positionCount = n;
        ring.loop = fill >= 1f;
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.PI * 0.5f - fill * Mathf.PI * 2f * i / (n - (ring.loop ? 0 : 1));
            ring.SetPosition(i, new Vector3(Mathf.Cos(a) * ringRadius, Mathf.Sin(a) * ringRadius * 0.6f, 0f));
        }
    }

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

        if (swingTimer > 0f)
        {
            swingTimer -= Time.deltaTime;
            if (Ready) SwingCheck();
        }

        DrawRing();
    }

    // a sword swing counts as the parry, as long as it's ready and actually catches a bullet
    public void Swing(Vector2 aim, float reach, float size)
    {
        swingAim = aim;
        swingReach = reach;
        swingSize = size;
        swingTimer = 0.12f;
        alreadyChecked.Clear();
        if (Ready) SwingCheck();
    }

    void SwingCheck()
    {
        bool caught = false;
        var at = (Vector2)transform.position + swingAim * swingReach;
        foreach (var hit in Physics2D.OverlapCircleAll(at, swingSize, projectileLayer))
        {
            var proj = hit.GetComponentInParent<EnemyProjectile>();
            if (proj && Deflect(proj, swingAim)) caught = true;
        }
        if (!caught) return;
        cooldownTimer = cooldown;
        swingTimer = 0f;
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

            Deflect(proj, aimDir);
        }
    }

    bool Deflect(EnemyProjectile proj, Vector2 aimDir)
    {
        if (proj.IsDeflected || proj.HasHit || alreadyChecked.Contains(proj)) return false;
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

        if (!proj.Deflect(newDir, speedMultiplier, damageMultiplier, homing ? target : null)) return false;
        alreadyChecked.Add(proj);
        Sfx.Play(s => s.parry);
        return true;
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