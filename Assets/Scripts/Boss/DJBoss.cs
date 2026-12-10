using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DJBoss : EnemyBase
{
    [Serializable]
    public class Phase
    {
        [Tooltip("the sprite/animator for this phase, gets switched on when the phase starts")]
        public GameObject look;
        public AudioClip music;
        public float bpm = 180;
        [Tooltip("seconds into the track where the first beat lands")]
        public float firstBeat;
        public float bulletSpeed = 4f;
        public Color[] bulletColors = { Color.white };
    }

    [SerializeField] Phase[] phases = new Phase[2];
    [SerializeField, Range(0, 1)] float phaseTwoAt = 0.5f;
    [SerializeField] AudioClip transition;
    [SerializeField] float transitionTime = 4f;

    [Header("shooting")]
    [SerializeField] EnemyProjectile bullet;
    [SerializeField] Transform muzzle;
    [SerializeField] float damage = 10f;
    [SerializeField] Laser[] lasers = new Laser[0];

    [Header("moving")]
    [SerializeField] float strafe = 1.5f;
    [SerializeField] float moveSpeed = 2f;

    int phase = -1;
    bool switching;
    float beat, songTime, lastT, flash;
    AudioSource song;
    Vector3 home;
    float wantX;
    readonly List<EnemyProjectile> shots = new List<EnemyProjectile>();
    Coroutine show;

    Phase P => phases[Mathf.Max(phase, 0)];

    protected override void Awake()
    {
        base.Awake();
        home = transform.position;
        health.onDamaged.AddListener(Hurt);
        health.onDied.AddListener(Died);
        for (int i = 0; i < phases.Length; i++)
            if (phases[i].look) phases[i].look.SetActive(i == 0);
    }

    void Start()
    {
        Hud.Boss = health;
        show = StartCoroutine(Show());
    }

    protected override void Tick()
    {
        Clock();
        var look = P.look ? P.look.transform : null;
        if (look)
        {
            float k = 1 - Mathf.Repeat(beat, 1);
            look.localScale = new Vector3(1 + 0.06f * k * k * k, 1 - 0.05f * k * k * k, 1);
        }
        var p = transform.position;
        p.x = Mathf.MoveTowards(p.x, home.x + wantX, moveSpeed * Time.deltaTime);
        transform.position = p;

        if (flash > Time.time) SetTint(new Color(1, 0.5f, 0.5f));
        else if (switching) SetTint(Color.Lerp(Color.white, new Color(1, 0.4f, 1), Mathf.PingPong(Time.time * 6, 1)));
        else ClearTint();
    }

    void Clock()
    {
        if (song && song.clip && song.isPlaying)
        {
            float t = song.timeSamples / (float)song.clip.frequency;
            if (t < lastT) songTime += song.clip.length;
            lastT = t;
            beat = (songTime + t - P.firstBeat) * P.bpm / 60f;
        }
        else if (Time.timeScale > 0) beat += Time.deltaTime * P.bpm / 60f;
    }

    void StartPhase(int i)
    {
        phase = i;
        for (int k = 0; k < phases.Length; k++)
            if (phases[k].look) phases[k].look.SetActive(k == i);
        if (P.look) spriteRenderer = P.look.GetComponentInChildren<SpriteRenderer>();
        songTime = 0;
        lastT = 0;
        beat = -P.firstBeat * P.bpm / 60f;
        song = P.music ? Music.Play(P.music, 0.3f) : null;
    }

    IEnumerator Show()
    {
        StartPhase(0);
        yield return Until(0);
        while (health.IsAlive)
        {
            var steps = phase == 0
                ? new Func<IEnumerator>[] { Rings, Sweep, Bursts }
                : new Func<IEnumerator>[] { Spiral, Cross, Pendulum };
            foreach (var step in steps)
            {
                yield return Run(step());
                if (switching) break;
                yield return Move();
            }
            if (switching) yield return Transition();
        }
    }

    IEnumerator Run(IEnumerator step)
    {
        bool done = false;
        var c = StartCoroutine(Wrap(step, () => done = true));
        while (!done && !switching && health.IsAlive) yield return null;
        if (!done) StopCoroutine(c);
        foreach (var l in lasers) l.Set(Laser.State.Off);
    }

    static IEnumerator Wrap(IEnumerator e, Action end)
    {
        yield return e;
        end();
    }

    IEnumerator Until(float b)
    {
        while (beat < b || Time.timeScale == 0) yield return null;
    }

    float Next(float every) => Mathf.Floor(beat / every + 1) * every;

    IEnumerator Move()
    {
        float start = Next(1);
        wantX = Mathf.Clamp(-Mathf.Sign(transform.position.x - home.x) * UnityEngine.Random.Range(0.5f, 1f) * strafe, -strafe, strafe);
        yield return Until(start + 2);
    }

    IEnumerator Rings()
    {
        float start = Next(2);
        for (int i = 0; i < 8; i++)
        {
            yield return Until(start + i * 2);
            Ring(12, i * 15, P.bulletSpeed, i);
        }
        yield return Until(start + 16);
    }

    IEnumerator Bursts()
    {
        float start = Next(2);
        for (int i = 0; i < 4; i++)
        {
            float b = start + i * 4;
            yield return Until(b);
            Aimed(3, 22, P.bulletSpeed * 1.1f, 0);
            yield return Until(b + 0.5f);
            Aimed(3, 22, P.bulletSpeed * 1.1f, 1);
            yield return Until(b + 1);
            Aimed(5, 18, P.bulletSpeed * 1.1f, 0);
        }
        yield return Until(start + 16);
    }

    IEnumerator Sweep()
    {
        if (lasers.Length == 0) yield break;
        var l = lasers[0];
        float side = UnityEngine.Random.value < 0.5f ? -1 : 1;
        float a0 = -90 - 70 * side, a1 = -90 + 70 * side;
        float start = Next(2);
        yield return Until(start);
        l.Angle = a0;
        l.Set(Laser.State.Warn);
        yield return Until(start + 4);
        float end = start + 12;
        int shot = 0;
        while (beat < end)
        {
            float k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start + 4, end, beat));
            l.Angle = Mathf.Lerp(a0, a1, k);
            l.Set(Mathf.Repeat(beat, 2) < 1 ? Laser.State.Hot : Laser.State.Cold);
            if (beat >= start + 4 + shot * 2)
            {
                Aimed(1, 0, P.bulletSpeed, shot++);
            }
            yield return null;
        }
        l.Set(Laser.State.Off);
    }

    IEnumerator Spiral()
    {
        float start = Next(2);
        for (int i = 0; i < 28; i++)
        {
            yield return Until(start + i * 0.5f);
            Ring(5, i * 17, P.bulletSpeed * 0.9f, i);
            if (i % 4 == 0) Ring(5, -i * 17, P.bulletSpeed * 0.6f, i + 1);
        }
        yield return Until(start + 16);
    }

    IEnumerator Cross()
    {
        if (lasers.Length < 2) yield break;
        float start = Next(2);
        yield return Until(start);
        lasers[0].Angle = -170;
        lasers[1].Angle = -10;
        foreach (var l in lasers) l.Set(Laser.State.Warn);
        yield return Until(start + 2);
        int ring = 0;
        while (beat < start + 18)
        {
            float k = Mathf.PingPong(Mathf.InverseLerp(start + 2, start + 18, beat) * 2, 1);
            k = Mathf.SmoothStep(0, 1, k);
            lasers[0].Angle = Mathf.Lerp(-170, -10, k);
            lasers[1].Angle = Mathf.Lerp(-10, -170, k);
            var s = Mathf.Repeat(beat, 1) < 0.5f ? Laser.State.Hot : Laser.State.Cold;
            foreach (var l in lasers) l.Set(s);
            if (beat >= start + 2 + ring * 4) Ring(8, ring * 22, P.bulletSpeed * 0.8f, ring++);
            yield return null;
        }
    }

    IEnumerator Pendulum()
    {
        if (lasers.Length < 2) yield break;
        float start = Next(2);
        yield return Until(start);
        foreach (var l in lasers) l.Set(Laser.State.Warn);
        int shot = 0;
        while (beat < start + 18)
        {
            float swing = 60 * Mathf.Sin((beat - start) * Mathf.PI / 8);
            lasers[0].Angle = -90 + 25 + swing;
            lasers[1].Angle = -90 - 25 - swing;
            if (beat >= start + 2)
            {
                var s = Mathf.Repeat(beat, 1) < 0.5f ? Laser.State.Hot : Laser.State.Cold;
                foreach (var l in lasers) l.Set(s);
                if (beat >= start + 2 + shot * 2) Aimed(3, 15, P.bulletSpeed * 1.15f, shot++);
            }
            yield return null;
        }
    }

    IEnumerator Transition()
    {
        health.Invulnerable = true;
        foreach (var l in lasers) l.Set(Laser.State.Off);
        Pop();
        wantX = 0;
        if (transition) Music.Play(transition, 0.4f, false);
        else Music.Stop(0.5f);
        song = null;
        if (CameraShake.Instance) CameraShake.Instance.Play(0.5f, 0.15f, 25f);
        for (float t = 0; t < transitionTime; t += Time.deltaTime) yield return null;
        switching = false;
        StartPhase(1);
        health.Invulnerable = false;
        if (CameraShake.Instance) CameraShake.Instance.Play(0.25f, 0.2f, 30f);
        yield return Until(0);
    }

    void Hurt(float _)
    {
        flash = Time.time + 0.08f;
        if (phase == 0 && !switching && health.Current <= health.Max * phaseTwoAt && phases.Length > 1)
        {
            switching = true;
            health.Invulnerable = true;
        }
    }

    void Died()
    {
        if (show != null) StopCoroutine(show);
        StopAllCoroutines();
        foreach (var l in lasers) l.Set(Laser.State.Off);
        Pop();
        Music.Stop(1.5f);
        if (CameraShake.Instance) CameraShake.Instance.Play(0.6f, 0.25f, 30f);
        if (Hud.Boss == health) Hud.Boss = null;
    }

    void Pop()
    {
        foreach (var s in shots)
            if (s && !s.HasHit) Destroy(s.gameObject);
        shots.Clear();
    }

    Vector2 From => muzzle ? (Vector2)muzzle.position : (Vector2)transform.position;

    void Ring(int count, float offset, float speed, int colour)
    {
        Sfx.Play(s => s.bossShot);
        for (int i = 0; i < count; i++)
        {
            float a = (offset + 360f * i / count) * Mathf.Deg2Rad;
            Fire(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), speed, colour);
        }
    }

    void Aimed(int count, float spread, float speed, int colour)
    {
        Sfx.Play(s => s.bossShot, count > 1 ? 1 : 0.6f);
        var to = HasTarget ? (Vector2)target.position - From : Vector2.down;
        float baseA = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            float a = (baseA + (i - (count - 1) * 0.5f) * spread) * Mathf.Deg2Rad;
            Fire(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), speed, colour);
        }
    }

    void Fire(Vector2 dir, float speed, int colour)
    {
        if (!bullet) return;
        var b = Instantiate(bullet, From, Quaternion.identity, transform.parent);
        b.Launch(dir, speed, damage, 7f);
        var cols = P.bulletColors;
        if (cols != null && cols.Length > 0)
        {
            var sr = b.GetComponentInChildren<SpriteRenderer>();
            if (sr) sr.color = cols[Mathf.Abs(colour) % cols.Length];
        }
        shots.RemoveAll(s => !s);
        shots.Add(b);
    }
}
