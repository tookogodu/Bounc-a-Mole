using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Screen flash when the mole is hurt, color flash on the human when hit,
// and a heartbeat with faint pulses while the mole is on low health
public class HitFlash : MonoBehaviour
{
    [Header("Player Hurt")]
    public Image screenOverlay;
    public Color hurtColor = new Color(1f, 0f, 0f, 0.35f);
    public float hurtDuration = 0.35f;

    [Header("Human Hit")]
    public Renderer[] humanRenderers;
    public Color humanColor = new Color(1f, 0.25f, 0.25f);
    public float humanDuration = 0.15f;

    [Header("Low Health")]
    public PlayerMovement mole;
    public BossMalletController boss;
    public AudioClip heartbeat;
    public int warningHP = 1;
    [Range(0f, 1f)] public float heartbeatVolume = 0.7f;
    [Range(0f, 1f)] public float pulseAlpha = 0.18f;  // strength of the faint flashes
    public float beatInterval = 1f;                   // seconds between heartbeats
    public float pulseDuration = 0.4f;                // how long each flash takes to fade

    float hurtTimeLeft;
    float beatTimer;       // time until the next heartbeat
    float pulseTimeLeft;
    AudioSource heartSource;
    Coroutine humanRoutine;

    void Awake()
    {
        if (screenOverlay != null) screenOverlay.color = Color.clear;

        heartSource = gameObject.AddComponent<AudioSource>();
        heartSource.playOnAwake = false;
    }

    void Update()
    {
        UpdateHeartbeat();
        UpdateOverlay();
    }

    public void PlayerHurt()
    {
        hurtTimeLeft = hurtDuration;
    }

    public void HumanHit()
    {
        if (humanRoutine != null) StopCoroutine(humanRoutine);
        humanRoutine = StartCoroutine(FlashHuman());
    }

    // On low health, plays the sound once per beat and starts a flash at the same moment
    void UpdateHeartbeat()
    {
        bool low = mole != null && mole.currentHP > 0 && mole.currentHP <= warningHP
                   && (boss == null || boss.bossHP > 0);
        if (!low)
        {
            beatTimer = 0f;  // the next low health beat starts immediately
            pulseTimeLeft = 0f;
            heartSource.Stop();
            return;
        }

        if (Time.deltaTime <= 0f) return;  // paused or frozen

        pulseTimeLeft -= Time.deltaTime;
        beatTimer -= Time.deltaTime;

        if (beatTimer <= 0f)
        {
            beatTimer = Mathf.Max(0.1f, beatInterval);
            pulseTimeLeft = pulseDuration;
            if (heartbeat != null) heartSource.PlayOneShot(heartbeat, heartbeatVolume);
        }
    }

    // The hurt flash and the heartbeat share one image, so the stronger one is shown
    void UpdateOverlay()
    {
        if (screenOverlay == null) return;

        float alpha = 0f;

        if (hurtTimeLeft > 0f)
        {
            hurtTimeLeft -= Time.unscaledDeltaTime;
            alpha = hurtColor.a * Mathf.Clamp01(hurtTimeLeft / Mathf.Max(0.01f, hurtDuration));
        }

        if (pulseTimeLeft > 0f)
        {
            float pulse = Mathf.Clamp01(pulseTimeLeft / Mathf.Max(0.01f, pulseDuration));
            alpha = Mathf.Max(alpha, pulseAlpha * pulse);
        }

        Color c = hurtColor;
        c.a = alpha;
        screenOverlay.color = c;
    }

    IEnumerator FlashHuman()
    {
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", humanColor);

        foreach (Renderer r in humanRenderers)
            if (r != null) r.SetPropertyBlock(block);

        yield return new WaitForSecondsRealtime(humanDuration);

        foreach (Renderer r in humanRenderers)
            if (r != null) r.SetPropertyBlock(null);
    }
}