using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;

public class MainMenu : MonoBehaviour
{
    [SerializeField] Button play, quit;
    [SerializeField] string gameScene = "Game";
    [SerializeField] AudioClip music;
    [SerializeField] VideoClip background;

    void Awake()
    {
        Time.timeScale = 1;
        AudioListener.pause = false;
        if (music) Music.Play(music, 1f);
        if (background && Camera.main)
        {
            var v = Camera.main.gameObject.AddComponent<VideoPlayer>();
            v.clip = background;
            v.isLooping = true;
            v.renderMode = VideoRenderMode.CameraFarPlane;
            v.targetCamera = Camera.main;
            v.aspectRatio = VideoAspectRatio.FitOutside;
            v.audioOutputMode = VideoAudioOutputMode.None;
            v.Play();
        }
        play.onClick.AddListener(() => SceneManager.LoadScene(gameScene));
        quit.onClick.AddListener(Quit);
        foreach (var b in new[] { play, quit }) b.onClick.AddListener(() => Sfx.Play(s => s.click));
        play.Select();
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
