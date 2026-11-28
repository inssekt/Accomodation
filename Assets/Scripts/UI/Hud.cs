using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class Hud : MonoBehaviour
{
    [SerializeField] TMP_Text hp, floorName, banner;
    [SerializeField] Image hpFill;
    [SerializeField] GameObject panel;
    [SerializeField] TMP_Text panelTitle;
    [SerializeField] Button resume, retry, menu;

    void Awake()
    {
        resume.onClick.AddListener(() => GameManager.I.Pause(false));
        retry.onClick.AddListener(() => GameManager.I.Retry());
        menu.onClick.AddListener(() => GameManager.I.ToMenu());
        panel.SetActive(false);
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
    public void ShowEnd(bool won) => Show(true, won ? "you made it to the roof" : "evicted", false);

    void Show(bool on, string title, bool paused)
    {
        panel.SetActive(on);
        panelTitle.text = title;
        resume.gameObject.SetActive(paused);
        retry.gameObject.SetActive(!paused);
        if (on) (paused ? resume : retry).Select();
    }
}
