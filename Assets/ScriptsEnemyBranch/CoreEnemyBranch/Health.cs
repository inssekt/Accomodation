using UnityEngine;
using UnityEngine.Events;
 
/// <summary>
/// Hit points for anything that can be damaged: the player and every enemy.
/// Call TakeDamage to hurt it. Hook audio, VFX and UI to the events in the Inspector.
/// TakeDamage can also be told which way the hit was travelling, so a dying enemy knows which way to fly.
/// </summary>
public class Health : MonoBehaviour
{
    [Header("Health")]
    [SerializeField, Min(1f)] private float maxHealth = 100f;
    [Tooltip("untick to start on the health below instead of full. editable live in play mode")]
    [SerializeField] private bool startFull = true;
    [SerializeField, Min(0f)] private float current = 100f;
 
    [Header("Events")]
    [Tooltip("Fires on every hit. Passes the damage amount.")]
    public UnityEvent<float> onDamaged = new UnityEvent<float>();
    public UnityEvent onDied = new UnityEvent();
 
    public float Current { get => current; private set => current = value; }
    public float Max => maxHealth;
    public bool IsAlive => Current > 0f;

    [Header("Invulnerability")]
    public UnityEvent onBlocked = new UnityEvent();
    public bool Invulnerable { get; set; }
    [Tooltip("seconds of free hits after taking damage, flickers meanwhile. 0 = off")]
    [SerializeField, Min(0f)] private float hurtGrace = 0f;
    float graceUntil;
    SpriteRenderer[] flicker;
 
    /// <summary>
    /// The direction of the most recent hit, with a length of 1.
    /// It is zero if that hit did not say which way it was travelling.
    /// It is set before onDamaged and onDied fire, so listeners can read it.
    /// </summary>
    public Vector2 LastHitDirection { get; private set; }
 
    private void Awake()
    {
        if (startFull) current = maxHealth;
        current = Mathf.Min(current, maxHealth);
    }

    private void OnValidate()
    {
        current = Mathf.Min(current, maxHealth);
        if (startFull && !Application.isPlaying) current = maxHealth;
    }
 
    /// <summary>Damage with no direction. Hazards, projectiles and Inspector events use this.</summary>
    public void TakeDamage(float amount)
    {
        TakeDamage(amount, Vector2.zero);
    }
 
    /// <summary>
    /// Damage with a direction. hitDirection is the way the blow was travelling,
    /// for example from the attacker towards the victim. It does not need to be a length of 1.
    /// </summary>
    public void TakeDamage(float amount, Vector2 hitDirection)
    {
        if (!IsAlive || amount <= 0f) return;

        if (Invulnerable) { Sfx.Play(s => s.block); onBlocked.Invoke(); return; }
        if (Time.time < graceUntil) return;
        
        LastHitDirection = hitDirection.sqrMagnitude > 0.0001f ? hitDirection.normalized : Vector2.zero;
 
        Current = Mathf.Max(0f, Current - amount);
        bool player = CompareTag("Player");
        Sfx.Play(s => player ? s.hurt : s.hit);
        onDamaged.Invoke(amount);
 
        if (Current > 0f)
        {
            if (hurtGrace > 0f) { graceUntil = Time.time + hurtGrace; flicker = GetComponentsInChildren<SpriteRenderer>(); }
            return;
        }
        if (!player && GetComponent<EnemyBase>())
        {
            if (!GetComponentInChildren<OneShotSound>()) Sfx.Play(s => s.scream);
            Sfx.Play(s => s.splat);
        }
        onDied.Invoke();
    }
 
    void LateUpdate()
    {
        if (flicker == null) return;
        bool on = !IsAlive || Time.time >= graceUntil || Mathf.Repeat(Time.time * 12f, 1f) < 0.6f;
        foreach (var r in flicker)
            if (r) { var c = r.color; c.a = on ? 1f : 0.25f; r.color = c; }
        if (Time.time >= graceUntil || !IsAlive) flicker = null;
    }

    public void Heal(float amount)
    {
        if (!IsAlive || amount <= 0f) return;
 
        Current = Mathf.Min(maxHealth, Current + amount);
    }
}
 