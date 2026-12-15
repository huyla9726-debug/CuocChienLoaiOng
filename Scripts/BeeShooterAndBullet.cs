using System.Collections;
using UnityEngine;

public class BeeShooterAndBullet : MonoBehaviour
{
    [Header("Cấu hình bắn")]
    public GameObject bulletPrefab;
    public Transform firePoint;
    public float baseFireRate = 3.8f;
    public float baseDamage = 14f;
    public float bulletSpeed = 16f;
    public KeyCode shootKey = KeyCode.Space;

    [Header("Màu & Hệ số theo cấp súng (Cấp 3 mạnh nhất)")]
    public Color weapon1Color = new Color(1f, 0.92f, 0.25f, 1f);
    public Color weapon2Color = new Color(1f, 0.45f, 0.12f, 1f);
    public Color weapon3Color = new Color(0.85f, 0.25f, 1f, 1f);

    public float weapon2DamageMultiplier = 1.65f;
    public float weapon3DamageMultiplier = 2.6f;

    public float weapon2FireRateMultiplier = 1.25f;
    public float weapon3FireRateMultiplier = 1.5f;

    private float nextFireTime;
    private int currentWeaponIndex = 0;
    private float bonusDamage = 0f;
    private float bonusFireRate = 0f;
    private Vector3 baseScale;
    private Coroutine recoilRoutine;

    private void Awake()
    {
        baseScale = transform.localScale;
        ApplyTurretSprite();
    }

    private void ApplyTurretSprite()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();

