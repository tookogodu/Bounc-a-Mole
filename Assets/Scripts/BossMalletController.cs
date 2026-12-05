using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public enum PatternKind { Sequence, SweepRows, SweepColumns }

[System.Serializable]
public class AttackPattern
{
    public string name = "Pattern";
    public PatternKind kind = PatternKind.Sequence;
    public int[] holes;
    public int parryStep = -1;
    public int[] sweepLines;
    public bool reverse;

    public bool IsSweep => kind != PatternKind.Sequence;
}

[System.Serializable]
public class SoundGroup
{
    public AudioClip[] clips;
    [Range(0f, 1f)] public float volume = 1f;
    int last = -1;

    public void Play(AudioSource source)
    {
        if (source == null || clips == null || clips.Length == 0) return;
        int i = Random.Range(0, clips.Length);
        if (i == last) i = (i + 1) % clips.Length;   // no same clip twice in a row
        last = i;
        if (clips[i] != null) source.PlayOneShot(clips[i], volume);
    }
}

public class BossMalletController : MonoBehaviour
{
    enum Coin { Ready, Airborne, Empty }

    #region Inspector

    [Header("References")]
    public PlayerMovement mole;
    public MeshRenderer[] holeRenderers;
    public Transform malletPivot, bossHeadTarget;
    public MeshRenderer malletHeadRenderer;
    public GameObject infoPanel;
    public Image bossHealthFill;
    public bool smoothBossHealthBar = true;
    public float bossHealthFillSpeed = 8f;

    [Header("Audio")]
    public AudioSource sfxSource;
    public SoundGroup holeHit, parry, coinThrow, coinHitHuman, coinBounce, coinLand, roundBell, sweepWhoosh, humanDamaged, slowMoSfx;
    public SoundGroup comboUp, comboHeart, comboLost, heartPickup;
    public HitFlash hitFlash;

    [Header("Music")]
    public AudioClip bossMusic;
    [Range(0f, 1f)] public float musicVolume = 0.3f;
    public float musicFadeTime = 1f;

    [Header("Combo")]
    public int comboForHeart = 5;
    public TextMeshPro comboText;
    public Transform comboBar;   // parent of the squares, first child = bottom square

    [Header("Heart Drop")]
    public Transform heartVisual;
    public float heartDropHeight = 7f;
    public float heartFallTime = 0.8f, heartStayTime = 3f;

    [Header("Visuals")]
    public ParticleSystem slamDust;
    public int dustCount = 35;
    public Material normalMat, warningMat, parryMat, bounceMat;
    public float queuedEmissionIntensity = 0.8f, activeEmissionIntensity = 2f;

    [Header("Boss Stats & Timing")]
    public int bossHP = 5;
    public float telegraphTime = 0.85f;
    public float patternStepShowDelay = 0.14f, fastWhackInterval = 0.35f;
    public float minSpeedScale = 0.6f;   // pace on the last round
    public float recoverTime = 0.8f;
    public int patternsBetweenSweeps = 2;
    public SpriteRenderer bossBar;   // the red humanHP sprite

    [Header("Rounds")]
    public int totalRounds = 5;
    public TextMeshPro roundText;
    public float roundPopupDuration = 1.6f;
    public Transform roundPopupSpot;   // where the sign slides to, the sign itself sits at the hidden spot

    [Header("Sweep")]
    public float sweepLineTime = 0.2f;
    public Vector3 sweepRotationOffset = Vector3.zero;
    public float sweepRotateTime = 0.15f;

    [Header("Bounce Window")]
    public float stunDuration = 1.5f;
    public float dodgeWindowDuration = 1.2f;
    public int bounceBonusDamage = 1;

    [Header("Coin")]
    public Transform potatoVisual;
    public float potatoArcHeight = 2f;
    public float throwDuration = 0.3f, potatoReturnTime = 0.6f;
    public float catchWindow = 1f;
    public int maxThrowsPerWindow = 3, potatoReloadRounds = 1;
    public float coinSpinSpeed = 720f;
    public float throwReleaseDelay = 0.15f;

    [Header("Parry Feel")]
    public float parryFreezeDuration = 0.18f;
    public float parryFreezeTimeScale = 0f;

    [Header("Screen Shake")]
    public Transform shakeTarget;
    public float parryShakeMagnitude = 0.15f, parryShakeDuration = 0.25f;
    public float bounceShakeMagnitude = 0.25f, bounceShakeDuration = 0.3f;

    [Header("Mallet Movement")]
    public float hoverHeight = 3f;
    public float slamHeight = 0.8f, moveDuration = 0.18f, slamDuration = 0.07f;

