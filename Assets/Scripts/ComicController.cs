using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Pages > Page (holds the comic image) > cover squares in reading order.
// Space fades the next square away to uncover its panel; after the last one, Space loads the game.
// Put this on an object that is NOT inside "Pages" (e.g. an empty ComicManager).
public class ComicController : MonoBehaviour
{
    public Transform pages;                 // children = pages, their children = cover squares
    public string nextScene = "PlayScene";
    public AudioSource music;               // optional, fades out at the end
    public float fadeTime = 0.5f;           // also the cooldown: Space is ignored while a square fades

    readonly List<Transform> covers = new List<Transform>();
    int shown;
    bool busy;

    void Start()
    {
        foreach (Transform pg in pages)
        {
            pg.gameObject.SetActive(false);
            foreach (Transform c in pg) if (c.GetComponent<Image>()) { c.gameObject.SetActive(true); covers.Add(c); }
        }

        if (covers.Count == 0) { Debug.LogError("ComicController: no squares found under 'pages'"); enabled = false; return; }
        StartCoroutine(Reveal());           // the first panel uncovers by itself
    }

    void Update()
    {
        if (!busy && Input.GetKeyDown(KeyCode.Space)) StartCoroutine(shown < covers.Count ? Reveal() : Finish());
    }

    IEnumerator Reveal()
    {
        busy = true;
        Transform c = covers[shown++];
        foreach (Transform pg in pages) pg.gameObject.SetActive(pg == c.parent);   // only the current page is visible

        Graphic[] parts = c.GetComponentsInChildren<Graphic>();      // the square and everything inside it

        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            foreach (Graphic part in parts) part.canvasRenderer.SetAlpha(1f - t / fadeTime);
            yield return null;
        }
        c.gameObject.SetActive(false);
        busy = false;
    }

    IEnumerator Finish()
    {
        busy = true;
        float v = music ? music.volume : 0f;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime * 2f)   // fade the music out over 0.5 s
        {
            if (music) music.volume = v * (1f - t);
            yield return null;
        }
        SceneManager.LoadScene(nextScene);
    }
}