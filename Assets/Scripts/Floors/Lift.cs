using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class Lift : MonoBehaviour
{
    [SerializeField] float bob = 0.06f;
    [Tooltip("if you were stood on it when it appeared you have to step off and back on")]
    [SerializeField] float armDelay = 1f;

    bool gone;
    float armAt;
    Vector3 home;

    void Start()
    {
        GetComponent<Collider2D>().isTrigger = true;
        home = transform.localPosition;
        armAt = Time.time + armDelay;
    }

    void Update()
    {
        transform.localPosition = home + Vector3.up * Mathf.Sin(Time.time * 3f) * bob;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (gone || Time.time < armAt) return;
        var who = other.attachedRigidbody ? other.attachedRigidbody.gameObject : other.gameObject;
        if (!who.CompareTag("Player")) return;
        gone = true;
        if (GameManager.I) GameManager.I.NextFloor();
    }
}
