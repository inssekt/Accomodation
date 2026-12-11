using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DJBoss : EnemyBase
{
    [Serializable]
    public class Phase
    {
        [Tooltip("dj bobbing behind the decks, 2 beats round")]
        public Sprite[] bop = new Sprite[0];
        [Tooltip("drawn pointing right, flipped when you're on the left")]
        public Sprite[] point = new Sprite[0];
        [Tooltip("decks and speakers, pumps once a beat")]
        public Sprite[] set = new Sprite[0];
        public AudioClip music;
        public float bpm = 180;
        [Tooltip("seconds into the track where the first beat lands")]
        public float firstBeat;
        public float bulletSpeed = 4f;
        public Color[] bulletColors = { Color.white };
        [Tooltip("bullet sprites, picked in turn and tinted with the colours above")]
        public Sprite[] notes = new Sprite[0];
    }

    [SerializeField] Phase[] phases = new Phase[2];
    [SerializeField, Range(0, 1)] float phaseTwoAt = 0.5f;
    [SerializeField] AudioClip transition;
    [SerializeField] float transitionTime = 4f;

    [Header("art")]
    [SerializeField] SpriteRenderer dj;
    [SerializeField] SpriteRenderer decks;
    [SerializeField] SpriteRenderer boom;
    [SerializeField] Sprite[] taunt = new Sprite[0];
    [SerializeField] Sprite[] death = new Sprite[0];
    [SerializeField] float tauntFps = 3, pointFps = 8, deathFps = 10;

    [Header("shooting")]
    [SerializeField] EnemyProjectile bullet;
    [SerializeField] Transform muzzle;
    [SerializeField] float damage = 10f;
    [SerializeField] Laser[] lasers = new Laser[0];

    [Header("lasers that cross the whole room")]
    [Tooltip("slower than the player, so you can outrun it")]
    [SerializeField] float sweepSpeed = 2.2f;
    [Tooltip("how much floor it leaves at the far end")]
    [SerializeField] float safeStrip = 1.6f;

    [Header("moving")]
    [SerializeField] float strafe = 1.5f;
    [SerializeField] float moveSpeed = 2f;

    int phase = -1, noteTurn;
    bool switching, taunting;
    float pointAt = -9;
    bool pointLeft;
    float beat, songTime, lastT, flash;
    AudioSource song;
    Vector3 home;
    float wantX;
    readonly List<EnemyProjectile> shots = new List<EnemyProjectile>();
    Coroutine show;
    Laser[] wall = new Laser[0];
    Room room;

    Phase P => phases[Mathf.Max(phase, 0)];

    protected override void Awake()
    {
        base.Awake();
        home = transform.position;
        health.onDamaged.AddListener(Hurt);
        health.onDied.AddListener(Died);
        if (dj) spriteRenderer = dj;
        if (boom) boom.enabled = false;
        room = GetComponentInParent<Room>();
        if (lasers.Length > 0)
        {
            var into = room ? room.transform : transform.parent;
            wall = new[] { Instantiate(lasers[0], into), Instantiate(lasers[0], into) };
            foreach (var l in wall) l.name = "room laser";
        }
    }

    Rect Arena
    {
        get
        {
            return room ? room.FloorRect : new Rect(home.x - 6, home.y - 8, 12, 9);
        }
    }

    void AllOff()
    {
        foreach (var l in lasers) l.Set(Laser.State.Off);
        foreach (var l in wall) if (l) l.Set(Laser.State.Off);
    }

    void Start()
    {
        Hud.Boss = health;
        show = StartCoroutine(Show());
    }

    protected override void Tick()
    {
        Clock();
        Animate();
        var p = transform.position;
        p.x = Mathf.MoveTowards(p.x, home.x + wantX, moveSpeed * Time.deltaTime);
        transform.position = p;

        if (flash > Time.time) SetTint(new Color(1, 0.5f, 0.5f));
        else if (switching) SetTint(Color.Lerp(Color.white, new Color(1, 0.4f, 1), Mathf.PingPong(Time.time * 6, 1)));
        else ClearTint();
    }

    void Animate()
    {
        if (taunting) return;
        var ph = P;
        if (decks && ph.set.Length > 0)
            decks.sprite = ph.set[(3 + (int)(Mathf.Repeat(beat, 1) * ph.set.Length)) % ph.set.Length];
        if (!dj) return;
        float into = (Time.time - pointAt) * pointFps;
        if (into < ph.point.Length)
        {
            dj.sprite = ph.point[(int)into];
            dj.flipX = pointLeft;
        }
        else if (ph.bop.Length > 0)
        {
            dj.sprite = ph.bop[(int)(Mathf.Repeat(beat, 2) / 2 * ph.bop.Length) % ph.bop.Length];
            dj.flipX = false;
        }
    }

    IEnumerator Taunt()
    {
        if (!dj || taunt.Length == 0) yield break;
        taunting = true;
        health.Invulnerable = true;
        if (decks && phases[0].set.Length > 0) decks.sprite = phases[0].set[0];
        for (float t = 0; t < taunt.Length / tauntFps; t += Time.deltaTime)
        {
            dj.sprite = taunt[Mathf.Min(taunt.Length - 1, (int)(t * tauntFps))];
            yield return null;
        }
        taunting = false;
        health.Invulnerable = false;
    }

    IEnumerator Boom()
    {
        if (!boom || death.Length == 0) yield break;
        boom.enabled = true;
        for (float t = 0; t < death.Length / deathFps; t += Time.deltaTime)
        {
            int f = Mathf.Min(death.Length - 1, (int)(t * deathFps));
            boom.sprite = death[f];
            // the fireball covers him by about here
            if (f >= 6) { if (dj) dj.enabled = false; if (decks) decks.enabled = false; }
            yield return null;
        }
        boom.enabled = false;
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
        songTime = 0;
        lastT = 0;
        beat = -P.firstBeat * P.bpm / 60f;
        song = P.music ? Music.Play(P.music, 0.3f) : null;
    }

    IEnumerator Show()
    {
        yield return Taunt();
        StartPhase(0);
        yield return Until(0);
        while (health.IsAlive)
        {
            var steps = phase == 0
                ? new Func<IEnumerator>[] { Rings, Wipe, Sweep, Bursts }
                : new Func<IEnumerator>[] { Spiral, Squeeze, Cross, Drop, Pendulum };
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
        AllOff();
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

    // one beam from the top wall, starts on your side and walks across the room
    IEnumerator Wipe()
    {
        if (wall.Length == 0) yield break;
        var box = Arena;
        var l = wall[0];
        bool fromLeft = HasTarget ? target.position.x < box.center.x : UnityEngine.Random.value < 0.5f;
        float x0 = fromLeft ? box.xMin + 0.3f : box.xMax - 0.3f;
        float x1 = fromLeft ? box.xMax - safeStrip : box.xMin + safeStrip;
        l.Angle = -90;
        l.transform.position = new Vector2(x0, box.yMax - 0.05f);
        float start = Next(2);
        yield return Until(start);
        l.Set(Laser.State.Warn);
        yield return Until(start + 3);
        l.Set(Laser.State.Hot);
        float go = start + 3, beats = Mathf.Abs(x1 - x0) / sweepSpeed * P.bpm / 60f;
        int shot = 0;
        while (beat < go + beats)
        {
            float x = Mathf.Lerp(x0, x1, Mathf.InverseLerp(go, go + beats, beat));
            l.transform.position = new Vector2(x, box.yMax - 0.05f);
            if (beat >= go + 1 + shot * 3) Aimed(1, 0, P.bulletSpeed * 0.8f, shot++);
            yield return null;
        }
        l.Set(Laser.State.Off);
        yield return Until(go + beats + 1);
    }

    // two beams close in from the side walls and stop with a gap somewhere in the middle
    IEnumerator Squeeze()
    {
        if (wall.Length < 2) yield break;
        var box = Arena;
        float gap = safeStrip * 1.4f;
        float mid = box.center.x + UnityEngine.Random.Range(-0.25f, 0.25f) * box.width;
        float y = box.yMax - 0.05f;
        wall[0].Angle = wall[1].Angle = -90;
        wall[0].transform.position = new Vector2(box.xMin + 0.3f, y);
        wall[1].transform.position = new Vector2(box.xMax - 0.3f, y);
        float start = Next(2);
        yield return Until(start);
        foreach (var l in wall) l.Set(Laser.State.Warn);
        yield return Until(start + 3);
        foreach (var l in wall) l.Set(Laser.State.Hot);
        float go = start + 3;
        float beats = Mathf.Max(mid - gap / 2 - box.xMin, box.xMax - mid - gap / 2) / sweepSpeed * P.bpm / 60f;
        int ring = 0;
        while (beat < go + beats + 2)
        {
            float k = Mathf.InverseLerp(go, go + beats, beat);
            wall[0].transform.position = new Vector2(Mathf.Lerp(box.xMin + 0.3f, mid - gap / 2, k), y);
            wall[1].transform.position = new Vector2(Mathf.Lerp(box.xMax - 0.3f, mid + gap / 2, k), y);
            if (beat >= go + ring * 4) Ring(6, ring * 30, P.bulletSpeed * 0.6f, ring++);
            yield return null;
        }
        foreach (var l in wall) l.Set(Laser.State.Off);
    }

    // a flat beam out of the side wall that comes down the room
    IEnumerator Drop()
    {
        if (wall.Length == 0) yield break;
        var box = Arena;
        var l = wall[0];
        bool fromLeft = UnityEngine.Random.value < 0.5f;
        float x = fromLeft ? box.xMin + 0.05f : box.xMax - 0.05f;
        float y0 = box.yMax - 0.3f, y1 = box.yMin + safeStrip;
        l.Angle = fromLeft ? 0 : 180;
        l.transform.position = new Vector2(x, y0);
        float start = Next(2);
        yield return Until(start);
        l.Set(Laser.State.Warn);
        yield return Until(start + 3);
        l.Set(Laser.State.Hot);
        float go = start + 3, beats = (y0 - y1) / sweepSpeed * P.bpm / 60f;
        int shot = 0;
        while (beat < go + beats)
        {
            l.transform.position = new Vector2(x, Mathf.Lerp(y0, y1, Mathf.InverseLerp(go, go + beats, beat)));
            if (beat >= go + 1 + shot * 2) Aimed(3, 18, P.bulletSpeed, shot++);
            yield return null;
        }
        l.Set(Laser.State.Off);
        yield return Until(go + beats + 1);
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
        AllOff();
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
        AllOff();
        Pop();
        Music.Stop(1.5f);
        if (CameraShake.Instance) CameraShake.Instance.Play(0.6f, 0.25f, 30f);
        StartCoroutine(Boom());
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
        pointAt = Time.time;
        pointLeft = to.x < 0;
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
        var sr = b.GetComponentInChildren<SpriteRenderer>();
        var cols = P.bulletColors;
        if (sr && cols != null && cols.Length > 0) sr.color = cols[Mathf.Abs(colour) % cols.Length];
        if (sr && P.notes != null && P.notes.Length > 0) sr.sprite = P.notes[noteTurn++ % P.notes.Length];
        shots.RemoveAll(s => !s);
        shots.Add(b);
    }
}
