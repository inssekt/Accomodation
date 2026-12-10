using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class Pickup : MonoBehaviour
{
    // Type the pickups into the area below
    public enum Type { Plaster, EnergyDrink, Cig }
    public Type type;
    public float amount = 25f;
    [SerializeField] float bob = 0.05f;

    Vector3 home;

    void Start()
    {
        GetComponent<Collider2D>().isTrigger = true;
        home = transform.localPosition;
        var body = GetComponent<Rigidbody2D>();
        if (!body) body = gameObject.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.sleepMode = RigidbodySleepMode2D.NeverSleep;
    }

    void Update() => transform.localPosition = home + Vector3.up * Mathf.Sin(Time.time * 4f) * bob;

    // what the pickups do when the player collides with them
    void OnTriggerStay2D(Collider2D other)
    {
        var who = other.attachedRigidbody ? other.attachedRigidbody.gameObject : other.gameObject;
        if (!who.CompareTag("Player") || !who.TryGetComponent(out PlayerStats p)) return;
        if (type == Type.Plaster)
        {
            if (!p.Hurt) return;
            p.Heal(amount);
        }
        else if (type == Type.EnergyDrink) p.SpeedBoost(1.5f, amount);
        else if (type == Type.Cig) p.FireProof(amount);
        Sfx.Play(s => s.pickup);
        Destroy(gameObject);
    }
}
