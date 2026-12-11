using UnityEngine;

// bullets turn to face where they're going, notes look better standing up with a little wobble
public class Upright : MonoBehaviour
{
    [SerializeField] float wobble = 15f;
    [SerializeField] float speed = 9f;

    float seed;

    void Awake() => seed = Random.value * 10f;

    void LateUpdate() => transform.rotation = Quaternion.Euler(0, 0, Mathf.Sin((Time.time + seed) * speed) * wobble);
}