        int size = 64;
        Texture2D tex = new Texture2D(size, size);
        Vector2 center = new Vector2(size * 0.5f, size * 0.42f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), center);
                bool inBase = dist <= 18f;
                bool inBarrel = Mathf.Abs(x - 32) <= 6 && y >= 26 && y <= 60;
                bool inTip = Mathf.Abs(x - 32) <= 8 && y >= 54 && y <= 61;

                if (inBase || inBarrel || inTip)
                {
                    bool isOutline = (!inBarrel && dist > 15f) || (inBarrel && Mathf.Abs(x - 32) >= 5);
                    tex.SetPixel(x, y, isOutline ? new Color(0.15f, 0.2f, 0.28f, 1f) : Color.white);
                }
                else
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }
        }
        tex.Apply();
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.42f), 42f);
        sr.sortingOrder = 6;
    }

    private void Start()
    {
        if (firePoint == null)
        {
            firePoint = transform;
        }
    }

    private void Update()
    {
        if (BeeWaveManager.Instance != null && BeeWaveManager.Instance.IsGameOver)
        {
            return;
        }

        AimAtMouse();
        HandleQuickWeaponSwitch();
        HandleShooting();
    }

    public void SetWeaponStats(int weaponIndex, float extraDamage, float extraFireRate)
    {
        currentWeaponIndex = Mathf.Clamp(weaponIndex, 0, 2);
        bonusDamage = Mathf.Max(0f, extraDamage);
        bonusFireRate = Mathf.Max(0f, extraFireRate);

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            if (currentWeaponIndex == 2)
                sr.color = new Color(0.85f, 0.35f, 1f, 1f);
            else if (currentWeaponIndex == 1)
                sr.color = new Color(1f, 0.55f, 0.2f, 1f);
            else
                sr.color = new Color(0.35f, 0.85f, 1f, 1f);
            sr.sortingOrder = 6;
        }
    }

    public string GetCurrentWeaponLabel()
    {
        if (currentWeaponIndex == 2) return "Súng Cấp 3 (Chùm 3 Tia)";
        if (currentWeaponIndex == 1) return "Súng Cấp 2 (Tia Đôi)";
        return "Súng Cấp 1 (Tiêu Chuẩn)";
    }

    private void AimAtMouse()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 mouseScreen = Input.mousePosition;
        mouseScreen.z = Mathf.Abs(cam.transform.position.z - transform.position.z);
        Vector3 mouseWorld = cam.ScreenToWorldPoint(mouseScreen);
        mouseWorld.z = transform.position.z;

        Vector2 dir = mouseWorld - transform.position;
        if (dir.sqrMagnitude > 0.0001f)
        {
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    private void HandleQuickWeaponSwitch()
    {
        if (BeeWaveManager.Instance == null) return;

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            BeeWaveManager.Instance.SelectWeapon(0);
        }
        else if (Input.GetKeyDown(KeyCode.Alpha2))
        {
            BeeWaveManager.Instance.SelectWeapon(1);
        }
        else if (Input.GetKeyDown(KeyCode.Alpha3))
        {
            BeeWaveManager.Instance.SelectWeapon(2);
        }
    }

    private void HandleShooting()
    {
        bool wantsShoot = Input.GetMouseButton(0) || Input.GetKey(shootKey);
        if (!wantsShoot || Time.time < nextFireTime) return;

        float rateMult = 1f;
        float dmgMult = 1f;
        if (currentWeaponIndex == 1)
        {
            rateMult = weapon2FireRateMultiplier;
            dmgMult = weapon2DamageMultiplier;
        }
        else if (currentWeaponIndex == 2)
        {
            rateMult = weapon3FireRateMultiplier;
            dmgMult = weapon3DamageMultiplier;
        }

        float fireRate = Mathf.Max(0.5f, (baseFireRate + bonusFireRate) * rateMult);
        nextFireTime = Time.time + (1f / fireRate);

        float totalVolleyDamage = (baseDamage + bonusDamage) * dmgMult;
        SpawnBullets(totalVolleyDamage);
        TriggerRecoil();
    }

    private void TriggerRecoil()
    {
        if (recoilRoutine != null)
        {
            StopCoroutine(recoilRoutine);
        }
        recoilRoutine = StartCoroutine(RecoilAnim());
    }

    private IEnumerator RecoilAnim()
    {
        transform.localScale = new Vector3(baseScale.x * 1.16f, baseScale.y * 0.86f, baseScale.z);
        yield return new WaitForSeconds(0.06f);
        transform.localScale = baseScale;
    }

    private void SpawnBullets(float totalVolleyDamage)
    {
        if (bulletPrefab == null) return;

        Vector3 spawnPos = (firePoint != null ? firePoint.position : transform.position) + transform.up * 0.45f;
        float baseAngle = transform.eulerAngles.z;

        if (currentWeaponIndex == 2)
        {
            float dmgPerBullet = totalVolleyDamage / 3f;
            SpawnSingleBullet(spawnPos, baseAngle, dmgPerBullet, 1.45f, weapon3Color);
            SpawnSingleBullet(spawnPos + transform.right * 0.16f, baseAngle + 7f, dmgPerBullet, 1.4f, weapon3Color);
            SpawnSingleBullet(spawnPos - transform.right * 0.16f, baseAngle - 7f, dmgPerBullet, 1.4f, weapon3Color);
        }
        else if (currentWeaponIndex == 1)
        {
            float dmgPerBullet = totalVolleyDamage * 0.5f;
            SpawnSingleBullet(spawnPos + transform.right * 0.14f, baseAngle + 5f, dmgPerBullet, 1.25f, weapon2Color);
            SpawnSingleBullet(spawnPos - transform.right * 0.14f, baseAngle - 5f, dmgPerBullet, 1.25f, weapon2Color);
        }
        else
        {
            SpawnSingleBullet(spawnPos, baseAngle, totalVolleyDamage, 1f, weapon1Color);
        }
    }

    private void SpawnSingleBullet(Vector3 pos, float zAngle, float damage, float scaleMult, Color color)
    {
        GameObject obj = Instantiate(bulletPrefab, pos, Quaternion.Euler(0f, 0f, zAngle));
        obj.transform.localScale = obj.transform.localScale * scaleMult;

        SpriteRenderer sr = obj.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sr.color = color;
            sr.sortingOrder = 7;
        }

        BeeBullet bullet = obj.GetComponent<BeeBullet>();
        if (bullet == null)
        {
            bullet = obj.AddComponent<BeeBullet>();
        }
        bullet.Initialize(damage, bulletSpeed, color);
    }
}

public class BeeBullet : MonoBehaviour
{
    private float damage = 14f;
    private float speed = 16f;
    private float lifeTime = 2.5f;
    private Color bulletColor = Color.yellow;

    public void Initialize(float dmg, float spd, Color color)
    {
        damage = dmg;
        speed = spd;
        bulletColor = color;
        Destroy(gameObject, lifeTime);
    }

    private void Update()
    {
        transform.Translate(Vector3.up * (speed * Time.deltaTime), Space.Self);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        BeeEnemy enemy = other.GetComponent<BeeEnemy>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage);
            SpawnHitSpark(transform.position, bulletColor);
            Destroy(gameObject);
        }
    }

    private void SpawnHitSpark(Vector3 pos, Color color)
    {
        GameObject spark = new GameObject("HitSpark");
        spark.transform.position = pos;
        SpriteRenderer sr = spark.AddComponent<SpriteRenderer>();
        sr.sprite = GetFallbackSprite();
        sr.color = color;
        sr.sortingOrder = 8;
        spark.transform.localScale = Vector3.one * 0.22f;
        Destroy(spark, 0.08f);
    }

    private static Sprite cachedSprite;
    private static Sprite GetFallbackSprite()
    {
        if (cachedSprite != null) return cachedSprite;
        Texture2D tex = new Texture2D(4, 4);
        Color[] cols = new Color[16];
        for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
        tex.SetPixels(cols);
        tex.Apply();
        cachedSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        return cachedSprite;
    }
}