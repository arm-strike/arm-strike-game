using UnityEngine;
using System.Collections;

public class Pin : MonoBehaviour
{
    [Header("倒れたと判定する傾き角度")]
    public float numberOfDegrees = 45f;

    [Header("消えるまでの時間（敵ヒット後の滞留秒数）")]
    public float destroyDelay = 0.5f;

    [Header("このピンの得点（基本ダメージ）")]
    public int pinScore = 10;

    [Header("ピンのぶっ飛ぶパワー（通常時ベース）")]
    public float explosionForce = 30f;

    [Header("回転の勢い倍率")]
    public float spinMultiplier = 50f;

    [Header("追尾中のX軸回転スピード（角速度）")]
    public float homingAngularSpeed = 25f;

    [Header("敵への追尾スピード（通常時ベース）")]
    public float homingSpeed = 80f;

    [Header("追尾を開始する最低プレイヤー速度")]
    public float minSpeedForHoming = 10f;

    [Header("速度ダメージの基準係数")]
    public float speedDamageFactor = 20f;

    [Header("追尾前の斜め上への打ち上げ時間（秒）")]
    public float launchUpDuration = 0.25f;

    [Header("打ち上げ時の上方向への補正倍率")]
    public float upwardForceRatio = 0.8f;

    [Header("--- ヒットストップ秒数の設定 ---")]
    public float gigaHitStopDuration = 0.15f;
    public float hardPinHitStopDuration = 0.3f;

    [Header("スコアポップアップのPrefab")]
    public GameObject scorePopupPrefab;

    [Header("--- エフェクトの設定 ---")]
    public GameObject hitByPlayerEffectPrefab;
    public GameObject enemyHitEffectPrefab;

    [Header("--- 【新規】SE（効果音）の設定 ---")]
    public AudioClip normalPinHitSE;  // 通常ピンが弾かれた時のSE
    public AudioClip specialPinHitSE; // 特殊ピン（HardPinなど）が弾かれた時のSE
    [Range(0f, 1f)] public float seVolume = 1.0f; // 音量

    [Header("--- 追尾ターゲットの設定 ---")]
    public string enemyTargetChildName = "TargetPoint";
    public string enemyTag = "Enemy";