    [Header("Stun Rest")]
    public Transform stunRestSpot;   // mallet pose when its lying on the table
    public float layDownTime = 0.35f, pickUpTime = 0.3f;
    public float restArcHeight = 0.4f;

    [Header("Head Recoil")]
    public Transform neckBone;
    public Vector3 headRecoilEuler = new Vector3(-25f, 0f, 0f);
    public float headSnapDuration = 0.06f, headReturnDuration = 0.22f;

    [Header("End Screen & Patterns")]
    public GameObject victoryPanel;
    public GameObject gameOverPanel;
    public List<AttackPattern> patterns = new List<AttackPattern>();

    [Header("Ending")]
    public Transform human;            // root of the human
    public Transform humanFallSpot;    // where he lands by the arcade machines
    public Transform hammerLandSpot;
    public UnityEngine.Animations.Rigging.Rig humanRig;
    public Animator humanAnim;         // plays the "Fall" state
    public CanvasGroup blackFade;
    public float slowMo = 0.2f;
    public float fallTime = 0.6f;      // in slowmo seconds, so about 3s on screen
    public float humanTurn = 180f;     // cancels the clips flip, 0 if the clip offset is fixed

    [Header("Tutorial")]
    public bool runFightOnStart = true;

    #endregion

    #region State

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    static readonly Color ParryBlue = new Color(0.1f, 0.6f, 1f);
    static readonly Color GreenPad = new Color(0.3f, 1f, 0.3f);

    Coin coin = Coin.Ready;
    int startingHP, combo, pendingHearts, reloadCounter;
    float pace = 1f, fill = 1f;
    bool fightActive, heartActive, parriedThisTurn, dodgedSweepThisTurn;
    Vector3 restPos, shakeRestPos, barScale, barPos;
    Quaternion restRot;
    Quaternion? neckRest;
    float shakeTimeLeft, shakeTotalTime, shakePower, recoilTime = 99f;
    MaterialPropertyBlock block;
    AudioSource musicSource;
    Material[] original;   // each cylinder keeps its own mat when not lit

    public bool ParriedLastAttack => parriedThisTurn;
    bool MatchOver => bossHP <= 0 || mole.currentHP <= 0;
    bool MatchShouldStop => fightActive && MatchOver;   // practice never ends so the tutorial cant softlock
    Vector3 HeadPosition => bossHeadTarget ? bossHeadTarget.position : new Vector3(0f, 5f, 6f);

    #endregion

    #region Unity messages

    void Awake()
    {
        Time.timeScale = 1f;
        block = new MaterialPropertyBlock();
        original = System.Array.ConvertAll(holeRenderers, r => r ? r.sharedMaterial : null);
        if (!sfxSource && !TryGetComponent(out sfxSource)) sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;

        // difficulty from the menu, 0 easy / 1 normal / 2 hard. inspector values are the hard ones
        int d = PlayerPrefs.GetInt("difficulty", 2);
        float slow = new[] { 1.4f, 1.2f, 1f }[d], wide = new[] { 1.5f, 1.25f, 1f }[d];
        telegraphTime *= slow; fastWhackInterval *= slow; recoverTime *= slow;
        stunDuration *= wide; dodgeWindowDuration *= wide; catchWindow *= wide;
        minSpeedScale = Mathf.Lerp(1f, minSpeedScale, new[] { 0.4f, 0.7f, 1f }[d]);
        bossHP = Mathf.RoundToInt(bossHP * new[] { 0.6f, 0.8f, 1f }[d]);

        startingHP = Mathf.Max(1, bossHP);
        restPos = malletPivot.position;
        restRot = malletPivot.rotation;
        if (!shakeTarget && Camera.main) shakeTarget = Camera.main.transform;
        if (shakeTarget) shakeRestPos = shakeTarget.localPosition;
        if (bossBar) { barScale = bossBar.transform.localScale; barPos = bossBar.transform.localPosition; }

        if (patterns == null || patterns.Count == 0)
            patterns = new List<AttackPattern>
            {
                new AttackPattern { name = "Corners", holes = new[] { 0, 2, 8, 6 } },
                new AttackPattern { name = "Cross", holes = new[] { 1, 5, 7, 3 } },
                new AttackPattern { name = "Diagonal", holes = new[] { 0, 4, 8 } },
                new AttackPattern { name = "Zigzag", holes = new[] { 2, 1, 4, 3, 6 } },
                new AttackPattern { name = "Spiral", holes = new[] { 0, 1, 2, 5, 8, 7 } },
                new AttackPattern { name = "Sweep Rows", kind = PatternKind.SweepRows },
                new AttackPattern { name = "Sweep Columns", kind = PatternKind.SweepColumns }
            };

        foreach (Object o in new Object[] { victoryPanel, gameOverPanel, potatoVisual, roundText, heartVisual, comboText }) Show(o, false);
    }

