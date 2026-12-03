using UnityEngine;
using System.Collections;

public class PlayerStats : MonoBehaviour
{
    // Player stats and any other variables you want to add like fire proof , speed boost, etc.
    public float health = 50f, maxHealth = 100f;
    public float moveSpeed = 5f;
    public bool fireProof;

    // Plaster
    public void Heal(float x) => health = Mathf.Min(health + x, maxHealth);

    // Energy Drink
    public void SpeedBoost(float mult, float secs) { StopCoroutine("Boost"); StartCoroutine(Boost(mult, secs)); }
    IEnumerator Boost(float mult, float secs)
    {
        moveSpeed = 5f * mult;
        yield return new WaitForSeconds(secs);
        moveSpeed = 5f;
    }

    // Cig 
    public void FireProof(float secs) { StopCoroutine("Fire"); StartCoroutine(Fire(secs)); }
    IEnumerator Fire(float secs)
    {
        fireProof = true;
        yield return new WaitForSeconds(secs);
        fireProof = false;
    }
}
