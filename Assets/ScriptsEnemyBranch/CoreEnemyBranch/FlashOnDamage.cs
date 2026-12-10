using System.Collections;
using UnityEngine;

/// <summary>
/// A very basic hit flash. When the Health on this object takes damage, its sprites flash for a moment.
/// Put it on the player's root object, next to Health. Nothing else needs to be hooked up for Tint or Fade mode.
/// It flashes every Sprite Renderer under the object (for example a body and an arm), or just the ones you list.
/// It uses real time, so a freeze frame (time scale 0) does not freeze the flash.
/// Every value below can be changed in the Inspector.
///
/// Modes:
///   Tint  = multiplies the sprite by the Flash Color. Only shows on light art.
///   Fade  = the sprite goes see-through for a moment.
///   Solid = the whole sprite shape turns the Flash Color (a classic hit flash). Needs the SpriteFlash shader and a Material.
/// </summary>
public class FlashOnDamage : MonoBehaviour
{
    public enum FlashMode { Tint, Fade, Solid }

    [Header("References (found automatically if left empty)")]
    [Tooltip("The Health that triggers the flash. Found on this object or its parents if left empty.")]
    [SerializeField] private Health health;
    [Tooltip("The sprites that flash. Leave this empty to flash every Sprite Renderer on this object and its children, for example a body and an arm. Add them here yourself to flash only some.")]
    [SerializeField] private SpriteRenderer[] spriteRenderers;

    [Header("Flash")]
    [Tooltip("Tint = multiplies the sprite by the Flash Color (barely shows on dark art). Fade = the sprite goes see-through. Solid = the whole sprite shape turns the Flash Color (needs the Flash Material below).")]
    [SerializeField] private FlashMode mode = FlashMode.Tint;
    [Tooltip("Tint and Solid modes. The colour of the flash. In Solid mode white or bright red look best.")]
    [SerializeField] private Color flashColor = new Color(1f, 0.25f, 0.25f, 1f);
    [Tooltip("Fade mode only. How see-through the sprites become. 0 = invisible, 1 = unchanged.")]
    [SerializeField, Range(0f, 1f)] private float fadeAlpha = 0.2f;
    [Tooltip("How long each flash lasts, in seconds.")]
    [SerializeField, Min(0.01f)] private float flashDuration = 0.1f;
    [Tooltip("How many times it flashes for one hit. 1 = a single flash. 3 = a quick blink.")]
    [SerializeField, Min(1)] private int flashCount = 1;
    [Tooltip("The gap between flashes, in seconds. Only used when Flash Count is above 1.")]
    [SerializeField, Min(0f)] private float gapBetweenFlashes = 0.06f;

    [Header("Solid mode")]
    [Tooltip("Solid mode only. A Material made from the 'Freshers Frenzy/Sprite Flash' shader. Right-click the shader in the Project window and choose Create > Material, then drag that Material here.")]
    [SerializeField] private Material flashMaterial;

    [Header("Testing")]
    [Tooltip("Tick this to print a message in the Console every time this script hears the player take damage. Use it to check the hit is reaching the script.")]
    [SerializeField] private bool logWhenHit = false;

    private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

    private Coroutine _routine;
    private Color[] _originalColors;
    private Material[] _originalMaterials;
    private Material _runtimeMaterial;

    private void Awake()
    {
        if (health == null) health = GetComponentInParent<Health>();

        if (spriteRenderers == null || spriteRenderers.Length == 0)
            spriteRenderers = GetComponentsInChildren<SpriteRenderer>(true);

        if (flashMaterial != null)
            _runtimeMaterial = new Material(flashMaterial); // a private copy, so the asset itself is never changed

        if (health == null)
            Debug.LogError($"{name}: no Health found. Put Flash On Damage on the same object as Health.", this);
        if (spriteRenderers.Length == 0)
            Debug.LogError($"{name}: no Sprite Renderer found. Drag the player's sprites into the Sprite Renderers list.", this);
        if (mode == FlashMode.Solid && flashMaterial == null)
            Debug.LogError($"{name}: Mode is Solid but Flash Material is empty. Drag a Material made from the Sprite Flash shader into the Flash Material slot. Until then it will use Tint instead.", this);
    }

    private void OnEnable()
    {
        if (health != null) health.onDamaged.AddListener(OnDamaged);
    }

    private void OnDisable()
    {
        if (health != null) health.onDamaged.RemoveListener(OnDamaged);
        StopFlash();
    }

    private void OnDestroy()
    {
        if (_runtimeMaterial != null) Destroy(_runtimeMaterial);
    }

    private void OnDamaged(float amount)
    {
        if (logWhenHit) Debug.Log($"{name}: Flash On Damage heard a hit of {amount}.", this);
        Flash();
    }

    /// <summary>
    /// Starts a flash. It runs by itself on damage, but you can also call it from any event in the Inspector.
    /// In Play mode, right-click the component's title bar and choose Test Flash to try it without taking damage.
    /// </summary>
    [ContextMenu("Test Flash")]
    public void Flash()
    {
        if (spriteRenderers == null || spriteRenderers.Length == 0) return;

        if (_routine != null)
        {
            // Already flashing: put everything back and start again from the originals.
            StopCoroutine(_routine);
            RestoreOriginals();
        }
        else
        {
            CaptureOriginals();
        }

        _routine = StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        for (int i = 0; i < flashCount; i++)
        {
            ApplyFlash();
            yield return new WaitForSecondsRealtime(flashDuration);

            RestoreOriginals();

            if (i < flashCount - 1) yield return new WaitForSecondsRealtime(gapBetweenFlashes);
        }

        _routine = null;
    }

    private void StopFlash()
    {
        if (_routine == null) return;

        StopCoroutine(_routine);
        _routine = null;
        RestoreOriginals();
    }

    private void CaptureOriginals()
    {
        if (_originalColors == null || _originalColors.Length != spriteRenderers.Length)
        {
            _originalColors = new Color[spriteRenderers.Length];
            _originalMaterials = new Material[spriteRenderers.Length];
        }

        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            if (spriteRenderers[i] == null) continue;
            _originalColors[i] = spriteRenderers[i].color;
            _originalMaterials[i] = spriteRenderers[i].sharedMaterial;
        }
    }

    private void ApplyFlash()
    {
        bool solid = mode == FlashMode.Solid && _runtimeMaterial != null;
        if (solid) _runtimeMaterial.SetColor(FlashColorId, flashColor);

        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            SpriteRenderer r = spriteRenderers[i];
            if (r == null) continue;

            if (solid)
            {
                r.sharedMaterial = _runtimeMaterial;
            }
            else if (mode == FlashMode.Fade)
            {
                Color original = _originalColors[i];
                r.color = new Color(original.r, original.g, original.b, original.a * fadeAlpha);
            }
            else
            {
                // Tint mode, or Solid mode with no Flash Material yet.
                r.color = flashColor;
            }
        }
    }

    private void RestoreOriginals()
    {
        if (_originalColors == null) return;

        for (int i = 0; i < spriteRenderers.Length && i < _originalColors.Length; i++)
        {
            SpriteRenderer r = spriteRenderers[i];
            if (r == null) continue;

            r.color = _originalColors[i];
            if (_originalMaterials[i] != null && r.sharedMaterial != _originalMaterials[i])
                r.sharedMaterial = _originalMaterials[i];
        }
    }
}
