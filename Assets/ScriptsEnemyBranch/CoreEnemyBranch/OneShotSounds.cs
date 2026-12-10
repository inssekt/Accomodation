using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Plays a short sound effect when told to. Hook Play to any event in the Inspector, for example
/// Health > On Died on an enemy. Nothing in your existing scripts needs to change.
///
/// - Add several clips and it picks one at random each time, so repeated sounds don't get boring.
/// - The sound plays from its own temporary object, so it keeps playing even if the enemy is
///   destroyed or switched off the moment it dies.
/// - It is a 2D game, so the sound is not positional: it plays at the same volume everywhere.
/// </summary>
public class OneShotSound : MonoBehaviour
{
    [Header("Sounds")]
    [Tooltip("The sound effects to choose from. With more than one, a random one plays each time.")]
    [SerializeField] private AudioClip[] clips;

    [Header("Volume and pitch")]
    [Tooltip("How loud the sound is. 1 = full volume.")]
    [SerializeField, Range(0f, 1f)] private float volume = 1f;
    [Tooltip("Each play, the pitch is nudged up or down by up to this much so the same clip sounds a little different every time. 0 = always identical.")]
    [SerializeField, Range(0f, 0.5f)] private float pitchVariation = 0.1f;

    [Header("Optional")]
    [Tooltip("Leave empty unless your project uses an Audio Mixer and you want this sound on one of its groups (for example an SFX group).")]
    [SerializeField] private AudioMixerGroup mixerGroup;
    [Tooltip("The shortest gap, in seconds, between two plays from this object. Stops the sound machine-gunning if the event fires many times at once.")]
    [SerializeField, Min(0f)] private float minGap = 0.05f;

    private float _lastPlayTime = -999f;

    /// <summary>Plays one of the clips. Choose this in the event's function dropdown.</summary>
    public void Play()
    {
        if (clips == null || clips.Length == 0)
        {
            Debug.LogWarning($"{name}: One Shot Sound has no clips. Drag your audio files into the Clips list.", this);
            return;
        }

        if (Time.unscaledTime - _lastPlayTime < minGap) return;
        _lastPlayTime = Time.unscaledTime;

        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (clip == null) return;

        float pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        pitch = Mathf.Max(0.1f, pitch);

        // A separate temporary object, so the sound is not cut off if this object is destroyed or switched off.
        GameObject temp = new GameObject("One Shot Sound (" + clip.name + ")");
        temp.transform.position = transform.position;

        AudioSource source = temp.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch;
        source.spatialBlend = 0f;        // 0 = 2D sound, the same loudness everywhere
        source.playOnAwake = false;
        if (mixerGroup != null) source.outputAudioMixerGroup = mixerGroup;
        source.Play();

        Destroy(temp, clip.length / pitch + 0.1f);
    }

    /// <summary>Same as Play, but with the float that Health's On Damaged event passes along. Use it for hurt sounds.</summary>
    public void PlayOnDamaged(float amount)
    {
        Play();
    }
}
