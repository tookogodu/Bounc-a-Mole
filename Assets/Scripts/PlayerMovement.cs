using System.Collections;
using UnityEngine;
using TMPro;

public class PlayerMovement : MonoBehaviour
{
    #region Inspector

    [Header("References")]
    public HitFlash hitFlash;

    [Header("Grid")]
    public Transform[] holes;   // index = row * 3 + col
    public int currentRow = 1;
    public int currentCol = 1;

    [Header("Movement Timing")]
    public float popDuration = 0.22f;
    public float hideDuration = 0.14f;
    public float hiddenY = -0.6f;    // these two are offsets from the hole, not world y
    public float visibleY = 0.5f;

    [Header("Animation")]
    public Animator anim;
    public string idleState = "Idle";
    public string throwState = "MoleThrow";
    public string parryState = "FrontFlip";
    public float actionAnimSpeed = 1f;

    [Header("Hide")]
    public KeyCode hideKey = KeyCode.Space;
    public float maxHideTime = 1.2f;
    public float hideCooldown = 1.5f;
    public TextMeshProUGUI hideText;

    [Header("Parry")]
    public KeyCode parryKey = KeyCode.UpArrow;
    public KeyCode altParryKey = KeyCode.P;   // for keyboards without arrows
    public float parryWindow = 0.3f;
    public float parryRecovery = 0.4f;

    [Header("Health")]
    public int maxHP = 5;
    public int currentHP;
    public TextMeshProUGUI hpText;
    public Transform hpBar;   // parent of the squares, they turn off starting from the first child

    [Header("Audio")]
    public SoundGroup damageSounds;
    public AudioSource sfxSource;

    #endregion

    #region State

    public bool isParrying { get; private set; }
    public bool isHiding { get; private set; }
    public bool inputLocked { get; set; }
    public bool movementLocked { get; set; }   // tutorial uses this

    public int Cell => currentRow * 3 + currentCol;
    public bool HideActive => isHiding || wantsToHide;
    public bool ParryPressed => Input.GetKeyDown(parryKey) || Input.GetKeyDown(altParryKey);
    public bool CanBeHit => currentHP > 0 && !isHiding;
    public bool IsInMotion => isMoving || hideBusy;
    bool Idle => !HideActive && !hideBusy && !isMoving;

    bool isMoving, hideBusy, wantsToHide, canParry = true;
    float hideTimer, hideCooldownTimer;
    Coroutine motionRoutine, actionRoutine;

    #endregion

    #region Unity messages

    void Awake()
    {
        SetHP(maxHP);
        transform.position = PosAt(visibleY);
    }

    void Update()
    {
        if (inputLocked || currentHP <= 0 || Time.timeScale == 0f) return;
        TickHide();
        if (movementLocked) return;

        // hold to hide, let go to pop back up
        bool holding = Input.GetKey(hideKey);
        if (holding && !HideActive && !isParrying && hideCooldownTimer <= 0f) BeginHide();
        else if (!holding && HideActive) StopHiding();
        if (HideActive || hideBusy) return;

        if (!isMoving) TryMoveInput();
        if (ParryPressed) TriggerParry();
    }

    #endregion

    #region Movement

    // a/d = rows, w/s = columns, matches the camera
    bool TryMoveInput()
    {
        int row = currentRow, col = currentCol;
        if (Input.GetKeyDown(KeyCode.D) && row > 0) row--;
        else if (Input.GetKeyDown(KeyCode.A) && row < 2) row++;
        else if (Input.GetKeyDown(KeyCode.W) && col > 0) col--;
        else if (Input.GetKeyDown(KeyCode.S) && col < 2) col++;
        else return false;

        StartMotion(HopRoutine(row, col));
        return true;
    }

    // sink into the old hole, swap, rise out of the new one. you can still get hit in the old hole for the first half
    IEnumerator HopRoutine(int row, int col)
    {
        isMoving = true;
        yield return Slide(PosAt(hiddenY), popDuration * 0.5f);
        currentRow = row;
        currentCol = col;
        transform.position = PosAt(hiddenY);
        yield return Slide(PosAt(visibleY), popDuration * 0.5f);
        isMoving = false;
    }

    Vector3 PosAt(float y) => holes[Cell].position + Vector3.up * y;   // relative to the hole so the sloped rows work

