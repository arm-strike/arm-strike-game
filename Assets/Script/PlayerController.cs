using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class PlayerController : MonoBehaviour
{
    [Header("--- 入力ソース ---")]
    public PlayerInputSourceHost inputSourceHost;

    [Header("--- 通常時の移動設定 ---")]
    public float maxForwardSpeed = 20f;
    public float normalTurnSpeed = 90f;
    public float acceleration = 10f;

    [Header("--- プッシュ（チャージ）設定 ---")]
    public float pushBrakeFactor = 0.95f;
    public float pushTurnSpeed = 180f;

    [Header("--- チャージダッシュ設定 ---")]
    public float maxCharge = 100f;
    public float chargeRate = 150f;
    public float dashForceMultiplier = 0.4f;

    [Header(" チャージ振動設定 ---")]
    public float shakeAmount = 0.05f;
    public Transform visualModel;

    [Header(" エフェクトの設定")]
    public ParticleSystem chargeEffect;
    public ParticleSystem dashTrailEffect;

    [Header(" UIゲージの設定")]
    public Slider chargeSlider;

    [Header(" 速度表示UIの設定")]
    public Text speedText;
    public TMP_Text speedTextTMP;

    [HideInInspector] public bool isGigaDash = false;

    [Header("Hit Effect Settings")]
    public GameObject hitEffectPrefab;
    public Transform effectSpawnPoint;

    [Header("--- ゲーム終了の設定 ---")]
    public float backFlyForce = 35f;
    public GameObject gameClearImageUI;
    public GameObject gameOverImageUI;
    public float displayDelaySeconds = 2.0f;

    [Header("--- 攻撃入力の猶予設定 ---")]
    public float bothAttackWindow = 0.15f; // 両腕攻撃とみなす時間的猶予（秒）

    public float CurrentSpeed => currentVelocity.magnitude;

    private Renderer ballRenderer;
    private Color originalColor;
    private bool isColorFlashing = false;

    private Image sliderFillImage;
    private Color sliderOriginalColor;

    private Rigidbody rb;
    private float currentForwardSpeed = 0f;
    private float currentCharge = 0f;
    private bool isPushing = false;
    private Vector3 currentVelocity;
    private KeyboardInputProvider keyboardInputFallback;
    private bool hasLoggedMissingInputHostWarning;

    private Vector3 visualModelDefaultPos;
    private Camera mainCamera;
    private float defaultFOV;

    private Animator animator;

    private bool isGameOver = false;
    private bool isGameClear = false;

    // 前フレームの攻撃入力を保持する変数（長押し防止・トリガー化用）
    private bool prevLeftAttack = false;
    private bool prevRightAttack = false;

    // 両腕攻撃判定のためのタイマー変数
    private float leftAttackBufferTimer = 0f;
    private float rightAttackBufferTimer = 0f;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        mainCamera = Camera.main;
        if (mainCamera != null)
        {
            defaultFOV = mainCamera.fieldOfView;
        }

        animator = GetComponentInChildren<Animator>();

        if (visualModel != null)
        {
            visualModelDefaultPos = visualModel.localPosition;
            ballRenderer = visualModel.GetComponent<Renderer>();
            if (ballRenderer != null)
            {
                originalColor = ballRenderer.material.color;
            }
        }
        else
        {
            visualModel = transform;
            visualModelDefaultPos = Vector3.zero;
        }

        if (chargeSlider != null)
        {
            chargeSlider.value = 0f;
            if (chargeSlider.fillRect != null)
            {
                sliderFillImage = chargeSlider.fillRect.GetComponent<Image>();
                if (sliderFillImage != null)
                {
                    sliderOriginalColor = sliderFillImage.color;
                }
            }
        }

        if (GetComponent<Collider>() != null)
        {
            PhysicMaterial PM = new PhysicMaterial
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicMaterialCombine.Minimum
            };
            GetComponent<Collider>().material = PM;
        }

        if (chargeEffect != null) chargeEffect.Stop();
        if (dashTrailEffect != null) dashTrailEffect.Stop();

        if (inputSourceHost == null)
        {
            inputSourceHost = GetComponent<PlayerInputSourceHost>();
        }

        if (keyboardInputFallback == null)
        {
            keyboardInputFallback = new KeyboardInputProvider();
        }
    }

    void Update()
    {
        if (isGameOver || isGameClear) return;

        PlayerInputState inputState = ReadInputState();
        float turnAxis = inputState.turnAxis;

        // 長押しではなく「押した瞬間（Down）」を検知する
        bool currentLeftAttack = inputState.leftAttackHeld;
        bool currentRightAttack = inputState.rightAttackHeld;

        bool leftAttackDown = currentLeftAttack && !prevLeftAttack;
        bool rightAttackDown = currentRightAttack && !prevRightAttack;

        prevLeftAttack = currentLeftAttack;
        prevRightAttack = currentRightAttack;

        bool pushInput = inputState.chargeHeld;

        float currentTurnSpeed = pushInput ? pushTurnSpeed : normalTurnSpeed;
        if (turnAxis != 0f)
        {
            transform.Rotate(Vector3.up, turnAxis * currentTurnSpeed * Time.deltaTime);
        }

        // --- チャージ・プッシュ処理 ---
        if (pushInput)
        {
            isPushing = true;
            currentForwardSpeed = Mathf.Lerp(currentForwardSpeed, 0f, pushBrakeFactor * Time.deltaTime * 5f);
            currentCharge = Mathf.MoveTowards(currentCharge, maxCharge, chargeRate * Time.deltaTime);

            float chargeRatio = currentCharge / maxCharge;
            float currentShake = shakeAmount * chargeRatio;
            visualModel.localPosition = visualModelDefaultPos + new Vector3(
                Random.Range(-currentShake, currentShake),
                Random.Range(-currentShake, currentShake),
                Random.Range(-currentShake, currentShake)
            );

            if (currentCharge >= maxCharge)
            {
                isColorFlashing = true;
                float flash = Mathf.PingPong(Time.time * 30f, 1f);
                Color flashColor = Color.Lerp(Color.white, new Color(0f, 0.8f, 1f), flash);

                if (ballRenderer != null) ballRenderer.material.color = flashColor;
                if (sliderFillImage != null) sliderFillImage.color = flashColor;
            }

            if (chargeEffect != null && !chargeEffect.isPlaying) chargeEffect.Play();
        }
        else
        {
            if (chargeEffect != null && chargeEffect.isPlaying)
            {
                chargeEffect.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }

            if (isPushing && currentCharge > 10f)
            {
                currentForwardSpeed = maxForwardSpeed + (currentCharge * dashForceMultiplier);

                if (mainCamera != null)
                {
                    float extraFOV = (currentCharge >= maxCharge) ? 35f : 0f;
                    mainCamera.fieldOfView = defaultFOV + (currentCharge * 0.3f) + extraFOV;
                }

                if (currentCharge >= maxCharge)
                {
                    isGigaDash = true;
                    if (dashTrailEffect != null && !dashTrailEffect.isPlaying) dashTrailEffect.Play();
                }

                isPushing = false;
            }

            currentForwardSpeed = Mathf.MoveTowards(currentForwardSpeed, maxForwardSpeed, acceleration * Time.deltaTime);
            currentCharge = Mathf.MoveTowards(currentCharge, 0f, chargeRate * Time.deltaTime * 2f);
            isPushing = false;

            if (currentForwardSpeed <= maxForwardSpeed + 2f)
            {
                isGigaDash = false;

                if (dashTrailEffect != null && dashTrailEffect.isPlaying)
                {
                    dashTrailEffect.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                }

                if (isColorFlashing)
                {
                    if (ballRenderer != null) ballRenderer.material.color = originalColor;
                    if (sliderFillImage != null) sliderFillImage.color = sliderOriginalColor;

                    isColorFlashing = false;
                }
            }

            if (isGigaDash)
            {
                float flash = Mathf.PingPong(Time.time * 20f, 1f);
                Color dashFlashColor = Color.Lerp(originalColor, Color.yellow, flash);

                if (ballRenderer != null) ballRenderer.material.color = dashFlashColor;
                if (sliderFillImage != null) sliderFillImage.color = dashFlashColor;
            }

            visualModel.localPosition = visualModelDefaultPos;
        }

        if (chargeSlider != null)
        {
            chargeSlider.value = currentCharge;
        }

        if (mainCamera != null)
        {
            mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, defaultFOV, Time.deltaTime * 4f);
        }

        Vector3 targetVelocity = transform.forward * currentForwardSpeed;
        float driftSmoothness = pushInput ? 8f : 3f;
        currentVelocity = Vector3.Lerp(currentVelocity, targetVelocity, Time.deltaTime * driftSmoothness);

        // --- 攻撃入力のバッファ管理（両腕判定の猶予を持たせる） ---
        if (leftAttackDown) leftAttackBufferTimer = bothAttackWindow;
        if (rightAttackDown) rightAttackBufferTimer = bothAttackWindow;

        if (leftAttackBufferTimer > 0f) leftAttackBufferTimer -= Time.deltaTime;
        if (rightAttackBufferTimer > 0f) rightAttackBufferTimer -= Time.deltaTime;

        // --- アニメーターへのパラメータ反映 ---
        if (animator != null)
        {
            animator.SetBool("IsCharging", pushInput);
            animator.SetBool("IsGiga", isGigaDash);

            // 猶予時間内に左右両方の入力が揃っているかチェック
            if (leftAttackBufferTimer > 0f && rightAttackBufferTimer > 0f)
            {
                animator.SetTrigger("AttackBoth");
                leftAttackBufferTimer = 0f;
                rightAttackBufferTimer = 0f;
            }
            else if (leftAttackDown)
            {
                animator.SetTrigger("AttackLeft");
            }
            else if (rightAttackDown)
            {
                animator.SetTrigger("AttackRight");
            }
        }

        rb.velocity = new Vector3(currentVelocity.x, rb.velocity.y, currentVelocity.z);

        UpdateSpeedUI();
    }


    void OnCollisionEnter(Collision collision)
    {
        if (isGameOver || isGameClear) return;

        GameObject enemyObj = (collision.gameObject.CompareTag("Enemy")) ? collision.gameObject :
                              (collision.transform.root != null && collision.transform.root.CompareTag("Enemy")) ? collision.transform.root.gameObject : null;

        if (enemyObj != null)
        {
            Enemy enemy = enemyObj.GetComponent<Enemy>();
            if (enemy != null)
            {
                Vector3 hitPoint = collision.contacts[0].point;

                // 衝突した瞬間に、すでに敵がダウン状態（HP0で倒れている状態）だったかチェック
                bool wasDownedBeforeHit = enemy.IsDowned;

                // ダメージを与える（またはダウン状態ならEnemy側のOnCollisionEnterで吹っ飛び処理が走る）
                enemy.TakeDamage(Mathf.RoundToInt(Mathf.Max(currentVelocity.magnitude * 5f, 1f)), hitPoint, currentVelocity);

                PlayHitEffect(hitPoint);

                // 判定：
                // 1. ぶつかる前からすでにダウンしていた、または今回の衝突で完全に撃破された場合
                if (wasDownedBeforeHit || enemy.IsDefeated)
                {
                    currentForwardSpeed *= 0.6f;
                    TriggerGameClear(); // 敵を倒した！ -> ゲームクリア
                }
                else
                {
                    // まだHPが残っている元気な敵に突撃してしまった場合 -> ゲームオーバー
                    currentForwardSpeed *= 0.3f;
                    TriggerGameOver();
                }
            }
        }
    }

    private void PlayHitEffect(Vector3 position)
    {
        if (animator != null) animator.SetTrigger("Hit");

        if (hitEffectPrefab != null)
        {
            Instantiate(hitEffectPrefab, position, Quaternion.identity);
        }
    }

    private void TriggerGameClear()
    {
        isGameClear = true;

        var camController = Camera.main.GetComponent<CameraController>();
        if (camController != null)
        {
            camController.SetGameClearFOV();
        }

        StartCoroutine(GameClearSequenceRoutine());
    }

    private IEnumerator GameClearSequenceRoutine()
    {
        float timer = 0f;
        while (timer < 1.0f)
        {
            timer += Time.deltaTime;
            currentForwardSpeed = Mathf.Lerp(currentForwardSpeed, 0f, Time.deltaTime * 2f);
            yield return null;
        }

        currentForwardSpeed = 0f;
        currentVelocity = Vector3.zero;
        if (rb != null) rb.velocity = Vector3.zero;

        yield return new WaitForSeconds(displayDelaySeconds);
        if (gameClearImageUI != null) gameClearImageUI.SetActive(true);
    }

    private void TriggerGameOver()
    {
        isGameOver = true;
        currentForwardSpeed = 0f;
        currentVelocity = Vector3.zero;

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.velocity = Vector3.zero;

            Vector3 flyDirection = (Vector3.back + Vector3.up * 0.5f).normalized;
            rb.AddForce(flyDirection * backFlyForce, ForceMode.Impulse);
            rb.AddTorque(Random.insideUnitSphere * 500f, ForceMode.Impulse);
        }

        StartCoroutine(GameOverSequenceRoutine());
    }

    private IEnumerator GameOverSequenceRoutine()
    {
        yield return new WaitForSeconds(displayDelaySeconds);
        if (gameOverImageUI != null)
        {
            gameOverImageUI.SetActive(true);
        }
    }

    private void UpdateSpeedUI()
    {
        float speed = currentVelocity.magnitude;
        string speedString = $"SPEED: {speed:F1}";

        if (speedTextTMP != null)
        {
            speedTextTMP.text = speedString;
        }
        else if (speedText != null)
        {
            speedText.text = speedString;
        }
    }

    private PlayerInputState ReadInputState()
    {
        if (inputSourceHost != null)
        {
            return inputSourceHost.ReadState();
        }

        if (!hasLoggedMissingInputHostWarning)
        {
            hasLoggedMissingInputHostWarning = true;
            Debug.LogWarning("[PlayerInput] PlayerInputSourceHost was not found on Player. Falling back to Keyboard.");
        }

        return keyboardInputFallback.ReadState();
    }
}