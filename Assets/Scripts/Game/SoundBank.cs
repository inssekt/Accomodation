using UnityEngine;

// lives at Resources/Sounds so anything can play from it without a scene reference
[CreateAssetMenu(menuName = "Accomodation/Sound Bank")]
public class SoundBank : ScriptableObject
{
    [Range(0, 1)] public float volume = 0.8f;

    [Header("player")]
    public Sound swing;
    public Sound hurt;
    public Sound parry;
    public Sound block;
    public Sound pickup;

    [Header("enemies")]
    public Sound hit;
    public Sound scream;
    public Sound splat;
    public Sound shoot;
    public Sound windup;
    public Sound strike;
    public Sound stomp;
    public Sound charge;
    public Sound gulp;
    public Sound boing;
    public Sound smash;
    public Sound rumble;
    public Sound whirr;

    [Header("hazards")]
    public Sound slip;
    public Sound whoosh;
    public Sound fall;

    [Header("boss")]
    public Sound bossShot;
    public Sound laserWarn;
    public Sound laserZap;

    [Header("rooms")]
    public Sound doorShut;
    public Sound doorOpen;
    public Sound roomClear;
    public Sound lift;
    public Sound click;
}
