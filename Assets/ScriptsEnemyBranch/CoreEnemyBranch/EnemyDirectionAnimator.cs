using UnityEngine;

/// <summary>
/// Tells an enemy's Animator which way the enemy is walking, so a Blend Tree can pick the sideways, up or down walk clip.
/// Put it on the enemy's root object, next to Enemy Animator. Enemy Animator itself is not changed.
/// It sets two Animator float parameters:
///   MoveX = 1 while walking mostly sideways, otherwise 0. Left and right are the same, because Enemy Animator flips the sprite.
///   MoveY = 1 while walking mostly up, -1 while walking mostly down, otherwise 0.
/// When the enemy stops, the last direction is kept. A Rigidbody 2D on the same object supplies the speed.
/// </summary>
public class EnemyDirectionAnimator : MonoBehaviour
{
    [Header("References (found automatically if left empty)")]
    [SerializeField] private Animator animator;

    [Header("Direction")]
    [Tooltip("Slower than this, in units per second, counts as standing still. The last direction is kept.")]
    [SerializeField, Min(0f)] private float movingThreshold = 0.1f;
    [Tooltip("To change between sideways and up or down, the new direction must be this many times stronger than the old one. A higher number stops flickering on diagonals.")]
    [SerializeField, Min(1f)] private float switchRatio = 1.25f;
    [Tooltip("The direction shown before the enemy has moved. Ticked = facing down the screen. Unticked = facing sideways.")]
    [SerializeField] private bool startFacingDown = true;

    [Header("Animator parameter names (must match the Animator window exactly)")]
    [SerializeField] private string moveXName = "MoveX";
    [SerializeField] private string moveYName = "MoveY";

    private Rigidbody2D _body;
    private int _moveXHash;
    private int _moveYHash;
    private bool _hasMoveX;
    private bool _hasMoveY;
    private bool _horizontal;
    private float _vertical = -1f;

    private void Awake()
    {
        _body = GetComponent<Rigidbody2D>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        _moveXHash = Animator.StringToHash(moveXName);
        _moveYHash = Animator.StringToHash(moveYName);
        _hasMoveX = HasParameter(moveXName);
        _hasMoveY = HasParameter(moveYName);

        if (animator != null && animator.runtimeAnimatorController != null && (!_hasMoveX || !_hasMoveY))
            Debug.LogWarning($"{name}: the Animator has no '{moveXName}' or '{moveYName}' parameter. Add both as Float in the Animator window.", this);

        _horizontal = !startFacingDown;
        Apply();
    }

    private void Update()
    {
        if (animator == null || !animator.enabled) return;   // a dead enemy's Animator is switched off

        Vector2 velocity = _body != null ? _body.linearVelocity : Vector2.zero;

        if (velocity.magnitude > movingThreshold)
        {
            float absX = Mathf.Abs(velocity.x);
            float absY = Mathf.Abs(velocity.y);

            if (_horizontal)
            {
                if (absY > absX * switchRatio) _horizontal = false;
            }
            else
            {
                if (absX > absY * switchRatio) _horizontal = true;
            }

            if (!_horizontal) _vertical = velocity.y >= 0f ? 1f : -1f;
        }

        Apply();
    }

    private void Apply()
    {
        if (animator == null) return;

        if (_hasMoveX) animator.SetFloat(_moveXHash, _horizontal ? 1f : 0f);
        if (_hasMoveY) animator.SetFloat(_moveYHash, _horizontal ? 0f : _vertical);
    }

    private bool HasParameter(string parameterName)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return false;

        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.name == parameterName) return true;
        }

        return false;
    }
}