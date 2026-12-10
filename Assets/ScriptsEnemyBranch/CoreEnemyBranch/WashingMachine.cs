using System.Collections;
using UnityEngine;
using UnityEngine.Events;
 
/// <summary>
/// A washing machine hazard. It cycles Closed, Warning, Open. While it is open it pulls the player
/// toward it. A player who reaches it is hidden inside, takes damage over time, then is spat out
/// and stunned for a moment. While someone is inside, the machine shows a different sprite and
/// animation. Every number below can be tweaked in the Inspector.
/// </summary>
[RequireComponent(typeof(Collider2D))]
[DefaultExecutionOrder(100)]   // runs after the player's own movement script, so the pull wins
public class WashingMachine : MonoBehaviour
{
    [Header("Cycle")]
    [Tooltip("Stays closed for a random time between these two values.")]
    [SerializeField, Min(0.1f)] private float minClosedTime = 2.5f;
    [SerializeField, Min(0.1f)] private float maxClosedTime = 5f;
    [Tooltip("Stays open for a random time between these two values. It only pulls while open.")]
    [SerializeField, Min(0.1f)] private float minOpenTime = 1.5f;
    [SerializeField, Min(0.1f)] private float maxOpenTime = 3f;
    [Tooltip("Warning time before the door opens, so the player can see it coming.")]
    [SerializeField, Min(0f)] private float warningTime = 0.6f;
 
    [Header("Pull")]
    [Tooltip("Set this to the Player layer.")]
    [SerializeField] private LayerMask victimLayers;
    [Tooltip("While the machine is open, anyone inside this radius is dragged toward it.")]
    [SerializeField, Min(0.1f)] private float pullRadius = 4f;
    [Tooltip("How fast the player is dragged, in units per second.")]
    [SerializeField, Min(0f)] private float pullSpeed = 3.5f;
    [Tooltip("Layers that block the pull, so the machine cannot drag the player through a wall. Set this to Wall.")]
    [SerializeField] private LayerMask pullBlockers;
    [Tooltip("The player is taken in when the gap between their collider and the machine's collider is this small.")]
    [SerializeField, Min(0f)] private float captureDistance = 0.15f;
 
    [Header("Inside the machine")]
    [Tooltip("The player stays inside for a random time between these two values.")]
    [SerializeField, Min(0.1f)] private float minHoldTime = 2f;
    [SerializeField, Min(0.1f)] private float maxHoldTime = 3f;
    [Tooltip("Damage taken every second while inside.")]
    [SerializeField, Min(0f)] private float damagePerSecond = 10f;
    [Tooltip("Seconds between damage hits. Each hit deals Damage Per Second times this. A smaller number means smoother damage.")]
    [SerializeField, Min(0.05f)] private float damageTickInterval = 0.5f;
    [Tooltip("The player stays stunned for this long after being spat out.")]
    [SerializeField, Min(0f)] private float stunAfterRelease = 1f;
    [Tooltip("Where the player is spat out, relative to the machine. (0, -1.5) is just below it.")]
    [SerializeField] private Vector2 releaseOffset = new Vector2(0f, -1.5f);
    [Tooltip("How long the player flies through the air when spat out.")]
    [SerializeField, Min(0.05f)] private float flingTime = 0.45f;
    [Tooltip("How high the spat out player arcs, in world units.")]
    [SerializeField, Min(0f)] private float flingHeight = 0.8f;
 
    [Header("Parry")]
    [Tooltip("parrying while it's pulling you slams the door shut and hurts it")]
    [SerializeField, Min(0f)] private float parryDamage = 25f;
    [Tooltip("stays shut this long after a parry")]
    [SerializeField, Min(0f)] private float parriedClosedTime = 4f;