    void Start()
    {
        if (runFightOnStart) StartFight();
    }

    void Update()
    {
        // boss hp bars, the image and the red sprite share the same smoothed value
        float target = Mathf.Clamp01((float)bossHP / startingHP);
        fill = smoothBossHealthBar ? Mathf.MoveTowards(fill, target, bossHealthFillSpeed * Time.unscaledDeltaTime) : target;
        if (bossHealthFill) bossHealthFill.fillAmount = fill;
        if (bossBar)
        {
            // shrink x and push it back so the same edge stays put, works with any pivot
            Transform b = bossBar.transform;
            b.localScale = new Vector3(barScale.x * fill, barScale.y, barScale.z);
            b.localPosition = barPos + b.localRotation * Vector3.right * (bossBar.sprite.bounds.max.x * barScale.x * (1f - fill));
        }

        if (shakeTimeLeft > 0f && shakeTarget)
        {
            shakeTimeLeft -= Time.unscaledDeltaTime;
            Vector2 rnd = shakeTimeLeft > 0f ? Random.insideUnitCircle * (shakePower * shakeTimeLeft / shakeTotalTime) : Vector2.zero;
            shakeTarget.localPosition = shakeRestPos + (Vector3)rnd;
        }
    }

    // after the animator, so the recoil doesnt get overwritten
    void LateUpdate()
    {
        if (!neckBone || neckRest == null) return;
        recoilTime += Time.unscaledDeltaTime;
        float k = (recoilTime - headSnapDuration) / headReturnDuration;
        float amt = recoilTime < headSnapDuration ? recoilTime / headSnapDuration : Mathf.Pow(Mathf.Clamp01(1f - k), 3f);
        if (amt > 0.0001f) neckBone.localRotation = Quaternion.Slerp(neckBone.localRotation, neckRest.Value * Quaternion.Euler(headRecoilEuler), amt);
    }

    #endregion

    #region Fight flow

    public void StartFight()
    {
        StopAllCoroutines();
        bossHP = startingHP;
        fill = 1f;
        coin = Coin.Ready;
        reloadCounter = combo = pendingHearts = 0;
        pace = 1f;
        heartActive = false;
        fightActive = true;

        Show(victoryPanel, false);
        Show(gameOverPanel, false);
        Show(heartVisual, false);
        Show(comboText, true);
        ShowCombo();
        StartCoroutine(FadeMusic(true));
        StartCoroutine(FightLoop());
    }

    IEnumerator FightLoop()
    {
        yield return new WaitForSeconds(0.5f);
        int shownRound = 0, sinceSweep = 0;
        AttackPattern last = null;

        while (!MatchOver)
        {
            // every section of the hp = one round, gets faster each round
            int round = Mathf.Clamp(1 + (startingHP - bossHP) * totalRounds / startingHP, 1, totalRounds);
            if (round != shownRound)
            {
                shownRound = round;
                pace = Mathf.Lerp(1f, minSpeedScale, totalRounds > 1 ? (round - 1f) / (totalRounds - 1f) : 0f);
                yield return ShowRoundPopup(round);
            }

            float warn = telegraphTime * pace;
            parriedThisTurn = dodgedSweepThisTurn = false;

            yield return DoSlam(mole.Cell, false, warn);   // always hits the mole's hole first
            if (MatchOver) break;

            AttackPattern next = last = SelectNextAttack(sinceSweep >= patternsBetweenSweeps, last);
            bool isSweep = next != null && next.IsSweep;
            if (isSweep) { yield return Sweep(next, warn); sinceSweep = 0; }
            else if (next != null) { yield return Sequence(next, warn); sinceSweep++; }
            if (MatchOver) break;

            bool reloadNow = (parriedThisTurn || isSweep) && coin == Coin.Empty && --reloadCounter <= 0;

            if (parriedThisTurn) yield return CoinWindow(stunDuration);
            else if (dodgedSweepThisTurn) yield return CoinWindow(dodgeWindowDuration);
            else
            {
                yield return ReturnHome(0.25f * pace);
                yield return new WaitForSeconds(recoverTime * pace);
            }

            if (reloadNow && !MatchOver) coin = Coin.Ready;
        }

        bool won = bossHP <= 0;
        fightActive = false;
        pendingHearts = 0;
        Show(comboText, false);
        Show(potatoVisual, false);
        Show(heartVisual, false);
        StartCoroutine(FadeMusic(false));
        ResetMalletNeutral();

        if (won) { mole.inputLocked = true; yield return WinCinematic(); }
        else malletPivot.SetPositionAndRotation(restPos, restRot);
        Show(won ? victoryPanel : gameOverPanel, true);
    }

