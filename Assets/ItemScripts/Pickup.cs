using UnityEngine;

public class Pickup : MonoBehaviour
{
    // Type the pickups into the area below
    public enum Type { Plaster, EnergyDrink, Cig }
    public Type type;
    public float amount = 25f;
    void OnTriggerEnter2D(Collider2D other)
    {
        // what the pickups do when the player collides with them
        if (!other.CompareTag("Player")) return;
        var p = other.GetComponent<PlayerStats>();
        if (type == Type.Plaster) p.Heal(amount);
        else if (type == Type.EnergyDrink) p.SpeedBoost(1.5f, amount);
        else if (type == Type.Cig) p.FireProof(amount);
        Destroy(gameObject);
    }
}