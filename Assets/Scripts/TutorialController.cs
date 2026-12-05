using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class TutorialController : MonoBehaviour
{
    #region Inspector

    [Header("Core References")]
    public PlayerMovement mole;
    public BossMalletController boss;
    public Transform targetCamera;
    public GameObject infoPanel;

    [Header("Helper Mole")]
    public Transform helperMole;
    public float helperHiddenY = -1f;    // offsets from the hole it pops out of
    public float helperVisibleY = 0.5f;
    public float helperPopDuration = 0.22f;
    public float introReadDuration = 2.2f, longBubbleReadDuration = 4.5f;

    [Header("Speech Bubble")]
    public Canvas worldPromptCanvas;
    public TextMeshProUGUI worldPromptText;
    public Vector3 speechBubbleOffset = new Vector3(0f, 1.6f, 0f);
    public bool faceCamera = true;

    [Header("Music")]
    public AudioClip tutorialMusic;
    public AudioSource tutorialSource;
    [Range(0f, 1f)] public float musicVolume = 0.3f;
    public float musicFadeTime = 1f;

    [Header("Camera Angles")]
    public Vector3 introCamOffset = new Vector3(0f, 2.8f, -3.2f);
    public Vector3 dodgeCamOffset = new Vector3(0f, 3.2f, -3.5f);
    public Vector3 parryCamOffset = new Vector3(2.8f, 2.6f, -2.2f);
    public Vector3 sweepCamOffset = new Vector3(0f, 4.2f, -4.5f);
    public float camMoveDuration = 0.28f;
    public bool liveTuneActiveOffset = true;   // keeps the cam following while a freeze is on

    [Header("Slow-Motion Freeze")]
    public float slowDownDuration = 0.35f;
    public float freezeSlamDurationMultiplier = 2.5f;

    [Header("Tutorial Settings")]
    public bool alwaysRunTutorial = true;
    public string tutorialDoneKey = "TutorialDone";
    public float stageDelay = 0.7f;
    public float dodgeTelegraph = 1.1f, parryTelegraph = 1.1f, patternTelegraph = 1.35f, sweepTelegraph = 1.2f;
    public bool canPlayerPause = false;

    #endregion

    #region State

    enum CamMode { Normal, Helper, Dodge, Parry, Sweep }

    CamMode camMode = CamMode.Normal;
    Vector3 normalCamPos;
    Quaternion normalCamRot;
    Coroutine camRoutine, helperRoutine;
    float helperBase;   // y of the hole the helper is standing in

    int CellCount => boss.holeRenderers.Length;

    #endregion

    #region Unity messages

    [ContextMenu("Reset Tutorial Progress")]
    void ResetTutorialProgress() { PlayerPrefs.DeleteKey(tutorialDoneKey); PlayerPrefs.Save(); }

    void Awake()
    {
        if (!mole) mole = FindFirstObjectByType<PlayerMovement>();
        if (!boss) boss = FindFirstObjectByType<BossMalletController>();
        if (!targetCamera && Camera.main) targetCamera = Camera.main.transform;
        if (!worldPromptText && worldPromptCanvas) worldPromptText = worldPromptCanvas.GetComponentInChildren<TextMeshProUGUI>(true);
    }

    void Start()
    {
        normalCamPos = targetCamera.position;
        normalCamRot = targetCamera.rotation;
        SetBubble(false);
        if (helperMole) helperMole.gameObject.SetActive(false);

        bool skip = !alwaysRunTutorial && PlayerPrefs.GetInt(tutorialDoneKey, 0) == 1;
        if (infoPanel) infoPanel.SetActive(skip);
        if (skip) { canPlayerPause = true; boss.StartFight(); enabled = false; return; }

        StartCoroutine(RunTutorial());
    }

    void OnDisable() => SetTimeScale(1f);

    void LateUpdate()
    {
        bool helperUp = helperMole && helperMole.gameObject.activeSelf;
        if (helperUp)   // helper always looks at the camera
        {
            Vector3 toCam = targetCamera.position - helperMole.position;
            toCam.y = 0f;
            if (toCam.sqrMagnitude > 0.0001f) helperMole.rotation = Quaternion.LookRotation(toCam);
        }

        if (worldPromptCanvas && worldPromptCanvas.gameObject.activeSelf)
        {
            Transform bubble = worldPromptCanvas.transform;
            bubble.position = (helperUp ? helperMole : mole.transform).position + speechBubbleOffset;
            if (faceCamera) bubble.rotation = Quaternion.LookRotation(bubble.position - targetCamera.position);
        }

        if (liveTuneActiveOffset && camRoutine == null && camMode != CamMode.Normal)
        {
            CamTarget(out Vector3 pos, out Quaternion rot);
            targetCamera.SetPositionAndRotation(pos, rot);
        }
    }

    static void SetTimeScale(float s)
    {
        Time.timeScale = s;
        Time.fixedDeltaTime = 0.02f * Mathf.Max(s, 0.001f);
    }

    #endregion

    #region Script

    IEnumerator RunTutorial()
    {
        StartCoroutine(FadeMusic(true));
        yield return null;
        mole.LockAtHole(true);
        yield return new WaitForSeconds(0.25f);
        yield return HelperSpeech("Use WASD to move", introReadDuration);
        yield return mole.RiseToSurface();
        yield return WaitForAllDirections();
        yield return new WaitForSeconds(stageDelay);

        // dodging
        yield return Drill(() => FrozenSlam(false), hp => mole.currentHP >= hp);
        for (int i = 0; i < 2; i++)
        {
            int v = i;
            yield return Drill(() => boss.PracticePattern(BuildPattern(v, -1, true), -1, patternTelegraph), _ => true);
        }
        yield return new WaitForSeconds(stageDelay);

        // parrying
        yield return Drill(() => FrozenSlam(true), _ => boss.ParriedLastAttack);
        yield return ParryPatterns(2);

        // coin
        yield return boss.LayDown();
        yield return HelperSpeech("Stand on the white holes to throw the coin when the human is stunned, dont forget to pick it back up!", longBubbleReadDuration);
        yield return boss.PracticeCoin(2);
        yield return new WaitForSeconds(stageDelay);
        yield return ParryPatterns(2);
        yield return new WaitForSeconds(stageDelay);

        // sweep, then the tired window
        yield return Drill(() => boss.PracticeSweep(sweepTelegraph, () => StartCoroutine(FreezeUntil(CamMode.Sweep,
            "Quick, hold Space to hide! After the sweep the human is tired, so it's a good window to throw that coin!",
            () => mole.TryTutorialHideInput() || mole.HideActive))), hp => mole.currentHP >= hp);
        yield return boss.PracticeCoin(1);
        yield return new WaitForSeconds(stageDelay);

        yield return HelperSpeech(
            $"Coin hits, parries and sweep dodges build your COMBO!|Reach {boss.comboForHeart}x for a heart! Getting hit or missing a parry resets it.|You can view your health and the human's health on your screen!",
            5f, () => { if (infoPanel) infoPanel.SetActive(true); });

        yield return FadeMusic(false);
        if (!alwaysRunTutorial) { PlayerPrefs.SetInt(tutorialDoneKey, 1); PlayerPrefs.Save(); }
        canPlayerPause = true;
        boss.StartFight();
    }

    // waits till the player moved in all 4 directions
    IEnumerator WaitForAllDirections()
    {
        int seen = 0, last = mole.Cell;
        while (seen != 0b1111)
        {
            int d = mole.Cell - last;
            if (d != 0) { seen |= d == -1 ? 1 : d == 1 ? 2 : d == -3 ? 4 : 8; last += d; }
            yield return null;
        }
    }

    // repeats the attempt till it passes, heals back any damage
    IEnumerator Drill(System.Func<IEnumerator> attempt, System.Func<int, bool> passed)
    {
        while (true)
        {
            int hp = mole.currentHP;
            yield return attempt();
            mole.movementLocked = false;
            bool ok = passed(hp);
            if (mole.currentHP < hp) mole.SetHP(hp);
            yield return new WaitForSeconds(0.45f);
            if (ok) yield break;
        }
    }

    IEnumerator ParryPatterns(int count)
    {
        for (int i = 0; i < count; i++)
        {
            int v = i;
            yield return Drill(() =>
            {
                int parryHole = (mole.Cell + 2 + v) % CellCount;
                return boss.PracticePattern(BuildPattern(v, parryHole, false), parryHole, patternTelegraph);
            }, _ => boss.ParriedLastAttack);
        }
    }

    IEnumerator FrozenSlam(bool parry)
    {
        mole.LockAtHole(false);
        System.Action freeze = parry
            ? () => StartCoroutine(FreezeUntil(CamMode.Parry, "Press Up Arrow or P to Parry!", () =>
            {
                if (!mole.ParryPressed) return false;
                mole.TriggerParry();
                return true;
            }))
            : () => StartCoroutine(FreezeUntil(CamMode.Dodge, "Press WASD to Dodge!", mole.TryTutorialDodgeInput));

        yield return boss.PracticeSlam(mole.Cell, parry, parry ? parryTelegraph : dodgeTelegraph, freeze, freezeSlamDurationMultiplier);
    }

    int[] BuildPattern(int variant, int exclude, bool includePlayer)
    {
        var cells = new List<int>();
        if (includePlayer) cells.Add(mole.Cell);
        int seed = includePlayer ? mole.Cell + 2 : exclude + 1, limit = includePlayer ? 4 : 3;

        for (int i = 0; i < CellCount && cells.Count < limit; i++)
        {
            int c = (seed + i * 2 + variant) % CellCount;
            if (c != exclude && !cells.Contains(c)) cells.Add(c);
        }
        return cells.ToArray();
    }

    // slows time to a stop and waits for the player to do the thing
    IEnumerator FreezeUntil(CamMode mode, string prompt, System.Func<bool> released)
    {
        SetCam(mode);
        HelperNearMole(prompt);
        float from = Time.timeScale, dur = Mathf.Max(0.01f, slowDownDuration);

        for (float t = 0f; ; t += Time.unscaledDeltaTime)
        {
            yield return null;
            if (released()) break;
            float k = Mathf.Clamp01(t / dur);
            SetTimeScale(Mathf.Lerp(from, 0f, 1f - (1f - k) * (1f - k)));
        }

        mole.movementLocked = false;
        HelperNearMole(null);
        SetCam(CamMode.Normal);
        SetTimeScale(1f);
    }

    #endregion

    #region Helper mole & bubble

    // "|" in the message = next bubble, helper only comes up once
    IEnumerator HelperSpeech(string msg, float read, System.Action midpoint = null)
    {
        PlaceHelper();
        SetCam(CamMode.Helper);
        yield return PopHelper(helperHiddenY, helperVisibleY);

        string[] parts = msg.Split('|');
        for (int i = 0; i < parts.Length; i++)
        {
            SetBubble(true, parts[i]);
            float wait = read;
            if (midpoint != null && i == parts.Length - 1)
            {
                yield return new WaitForSeconds(0.6f);
                midpoint();
                wait = Mathf.Max(0.1f, read - 0.6f);
            }
            yield return new WaitForSeconds(wait);
            SetBubble(false);
            if (i < parts.Length - 1) yield return new WaitForSeconds(0.3f);
        }

        yield return PopHelper(helperVisibleY, helperHiddenY, true);
        SetCam(CamMode.Normal);
        yield return new WaitForSeconds(camMoveDuration);
    }

    // quick hint bubble during a freeze, msg null = hide it
    void HelperNearMole(string msg)
    {
        bool show = msg != null;
        SetBubble(false, msg);
        if (!helperMole) { SetBubble(show); return; }
        if (!show && !helperMole.gameObject.activeSelf) return;
        if (show) PlaceHelper();

        if (helperRoutine != null) StopCoroutine(helperRoutine);
        helperRoutine = StartCoroutine(PopHelper(show ? helperHiddenY : helperMole.position.y - helperBase, show ? helperVisibleY : helperHiddenY, !show, show));
    }

    // puts the helper under the hole next to the player
    void PlaceHelper()
    {
        if (!helperMole) return;
        Vector3 p = mole.holes[mole.Cell % 3 < 2 ? mole.Cell + 1 : mole.Cell - 1].position;
        helperBase = p.y;
        helperMole.position = new Vector3(p.x, p.y + helperHiddenY, p.z);
        helperMole.gameObject.SetActive(true);
    }

    IEnumerator PopHelper(float from, float to, bool deactivate = false, bool bubbleAfter = false)
    {
        if (helperMole)
        {
            Vector3 p = helperMole.position;
            for (float t = 0f; t < helperPopDuration; t += Time.unscaledDeltaTime)
            {
                helperMole.position = new Vector3(p.x, helperBase + Mathf.Lerp(from, to, 1f - Mathf.Pow(1f - t / helperPopDuration, 3f)), p.z);
                yield return null;
            }
            helperMole.position = new Vector3(p.x, helperBase + to, p.z);
            if (deactivate) helperMole.gameObject.SetActive(false);
        }
        if (bubbleAfter) SetBubble(true);
    }

    void SetBubble(bool visible, string text = null)
    {
        if (text != null && worldPromptText) worldPromptText.text = text;
        if (worldPromptCanvas) worldPromptCanvas.gameObject.SetActive(visible);
        else if (worldPromptText) worldPromptText.gameObject.SetActive(visible);
    }

    #endregion

    #region Camera

    void SetCam(CamMode mode)
    {
        camMode = mode;
        if (camRoutine != null) StopCoroutine(camRoutine);

        if (mode == CamMode.Normal) camRoutine = StartCoroutine(AnimateCamera(normalCamPos, normalCamRot));
        else
        {
            CamTarget(out Vector3 pos, out Quaternion rot);
            camRoutine = StartCoroutine(AnimateCamera(pos, rot));
        }
    }

    void CamTarget(out Vector3 pos, out Quaternion rot)
    {
        Vector3 focus = camMode == CamMode.Helper && helperMole
            ? new Vector3(helperMole.position.x, helperBase + helperVisibleY, helperMole.position.z)
            : mole.transform.position;

        pos = focus + camMode switch
        {
            CamMode.Helper => introCamOffset,
            CamMode.Dodge => dodgeCamOffset,
            CamMode.Parry => parryCamOffset,
            CamMode.Sweep => sweepCamOffset,
            _ => Vector3.zero
        };
        rot = Quaternion.LookRotation(focus - pos);
    }

    IEnumerator AnimateCamera(Vector3 destPos, Quaternion destRot)
    {
        Vector3 startPos = targetCamera.position;
        Quaternion startRot = targetCamera.rotation;
        float dur = Mathf.Max(0.0001f, camMoveDuration);

        for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / dur);
            targetCamera.SetPositionAndRotation(Vector3.Lerp(startPos, destPos, k), Quaternion.Slerp(startRot, destRot, k));
            yield return null;
        }

        targetCamera.SetPositionAndRotation(destPos, destRot);
        camRoutine = null;
    }

    #endregion

    #region Music

    IEnumerator FadeMusic(bool fadeIn)
    {
        if (fadeIn)
        {
            if (!tutorialSource || !tutorialMusic) yield break;
            tutorialSource.clip = tutorialMusic;
            tutorialSource.loop = true;
            tutorialSource.volume = 0f;
            tutorialSource.Play();
        }
        else if (!tutorialSource || !tutorialSource.isPlaying) yield break;

        float from = tutorialSource.volume, to = fadeIn ? musicVolume : 0f;
        for (float t = 0f; t < musicFadeTime; t += Time.unscaledDeltaTime)
        {
            tutorialSource.volume = Mathf.Lerp(from, to, t / musicFadeTime);
            yield return null;
        }
        tutorialSource.volume = to;

        if (!fadeIn) { tutorialSource.Stop(); tutorialSource.volume = from; }
    }

    #endregion
}