    AttackPattern SelectNextAttack(bool wantSweep, AttackPattern avoid)
    {
        if (patterns == null) return null;
        var pool = patterns.FindAll(p => p != null && p.IsSweep == wantSweep);
        if (pool.Count == 0) pool = patterns.FindAll(p => p != null);
        if (pool.Count <= 1) return pool.Count == 1 ? pool[0] : null;

        int i = Random.Range(0, pool.Count);
        return pool[pool[i] == avoid ? (i + 1) % pool.Count : i];   // dont repeat the last one
    }

    IEnumerator ShowRoundPopup(int round)
    {
        roundBell.Play(sfxSource);
        if (!roundText) yield break;

        int pct = Mathf.RoundToInt((1f / pace - 1f) * 100f);
        string detail = pct > 0 ? $"{pct}% faster!!" : "Get ready!";
        roundText.text = round == totalRounds ? $"FINAL ROUND!\nRound {round}: {detail}" : $"ROUND {round}\n{detail}";

        Transform sign = roundText.transform.parent;   // the png, text is its child
        Vector3 hidden = sign.position, shown = roundPopupSpot ? roundPopupSpot.position : hidden;
        Show(sign, true);
        Show(roundText, true);

        for (float t = 0f; t < roundPopupDuration; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(Mathf.Min(t, roundPopupDuration - t) / 0.25f);   // slide in 0.25s, hold, slide out 0.25s
            sign.position = Vector3.Lerp(hidden, shown, k * k * (3f - 2f * k));
            yield return null;
        }

        sign.position = hidden;
        Show(sign, false);
    }

    #endregion

    #region Ending

