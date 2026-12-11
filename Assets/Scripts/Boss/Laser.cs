using UnityEngine;

public class Laser : MonoBehaviour
{
    public enum State { Off, Warn, Cold, Hot }

    [Tooltip("thin line that shows where it's about to fire")]
    [SerializeField] SpriteRenderer beam;
    [Tooltip("art is drawn pointing down. head sits at the muzzle, body gets tiled the rest of the way")]
    [SerializeField] SpriteRenderer head, body;
    [SerializeField] Sprite[] charge = new Sprite[0], headLoop = new Sprite[0], bodyLoop = new Sprite[0];
    [SerializeField] float fps = 24f;
    [SerializeField] float headLength = 0.64f;

    [SerializeField] float damage = 15f;
    [SerializeField] float hitEvery = 0.5f;
    [SerializeField] float maxLength = 20f;
    [SerializeField] float warnWidth = 0.06f, coldWidth = 0.14f, hotWidth = 0.34f;
    [SerializeField] Color warnColor = new Color(1f, 0.3f, 0.8f, 0.35f);
    [SerializeField] Color coldColor = new Color(1f, 0.35f, 0.85f, 0.55f);
    [SerializeField] Color hotColor = new Color(1f, 0.85f, 1f, 1f);

    public float Angle { get; set; }
    public State Now { get; private set; }

    Transform player;
    Health playerHp;
    float nextHit;
    float width;
    float since;

    public void Set(State s)
    {
        if (s == Now) return;
        if (s == State.Warn) Sfx.Play(b => b.laserWarn);
        if (s == State.Hot) Sfx.Play(b => b.laserZap);
        if (s == State.Warn || Now == State.Off || Now == State.Warn) since = 0;
        Now = s;
    }

    void LateUpdate()
    {
        since += Time.deltaTime;
        bool art = head && body && headLoop.Length > 0 && bodyLoop.Length > 0;
        bool line = false, cap = false, rest = false;

        if (Now == State.Off) width = 0;
        else
        {
            float want = Now == State.Hot ? hotWidth : Now == State.Cold ? coldWidth : warnWidth;
            width = Mathf.MoveTowards(width, want, Time.deltaTime * 4f);
            var from = (Vector2)transform.position;
            var dir = new Vector2(Mathf.Cos(Angle * Mathf.Deg2Rad), Mathf.Sin(Angle * Mathf.Deg2Rad));
            var hit = Physics2D.Raycast(from, dir, maxLength, LayerMask.GetMask("Walls"));
            float len = hit ? hit.distance : maxLength;
            var tint = Now == State.Hot ? hotColor : Now == State.Cold ? coldColor : warnColor;

            line = Now == State.Warn || !art;
            if (line)
            {
                beam.color = tint;
                var size = beam.sprite.bounds.size;
                beam.transform.SetPositionAndRotation(from + dir * len * 0.5f, Quaternion.Euler(0, 0, Angle));
                beam.transform.localScale = new Vector3(len / size.x, Mathf.Max(width, 0.02f) / size.y, 1);
            }

            if (art)
            {
                int frame = Mathf.FloorToInt(since * fps);
                var down = Quaternion.Euler(0, 0, Angle + 90);
                var squash = new Vector3(Now == State.Warn ? 1 : Mathf.Clamp01(width / hotWidth), 1, 1);
                if (Now != State.Warn) tint.a = Now == State.Hot ? 1 : coldColor.a;
                else tint = Color.white;

                cap = Now != State.Warn || charge.Length > 0;
                head.sprite = Now != State.Warn ? headLoop[frame % headLoop.Length]
                    : charge.Length > 0 ? charge[frame < charge.Length ? frame : charge.Length - 4 + frame % 4] : head.sprite;
                head.color = tint;
                head.transform.SetPositionAndRotation(from, down);
                head.transform.localScale = squash;

                rest = Now != State.Warn && len > headLength;
                if (rest)
                {
                    body.sprite = bodyLoop[frame % bodyLoop.Length];
                    body.color = tint;
                    body.size = new Vector2(body.sprite.bounds.size.x, len - headLength);
                    body.transform.SetPositionAndRotation(from + dir * headLength, down);
                    body.transform.localScale = squash;
                }
            }

            if (Now == State.Hot) Burn(from, dir, len);
        }

        if (beam) beam.enabled = line;
        if (head) head.enabled = cap;
        if (body) body.enabled = rest;
    }

    void Burn(Vector2 from, Vector2 dir, float len)
    {
        if (!player)
        {
            var p = GameObject.FindWithTag("Player");
            if (!p) return;
            player = p.transform;
            playerHp = p.GetComponent<Health>();
        }
        if (!playerHp || Time.time < nextHit) return;

        var rel = (Vector2)player.position - from;
        float along = Mathf.Clamp(Vector2.Dot(rel, dir), 0, len);
        if ((rel - dir * along).magnitude > width * 0.5f + 0.15f) return;
        nextHit = Time.time + hitEvery;
        playerHp.TakeDamage(damage, new Vector2(-dir.y, dir.x) * Mathf.Sign(Vector2.Dot(rel, new Vector2(-dir.y, dir.x))));
    }
}
