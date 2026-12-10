using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    [SerializeField] Button play, quit;
    [SerializeField] string gameScene = "Game";
    [SerializeField] AudioClip music;

    void Awake()
    {
        Time.timeScale = 1;
        AudioListener.pause = false;
        if (music) Music.Play(music, 1f);
        play.onClick.AddListener(() => SceneManager.LoadScene(gameScene));
        quit.onClick.AddListener(Quit);
        foreach (var b in new[] { play, quit }) b.onClick.AddListener(() => Sfx.Play(s => s.click));
        play.Select();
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