    // last hit: slowmo, human stumbles back, hammer gets thrown, fade to black
    IEnumerator WinCinematic()
    {
        if (!human || !humanFallSpot || !hammerLandSpot) { Time.timeScale = 1f; yield break; }   // something not assigned, skip it

        Time.timeScale = slowMo;
        Time.fixedDeltaTime = 0.02f * slowMo;
        if (humanRig) humanRig.weight = 0f;   // hand lets go
        human.Rotate(0f, humanTurn, 0f);      // has to happen before the clip starts
        if (humanAnim) humanAnim.Play("Fall", 0, 0f);

        Vector3 h0 = human.position, m0 = malletPivot.position;
        Quaternion mr0 = malletPivot.rotation;

        for (float t = 0f; t < 1f; t += Time.deltaTime / fallTime)
        {
            float k = t * t * (3f - 2f * t);
            human.position = Vector3.Lerp(h0, humanFallSpot.position, k) + human.right * Mathf.Sin(t * 18f) * 0.15f * (1f - t);   // little sway

            Vector3 arc = Vector3.up * 6f * t * (1f - t);
            malletPivot.SetPositionAndRotation(Vector3.Lerp(m0, hammerLandSpot.position, t) + arc,
                Quaternion.AngleAxis(540f * (1f - t), Vector3.right) * Quaternion.Slerp(mr0, hammerLandSpot.rotation, t));
            yield return null;
        }

        human.position = humanFallSpot.position;
        malletPivot.SetPositionAndRotation(hammerLandSpot.position, hammerLandSpot.rotation);
        holeHit.Play(sfxSource);

        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        yield return new WaitForSecondsRealtime(0.7f);

        if (blackFade) for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime) { blackFade.alpha = t; yield return null; }
    }

    void DamageBoss(int amount)
    {
        bossHP = Mathf.Max(0, bossHP - amount);
        humanDamaged.Play(sfxSource);
        if (hitFlash) hitFlash.HumanHit();
        if (neckBone) { neckRest ??= neckBone.localRotation; recoilTime = 0f; }

        if (bossHP <= 0 && fightActive && human)   // final hit, slowmo starts right here
        {
            Time.timeScale = slowMo;
            if (infoPanel) infoPanel.SetActive(false);
            slowMoSfx.Play(sfxSource);
        }
    }

    #endregion

    #region Attacks

    IEnumerator DoSlam(int cell, bool parryable, float windup, System.Action onAboutToHit = null, float slamMul = 1f)
    {
        if (!IsValidCell(cell)) yield break;

        Vector3 p = CellPos(cell), top = At(p, hoverHeight);
        Warn(malletHeadRenderer, parryable, activeEmissionIntensity);
        Tint(cell, parryable, activeEmissionIntensity);

        float moveT = Mathf.Min(moveDuration * pace, windup * 0.6f);
        yield return MoveMallet(top, moveT, true);
        yield return new WaitForSeconds(Mathf.Max(0.05f, windup - moveT));

        onAboutToHit?.Invoke();
        yield return MoveMallet(At(p, slamHeight), Mathf.Max(0.01f, slamDuration * slamMul * pace), false);
        ClearCell(cell);

        if (mole.CanBeHit && mole.Cell == cell)
        {
            if (parryable && mole.isParrying)
            {
                parry.Play(sfxSource);
                parriedThisTurn = true;
                AddCombo();
                yield return ParryKnockback();
                yield break;
            }
            mole.TakeDamage(1);
            LoseCombo();
        }
        if (parryable) LoseCombo();   // blue hole and no parry

        holeHit.Play(sfxSource);
        if (slamDust) { slamDust.transform.position = p + Vector3.up * 0.1f; slamDust.Emit(dustCount); }

        yield return new WaitForSeconds(0.07f * pace);
        yield return MoveMallet(top, slamDuration * 1.2f * pace, true);
    }

    IEnumerator Sequence(AttackPattern pat, float warn)
    {
        var cells = new List<int>();
        if (pat.holes != null) foreach (int c in pat.holes) if (IsValidCell(c)) cells.Add(c);
        if (cells.Count == 0) yield break;

        int blue = pat.parryStep < 0 ? Random.Range(0, cells.Count) : Mathf.Min(pat.parryStep, cells.Count - 1);
        yield return SlamChain(cells, blue, patternStepShowDelay * pace, warn * 0.45f, fastWhackInterval * pace, false);
    }

    IEnumerator SlamChain(List<int> cells, int blueIdx, float showDelay, float preDelay, float stepWindup, bool stopOnHit)
    {
        for (int i = 0; i < cells.Count; i++)
        {
            Tint(cells[i], i == blueIdx, queuedEmissionIntensity);
            if (showDelay > 0f) yield return new WaitForSeconds(showDelay);
        }
        yield return new WaitForSeconds(preDelay);

        for (int i = 0; i < cells.Count; i++)
        {
            int hp = mole.currentHP;
            yield return DoSlam(cells[i], i == blueIdx, stepWindup);
            if (parriedThisTurn || MatchShouldStop || (stopOnHit && mole.currentHP < hp)) break;
        }
        ResetMalletNeutral();
    }

    IEnumerator Sweep(AttackPattern pat, float warn, System.Action onAboutToSweep = null)
    {
        bool rows = pat.kind == PatternKind.SweepRows;
        var lines = new List<int>();
        if (pat.sweepLines != null) foreach (int v in pat.sweepLines) if (v >= 0 && v < 3) lines.Add(v);
        if (lines.Count == 0) { lines.AddRange(new[] { 0, 1, 2 }); if (pat.reverse) lines.Reverse(); }

        int n = lines.Count;
        Vector3 span = LineMid(rows, 2) - LineMid(rows, 0);
        span.y = 0f;
        Vector3 dir = span.sqrMagnitude > 0.0001f ? span.normalized : Vector3.right;
        if (n > 1 ? lines[n - 1] < lines[0] : pat.reverse) dir = -dir;
        Vector3 half = dir * (span.magnitude * 0.5f);
        Vector3 start = LineMid(rows, lines[0]) - half, end = LineMid(rows, lines[n - 1]) + half;

        foreach (int l in lines) foreach (int c in LineCells(rows, l)) Tint(c, false, queuedEmissionIntensity);
        Warn(malletHeadRenderer, false, activeEmissionIntensity);

        yield return MoveMallet(At(start, hoverHeight), moveDuration * 1.5f * pace, true);
        yield return MoveMallet(malletPivot.position, sweepRotateTime * pace, false, Quaternion.LookRotation(dir) * Quaternion.Euler(sweepRotationOffset));
        yield return new WaitForSeconds(Mathf.Max(0.05f, warn - sweepRotateTime * pace));
        if (MatchShouldStop) yield break;

        onAboutToSweep?.Invoke();
        yield return MoveMallet(At(start, slamHeight), slamDuration * 2f * pace, false);
        sweepWhoosh.Play(sfxSource);

        bool connected = false;
        foreach (int l in lines)
        {
            int[] cells = LineCells(rows, l);
            foreach (int c in cells) Tint(c, false, activeEmissionIntensity);
            yield return MoveMallet(At(LineMid(rows, l), slamHeight), sweepLineTime * pace, false);

            if (mole.CanBeHit && System.Array.IndexOf(cells, mole.Cell) >= 0)
            {
                mole.TakeDamage(1);
                LoseCombo();
                connected = true;
            }
            foreach (int c in cells) ClearCell(c);
            if (MatchShouldStop) yield break;
        }

        yield return MoveMallet(At(end, slamHeight), sweepLineTime * pace, false);
        yield return MoveMallet(malletPivot.position, sweepRotateTime * pace, false, restRot);
        ResetMalletNeutral();
        dodgedSweepThisTurn = !connected;
        if (!connected) AddCombo();
    }

    IEnumerator ParryKnockback()
    {
        Shake(parryShakeMagnitude, parryShakeDuration);
        Time.timeScale = parryFreezeTimeScale;
        yield return new WaitForSecondsRealtime(parryFreezeDuration);
        Time.timeScale = 1f;

        Vector3 from = malletPivot.position, head = HeadPosition;
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            malletPivot.position = Vector3.Lerp(from, head, t / 0.25f);
            yield return null;
        }
        malletPivot.SetPositionAndRotation(head, restRot);
        DamageBoss(1);
    }

    #endregion

    #region Coin

    IEnumerator CoinWindow(float openTime)
    {
        yield return LayDown();
        if (MatchShouldStop) yield break;

        if (coin == Coin.Ready)
        {
            int pad = NeighborCell();
            Pad(pad);
            yield return WaitToStand(pad, openTime);
            bool keepThrowing = IsStandingOn(pad);
            WipeBoard();

            for (int thrown = 0; keepThrowing && !MatchShouldStop;)
            {
                yield return ThrowCoin(RandomCellExcept(mole.Cell), catchWindow);
                keepThrowing = coin == Coin.Ready && (maxThrowsPerWindow <= 0 || ++thrown < maxThrowsPerWindow);
            }
        }
        else yield return new WaitForSeconds(openTime);

        yield return new WaitForSeconds(0.3f);
        if (!MatchShouldStop) yield return ReturnHome(pickUpTime);
    }

    // catchTime < 0 = tutorial, waits forever for the catch and no penalty
    IEnumerator ThrowCoin(int dropCell, float catchTime)
    {
        while (mole.IsInMotion) yield return null;
        mole.PlayThrow();
        yield return new WaitForSeconds(throwReleaseDelay);

        coin = Coin.Airborne;
        Vector3 head = HeadPosition;

        coinThrow.Play(sfxSource);
        yield return TossArc(mole.transform.position + Vector3.up * 0.5f, head, throwDuration);
        coinHitHuman.Play(sfxSource);
        coinBounce.Play(sfxSource);
        AddCombo();
        DamageBoss(bounceBonusDamage);
        Shake(bounceShakeMagnitude, bounceShakeDuration);
        if (MatchShouldStop) yield break;

        Pad(dropCell);
        yield return TossArc(head, CellPos(dropCell) + Vector3.up * 0.3f, potatoReturnTime);
        coinLand.Play(sfxSource);
        yield return WaitToStand(dropCell, catchTime);

        bool caught = IsStandingOn(dropCell);
        WipeBoard();
        Show(potatoVisual, false);
        if (MatchShouldStop) yield break;

        if (caught) coin = Coin.Ready;
        else
        {
            reloadCounter = Mathf.Max(1, potatoReloadRounds);
            coin = Coin.Empty;
            LoseCombo();
        }
    }

    IEnumerator WaitToStand(int cell, float timeout)
    {
        for (float t = 0f; (timeout < 0f || t < timeout) && !MatchShouldStop && !IsStandingOn(cell); t += Time.deltaTime)
            yield return null;
    }

    IEnumerator TossArc(Vector3 a, Vector3 b, float time)
    {
        if (!potatoVisual) { yield return new WaitForSeconds(time); yield break; }

        bool fresh = !potatoVisual.gameObject.activeSelf;
        potatoVisual.position = a;
        Show(potatoVisual, true);
        var trail = potatoVisual.GetComponentInChildren<TrailRenderer>();
        if (fresh && trail) trail.Clear();

        float dur = Mathf.Max(0.01f, time);
        for (float p = 0f; p < 1f;)
        {
            yield return null;
            if (Time.deltaTime <= 0f) continue;

            float next = Mathf.Min(1f, p + Time.deltaTime / dur);
            if (trail) for (int i = 1; i < 8; i++) trail.AddPosition(ArcPoint(a, b, Mathf.Lerp(p, next, i / 8f)));   // extra points so the trail isnt blocky
            p = next;
            potatoVisual.position = ArcPoint(a, b, p);
            potatoVisual.Rotate(Vector3.right, coinSpinSpeed * Time.deltaTime, Space.World);
        }
    }

    Vector3 ArcPoint(Vector3 a, Vector3 b, float p) => Vector3.Lerp(a, b, p) + Vector3.up * (Mathf.Sin(p * Mathf.PI) * potatoArcHeight);

    #endregion

    #region Combo & hearts

    void AddCombo()
    {
        if (!fightActive) return;
        combo++;
        ShowCombo();
        if (combo >= comboForHeart)
        {
            combo = 0;
            pendingHearts++;
            comboHeart.Play(sfxSource);
            TrySpawnHeart();
            Invoke(nameof(ShowCombo), 0.4f);   // full bar stays lit a sec before it empties
        }
        else comboUp.Play(sfxSource);
    }

    void LoseCombo()
    {
        if (!fightActive || combo == 0) return;
        combo = 0;
        comboLost.Play(sfxSource);
        ShowCombo();
    }

    void ShowCombo()
    {
        if (comboText) comboText.text = $"COMBO {combo}/{comboForHeart}";
        if (comboBar) for (int i = 0; i < comboBar.childCount && i < comboForHeart; i++) comboBar.GetChild(i).gameObject.SetActive(i < combo);
    }

    void TrySpawnHeart()
    {
        if (!heartVisual || heartActive || pendingHearts <= 0) return;
        pendingHearts--;
        StartCoroutine(HeartRoutine(RandomCellExcept(mole.Cell)));
    }

    // heart arcs from the top square of the combo bar to a random hole
    IEnumerator HeartRoutine(int cell)
    {
        heartActive = true;
        Vector3 target = CellPos(cell) + Vector3.up * 0.6f;
        Vector3 start = comboBar && comboBar.childCount >= comboForHeart ? comboBar.GetChild(comboForHeart - 1).position : target + Vector3.up * heartDropHeight;
        heartVisual.position = start;
        Show(heartVisual, true);
        var trail = heartVisual.GetComponentInChildren<TrailRenderer>();
        if (trail) trail.Clear();

        for (float t = 0f; t < heartFallTime && fightActive && !MatchOver; t += Time.deltaTime)
        {
            heartVisual.position = ArcPoint(start, target, t / heartFallTime);
            yield return null;
        }

        for (float t = 0f; t < heartStayTime && fightActive && !MatchOver; t += Time.deltaTime)
        {
            heartVisual.position = target + Vector3.up * (t < 0.35f ? Mathf.Sin(t / 0.35f * Mathf.PI) * 0.6f : 0f);   // small bounce on landing
            if (IsStandingOn(cell)) { mole.Heal(1); heartPickup.Play(sfxSource); break; }
            yield return null;
        }

        Show(heartVisual, false);
        heartActive = false;
        if (fightActive && !MatchOver) TrySpawnHeart();
    }

    #endregion

    #region Music

    IEnumerator FadeMusic(bool fadeIn)
    {
        if (fadeIn)
        {
            if (!bossMusic) yield break;
            if (!musicSource) musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.clip = bossMusic;
            musicSource.loop = true;
            musicSource.volume = 0f;
            musicSource.Play();
        }
        else if (!musicSource || !musicSource.isPlaying) yield break;

        float from = musicSource.volume, to = fadeIn ? musicVolume : 0f;
        for (float t = 0f; t < musicFadeTime; t += Time.unscaledDeltaTime)
        {
            musicSource.volume = Mathf.Lerp(from, to, t / musicFadeTime);
            yield return null;
        }
        musicSource.volume = to;

        if (!fadeIn) { musicSource.Stop(); musicSource.volume = from; }
    }

    #endregion

    #region Grid & visuals

    bool IsValidCell(int cell) => holeRenderers != null && cell >= 0 && cell < holeRenderers.Length && holeRenderers[cell];
    bool IsStandingOn(int cell) => !mole.isHiding && mole.Cell == cell;
    static int[] LineCells(bool rows, int l) => rows ? new[] { l * 3, l * 3 + 1, l * 3 + 2 } : new[] { l, l + 3, l + 6 };
    static Vector3 At(Vector3 p, float y) => new Vector3(p.x, y, p.z);
    Vector3 CellPos(int cell) => mole.holes[cell].position;   // cylinders only light up, positions come from the mole's holes

    Vector3 LineMid(bool rows, int line)
    {
        Vector3 sum = Vector3.zero;
        int n = 0;
        foreach (int c in LineCells(rows, line)) if (IsValidCell(c)) { sum += CellPos(c); n++; }
        return n > 0 ? sum / n : Vector3.zero;
    }

    int NeighborCell()
    {
        int cur = mole.Cell, r = cur / 3, c = cur % 3;
        var options = new List<int>();
        if (r > 0) options.Add(cur - 3);
        if (r < 2) options.Add(cur + 3);
        if (c > 0) options.Add(cur - 1);
        if (c < 2) options.Add(cur + 1);
        return options[Random.Range(0, options.Count)];
    }

    int RandomCellExcept(int skip)
    {
        int c = Random.Range(0, holeRenderers.Length - 1);
        return c >= skip ? c + 1 : c;
    }

    void SetLook(Renderer r, Material mat, Color? emission)
    {
        if (!r) return;
        r.sharedMaterial = mat;
        if (emission == null) { r.SetPropertyBlock(null); return; }
        r.GetPropertyBlock(block);
        block.SetColor(EmissionId, emission.Value);
        r.SetPropertyBlock(block);
    }

    void Warn(Renderer r, bool blue, float intensity) => SetLook(r, blue ? parryMat : warningMat, (blue ? ParryBlue : Color.red) * intensity);
    void Tint(int cell, bool blue, float intensity) { if (IsValidCell(cell)) Warn(holeRenderers[cell], blue, intensity); }
    void Pad(int cell) { if (IsValidCell(cell)) SetLook(holeRenderers[cell], bounceMat ? bounceMat : parryMat, GreenPad * activeEmissionIntensity); }
    void ClearCell(int cell) { if (IsValidCell(cell)) SetLook(holeRenderers[cell], original[cell], null); }
    void WipeBoard() { for (int i = 0; i < holeRenderers.Length; i++) ClearCell(i); }
    void ResetMalletNeutral() { WipeBoard(); SetLook(malletHeadRenderer, normalMat, null); }

    void Shake(float mag, float dur) { shakePower = mag; shakeTimeLeft = shakeTotalTime = Mathf.Max(0.01f, dur); }

    static void Show(Object o, bool on)
    {
        if (!o) return;
        (o is GameObject g ? g : ((Component)o).gameObject).SetActive(on);
    }

    // moves the mallet, rot is optional, arc = little hop in the middle
    IEnumerator MoveMallet(Vector3 pos, float dur, bool ease, Quaternion? rot = null, float arc = 0f)
    {
        Vector3 p0 = malletPivot.position;
        Quaternion r0 = malletPivot.rotation, r1 = rot ?? r0;
        dur = Mathf.Max(0.0001f, dur);
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur, e = ease ? 1f - Mathf.Pow(1f - k, 3f) : k;
            malletPivot.SetPositionAndRotation(Vector3.Lerp(p0, pos, e) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * arc), Quaternion.Slerp(r0, r1, e));
            yield return null;
        }
        malletPivot.SetPositionAndRotation(pos, r1);
    }

    #endregion

    #region Tutorial API

    public IEnumerator ReturnHome(float time = 0.25f)
    {
        ResetMalletNeutral();
        yield return MoveMallet(restPos, time, true, restRot);
    }

    public IEnumerator LayDown()
    {
        ResetMalletNeutral();
        if (stunRestSpot) yield return MoveMallet(stunRestSpot.position, layDownTime, true, stunRestSpot.rotation, restArcHeight);
        else yield return MoveMallet(restPos, 0.25f, true, restRot);
    }

    public IEnumerator PracticeSlam(int cell, bool parryable, float windup, System.Action onAboutToHit, float slamMul)
    {
        parriedThisTurn = false;
        yield return DoSlam(cell, parryable, windup, onAboutToHit, slamMul);
        ResetMalletNeutral();
    }

    public IEnumerator PracticePattern(int[] hazards, int parryCell, float windup)
    {
        var cells = new List<int>();
        if (hazards != null) foreach (int c in hazards) if (IsValidCell(c) && !cells.Contains(c)) cells.Add(c);
        if (IsValidCell(parryCell) && !cells.Contains(parryCell)) cells.Add(parryCell);
        if (cells.Count == 0) yield break;

        parriedThisTurn = false;
        yield return SlamChain(cells, cells.IndexOf(parryCell), patternStepShowDelay,
            Mathf.Max(0.1f, windup * 0.45f), Mathf.Max(0.08f, windup * 0.55f / cells.Count), true);
    }

    public IEnumerator PracticeSweep(float windup, System.Action onAboutToSweep)
    {
        yield return Sweep(new AttackPattern { kind = PatternKind.SweepRows, reverse = true }, windup, onAboutToSweep);   // reversed so its different from the real fight
        yield return ReturnHome();
    }

    public IEnumerator PracticeCoin(int throws)
    {
        yield return LayDown();
        int pad = NeighborCell();
        Pad(pad);
        yield return WaitToStand(pad, -1f);
        WipeBoard();
        for (int i = 0; i < throws; i++) yield return ThrowCoin(RandomCellExcept(mole.Cell), -1f);
        yield return ReturnHome(pickUpTime);
    }

    #endregion
}