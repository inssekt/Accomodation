using UnityEngine;

public class PlayerStats : MonoBehaviour
{
    public float speedMult = 1f;
    public bool fireProof;

    public bool Hurt => hp && hp.Current < hp.Max;
    public float BoostLeft => Mathf.Max(0f, boostEnd - Time.time);
    public float FireLeft => Mathf.Max(0f, fireEnd - Time.time);

    Health hp;
    float boostEnd, fireEnd;

    void Awake() => hp = GetComponent<Health>();

    // Plaster
    public void Heal(float x)
    {
        if (hp) hp.Heal(x);
    }

    // Energy Drink
    public void SpeedBoost(float mult, float secs)
    {
        speedMult = mult;
        boostEnd = Time.time + secs;
    }

    // Cig
    public void FireProof(float secs)
    {
        fireProof = true;
        fireEnd = Time.time + secs;
    }

    void Update()
    {
        if (speedMult != 1f && Time.time >= boostEnd) speedMult = 1f;
        if (fireProof && Time.time >= fireEnd) fireProof = false;
    }
}
