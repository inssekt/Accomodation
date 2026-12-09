using System.Collections;
using UnityEngine;

/// <summary>
/// Plays a list of sprites one after another on a Sprite Renderer, like a flip-book. It needs no Animator.
/// Call Play() from an event in the Inspector, for example Attack Zone > On Strike Started or Enemy Corpse > On Launched.
/// Every setting is in the Inspector, so the same script runs a cloud, a death sequence or any other short effect.
/// </summary>
public class FrameFlipbook : MonoBehaviour
{
    [Header("Frames")]
    [Tooltip("The sprites to show, in order. Drag them in from the sliced sheet.")]
    [SerializeField] private Sprite[] frames;
    [SerializeField, Min(0.1f)] private float framesPerSecond = 12f;
    [Tooltip("Ticked = it starts again from the first frame when it reaches the last one.")]
    [SerializeField] private bool loop = false;

    [Header("Showing and hiding")]
    [Tooltip("The Sprite Renderer that shows the frames. Found on this object or in its children if left empty.")]
    [SerializeField] private SpriteRenderer target;
    [Tooltip("Ticked = the Sprite Renderer stays switched off until Play() is called, and switches off again after the last frame. Unticked = the last frame stays on screen.")]
    [SerializeField] private bool hideWhenNotPlaying = true;
    [Tooltip("Ticked = the frames keep running during a freeze frame (time scale 0).")]
    [SerializeField] private bool ignoreTimeScale = false;

    private Coroutine _routine;

    /// <summary>True while the frames are running.</summary>
    public bool IsPlaying => _routine != null;

    private void Awake()
    {
        if (target == null) target = GetComponentInChildren<SpriteRenderer>();
        if (target != null && hideWhenNotPlaying) target.enabled = false;
    }

    /// <summary>Starts the frames from the first one. Calling it again restarts them.</summary>
    public void Play()
    {
        if (target == null || frames == null || frames.Length == 0) return;

        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(PlayFrames());
    }

    /// <summary>Stops at once. The Sprite Renderer is switched off if Hide When Not Playing is ticked.</summary>
    public void Stop()
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;

        if (target != null && hideWhenNotPlaying) target.enabled = false;
    }

    private IEnumerator PlayFrames()
    {
        float frameTime = 1f / framesPerSecond;
        target.enabled = true;

        do
        {
            for (int i = 0; i < frames.Length; i++)
            {
                target.sprite = frames[i];

                if (ignoreTimeScale) yield return new WaitForSecondsRealtime(frameTime);
                else yield return new WaitForSeconds(frameTime);
            }
        }
        while (loop);

        if (hideWhenNotPlaying) target.enabled = false;
        _routine = null;
    }
}
