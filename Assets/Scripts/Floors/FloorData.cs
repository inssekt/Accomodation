using System;
using UnityEngine;

[Serializable]
public class EnemyPick
{
    public EnemyBase prefab;
    [Min(1)] public int cost = 1;
    [Min(0)] public int weight = 10;
}

[CreateAssetMenu(menuName = "Accomodation/Floor", fileName = "Floor")]
public class FloorData : ScriptableObject
{
    public string title = "Basement";
    public Vector2Int roomCount = new Vector2Int(7, 10);
    [Range(0, 1)] [Tooltip("how often a room tries to be big or L shaped")]
    public float bigRooms = 0.25f;
    [Tooltip("skip the layout, the floor is just the boss room")]
    public bool bossOnly;
    public AudioClip music;

    [Header("rooms")]
    public RoomStyle[] styles = new RoomStyle[0];
    public RoomStyle startStyle;
    [Tooltip("hand made rooms, built off the room template")]
    public Room[] presets = new Room[0];
    [Range(0, 1)] public float presetChance = 0.3f;
    [Tooltip("empty = we just make a big room with a few waves in it")]
    public Room bossRoom;

    [Header("enemies")]
    public EnemyPick[] enemies = new EnemyPick[0];
    public int budget = 3;
    [Tooltip("extra budget per room away from the start")]
    public float budgetPerStep = 0.5f;
    public int maxBudget = 10;
    public int bossWaves = 3;

    [Header("pickups")]
    public Pickup[] drops = new Pickup[0];
    [Range(0, 1)] public float dropChance = 0.35f;
    public int stashCount = 3;

    public RoomStyle PickStyle(int doorCount, System.Random rng, bool rect = true)
    {
        var ok = Array.FindAll(styles, s => s && s.Fits(doorCount) && (rect || s.CanTurn));
        if (ok.Length == 0) ok = Array.FindAll(styles, s => s && (rect || s.CanTurn));
        if (ok.Length == 0) ok = Array.FindAll(styles, s => s);
        return ok.Length == 0 ? null : ok[rng.Next(ok.Length)];
    }

    public int BudgetFor(int depth) => Mathf.Min(maxBudget, Mathf.RoundToInt(budget + depth * budgetPerStep));
}
