using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class Sound
{
    public AudioClip[] clips = new AudioClip[0];
    [Range(0, 1)] public float volume = 1;
    public float pitch = 1;
    [Range(0, 0.5f)] public float pitchWobble = 0.06f;
    [Tooltip("ignores repeats closer than this, stops 12 bullets making 12 sounds")]
    public float gap = 0.04f;
    [NonSerialized] public float last = -1;
}

public class Sfx : MonoBehaviour
{
    static Sfx me;
    static SoundBank bank;
    readonly List<AudioSource> pool = new List<AudioSource>();

    public static SoundBank Bank
    {
        get
        {
            if (!bank) bank = Resources.Load<SoundBank>("Sounds");
            if (!bank) bank = ScriptableObject.CreateInstance<SoundBank>();
            return bank;
        }
    }

    public static void Play(Func<SoundBank, Sound> pick, float volume = 1, float pitch = 1, float delay = 0)
    {
        var s = pick(Bank);
        if (s == null || s.clips.Length == 0) return;
        if (Time.unscaledTime - s.last < s.gap) return;
        var clip = s.clips[UnityEngine.Random.Range(0, s.clips.Length)];
        if (!clip) return;
        s.last = Time.unscaledTime;

        if (!me) me = new GameObject("Sfx").AddComponent<Sfx>();
        var src = me.Free();
        src.clip = clip;
        src.volume = s.volume * volume * Bank.volume;
        src.pitch = s.pitch * pitch * (1 + UnityEngine.Random.Range(-s.pitchWobble, s.pitchWobble));
        src.PlayDelayed(delay);
    }

    // a looping source stuck on something, caller starts and stops it
    public static AudioSource Loop(GameObject on, Func<SoundBank, Sound> pick)
    {
        var s = pick(Bank);
        if (s == null || s.clips.Length == 0 || !s.clips[0]) return null;
        var src = on.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = true;
        src.clip = s.clips[UnityEngine.Random.Range(0, s.clips.Length)];
        src.volume = s.volume * Bank.volume;
        src.pitch = s.pitch;
        return src;
    }

    AudioSource Free()
    {
        foreach (var a in pool)
            if (!a.isPlaying) return a;
        if (pool.Count >= 24) return pool[UnityEngine.Random.Range(0, pool.Count)];
        var src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.ignoreListenerPause = false;
        pool.Add(src);
        return src;
    }
}
