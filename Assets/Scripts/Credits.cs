using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class Credits : MonoBehaviour
{
    public RectTransform text;            
    public float speed = 80f;             
    public string menuScene = "MainMenu";

    TMP_Text tmp;

    void Start()
    {
        tmp = text.GetComponent<TMP_Text>();
        float screenH = ((RectTransform)text.parent).rect.height;
        text.anchoredPosition = new Vector2(text.anchoredPosition.x, -screenH);   // starts just below the screen
    }

    void Update()
    {
        text.anchoredPosition += Vector2.up * (Input.GetKey(KeyCode.Space) ? speed * 4f : speed) * Time.deltaTime;   // hold space to speed up

        // done when the last line has fully left the top, esc skips
        float height = Mathf.Max(text.rect.height, tmp ? tmp.preferredHeight : 0f);
        if (text.anchoredPosition.y >= height || Input.GetKeyDown(KeyCode.Escape)) SceneManager.LoadScene(menuScene);
    }
}