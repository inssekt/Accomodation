using System.Collections;
using UnityEngine;

public class Music : MonoBehaviour
{
    [Range(0, 1)] public float volume = 0.6f;

    static Music me;
    readonly AudioSource[] src = new AudioSource[2];
    int cur;

    static Music Me
    {
        get
        {
            if (!me) me = new GameObject("Music").AddComponent<Music>();
            return me;
        }
    }

    void Awake()
    {
        me = this;
        for (int i = 0; i < 2; i++)
        {
            src[i] = gameObject.AddComponent<AudioSource>();
            src[i].playOnAwake = false;
            src[i].volume = 0;
        }
    }

    public static AudioSource Play(AudioClip clip, float fade = 1f, bool loop = true)
    {
        var m = Me;
        var now = m.src[m.cur];
        if (clip && now.clip == clip && now.isPlaying) return now;
        m.cur ^= 1;
        var next = m.src[m.cur];
        next.Stop();
        next.clip = clip;
        next.loop = loop;
        next.volume = 0;
        if (clip) next.Play();
        m.StopAllCoroutines();
        m.StartCoroutine(m.Fade(now, next, fade));
        return next;
    }

    public static void Stop(float fade = 1f) => Play(null, fade);

    IEnumerator Fade(AudioSource from, AudioSource to, float time)
    {
        float start = from.volume;
        for (float t = 0; t < time; t += Time.unscaledDeltaTime)
        {
            from.volume = start * (1 - t / time);
            if (to.clip) to.volume = volume * t / time;
            yield return null;
        }
        from.Stop();
        from.volume = 0;
        to.volume = to.clip ? volume : 0;
    }
}