    IEnumerator Slide(Vector3 target, float time)
    {
        Vector3 start = transform.position;
        time = Mathf.Max(0.0001f, time);
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            transform.position = Vector3.Lerp(start, target, t / time);
            yield return null;
        }
        transform.position = target;
    }

    void StartMotion(IEnumerator routine)
    {
        if (actionRoutine != null)   // cut the throw anim if we move
        {
            StopCoroutine(actionRoutine);
            actionRoutine = null;
            if (anim) anim.Play(idleState, 0, 0f);
        }
        StopMotion();
        motionRoutine = StartCoroutine(routine);
    }

    void StopMotion()
    {
        if (motionRoutine != null) StopCoroutine(motionRoutine);
        isMoving = hideBusy = false;
    }

    #endregion

    #region Hide

    void TickHide()
    {
        // timer is paused while locked so the tutorial can keep him underground
        if (!movementLocked && HideActive) { if ((hideTimer += Time.deltaTime) >= maxHideTime) StopHiding(); }
        else if (hideCooldownTimer > 0f) hideCooldownTimer -= Time.deltaTime;

        if (hideText)
            hideText.text = HideActive ? $"HIDING {Mathf.Max(0f, maxHideTime - hideTimer):0.0}s"
                : hideCooldownTimer > 0f ? $"Hide: {hideCooldownTimer:0.0}s"
                : "Hold Space to Hide";
    }

    void BeginHide()
    {
        wantsToHide = true;
        hideTimer = 0f;
        StartMotion(HideRoutine(true));
    }

    void StopHiding()
    {
        wantsToHide = false;
        if (!isHiding && !hideBusy) return;
        isHiding = false;
        hideCooldownTimer = hideCooldown;
        StartMotion(HideRoutine(false));
    }

    IEnumerator HideRoutine(bool down)
    {
        hideBusy = true;
        yield return Slide(PosAt(down ? hiddenY : visibleY), hideDuration);

        if (down && wantsToHide && Input.GetKey(hideKey)) isHiding = true;
        else if (down)   // let go of the key on the way down, come straight back up
        {
            wantsToHide = false;
            hideCooldownTimer = hideCooldown;
            yield return Slide(PosAt(visibleY), hideDuration);
        }
        hideBusy = false;
    }

    #endregion

    #region Parry & throw

    // tutorial calls this too
    public void TriggerParry()
    {
        if (canParry) StartCoroutine(ParryRoutine());
    }

    IEnumerator ParryRoutine()
    {
        canParry = false;
        isParrying = true;
        if (anim) anim.Play(parryState, 0, 0f);   // flip goes back to idle by itself (exit time in the animator)
        yield return new WaitForSeconds(parryWindow);

        isParrying = false;
        yield return new WaitForSeconds(parryRecovery);   // cant spam it
        canParry = true;
    }

    // boss script calls this
    public void PlayThrow()
    {
        if (!anim || IsInMotion || isHiding) return;
        if (actionRoutine != null) StopCoroutine(actionRoutine);
        actionRoutine = StartCoroutine(ThrowRoutine());
    }

    IEnumerator ThrowRoutine()
    {
        anim.speed = actionAnimSpeed;
        anim.Play(throwState, 0, 0f);
        yield return null;   // animator needs a frame to switch

        for (var s = anim.GetCurrentAnimatorStateInfo(0); s.IsName(throwState) && s.normalizedTime < 1f; s = anim.GetCurrentAnimatorStateInfo(0))
            yield return null;

        actionRoutine = null;
        anim.Play(idleState, 0, 0f);
    }

    #endregion

    #region Health

    public void TakeDamage(int amount = 1)
    {
        if (!CanBeHit) return;
        SetHP(currentHP - amount);
        if (hitFlash) hitFlash.PlayerHurt();
        damageSounds.Play(sfxSource);
    }

    public void Heal(int amount) => SetHP(currentHP + amount);

    public void SetHP(int hp)
    {
        currentHP = Mathf.Clamp(hp, 0, maxHP);
        if (hpText) hpText.text = $"HP: {currentHP}/{maxHP}";
        if (hpBar) for (int i = 0; i < maxHP && i < hpBar.childCount; i++) hpBar.GetChild(i).gameObject.SetActive(i >= maxHP - currentHP);
    }

    #endregion

    #region Tutorial API

    public bool TryTutorialHideInput()
    {
        if (!Idle || !Input.GetKey(hideKey)) return false;
        BeginHide();
        return true;
    }

    public bool TryTutorialDodgeInput() => TryTutorialHideInput() || (Idle && TryMoveInput());

    // snaps him into his hole and freezes him there
    public void LockAtHole(bool underground)
    {
        StopMotion();
        wantsToHide = false;
        isHiding = underground;
        movementLocked = true;
        transform.position = PosAt(underground ? hiddenY : visibleY);
    }

    public IEnumerator RiseToSurface()
    {
        StopMotion();
        wantsToHide = false;
        isHiding = false;
        yield return Slide(PosAt(visibleY), popDuration);
        movementLocked = false;
    }

    #endregion
}