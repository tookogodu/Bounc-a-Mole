using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
public class MainMenu : MonoBehaviour
{
    // scene that loads when after choose dificulty
    public string nextScene = "PlayScene";

        // hiden in webgl builds brah
    public GameObject quitButton;

    public GameObject difficultyPanel;

    [Header("Sound")]
    public AudioClip clickClip;
    public AudioClip selectClip;
    [Range(0f, 1f)] public float clickVolume = 1f;
    [Range(0f, 1f)] public float selectVolume = 1f;
    public AudioSource audioSource;


    public void ShowDifficulty() => difficultyPanel.SetActive(true);


    void Start()
    {
        // in case we got here from a paused game
        Time.timeScale = 1f;
        AudioListener.pause = false;

#if UNITY_WEBGL
        if (quitButton != null) quitButton.SetActive(false);
#endif
    }

    public void Play(int difficulty)
    {
        PlayerPrefs.SetInt("difficulty", difficulty);
        SceneManager.LoadScene(nextScene);
    }

    // Called by the Quit button (only works in a built desktop game)
    public void QuitGame()
    {
        Application.Quit();
    }

    public void OnSelect()
    {
        if (audioSource != null && selectClip != null)
            audioSource.PlayOneShot(selectClip, selectVolume);
    }

    public void OnClick()
    {
        if (audioSource != null && clickClip != null)
            audioSource.PlayOneShot(clickClip, clickVolume);
    }
}