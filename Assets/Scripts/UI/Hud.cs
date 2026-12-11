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
    [SerializeField] int spinLoops = 5;
    [SerializeField] float spinFrameTime = 0.08f, playerHeight = 2.2f;
    [Tooltip("how far down the face picture the middle of the screen sits")]
    [SerializeField, Range(0, 1)] float faceCentre = 0.6f;
    [Header("health laser")]
    [SerializeField] RectTransform beamArea;
    [SerializeField] Image beam, beamGhost;
    [SerializeField] Sprite[] beamFrames = new Sprite[0];
    [SerializeField] float calmFps = 3, hurtFps = 26, hurtTime = 0.8f;
    [SerializeField] Color beamColour = new Color(1, 0.12f, 0.1f), ghostColour = new Color(0.45f, 0.05f, 0.05f);

    [Header("pickups")]
    [SerializeField] Image speedIcon, fireIcon;
    [SerializeField] TMP_Text speedTime, fireTime;

    [SerializeField] GameObject bossBar;
    [SerializeField] Image bossFill;

    public static Health Boss;

    float lastHp = -1, hurtUntil, beamT, ghostLen = -1;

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
        Laser(h);
        floorName.text = gm.Floor.title;
        if (bossBar)
        {
            bossBar.SetActive(Boss && Boss.IsAlive);
            if (Boss) bossFill.fillAmount = Boss.Current / Boss.Max;
        }

        var s = h.GetComponent<PlayerStats>();
        Timer(speedIcon, speedTime, s ? s.BoostLeft : 0);
        Timer(fireIcon, fireTime, s ? s.FireLeft : 0);
        if (buffs) buffs.text = "";
    }

    // the beam just idles along, takes a hit and it goes mad for a bit while the lost bit burns off
    void Laser(Health h)
    {
        if (!beam || !beamArea) return;
        if (lastHp >= 0 && h.Current < lastHp) hurtUntil = Time.unscaledTime + hurtTime;
        lastHp = h.Current;
        float hurt = Mathf.Clamp01((hurtUntil - Time.unscaledTime) / hurtTime);

        float full = beamArea.rect.width;
        float len = full * Mathf.Clamp01(h.Current / h.Max);
        if (ghostLen < 0 || ghostLen < len) ghostLen = len;
        else if (hurt < 0.6f) ghostLen = Mathf.MoveTowards(ghostLen, len, full * 0.8f * Time.unscaledDeltaTime);

        beamT += Time.unscaledDeltaTime * Mathf.Lerp(calmFps, hurtFps, hurt);
        if (beamFrames.Length > 0) beam.sprite = beamGhost.sprite = beamFrames[(int)beamT % beamFrames.Length];

        // the beam only fills the middle of its picture, the box clips the rest
        float calm = beamArea.rect.height * 1.9f;
        float thick = calm * (1 + 0.45f * hurt * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 40)));
        // the art runs down the picture, turned so it runs left to right, one tile across
        beam.rectTransform.sizeDelta = new Vector2(thick, len);
        beamGhost.rectTransform.sizeDelta = new Vector2(calm, ghostLen);
        if (beam.sprite)
        {
            beam.pixelsPerUnitMultiplier = beam.sprite.rect.width / thick;
            beamGhost.pixelsPerUnitMultiplier = beam.sprite.rect.width / calm;
        }
        beam.color = Color.Lerp(beamColour, Color.white, hurt * 0.7f * Mathf.PingPong(Time.unscaledTime * 12, 1));
        beamGhost.color = ghostColour;
        beam.enabled = len > 0.5f;
        beamGhost.enabled = ghostLen > 0.5f;
    }

    static void Timer(Image icon, TMP_Text text, float left)
    {
        if (!icon) return;
        // the icon sits in its own little box, that's what gets shown and hidden
        icon.transform.parent.gameObject.SetActive(left > 0);
        if (left <= 0) return;
        text.text = Mathf.CeilToInt(left) + "s";
        // blinks when it's about to run out
        var c = icon.color;
        c.a = left > 3 || Mathf.Repeat(left, 0.5f) > 0.2f ? 1 : 0.3f;
        icon.color = c;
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

    // he spins up on the spot he died until he fills the screen, then the face lands
    IEnumerator Death()
    {
        var pic = (RectTransform)deathPic.transform;
        var area = (RectTransform)pic.parent;
        pic.anchorMin = pic.anchorMax = new Vector2(0.5f, 0.5f);
        deathPic.preserveAspect = true;

        Vector2 from = Vector2.zero;
        float fromSize = area.rect.height * 0.15f;
        var player = GameObject.FindWithTag("Player");
        var cam = Camera.main;
        if (player && cam)
        {
            var canvas = deathPic.canvas.rootCanvas;
            var uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, cam.WorldToScreenPoint(player.transform.position), uiCam, out from);
            from += area.rect.center;
            fromSize = playerHeight * area.rect.height / (cam.orthographicSize * 2);
            foreach (var r in player.GetComponentsInChildren<SpriteRenderer>()) r.enabled = false;
        }
        // big enough to cover the far corners from where he is
        var half = area.rect.size / 2;
        float toSize = 2.2f * Mathf.Max(half.x + Mathf.Abs(from.x), half.y + Mathf.Abs(from.y));

        deathPic.gameObject.SetActive(true);
        if (deathFrames.Length > 0)
        {
            float total = spinLoops * deathFrames.Length * spinFrameTime;
            for (float t = 0; t < total; t += Time.unscaledDeltaTime)
            {
                float k = t / total;
                deathPic.sprite = deathFrames[(int)(t / spinFrameTime) % deathFrames.Length];
                pic.anchoredPosition = from;
                float size = Mathf.Lerp(fromSize, toSize, k * k * k);
                pic.sizeDelta = new Vector2(size, size);
                yield return null;
            }
        }
        if (deathFace)
        {
            // fill the screen, keep the face in the middle
            deathPic.sprite = deathFace;
            float aspect = deathFace.rect.width / deathFace.rect.height;
            var full = area.rect.size;
            var size = new Vector2(full.x, full.x / aspect);
            if (size.y < full.y) size = new Vector2(full.y * aspect, full.y);
            pic.sizeDelta = size;
            pic.anchoredPosition = new Vector2(0, (faceCentre - 0.5f) * size.y);
        }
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
