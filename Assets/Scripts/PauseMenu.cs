using UnityEngine;
using UnityEngine.SceneManagement;

public class PauseMenu : MonoBehaviour
{
    public GameObject pausePanel;
    public GameObject infoPanel;
    public KeyCode pauseKey = KeyCode.P;
    public string mainMenuScene = "MainMenu";
    public TutorialController tutCont;
    public string creditsScene = "CreditsScene";

    // we dont use sound group here because it does not work wwhen the timescale is 0(when its pausedd)
    [Header("Sound")]
    public AudioClip clickClip;
    public AudioClip selectClip;
    [Range(0f, 1f)] public float clickVolume = 1f;
    [Range(0f, 1f)] public float selectVolume = 1f;
    public AudioSource audioSource;

    bool isPaused;

    void Awake()
    {
        if (audioSource != null)
            audioSource.ignoreListenerPause = true;
    }

    
    public void Continue() { Time.timeScale = 1f; SceneManager.LoadScene(creditsScene); }

    void Start()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (pausePanel != null) pausePanel.SetActive(false);
    }

    void Update()
    {
        if (Input.GetKeyDown(pauseKey))
        {
            if (isPaused) Resume();
            else Pause();
        }

        if (isPaused) Time.timeScale = 0f;
    }

    public void Pause()
    {
        if (tutCont != null && tutCont.canPlayerPause == false) return;
        isPaused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        OnClick();
        if (infoPanel != null) infoPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(true);
    }

    public void Resume()
    {
        isPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        OnClick();
        if (infoPanel != null) infoPanel.SetActive(true);
        if (pausePanel != null) pausePanel.SetActive(false);
    }

    public void Restart()
    {
        OnClick();
        Resume();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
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

    public void QuitToMenu()
    {
        Resume();
        SceneManager.LoadScene(mainMenuScene);
    }
}