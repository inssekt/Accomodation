using UnityEngine;

public class PlayerLook : MonoBehaviour
{
    public SpriteRenderer body, arms;
    public Sprite[] walkRight, walkLeft, walkUp, walkDown;
    public Sprite[] armsRight, armsLeft, armsUp, armsDown;
    public Sprite[] swingSide, swingUp;
    public Sprite[] dizzy, slip, getUp;
    public Sprite[] idle;
    public float idleFps = 4f, idleDelay = 0.4f;
    public int stunLoop = 6;
    public float fps = 12f, swingFps = 16f, pixels = 28f;
    public int idleFrame = 3;
    public Vector2 shoulderLeft = new(36, 28), shoulderRight = new(27, 28), shoulderUp = new(35, 27), shoulderDown = new(35, 28);

    public Vector2 Facing { get; private set; } = Vector2.down;
    public bool Swinging => swingT < (Side ? swingSide : swingUp).Length;

    Vector2 move, aim = Vector2.left;
    float walkT, idleT, swingT = 99, diedAt = -1;
    Stunnable stun;
    Health health;

    void Awake()
    {
        stun = GetComponent<Stunnable>();
        health = GetComponent<Health>();
    }

    bool Side => Mathf.Abs(aim.x) >= Mathf.Abs(aim.y);

    public void Move(Vector2 input) => move = input;

    public void Swing(Vector2 direction)
    {
        aim = direction;
        swingT = 0;
    }

    void LateUpdate()
    {
        if (Knocked()) return;

        bool walking = move.sqrMagnitude > 0.01f;
        if (walking) Facing = Mathf.Abs(move.x) >= Mathf.Abs(move.y) ? new Vector2(Mathf.Sign(move.x), 0) : new Vector2(0, Mathf.Sign(move.y));
        walkT = walking ? walkT + Time.deltaTime * fps : 0;

        var walk = Facing.x > 0 ? walkRight : Facing.x < 0 ? walkLeft : Facing.y > 0 ? walkUp : walkDown;
        var arm = Facing.x > 0 ? armsRight : Facing.x < 0 ? armsLeft : Facing.y > 0 ? armsUp : armsDown;
        int frame = walking ? (int)walkT % walk.Length : idleFrame;
        idleT = walking ? 0 : idleT + Time.deltaTime;

        swingT += Time.deltaTime * swingFps;
        // idle art only faces the camera and has the arms drawn in, so give a quick stop a moment first
        bool idling = !walking && idle.Length > 0 && !Swinging && idleT > idleDelay;
        body.sprite = idling ? idle[(int)((idleT - idleDelay) * idleFps) % idle.Length] : walk[frame];
        if (idling)
        {
            arms.sprite = null;
            return;
        }
        if (Swinging)
        {
            arms.sprite = (Side ? swingSide : swingUp)[(int)swingT];
            arms.flipX = Side && aim.x > 0;
            arms.flipY = !Side && aim.y < 0;
            var s = Side ? (aim.x > 0 ? shoulderRight : shoulderLeft) : (aim.y > 0 ? shoulderUp : shoulderDown);
            arms.transform.localPosition = new Vector3((s.x - 32) / pixels, (32 - s.y) / pixels);
        }
        else
        {
            arms.sprite = arm[frame % arm.Length];
            arms.flipX = arms.flipY = false;
            arms.transform.localPosition = Vector3.zero;
        }
    }

    bool Knocked()
    {
        bool dead = health && !health.IsAlive;
        bool stunned = stun && stun.IsStunned;
        if (!dead) diedAt = -1;
        if (!dead && !stunned) return false;

        arms.sprite = null;
        if (dead)
        {
            if (diedAt < 0) diedAt = Time.time;
            if (slip.Length > 0) body.sprite = slip[Mathf.Min((int)((Time.time - diedAt) * fps), slip.Length - 1)];
            return true;
        }

        float since = stun.Duration - stun.TimeRemaining;
        if (!stun.Slipped)
        {
            if (dizzy.Length > 0) body.sprite = dizzy[(int)(since * 10) % Mathf.Min(stunLoop, dizzy.Length)];
            return true;
        }

        float upTime = Mathf.Min(getUp.Length / fps, stun.Duration * 0.6f);
        if (getUp.Length > 0 && stun.TimeRemaining < upTime)
            body.sprite = getUp[Mathf.Clamp((int)((1 - stun.TimeRemaining / upTime) * getUp.Length), 0, getUp.Length - 1)];
        else if (slip.Length > 0)
            body.sprite = slip[Mathf.Min((int)(since * fps), slip.Length - 1)];
        return true;
    }
}
