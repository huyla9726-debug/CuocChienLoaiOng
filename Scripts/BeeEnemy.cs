using System.Collections;
using UnityEngine;

public class BeeEnemy : MonoBehaviour
{
    public enum EnemyType
    {
        NormalBee,
        BomberBee
    }

    [Header("Chỉ số quái")]
    public EnemyType enemyType = EnemyType.NormalBee;
    public float maxHp = 110f;
    public float moveSpeed = 2.4f;
    public int goldReward = 35;
    public int villageDamage = 18;
    public GameObject pickupPrefab;

    [Header("Hệ số tăng độ trâu theo đợt")]
    public float hpPerWaveMultiplier = 1.15f;
    public float speedPerWaveMultiplier = 0.1f;

    [Header("Nhịp đổi tốc cho Ong Bom")]
    public float pulseInterval = 1.4f;
    public float fastMultiplier = 1.85f;
    public float slowMultiplier = 0.6f;

    private float currentHp;
    private float scaledMaxHp;
    private int scaledGoldReward;
    private Transform[] waypoints;
    private int waypointIndex = 0;
    private bool isFastPhase = true;
    private SpriteRenderer spriteRenderer;
    private Color activeColor;
    private bool isDead = false;

    private Transform hpBarFill;
    private Transform hpBarRoot;
    private static Sprite whitePixelSprite;
    private static Sprite beeBodySprite;
    private static Sprite gemPickupSprite;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            spriteRenderer.sprite = GetBeeSprite();
            spriteRenderer.sortingOrder = 5;
            activeColor = spriteRenderer.color;
        }
        CreateHealthBar();
    }

    private void CreateHealthBar()
    {
        hpBarRoot = new GameObject("HPBar").transform;
        hpBarRoot.SetParent(transform);
        hpBarRoot.localPosition = new Vector3(0f, 0.72f, 0f);

        GameObject bg = new GameObject("BG");
        bg.transform.SetParent(hpBarRoot);
        bg.transform.localPosition = Vector3.zero;
        bg.transform.localScale = new Vector3(0.95f, 0.14f, 1f);
        SpriteRenderer bgSr = bg.AddComponent<SpriteRenderer>();
        bgSr.sprite = GetWhiteSprite();
        bgSr.color = new Color(0.08f, 0.08f, 0.08f, 0.88f);
        bgSr.sortingOrder = 9;

        GameObject fill = new GameObject("Fill");
        fill.transform.SetParent(hpBarRoot);
        fill.transform.localPosition = new Vector3(-0.475f, 0f, 0f);
        fill.transform.localScale = new Vector3(0.95f, 0.1f, 1f);
        SpriteRenderer fillSr = fill.AddComponent<SpriteRenderer>();
        fillSr.sprite = GetWhiteSprite();
        fillSr.color = new Color(0.2f, 0.95f, 0.35f, 1f);
        fillSr.sortingOrder = 10;

        hpBarFill = fill.transform;
    }

    private void LateUpdate()
    {
        if (hpBarRoot != null)
        {
            hpBarRoot.rotation = Quaternion.identity;
        }
    }

    public void InitializePath(Transform[] pathPoints, int waveIndex)
    {
        waypoints = pathPoints;
        waypointIndex = 0;
        isDead = false;

        float baseHp = enemyType == EnemyType.BomberBee ? Mathf.Max(maxHp, 145f) : Mathf.Max(maxHp, 110f);
        float hpScale = 1f + Mathf.Max(0, waveIndex) * hpPerWaveMultiplier;
        float speedScale = 1f + Mathf.Max(0, waveIndex) * speedPerWaveMultiplier;

        scaledMaxHp = baseHp * hpScale;
        currentHp = scaledMaxHp;
        moveSpeed *= speedScale;
        scaledGoldReward = goldReward + Mathf.Max(0, waveIndex) * 15;

        UpdateHealthBar();

        if (spriteRenderer != null)
        {
            activeColor = enemyType == EnemyType.BomberBee
                ? new Color(1f, 0.3f, 0.25f, 1f)
                : new Color(1f, 0.85f, 0.22f, 1f);
            spriteRenderer.color = activeColor;
        }

        if (waypoints != null && waypoints.Length > 0)
        {
            transform.position = waypoints[0].position;
            waypointIndex = Mathf.Min(1, waypoints.Length - 1);
        }

        if (enemyType == EnemyType.BomberBee)
        {
            StartCoroutine(BomberPulseRoutine());
        }
    }

    private IEnumerator BomberPulseRoutine()
    {
        while (!isDead)
        {
            isFastPhase = !isFastPhase;
            activeColor = isFastPhase
                ? new Color(1f, 0.22f, 0.22f, 1f)
                : new Color(1f, 0.68f, 0.18f, 1f);

            if (spriteRenderer != null)
            {
                spriteRenderer.color = activeColor;
            }

            yield return new WaitForSeconds(pulseInterval);
        }
    }

    private void Update()
    {
        if (isDead || (BeeWaveManager.Instance != null && BeeWaveManager.Instance.IsGameOver))
        {
            return;
        }

        if (waypoints == null || waypoints.Length == 0) return;

        Transform target = waypoints[waypointIndex];
        float speedMult = 1f;
        if (enemyType == EnemyType.BomberBee)
        {
            speedMult = isFastPhase ? fastMultiplier : slowMultiplier;
        }

        Vector3 dir = target.position - transform.position;
        if (dir.sqrMagnitude > 0.0001f)
        {
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
            transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.Euler(0f, 0f, angle), Time.deltaTime * 12f);
        }

        transform.position = Vector3.MoveTowards(transform.position, target.position, moveSpeed * speedMult * Time.deltaTime);

        if (Vector3.Distance(transform.position, target.position) <= 0.08f)
        {
            waypointIndex++;
            if (waypointIndex >= waypoints.Length)
            {
                ReachVillage();
            }
        }
    }

    public void TakeDamage(float amount)
    {
        if (isDead) return;

        currentHp = Mathf.Max(0f, currentHp - amount);
        UpdateHealthBar();
        StartCoroutine(HitFlash());

        if (currentHp <= 0f)
        {
            Die(true);
        }
    }

    private void UpdateHealthBar()
    {
        if (hpBarFill == null || scaledMaxHp <= 0f) return;
        float ratio = Mathf.Clamp01(currentHp / scaledMaxHp);
        hpBarFill.localScale = new Vector3(0.95f * ratio, 0.1f, 1f);
        hpBarFill.localPosition = new Vector3(-0.475f + (0.475f * ratio), 0f, 0f);
    }

    private IEnumerator HitFlash()
    {
        if (spriteRenderer == null) yield break;
        spriteRenderer.color = Color.white;
        yield return new WaitForSeconds(0.06f);
        if (!isDead && spriteRenderer != null)
        {
            spriteRenderer.color = activeColor;
        }
    }

    private void ReachVillage()
    {
        if (isDead) return;
        isDead = true;

        if (BeeWaveManager.Instance != null)
        {
            BeeWaveManager.Instance.DamageVillage(villageDamage);
            BeeWaveManager.Instance.NotifyEnemyRemoved();
        }

        Destroy(gameObject);
    }

    private void Die(bool giveReward)
    {
        if (isDead) return;
        isDead = true;

        if (giveReward && BeeWaveManager.Instance != null)
        {
            BeeWaveManager.Instance.AddGold(scaledGoldReward);
            BeeWaveManager.Instance.NotifyEnemyRemoved();
            SpawnFloatingText($"+{scaledGoldReward}G", transform.position, new Color(1f, 0.88f, 0.25f, 1f));
        }

        if (Random.value < 0.4f)
        {
            GameObject p = pickupPrefab != null ? Instantiate(pickupPrefab, transform.position, Quaternion.identity) : new GameObject("GoldPickup");
            p.transform.position = transform.position;

            SpriteRenderer pSr = p.GetComponent<SpriteRenderer>();
            if (pSr == null) pSr = p.AddComponent<SpriteRenderer>();
            pSr.sprite = GetGemPickupSprite();
            pSr.color = new Color(1f, 0.86f, 0.18f, 1f);
            pSr.sortingOrder = 7;
            p.transform.localScale = new Vector3(0.62f, 0.62f, 1f);

            BeePickupCollectible colItem = p.GetComponent<BeePickupCollectible>();
            if (colItem == null)
            {
                colItem = p.AddComponent<BeePickupCollectible>();
            }
            colItem.bonusGold = 20;
        }

        StartCoroutine(DeathPopAndDestroy());
    }

    private void SpawnFloatingText(string text, Vector3 pos, Color color)
    {
        GameObject obj = new GameObject("FloatingGold");
        obj.transform.position = pos + new Vector3(0f, 0.4f, 0f);
        TextMesh tm = obj.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 24;
        tm.characterSize = 0.12f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.color = color;
        obj.GetComponent<MeshRenderer>().sortingOrder = 15;
        obj.AddComponent<BeeFloatingText>();
    }

    private IEnumerator DeathPopAndDestroy()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
        if (hpBarRoot != null) hpBarRoot.gameObject.SetActive(false);

        Vector3 startScale = transform.localScale;
        float t = 0f;
        while (t < 0.14f)
        {
            t += Time.deltaTime;
            float p = t / 0.14f;
            transform.localScale = Vector3.Lerp(startScale, startScale * 1.45f, p);
            if (spriteRenderer != null)
            {
                spriteRenderer.color = new Color(activeColor.r, activeColor.g, activeColor.b, 1f - p);
            }
            yield return null;
        }
        Destroy(gameObject);
    }

    private static Sprite GetGemPickupSprite()
    {
        if (gemPickupSprite != null) return gemPickupSprite;

        int size = 64;
        Texture2D tex = new Texture2D(size, size);
        Vector2 center = new Vector2(32f, 32f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - center.x) / 18f;
                float dy = Mathf.Abs(y - center.y) / 24f;
                float manhattan = dx + dy;

                if (manhattan <= 1f)
                {
                    bool isBorder = manhattan > 0.82f;
                    bool isHighlight = (x - center.x) < 0f && (y - center.y) > 0f && manhattan < 0.55f;
                    if (isBorder)
                        tex.SetPixel(x, y, new Color(0.65f, 0.35f, 0.05f, 1f));
                    else if (isHighlight)
                        tex.SetPixel(x, y, new Color(1f, 0.98f, 0.72f, 1f));
                    else
                        tex.SetPixel(x, y, Color.white);
                }
                else
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }
        }
        tex.Apply();
        gemPickupSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 48f);
        return gemPickupSprite;
    }

    private static Sprite GetBeeSprite()
    {
        if (beeBodySprite != null) return beeBodySprite;

        int size = 64;
        Texture2D tex = new Texture2D(size, size);
        Vector2 bodyCenter = new Vector2(32f, 30f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - bodyCenter.x) / 13f;
                float dy = (y - bodyCenter.y) / 19f;
                bool inBody = (dx * dx + dy * dy) <= 1f;

                float wingL = Vector2.Distance(new Vector2(x, y), new Vector2(16f, 34f));
                float wingR = Vector2.Distance(new Vector2(x, y), new Vector2(48f, 34f));
                bool inWing = (wingL <= 10f || wingR <= 10f) && !inBody;

                bool inStinger = Mathf.Abs(x - 32) <= 2 && y >= 6 && y <= 12;

                if (inBody)
                {
                    bool isStripe = (y >= 20 && y <= 24) || (y >= 30 && y <= 34);
                    tex.SetPixel(x, y, isStripe ? new Color(0.14f, 0.12f, 0.1f, 1f) : Color.white);
                }
                else if (inWing)
                {
                    tex.SetPixel(x, y, new Color(0.85f, 0.96f, 1f, 0.72f));
                }
                else if (inStinger)
                {
                    tex.SetPixel(x, y, new Color(0.15f, 0.12f, 0.1f, 1f));
                }
                else
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }
        }
        tex.Apply();
        beeBodySprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 46f);
        return beeBodySprite;
    }

    private static Sprite GetWhiteSprite()
    {
        if (whitePixelSprite != null) return whitePixelSprite;
        Texture2D tex = new Texture2D(2, 2);
        Color[] cols = { Color.white, Color.white, Color.white, Color.white };
        tex.SetPixels(cols);
        tex.Apply();
        whitePixelSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
        return whitePixelSprite;
    }
}

