using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager I { get; private set; }
    public Room CurrentRoom => dungeon ? dungeon.Current : null;

    [Tooltip("bottom of the building first")]
    public FloorData[] floors = new FloorData[0];
    [SerializeField] Dungeon dungeon;
    [SerializeField] Hud hud;
    [SerializeField] GameObject playerPrefab;
    [Tooltip("0 = new one every run. set it to replay a layout")]
    [SerializeField] int seed;
    [SerializeField] string menuScene = "MainMenu";
    [SerializeField] AudioClip winMusic, deathSound;

    [Tooltip("bit of max health given back on each new floor")]
    [SerializeField, Range(0, 1)] float floorHeal = 0.3f;

    [Header("testing, editor only")]
    [Tooltip("start the run on this floor, 1 = bottom. in play: F5 / PageUp next, PageDown back, Alt+number jumps")]
    [SerializeField, Min(1)] int startFloor = 1;

    public int FloorNum { get; private set; }
    public FloorData Floor => floors[FloorNum];
    public Health PlayerHp { get; private set; }
    public bool Paused { get; private set; }
    public bool Over { get; private set; }
    public int Seed => seed;
    public string Summary => $"made it to {Floor.title}\n{dungeon.ClearedRooms} rooms cleared in {Mathf.FloorToInt(Time.time - started) / 60}:{Mathf.FloorToInt(Time.time - started) % 60:00}";

    float started;

    void Awake()
    {
        I = this;
        Time.timeScale = 1;
        AudioListener.pause = false;
    }

    void Start()
    {
        if (floors.Length == 0 || System.Array.Exists(floors, f => !f))
        {
            Debug.LogError("GameManager has no floors or an empty slot", this);
            return;
        }

        var p = GameObject.FindWithTag("Player");
        if (!p) p = Instantiate(playerPrefab);
        dungeon.player = p.transform;
        PlayerHp = p.GetComponent<Health>();
        if (PlayerHp) PlayerHp.onDied.AddListener(() => StartCoroutine(End(false)));

        if (seed == 0) seed = Random.Range(1, 999999);
        started = Time.time;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Go(Mathf.Clamp(startFloor - 1, 0, floors.Length - 1));
#else
        Go(0);
#endif
    }

    void Go(int i)
    {
        if (i > 0 && PlayerHp) PlayerHp.Heal(PlayerHp.Max * floorHeal);
        FloorNum = i;
        dungeon.Build(Floor, seed + i * 7919);
        if (Floor.music) Music.Play(Floor.music, 1.5f);
        else Music.Stop(1.5f);
        if (hud) hud.Banner(Floor.title);
    }

    public void NextFloor()
    {
        if (Over) return;
        if (FloorNum + 1 < floors.Length) Go(FloorNum + 1);
        else StartCoroutine(End(true));
    }

    IEnumerator End(bool won)
    {
        if (Over) yield break;
        Over = true;
        if (won ? winMusic : deathSound) Music.Play(won ? winMusic : deathSound, 0.5f, won);
        else Music.Stop(0.5f);
        // dying freezes straight away so the spin starts right where he dropped
        if (won) yield return new WaitForSecondsRealtime(0.3f);
        Time.timeScale = 0;
        if (hud) hud.ShowEnd(won);
    }

    void Update()
    {
        var kb = Keyboard.current;
        bool esc = (kb != null && kb.escapeKey.wasPressedThisFrame) || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
        if (esc && !Over) Pause(!Paused);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (kb == null || Over) return;
        if (kb.f5Key.wasPressedThisFrame || kb.pageUpKey.wasPressedThisFrame) GoTo(FloorNum + 1);
        if (kb.pageDownKey.wasPressedThisFrame) GoTo(FloorNum - 1);
        if (kb.altKey.isPressed)
            for (int i = 0; i < floors.Length && i < 9; i++)
                if (kb[Key.Digit1 + i].wasPressedThisFrame) GoTo(i);
#endif
    }

    // testing only, jumps without winning
    public void GoTo(int i)
    {
        if (Over || i < 0 || i >= floors.Length) return;
        Go(i);
    }

    public void Pause(bool on)
    {
        Paused = on;
        Time.timeScale = on ? 0 : 1;
        AudioListener.pause = on;
        if (hud) hud.ShowPause(on);
    }

    public void Retry()
    {
        Time.timeScale = 1;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void ToMenu()
    {
        Time.timeScale = 1;
        SceneManager.LoadScene(menuScene);
    }
}
