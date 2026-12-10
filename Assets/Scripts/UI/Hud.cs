using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class Hud : MonoBehaviour
{
    [SerializeField] TMP_Text hp, floorName, banner, buffs, stats;
    [SerializeField] Image hpFill;
    [SerializeField] GameObject panel;
    [SerializeField] TMP_Text panelTitle;
    [SerializeField] Button resume, retry, menu;
    [SerializeField] Image deathPic;
    [SerializeField] Sprite[] deathFrames;
    [SerializeField] Sprite deathFace;
    [SerializeField] GameObject bossBar;
    [SerializeField] Image bossFill;

    public static Health Boss;

    void Awake()
    {
        resume.onClick.AddListener(() => GameManager.I.Pause(false));
        retry.onClick.AddListener(() => GameManager.I.Retry());
        menu.onClick.AddListener(() => GameManager.I.ToMenu());
        foreach (var b in new[] { resume, retry, menu }) b.onClick.AddListener(() => Sfx.Play(s => s.click));
        panel.SetActive(false);
        if (deathPic) deathPic.gameObject.SetActive(false);
        banner.alpha = 0;
    }

    void Update()
    {
        var gm = GameManager.I;
        if (!gm || !gm.PlayerHp) return;
        var h = gm.PlayerHp;
        hp.text = $"{Mathf.CeilToInt(h.Current)} / {h.Max:0}";
        if (hpFill) hpFill.fillAmount = h.Current / h.Max;
        floorName.text = gm.Floor.title;
        if (bossBar)
        {
            bossBar.SetActive(Boss && Boss.IsAlive);
            if (Boss) bossFill.fillAmount = Boss.Current / Boss.Max;
        }

        if (!buffs) return;
        var s = h.GetComponent<PlayerStats>();
        buffs.text = !s ? "" : (s.BoostLeft > 0 ? $"speed {s.BoostLeft:0}s   " : "") + (s.FireLeft > 0 ? $"fireproof {s.FireLeft:0}s" : "");
    }

    public void Banner(string text)
    {
        StopAllCoroutines();
        StartCoroutine(Flash(text));
    }

    IEnumerator Flash(string text)
    {
        banner.text = text;
        for (float t = 0; t < 3f; t += Time.unscaledDeltaTime)
        {
            banner.alpha = t < 0.4f ? t / 0.4f : t > 2.2f ? 1 - (t - 2.2f) / 0.8f : 1;
            yield return null;
        }
        banner.alpha = 0;
    }

    public void ShowPause(bool on) => Show(on, "paused", true);
    public void ShowEnd(bool won)
    {
        if (!won && deathPic) { StartCoroutine(Death()); return; }
        Show(true, won ? "you shut the party down" : "evicted", false);
        if (stats) stats.text = GameManager.I.Summary;
    }

    IEnumerator Death()
    {
        deathPic.gameObject.SetActive(true);
        foreach (var f in deathFrames)
        {
            deathPic.sprite = f;
            yield return new WaitForSecondsRealtime(0.18f);
        }
        if (deathFace) deathPic.sprite = deathFace;
        Show(true, "evicted", false);
        if (stats) stats.text = GameManager.I.Summary;
    }

    void Show(bool on, string title, bool paused)
    {
        panel.SetActive(on);
        panelTitle.text = title;
        if (stats) stats.text = "";
        resume.gameObject.SetActive(paused);
        retry.gameObject.SetActive(!paused);
        if (on) (paused ? resume : retry).Select();
    }
}