    [Header("Visuals")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Color closedColor = new Color(0.7f, 0.7f, 0.75f);
    [SerializeField] private Color warningColor = new Color(1f, 0.85f, 0.3f);
    [SerializeField] private Color openColor = new Color(0.9f, 0.3f, 0.3f);
    [SerializeField] private Color occupiedColor = new Color(0.55f, 0.25f, 0.6f);
    [SerializeField] private Color brokenColor = new Color(0.4f, 0.38f, 0.38f);
 
    [Header("While someone is inside")]
    [Tooltip("Optional. This sprite is shown while the player is inside. Leave it empty if your Animator already changes the sprite.")]
    [SerializeField] private Sprite occupiedSprite;
    [Tooltip("The object that shakes while occupied. Leave it empty to use the sprite's object. Use a child, so the machine's collider does not move.")]
    [SerializeField] private Transform visualRoot;
    [Tooltip("How far the shake moves, in world units. 0 = no shake.")]
    [SerializeField, Min(0f)] private float shakeStrength = 0.06f;
    [SerializeField, Min(0f)] private float shakeSpeed = 40f;
    [Tooltip("Optional. Found in the children automatically if left empty.")]
    [SerializeField] private Animator animator;
    [Tooltip("The Animator Bool that is true while someone is inside. Make an Animator parameter with exactly this name.")]
    [SerializeField] private string occupiedParameter = "Occupied";
 
    [Header("Events (hook up animation, audio, VFX)")]
    public UnityEvent onWarning = new UnityEvent();
    public UnityEvent onOpen = new UnityEvent();
    public UnityEvent onClose = new UnityEvent();
    public UnityEvent<GameObject> onCapture = new UnityEvent<GameObject>();
    public UnityEvent<GameObject> onRelease = new UnityEvent<GameObject>();
 
    private enum State { Closed, Warning, Open, Occupied, Broken }
 
    private State _state = State.Closed;
    private float _nextChangeTime;
    private float _nextDamageTime;
 
    private Collider2D _collider;
    private Sprite _idleSprite;
    private Vector3 _visualRestPosition;
    private int _occupiedHash;
    private bool _animatorHasParameter;
 
    private Rigidbody2D _victimBody;
    private Health _victimHealth;
    private Renderer[] _victimRenderers;
    private bool[] _victimRendererStates;
    private Rigidbody2D _flung;
    private Health _health;
    private float _flashUntil;
    private Vector2 _flingTo;
    private AudioSource _rumble, _whirr;
    private Room _room;
 
    private bool CanShake => visualRoot != null && visualRoot != transform;
 
    private void Awake()
    {
        _collider = GetComponent<Collider2D>();
 
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            _idleSprite = spriteRenderer.sprite;
            if (visualRoot == null && spriteRenderer.transform != transform) visualRoot = spriteRenderer.transform;
        }
        if (visualRoot != null) _visualRestPosition = visualRoot.localPosition;
 
        if (animator == null) animator = GetComponentInChildren<Animator>();
        _occupiedHash = Animator.StringToHash(occupiedParameter);
        _animatorHasParameter = AnimatorHasBool(_occupiedHash);

        _room = GetComponentInParent<Room>();
        _rumble = Sfx.Loop(gameObject, s => s.rumble);
        _whirr = Sfx.Loop(gameObject, s => s.whirr);

        // optional, with a Health on it the player can smash it
        _health = GetComponent<Health>();
        if (_health != null)
        {
            _health.onDamaged.AddListener(_ => Hurt());
            _health.onDied.AddListener(Break);
        }
    }

    private void Hurt()
    {
        Sfx.Play(s => s.block);
        _flashUntil = Time.time + 0.08f;
        if (spriteRenderer != null) spriteRenderer.color = Color.white * 2f;
    }

    private void Break()
    {
        if (_state == State.Occupied) ReleaseVictim(false);
        SetState(State.Broken);
        Sfx.Play(s => s.smash);
        if (CameraShake.Instance) CameraShake.Instance.Play(0.15f, 0.1f, 30f);
        if (visualRoot != null) visualRoot.localRotation = Quaternion.Euler(0, 0, Random.value < 0.5f ? -8f : 8f);
    }
 
    private void Start()
    {
        // A random first delay stops a room full of machines opening in sync.
        _nextChangeTime = Time.time + Random.Range(0f, maxClosedTime);
        ApplyVisuals();
    }
 
    private void OnValidate()
    {
        maxClosedTime = Mathf.Max(maxClosedTime, minClosedTime);
        maxOpenTime = Mathf.Max(maxOpenTime, minOpenTime);
        maxHoldTime = Mathf.Max(maxHoldTime, minHoldTime);
    }
 
    private void OnDisable()
    {
        // If the machine is switched off or destroyed with someone inside, give them back.
        if (_state == State.Occupied) ReleaseVictim(false);
        if (_flung != null) Land();
    }
 
    private void Update()
    {
        if (_flashUntil > 0 && Time.time >= _flashUntil) { _flashUntil = 0; ApplyVisuals(); }
        Loops();
        switch (_state)
        {
            case State.Closed:
                if (Time.time >= _nextChangeTime) SetState(State.Warning);
                break;
 
            case State.Warning:
                if (Time.time >= _nextChangeTime) SetState(State.Open);
                break;
 
            case State.Open:
                if (Time.time >= _nextChangeTime) SetState(State.Closed);
                break;
 
            case State.Occupied:
                UpdateOccupied();
                break;
        }
    }
 
