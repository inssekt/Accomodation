using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;

public class MainMenu : MonoBehaviour
{
    [SerializeField] Button play, quit;

    [Header("settings")]
    [SerializeField] Button settings;
    [SerializeField] GameObject buttons, settingsPanel;
    [SerializeField] Slider volume;
    [SerializeField] Toggle fullscreen;
    [SerializeField] Button back;

    bool busy;
    [SerializeField] string gameScene = "Game";
    [SerializeField] AudioClip music;
    [SerializeField] VideoClip background;

    void Awake()
    {
        Time.timeScale = 1;
        AudioListener.pause = false;
        if (music) Music.Play(music, 1f);
        if (background) Backdrop();
        AudioListener.volume = PlayerPrefs.GetFloat("volume", 1f);
        Hook(play, () => SceneManager.LoadScene(gameScene));
        Hook(quit, Quit);
        Hook(settings, () => ShowSettings(true));
        if (back) back.onClick.AddListener(() => { Sfx.Play(s => s.click); ShowSettings(false); });
        if (volume)
        {
            volume.value = AudioListener.volume;
            volume.onValueChanged.AddListener(v => { AudioListener.volume = v; PlayerPrefs.SetFloat("volume", v); });
        }
        if (fullscreen)
        {
            fullscreen.isOn = Screen.fullScreenMode != FullScreenMode.Windowed;
            fullscreen.onValueChanged.AddListener(on => Screen.fullScreenMode = on ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }
        if (settingsPanel) settingsPanel.SetActive(false);
        play.Select();
    }

    // straight to the camera it gets smoothed, so go through a point filtered texture behind the ui
    void Backdrop()
    {
        var rt = new RenderTexture((int)background.width, (int)background.height, 0) { filterMode = FilterMode.Point };
        var v = gameObject.AddComponent<VideoPlayer>();
        v.clip = background;
        v.isLooping = true;
        v.renderMode = VideoRenderMode.RenderTexture;
        v.targetTexture = rt;
        v.audioOutputMode = VideoAudioOutputMode.None;
        v.Play();

        var canvas = play.GetComponentInParent<Canvas>().transform;
        var go = new GameObject("video", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        go.transform.SetParent(canvas, false);
        go.transform.SetAsFirstSibling();
        var img = go.GetComponent<RawImage>();
        img.texture = rt;
        img.raycastTarget = false;
        var fit = go.GetComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = (float)background.width / background.height;
    }

    void Hook(Button b, Action then)
    {
        if (!b) return;
        b.onClick.AddListener(() =>
        {
            if (busy) return;
            Sfx.Play(s => s.click);
            StartCoroutine(After(b.TryGetComponent(out SpriteButton art) ? art.Press() : 0, then));
        });
    }

    IEnumerator After(float wait, Action then)
    {
        busy = true;
        yield return new WaitForSecondsRealtime(wait);
        busy = false;
        then();
    }

    void ShowSettings(bool on)
    {
        if (!settingsPanel) return;
        settingsPanel.SetActive(on);
        if (buttons) buttons.SetActive(!on);
        if (on && volume) volume.Select();
        else if (!on) settings.Select();
    }

    // busy picture behind it, so the words need an edge
    void Start()
    {
        if (!background) return;
        foreach (var txt in FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
        {
            txt.outlineWidth = 0.2f;
            txt.outlineColor = new Color32(20, 12, 20, 255);
            txt.fontMaterial.EnableKeyword("OUTLINE_ON");
            txt.fontMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, 0.3f);
        }
    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
