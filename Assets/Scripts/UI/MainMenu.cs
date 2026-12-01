using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    [SerializeField] Button play, quit;
    [SerializeField] string gameScene = "Game";

    void Awake()
    {
        Time.timeScale = 1;
        play.onClick.AddListener(() => SceneManager.LoadScene(gameScene));
        quit.onClick.AddListener(Quit);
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