    private void FixedUpdate()
    {
        if (_state != State.Open) return;
 
        Collider2D hit = Physics2D.OverlapCircle(transform.position, pullRadius, victimLayers);
        if (hit == null) return;
 
        Rigidbody2D body = hit.attachedRigidbody;
        if (body == null) return;
 
        Vector2 center = transform.position;
        int blockers = pullBlockers.value != 0 ? pullBlockers.value : LayerMask.GetMask("Walls");
        if (Physics2D.Linecast(center, body.position, blockers)) return;
 
        var parry = body.GetComponentInParent<ParryProjectiles>();
        if (parry != null && parry.Active)
        {
            SlamShut();
            return;
        }

        // The machine is solid, so measure the gap between the two colliders, not the distance to the centre.
        ColliderDistance2D gap = hit.Distance(_collider);
        if (gap.isValid && gap.distance <= captureDistance)
        {
            Capture(body);
            return;
        }
 
        // Drag the player toward the centre. This replaces their own velocity for this step.
        Vector2 toMachine = center - body.position;
        float speed = Mathf.Min(pullSpeed, toMachine.magnitude / Time.fixedDeltaTime);
        body.linearVelocity = toMachine.normalized * speed;
    }
 
    private void SlamShut()
    {
        SetState(State.Closed);
        _nextChangeTime = Time.time + parriedClosedTime;
        Sfx.Play(s => s.parry);
        Sfx.Play(s => s.stomp);
        if (CameraShake.Instance) CameraShake.Instance.Play(0.12f, 0.08f, 30f);
        if (_health != null) _health.TakeDamage(parryDamage);
        else Hurt();
    }

    private void Loops()
    {
        // only the room you're stood in, not every machine on the floor
        bool here = _room == null || GameManager.I == null || GameManager.I.CurrentRoom == _room;
        bool rumbling = here && _state == State.Occupied, whirring = here && _state == State.Open;
        if (_rumble != null && _rumble.isPlaying != rumbling) { if (rumbling) _rumble.Play(); else _rumble.Stop(); }
        if (_whirr != null && _whirr.isPlaying != whirring) { if (whirring) _whirr.Play(); else _whirr.Stop(); }
    }

    private void SetState(State next)
    {
        _state = next;
        ApplyVisuals();
        Loops();
 
        switch (next)
        {
            case State.Closed:
                _nextChangeTime = Time.time + Random.Range(minClosedTime, maxClosedTime);
                onClose.Invoke();
                break;
 
            case State.Warning:
                _nextChangeTime = Time.time + warningTime;
                onWarning.Invoke();
                break;
 
            case State.Open:
                _nextChangeTime = Time.time + Random.Range(minOpenTime, maxOpenTime);
                onOpen.Invoke();
                break;
 
            case State.Occupied:
                // Capture() has already set how long the player stays inside.
                break;
        }
    }
 
    private void Capture(Rigidbody2D body)
    {
        _victimBody = body;
        _victimHealth = body.GetComponentInParent<Health>();
        Stunnable stunnable = body.GetComponentInParent<Stunnable>();
 
        float holdTime = Random.Range(minHoldTime, maxHoldTime);
        _nextChangeTime = Time.time + holdTime;
        _nextDamageTime = Time.time + damageTickInterval;
 
        // One stun covers the whole stay plus the recovery after being spat out.
        if (stunnable != null) stunnable.Stun(holdTime + 0.1f, false, true);
 
        HideVictim();
        SetState(State.Occupied);
        Sfx.Play(s => s.gulp);
        onCapture.Invoke(body.gameObject);
    }
 
    private void UpdateOccupied()
    {
        bool victimMissing = _victimBody == null;
        bool victimDead = _victimHealth != null && !_victimHealth.IsAlive;
 
        if (victimMissing || victimDead || Time.time >= _nextChangeTime)
        {
            Release();
            return;
        }
 
        // Keep the player inside the drum.
        Vector3 inside = _victimBody.transform.position;
        _victimBody.transform.position = new Vector3(transform.position.x, transform.position.y, inside.z);
 
        if (CanShake)
        {
            Vector2 shake = new Vector2(Mathf.Sin(Time.time * shakeSpeed), Mathf.Cos(Time.time * shakeSpeed * 1.3f)) * shakeStrength;
            visualRoot.localPosition = _visualRestPosition + (Vector3)shake;
        }
 
        if (_victimHealth != null && Time.time >= _nextDamageTime)
        {
            _nextDamageTime = Time.time + damageTickInterval;
            _victimHealth.TakeDamage(damagePerSecond * damageTickInterval);
        }
    }
 
    private void Release()
    {
        GameObject victim = _victimBody != null ? _victimBody.gameObject : null;
 
        ReleaseVictim(true);
        SetState(State.Closed);
 
        if (victim != null) onRelease.Invoke(victim);
    }
 
