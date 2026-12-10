using UnityEngine;

public class Laser : MonoBehaviour
{
    public enum State { Off, Warn, Cold, Hot }

    [SerializeField] SpriteRenderer beam;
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

    public void Set(State s)
    {
        if (s == Now) return;
        if (s == State.Warn) Sfx.Play(b => b.laserWarn);
        if (s == State.Hot) Sfx.Play(b => b.laserZap);
        Now = s;
    }

    void LateUpdate()
    {
        if (Now == State.Off)
        {
            beam.enabled = false;
            width = 0;
            return;
        }

        float want = Now == State.Hot ? hotWidth : Now == State.Cold ? coldWidth : warnWidth;
        width = Mathf.MoveTowards(width, want, Time.deltaTime * 4f);
        var from = (Vector2)transform.position;
        var dir = new Vector2(Mathf.Cos(Angle * Mathf.Deg2Rad), Mathf.Sin(Angle * Mathf.Deg2Rad));
        var hit = Physics2D.Raycast(from, dir, maxLength, LayerMask.GetMask("Walls"));
        float len = hit ? hit.distance : maxLength;

        beam.enabled = true;
        beam.color = Now == State.Hot ? hotColor : Now == State.Cold ? coldColor : warnColor;
        var size = beam.sprite.bounds.size;
        beam.transform.SetPositionAndRotation(from + dir * len * 0.5f, Quaternion.Euler(0, 0, Angle));
        beam.transform.localScale = new Vector3(len / size.x, Mathf.Max(width, 0.02f) / size.y, 1);

        if (Now == State.Hot) Burn(from, dir, len);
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
