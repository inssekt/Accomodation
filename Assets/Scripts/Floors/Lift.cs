using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class Lift : MonoBehaviour
{
    [SerializeField] float bob = 0.06f;

    Collider2D col;
    bool armed, checkedSpawn, gone;
    Vector3 home;

    void Start()
    {
        col = GetComponent<Collider2D>();
        col.isTrigger = true;
        home = transform.localPosition;
        var body = GetComponent<Rigidbody2D>();
        if (!body) body = gameObject.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.sleepMode = RigidbodySleepMode2D.NeverSleep;
    }

    void Update() => transform.localPosition = home + Vector3.up * Mathf.Sin(Time.unscaledTime * 3f) * bob;

    void FixedUpdate()
    {
        if (checkedSpawn) return;
        checkedSpawn = true;
        var hits = new List<Collider2D>();
        col.Overlap(hits);
        armed = !hits.Exists(IsPlayer);
    }

    static bool IsPlayer(Collider2D c) => (c.attachedRigidbody ? c.attachedRigidbody.gameObject : c.gameObject).CompareTag("Player");

    void OnTriggerExit2D(Collider2D other)
    {
        if (IsPlayer(other)) armed = true;
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (gone || !armed || !checkedSpawn || !IsPlayer(other)) return;
        gone = true;
        Sfx.Play(s => s.lift);
        if (GameManager.I) GameManager.I.NextFloor();
    }
}