    private Rigidbody rb;
    private bool isFallen = false;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    void Update()
    {
        if (isFallen) return;

        float angle = Vector3.Angle(transform.up, Vector3.up);
        if (angle > numberOfDegrees)
        {
            TriggerFallProcess(false);
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        if (isFallen) return;

        // 追尾中に敵に当たった場合
        if (collision.gameObject.CompareTag(enemyTag) || collision.transform.root.CompareTag(enemyTag))
        {
            Enemy enemy = collision.gameObject.GetComponent<Enemy>() ?? collision.transform.root.GetComponent<Enemy>();
            if (enemy != null)
            {
                ProcessEnemyHit(enemy);
                return;
            }
        }

        PlayerController player = collision.transform.root.GetComponent<PlayerController>();
        bool isHitByPlayer = collision.gameObject.CompareTag("Player") || player != null;

        if (isHitByPlayer)
        {
            if (hitByPlayerEffectPrefab != null)
            {
                Vector3 effectPos = collision.contacts.Length > 0 ? collision.contacts[0].point : transform.position;
                Instantiate(hitByPlayerEffectPrefab, effectPos, Quaternion.identity);
            }

            // ▼▼▼ 【新規】ピンの種類に応じたSEを再生 ▼▼▼
            bool isHardPin = gameObject.CompareTag("HardPin");
            AudioClip clipToPlay = isHardPin ? specialPinHitSE : normalPinHitSE;
            if (clipToPlay != null)
            {
                AudioSource.PlayClipAtPoint(clipToPlay, transform.position, seVolume);
            }
            // ▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲▲

            if (rb != null)
            {
                bool isGiga = (player != null && player.isGigaDash);
                float impactPlayerSpeed = (player != null) ? player.CurrentSpeed : 20f;

                if (isGiga)
                {
                    pinScore *= 2;
                    if (HitStopManager.instance != null)
                    {
                        HitStopManager.instance.TriggerHitStop(gigaHitStopDuration);
                    }
                }
                else if (isHardPin)
                {
                    if (HitStopManager.instance != null)
                    {
                        HitStopManager.instance.TriggerHitStop(hardPinHitStopDuration);
                    }
                }

                Vector3 hitDirection = (transform.position - collision.transform.position).normalized;
                Vector3 launchDirection = (hitDirection + Vector3.up * upwardForceRatio).normalized;

                float spinForce = impactPlayerSpeed * spinMultiplier;
                rb.AddTorque(transform.right * spinForce, ForceMode.Impulse);

                Transform targetPoint = GetNearestEnemyTargetTransform();
                if (impactPlayerSpeed >= minSpeedForHoming && targetPoint != null)
                {
                    isFallen = true;

                    float baseHomingSpeed = isGiga ? homingSpeed * 1.5f : homingSpeed;
                    float finalHomingSpeed = baseHomingSpeed * (impactPlayerSpeed / 20f);
                    float initialLaunchForce = (isGiga ? explosionForce * 2f : explosionForce) * (impactPlayerSpeed / 15f);

                    StartCoroutine(LaunchAndHomingRoutine(targetPoint, finalHomingSpeed, initialLaunchForce, launchDirection));
                }
                else
                {
                    float baseForce = isGiga ? explosionForce * 2.5f : explosionForce;
                    float finalForce = baseForce * (impactPlayerSpeed / 15f);

                    rb.velocity = launchDirection * finalForce;
                    TriggerFallProcess(true);
                }
            }
        }
    }

    private IEnumerator LaunchAndHomingRoutine(Transform targetTransform, float homingSpeed, float initialForce, Vector3 launchDir)
    {
        rb.useGravity = true;
        rb.velocity = launchDir * initialForce;

        float timer = 0f;
        while (timer < launchUpDuration)
        {
            timer += Time.deltaTime;
            yield return null;
        }

        rb.useGravity = false;
        rb.freezeRotation = false;

        while (targetTransform != null)
        {
            Vector3 targetPos = targetTransform.position;
            Vector3 dir = (targetPos - transform.position).normalized;

            rb.velocity = dir * homingSpeed;

            if (dir.sqrMagnitude > 0.001f)
            {
                rb.angularVelocity = transform.right * homingAngularSpeed;
            }

            Collider[] hitColliders = Physics.OverlapSphere(transform.position, 1.2f);
            foreach (var col in hitColliders)
            {
                if (col.CompareTag(enemyTag) || col.transform.root.CompareTag(enemyTag))
                {
                    Enemy enemy = col.GetComponent<Enemy>() ?? col.transform.root.GetComponent<Enemy>();
                    if (enemy != null)
                    {
                        ProcessEnemyHit(enemy);
                        yield break;
                    }
                }
            }

            if (Vector3.Distance(transform.position, targetPos) < 1.2f)
            {
                Enemy enemy = targetTransform.GetComponentInParent<Enemy>();
                if (enemy != null)
                {
                    ProcessEnemyHit(enemy);
                }
                else
                {
                    ProcessEnemyHit(null);
                }
                yield break;
            }

            yield return null;
        }

        rb.useGravity = true;
        rb.angularVelocity = Vector3.zero;
        rb.velocity = Vector3.zero;
        TriggerFallProcess(true);
    }

    private void ProcessEnemyHit(Enemy enemy)
    {
        float currentSpeed = rb != null ? rb.velocity.magnitude : 20f;
        int calculatedDamage = CalculateDamageBySpeed(currentSpeed);

        if (enemyHitEffectPrefab != null)
        {
            Instantiate(enemyHitEffectPrefab, transform.position, Quaternion.identity);
        }

        if (enemy != null)
        {
            enemy.TakeDamage(calculatedDamage);
        }

        if (ScoreManager.instance != null)
        {
            ScoreManager.instance.AddScore(pinScore);
        }

        if (scorePopupPrefab != null)
        {
            Vector3 spawnPos = transform.position + Vector3.up * 1.5f;
            GameObject popupObj = Instantiate(scorePopupPrefab, spawnPos, Quaternion.identity);

            ScorePopup popup = popupObj.GetComponent<ScorePopup>();
            if (popup != null)
            {
                popup.Setup(pinScore);
            }
        }

        Destroy(gameObject);
    }

    private Transform GetNearestEnemyTargetTransform()
    {
        GameObject[] enemies = GameObject.FindGameObjectsWithTag(enemyTag);
        if (enemies == null || enemies.Length == 0) return null;

        GameObject nearestEnemy = null;
        float minDistance = Mathf.Infinity;

        foreach (GameObject enemy in enemies)
        {
            float distance = Vector3.Distance(transform.position, enemy.transform.position);
            if (distance < minDistance)
            {
                minDistance = distance;
                nearestEnemy = enemy;
            }
        }

        if (nearestEnemy == null) return null;

        Transform targetChild = nearestEnemy.transform.Find(enemyTargetChildName);
        if (targetChild != null)
        {
            return targetChild;
        }

        return nearestEnemy.transform;
    }

    private int CalculateDamageBySpeed(float speed)
    {
        if (speedDamageFactor <= 0) speedDamageFactor = 1f;

        float speedMultiplier = speed / speedDamageFactor;
        int finalDamage = Mathf.RoundToInt(pinScore * speedMultiplier);

        return Mathf.Max(1, finalDamage);
    }

    private void TriggerFallProcess(bool immediateDestroy)
    {
        isFallen = true;

        if (ScoreManager.instance != null)
        {
            ScoreManager.instance.AddScore(pinScore);
        }

        if (scorePopupPrefab != null)
        {
            Vector3 spawnPos = transform.position + Vector3.up * 1.5f;
            GameObject popupObj = Instantiate(scorePopupPrefab, spawnPos, Quaternion.identity);

            ScorePopup popup = popupObj.GetComponent<ScorePopup>();
            if (popup != null)
            {
                popup.Setup(pinScore);
            }
        }

        StartCoroutine(DestroyRoutine(immediateDestroy ? destroyDelay : 2.0f));
    }

    private IEnumerator DestroyRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);
        Destroy(gameObject);
    }

    public void DestroyObject()
    {
        Destroy(gameObject);
    }
}