    private void HideVictim()
    {
        // Remember which renderers were showing, so exactly those come back.
        _victimRenderers = _victimBody.GetComponentsInChildren<Renderer>();
        _victimRendererStates = new bool[_victimRenderers.Length];
        for (int i = 0; i < _victimRenderers.Length; i++)
        {
            _victimRendererStates[i] = _victimRenderers[i].enabled;
            _victimRenderers[i].enabled = false;
        }
 
        Vector3 position = _victimBody.transform.position;
        _victimBody.transform.position = new Vector3(transform.position.x, transform.position.y, position.z);
 
        // A body that is not simulated has no collisions, so bullets and enemies pass through.
        _victimBody.linearVelocity = Vector2.zero;
        _victimBody.simulated = false;
    }
 
    // Spit out at the release offset, or the nearest spot round the machine that isn't in a wall.
    private Vector2 ClearSpot(Vector2 wanted)
    {
        int walls = pullBlockers.value != 0 ? pullBlockers.value : LayerMask.GetMask("Walls");
        Vector2 center = transform.position;
        float reach = Mathf.Max(releaseOffset.magnitude, 1f);
        float start = Mathf.Atan2(wanted.y - center.y, wanted.x - center.x);
        for (int ring = 0; ring < 3; ring++)
            for (int i = 0; i < 8; i++)
            {
                float a = start + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * Mathf.PI / 4f;
                Vector2 p = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (reach + ring * 0.6f);
                if (!Physics2D.OverlapCircle(p, 0.5f, walls) && !Physics2D.Linecast(center, p, walls)) return p;
            }
        return wanted;
    }

    private void ReleaseVictim(bool fling)
    {
        if (_victimBody != null)
        {
            Vector2 spitOut = ClearSpot(transform.TransformPoint(releaseOffset));
            bool alive = _victimHealth == null || _victimHealth.IsAlive;
            if (fling && alive && isActiveAndEnabled)
            {
                Stunnable stunnable = _victimBody.GetComponentInParent<Stunnable>();
                if (stunnable != null) stunnable.Stun(flingTime + stunAfterRelease, true, true);
                Sfx.Play(s => s.boing);
                StartCoroutine(Fling(_victimBody, transform.position, spitOut));
            }
            else
            {
                _victimBody.transform.position = new Vector3(spitOut.x, spitOut.y, _victimBody.transform.position.z);
                _victimBody.simulated = true;
                _victimBody.linearVelocity = Vector2.zero;
            }
        }
 
        if (_victimRenderers != null)
        {
            for (int i = 0; i < _victimRenderers.Length; i++)
            {
                if (_victimRenderers[i] != null) _victimRenderers[i].enabled = _victimRendererStates[i];
            }
        }
 
        _victimBody = null;
        _victimHealth = null;
        _victimRenderers = null;
        _victimRendererStates = null;
    }
 
    // The player arcs out of the drum spinning, and lands in the slip pose.
    private IEnumerator Fling(Rigidbody2D body, Vector2 from, Vector2 to)
    {
        _flung = body;
        _flingTo = to;
        float spin = to.x >= from.x ? -360f : 360f;
        for (float k = 0f; k < 1f; k += Time.deltaTime / flingTime)
        {
            if (body == null) { _flung = null; yield break; }
            Vector2 p = Vector2.Lerp(from, to, k) + Vector2.up * (4f * k * (1f - k) * flingHeight);
            body.transform.SetPositionAndRotation(new Vector3(p.x, p.y, body.transform.position.z), Quaternion.Euler(0f, 0f, spin * k));
            yield return null;
        }
        Land();
    }

    private void Land()
    {
        if (_flung != null)
        {
            Transform t = _flung.transform;
            t.SetPositionAndRotation(new Vector3(_flingTo.x, _flingTo.y, t.position.z), Quaternion.identity);
            _flung.simulated = true;
            _flung.linearVelocity = Vector2.zero;
        }
        _flung = null;
    }

    private void ApplyVisuals()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.color = _state switch
            {
                State.Warning => warningColor,
                State.Open => openColor,
                State.Occupied => occupiedColor,
                State.Broken => brokenColor,
                _ => closedColor
            };
 
            if (occupiedSprite != null)
                spriteRenderer.sprite = _state == State.Occupied ? occupiedSprite : _idleSprite;
        }
 
        if (_animatorHasParameter) animator.SetBool(_occupiedHash, _state == State.Occupied);
 
        if (_state != State.Occupied && CanShake) visualRoot.localPosition = _visualRestPosition;
    }
 
    private bool AnimatorHasBool(int nameHash)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return false;
 
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.nameHash == nameHash && parameter.type == AnimatorControllerParameterType.Bool) return true;
        }
        return false;
    }
 
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, pullRadius);
 
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.TransformPoint(releaseOffset), 0.25f);
    }
}