public class BeeFloatingText : MonoBehaviour
{
    private float timer = 0f;
    private TextMesh tm;

    private void Awake()
    {
        tm = GetComponent<TextMesh>();
    }

    private void Update()
    {
        timer += Time.deltaTime;
        transform.position += Vector3.up * (1.2f * Time.deltaTime);
        if (tm != null)
        {
            Color c = tm.color;
            c.a = Mathf.Clamp01(1f - (timer / 0.65f));
            tm.color = c;
        }
        if (timer >= 0.65f)
        {
            Destroy(gameObject);
        }
    }
}

public class BeePickupCollectible : MonoBehaviour
{
    public int bonusGold = 20;
    private Transform targetShooter;
    private float lifeTimer = 4.5f;
    private float bobPhase = 0f;

    private void Start()
    {
        bobPhase = Random.Range(0f, Mathf.PI * 2f);
        BeeShooterAndBullet shooter = FindFirstObjectByType<BeeShooterAndBullet>();
        if (shooter != null)
        {
            targetShooter = shooter.transform;
        }
        Destroy(gameObject, lifeTimer);
    }

    private void Update()
    {
        bobPhase += Time.deltaTime * 8f;
        float pulse = 1f + Mathf.Sin(bobPhase) * 0.14f;
        transform.localScale = new Vector3(0.62f * pulse, 0.62f * pulse, 1f);

        if (targetShooter != null)
        {
            transform.position = Vector3.MoveTowards(transform.position, targetShooter.position, 8.5f * Time.deltaTime);
            if (Vector3.Distance(transform.position, targetShooter.position) < 0.35f)
            {
                if (BeeWaveManager.Instance != null)
                {
                    BeeWaveManager.Instance.AddGold(bonusGold);
                }
                Destroy(gameObject);
            }
        }
    }
}