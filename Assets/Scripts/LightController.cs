using UnityEngine;

// Put this on an empty GameObject and drag all your point lights into "Lights".
// Every 5-10 seconds each light picks a new hue a little left or right of its ORIGINAL color on the color wheel and fades to it.
public class LightController : MonoBehaviour
{
    public Light[] lights;
    public float shift = 0.08f;                          // max hue distance from the original (0.08 is about 30 degrees)
    public Vector2 interval = new Vector2(5f, 10f);      // seconds between changes
    public float fade = 1.5f;                            // how slowly the color glides to the new hue

    Vector3[] hsv;
    float[] offset, goal;
    float next;

    void Start()
    {
        hsv = new Vector3[lights.Length];
        offset = new float[lights.Length];
        goal = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++)
            Color.RGBToHSV(lights[i].color, out hsv[i].x, out hsv[i].y, out hsv[i].z);
    }

    void Update()
    {
        if (Time.unscaledTime >= next)
        {
            next = Time.unscaledTime + Random.Range(interval.x, interval.y);
            for (int i = 0; i < goal.Length; i++) goal[i] = Random.Range(-shift, shift);
        }

        for (int i = 0; i < lights.Length; i++)
        {
            offset[i] = Mathf.Lerp(offset[i], goal[i], Time.unscaledDeltaTime / fade);
            lights[i].color = Color.HSVToRGB(Mathf.Repeat(hsv[i].x + offset[i], 1f), hsv[i].y, hsv[i].z);
        }
    }
}