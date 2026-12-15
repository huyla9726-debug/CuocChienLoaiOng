using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class BeeWaveManager : MonoBehaviour
{
    public static BeeWaveManager Instance { get; private set; }

    [System.Serializable]
    public class WaveConfig
    {
        public string waveName = "Đợt";
        public int normalBeeCount = 5;
        public int bomberBeeCount = 2;
        public float spawnInterval = 0.75f;
    }

    [Header("Quái & Đường đi")]
    public GameObject normalBeePrefab;
    public GameObject bomberBeePrefab;
    public Transform[] waypoints;
    public List<WaveConfig> waves = new List<WaveConfig>();

    [Header("Chỉ số người chơi & Căn cứ")]
    public int villageHp = 100;
    public int gold = 350;
    public int currentWaveIndex = 0;

    [Header("Kho súng & Nâng cấp")]
    public int currentWeaponIndex = 0;
    public bool weapon2Unlocked = false;
    public bool weapon3Unlocked = false;
    public int unlockWeapon2Cost = 140;
    public int unlockWeapon3Cost = 200;
    public int upgradeDamageCost = 50;
    public int upgradeFireRateCost = 50;
    public float bonusDamage = 0f;
    public float bonusFireRate = 0f;

    [Header("UI (Tự động dựng chuẩn - không cần kéo tay)")]
    public Text statusText;
    public GameObject shopPanel;

    public bool IsGameOver { get; private set; }

    private BeeShooterAndBullet shooter;
    private int aliveEnemies = 0;
    private bool isSpawning = false;
    private string feedbackMessage = "Sẵn sàng chiến đấu!";
    private GameObject endOverlayPanel;
    private Text endTitleText;
    private Text endSubText;
    private Canvas mainCanvas;

    private Text shopGoldHeaderText;
    private Text btnWeapon2Text;
    private Text btnWeapon3Text;
    private Text btnDamageText;
    private Text btnFireRateText;

    private void Awake()
    {
        Time.timeScale = 1f;

        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        shooter = FindFirstObjectByType<BeeShooterAndBullet>();
        EnsureWavesConfigured();
    }

    private void EnsureWavesConfigured()
    {
        if (waves == null)
        {
            waves = new List<WaveConfig>();
        }

        if (waves.Count < 3)
        {
            waves.Clear();
            waves.Add(new WaveConfig { waveName = "Đợt 1", normalBeeCount = 5, bomberBeeCount = 2, spawnInterval = 0.75f });
            waves.Add(new WaveConfig { waveName = "Đợt 2", normalBeeCount = 8, bomberBeeCount = 4, spawnInterval = 0.65f });
            waves.Add(new WaveConfig { waveName = "Đợt 3", normalBeeCount = 11, bomberBeeCount = 6, spawnInterval = 0.55f });
        }
    }

    private void Start()
    {
        EnsureEventSystem();
        BuildArenaBackdropAndPath();
        StyleVillageGoal();
        BuildFreshProfessionalUI();
        SyncShooterStats();
        UpdateUI();
        StartCoroutine(RunWaveRoutine(currentWaveIndex));
    }

    private void StyleVillageGoal()
    {
        GameObject goal = GameObject.Find("VillageGoal");
        if (goal == null && waypoints != null && waypoints.Length > 0 && waypoints[waypoints.Length - 1] != null)
        {
            goal = waypoints[waypoints.Length - 1].gameObject;
        }

        if (goal != null)
        {
            SpriteRenderer sr = goal.GetComponent<SpriteRenderer>();
            if (sr == null) sr = goal.AddComponent<SpriteRenderer>();
            sr.sprite = CreateHexagonHiveSprite();
            sr.color = new Color(1f, 0.78f, 0.18f, 1f);
            sr.sortingOrder = 4;
            goal.transform.localScale = new Vector3(1.15f, 1.15f, 1f);
        }
    }

    private void BuildArenaBackdropAndPath()
    {
        if (Camera.main != null)
        {
            Camera.main.backgroundColor = new Color(0.10f, 0.17f, 0.12f, 1f);
        }

        Texture2D dotTex = new Texture2D(2, 2);
        dotTex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
        dotTex.Apply();
        Sprite dotSprite = Sprite.Create(dotTex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);

        for (int i = 0; i < 32; i++)
        {
            GameObject decor = new GameObject("GrassDecor_" + i);
            decor.transform.SetParent(transform);
            decor.transform.position = new Vector3(Random.Range(-8.5f, 8.5f), Random.Range(-4.5f, 4.2f), 1f);
            float s = Random.Range(0.12f, 0.28f);
            decor.transform.localScale = new Vector3(s, s, 1f);
            SpriteRenderer sr = decor.AddComponent<SpriteRenderer>();
            sr.sprite = dotSprite;
            sr.color = new Color(0.15f, 0.25f, 0.17f, 0.55f);
            sr.sortingOrder = -4;
        }

        if (waypoints == null || waypoints.Length < 2) return;

        List<Vector3> validPoints = new List<Vector3>();
        for (int i = 0; i < waypoints.Length; i++)
        {
            if (waypoints[i] != null)
            {
                Vector3 p = waypoints[i].position;
                p.z = 0.5f;
                validPoints.Add(p);
            }
        }

        if (validPoints.Count >= 2)
        {
            CreatePathLine("PathBorder", validPoints, 0.62f, new Color(0.18f, 0.13f, 0.08f, 0.96f), -3);
            CreatePathLine("RuntimePathLine", validPoints, 0.42f, new Color(0.45f, 0.35f, 0.22f, 0.96f), -2);
        }
    }

    private void CreatePathLine(string objName, List<Vector3> points, float width, Color color, int sortingOrder)
    {
        Transform existing = transform.Find(objName);
        GameObject pathObj = existing != null ? existing.gameObject : new GameObject(objName);
        pathObj.transform.SetParent(transform);

        LineRenderer lr = pathObj.GetComponent<LineRenderer>();
        if (lr == null) lr = pathObj.AddComponent<LineRenderer>();

        lr.positionCount = points.Count;
        lr.SetPositions(points.ToArray());
        lr.startWidth = width;
        lr.endWidth = width;
        lr.numCapVertices = 8;
        lr.numCornerVertices = 8;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = color;
        lr.endColor = color;
        lr.sortingOrder = sortingOrder;
    }

    private void EnsureEventSystem()
    {
        EventSystem es = FindFirstObjectByType<EventSystem>();
        if (es == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
        }
        else if (es.GetComponent<BaseInputModule>() == null)
        {
            es.gameObject.AddComponent<StandaloneInputModule>();
        }
    }

    private void BuildFreshProfessionalUI()
    {
        mainCanvas = FindFirstObjectByType<Canvas>();
        if (mainCanvas == null)
        {
            GameObject canvasObj = new GameObject("Canvas");
            mainCanvas = canvasObj.AddComponent<Canvas>();
            mainCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            mainCanvas.sortingOrder = 10;
            canvasObj.AddComponent<GraphicRaycaster>();
        }

        CanvasScaler scaler = mainCanvas.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = mainCanvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;

        for (int i = mainCanvas.transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(mainCanvas.transform.GetChild(i).gameObject);
        }

        GameObject topBar = new GameObject("TopBar");
        topBar.transform.SetParent(mainCanvas.transform, false);
        RectTransform barRect = topBar.AddComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0f, 1f);
        barRect.anchorMax = new Vector2(1f, 1f);
        barRect.pivot = new Vector2(0.5f, 1f);
        barRect.anchoredPosition = Vector2.zero;
        barRect.sizeDelta = new Vector2(0f, 56f);

        Image barBg = topBar.AddComponent<Image>();
        barBg.color = new Color(0.05f, 0.08f, 0.13f, 0.92f);
        barBg.raycastTarget = false;

        GameObject txtObj = new GameObject("StatusText");
        txtObj.transform.SetParent(topBar.transform, false);
        RectTransform txtRect = txtObj.AddComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = new Vector2(20f, 4f);
        txtRect.offsetMax = new Vector2(-20f, -4f);

        statusText = txtObj.AddComponent<Text>();
        statusText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        statusText.fontSize = 18;
        statusText.color = new Color(0.96f, 0.98f, 1f, 1f);
        statusText.alignment = TextAnchor.MiddleLeft;
        statusText.horizontalOverflow = HorizontalWrapMode.Overflow;
        statusText.raycastTarget = false;

        shopPanel = new GameObject("ShopPanel");
        shopPanel.transform.SetParent(mainCanvas.transform, false);
        RectTransform panelRect = shopPanel.AddComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(410f, 440f);

        Image panelBg = shopPanel.AddComponent<Image>();
        panelBg.color = new Color(0.07f, 0.11f, 0.18f, 0.97f);
        panelBg.raycastTarget = true;

        Text titleLbl = CreateLabel(shopPanel.transform, "ShopTitle", "XƯỞNG NÂNG CẤP VŨ KHÍ", 22, new Color(1f, 0.84f, 0.24f, 1f), new Vector2(370f, 36f));
        titleLbl.rectTransform.anchoredPosition = new Vector2(0f, 182f);

        shopGoldHeaderText = CreateLabel(shopPanel.transform, "ShopGoldLbl", $"Vàng hiện có: {gold}G", 17, new Color(0.45f, 1f, 0.65f, 1f), new Vector2(370f, 28f));
        shopGoldHeaderText.rectTransform.anchoredPosition = new Vector2(0f, 150f);

        Button btnW2 = CreateActionButton(shopPanel.transform, "Btn_BuyWeapon2", "", new Color(0.88f, 0.36f, 0.12f, 1f), new Vector2(350f, 44f), BuyWeapon2, out btnWeapon2Text);
        btnW2.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 102f);

        Button btnW3 = CreateActionButton(shopPanel.transform, "Btn_BuyWeapon3", "", new Color(0.58f, 0.22f, 0.88f, 1f), new Vector2(350f, 44f), BuyWeapon3, out btnWeapon3Text);
        btnW3.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 48f);

        Button btnDmg = CreateActionButton(shopPanel.transform, "Btn_UpgradeDmg", "", new Color(0.16f, 0.46f, 0.88f, 1f), new Vector2(350f, 44f), UpgradeDamage, out btnDamageText);
        btnDmg.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -6f);

        Button btnRate = CreateActionButton(shopPanel.transform, "Btn_UpgradeRate", "", new Color(0.16f, 0.46f, 0.88f, 1f), new Vector2(350f, 44f), UpgradeFireRate, out btnFireRateText);
        btnRate.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -60f);

        Button btnNext = CreateActionButton(shopPanel.transform, "Btn_NextWave", "Bắt Đầu Đợt Tiếp Theo >>", new Color(0.14f, 0.66f, 0.36f, 1f), new Vector2(350f, 48f), StartNextWaveButton, out _);
        btnNext.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -124f);

        shopPanel.SetActive(false);

        endOverlayPanel = new GameObject("EndOverlayPanel");
        endOverlayPanel.transform.SetParent(mainCanvas.transform, false);
        RectTransform endRect = endOverlayPanel.AddComponent<RectTransform>();
        endRect.anchorMin = Vector2.zero;
        endRect.anchorMax = Vector2.one;
        endRect.offsetMin = Vector2.zero;
        endRect.offsetMax = Vector2.zero;

        Image endBg = endOverlayPanel.AddComponent<Image>();
        endBg.color = new Color(0.03f, 0.04f, 0.07f, 0.93f);
        endBg.raycastTarget = true;

        endTitleText = CreateLabel(endOverlayPanel.transform, "EndTitle", "KẾT THÚC", 36, Color.white, new Vector2(900f, 64f));
        endTitleText.rectTransform.anchoredPosition = new Vector2(0f, 75f);

        endSubText = CreateLabel(endOverlayPanel.transform, "EndSub", "", 20, new Color(0.85f, 0.9f, 0.95f, 1f), new Vector2(700f, 40f));
        endSubText.rectTransform.anchoredPosition = new Vector2(0f, 22f);

        Button retryBtn = CreateActionButton(endOverlayPanel.transform, "Btn_Restart", "Chơi Lại Từ Đầu", new Color(0.18f, 0.65f, 0.36f, 1f), new Vector2(260f, 54f), RestartGame, out _);
        retryBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -45f);

        endOverlayPanel.SetActive(false);
    }

    private Text CreateLabel(Transform parent, string objName, string textValue, int fontSize, Color color, Vector2 size)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(parent, false);

        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;

        Text txt = obj.AddComponent<Text>();
        txt.text = textValue;
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize = fontSize;
        txt.color = color;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.raycastTarget = false;
        return txt;
    }

    private Button CreateActionButton(Transform parent, string objName, string label, Color bgColor, Vector2 size, UnityEngine.Events.UnityAction action, out Text labelText)
    {
        GameObject btnObj = new GameObject(objName);
        btnObj.transform.SetParent(parent, false);

        RectTransform rect = btnObj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;

        Image img = btnObj.AddComponent<Image>();
        img.color = bgColor;
        img.raycastTarget = true;

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.interactable = true;

        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        btn.colors = cb;

        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(action);

        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(btnObj.transform, false);

        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(8f, 2f);
        textRect.offsetMax = new Vector2(-8f, -2f);

        labelText = textObj.AddComponent<Text>();
        labelText.text = label;
        labelText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        labelText.fontSize = 16;
        labelText.color = Color.white;
        labelText.alignment = TextAnchor.MiddleCenter;
        labelText.raycastTarget = false;

        return btn;
    }

    private IEnumerator RunWaveRoutine(int index)
    {
        if (IsGameOver) yield break;

        if (shopPanel != null) shopPanel.SetActive(false);
        isSpawning = true;
        aliveEnemies = 0;

        WaveConfig cfg = waves[Mathf.Clamp(index, 0, waves.Count - 1)];
        feedbackMessage = $"Đang diễn ra {cfg.waveName} (Phím 1/2/3 đổi súng)";
        UpdateUI();

        List<GameObject> queue = new List<GameObject>();
        for (int i = 0; i < cfg.normalBeeCount; i++) if (normalBeePrefab != null) queue.Add(normalBeePrefab);
        for (int i = 0; i < cfg.bomberBeeCount; i++) if (bomberBeePrefab != null) queue.Add(bomberBeePrefab);

        for (int i = 0; i < queue.Count; i++)
        {
            if (IsGameOver) yield break;

            GameObject prefabToSpawn = queue[i];
            GameObject enemyObj = Instantiate(prefabToSpawn);
            aliveEnemies++;

            BeeEnemy enemy = enemyObj.GetComponent<BeeEnemy>();
            if (enemy != null)
            {
                enemy.enemyType = (prefabToSpawn == bomberBeePrefab) ? BeeEnemy.EnemyType.BomberBee : BeeEnemy.EnemyType.NormalBee;
                enemy.InitializePath(waypoints, index);
            }

            UpdateUI();
            yield return new WaitForSeconds(cfg.spawnInterval);
        }

        isSpawning = false;
        CheckWaveCompleted();
    }

    public void NotifyEnemyRemoved()
    {
        aliveEnemies = Mathf.Max(0, aliveEnemies - 1);
        UpdateUI();
        CheckWaveCompleted();
    }

    private void CheckWaveCompleted()
    {
        if (IsGameOver || isSpawning || aliveEnemies > 0) return;

        if (currentWaveIndex >= waves.Count - 1)
        {
            ShowEndScreen(true);
            return;
        }

        feedbackMessage = "Hoàn thành đợt! Chọn nâng cấp bên dưới.";
        if (shopPanel != null)
        {
            shopPanel.SetActive(true);
            shopPanel.transform.SetAsLastSibling();
        }
        UpdateUI();
    }

    public void BuyWeapon2()
    {
        if (IsGameOver) return;

        if (!weapon2Unlocked)
        {
            if (gold < unlockWeapon2Cost)
            {
                feedbackMessage = $"Không đủ vàng! Cần {unlockWeapon2Cost}G (hiện có {gold}G).";
                UpdateUI();
                return;
            }

            gold -= unlockWeapon2Cost;
            weapon2Unlocked = true;
            currentWeaponIndex = 1;
            feedbackMessage = $"Đã mua Súng Cấp 2 (-{unlockWeapon2Cost}G)!";
        }
        else
        {
            currentWeaponIndex = (currentWeaponIndex == 1) ? 0 : 1;
            feedbackMessage = currentWeaponIndex == 1 ? "Đã trang bị Súng Cấp 2!" : "Đã đổi về Súng Cấp 1!";
        }

        SyncShooterStats();
        UpdateUI();
    }

    public void BuyWeapon3()
    {
        if (IsGameOver) return;

        if (!weapon3Unlocked)
        {
            if (gold < unlockWeapon3Cost)
            {
                feedbackMessage = $"Không đủ vàng! Cần {unlockWeapon3Cost}G (hiện có {gold}G).";
                UpdateUI();
                return;
            }

            gold -= unlockWeapon3Cost;
            weapon3Unlocked = true;
            currentWeaponIndex = 2;
            feedbackMessage = $"Đã mua Súng Cấp 3 (-{unlockWeapon3Cost}G)!";
        }
        else
        {
            currentWeaponIndex = (currentWeaponIndex == 2) ? (weapon2Unlocked ? 1 : 0) : 2;
            feedbackMessage = currentWeaponIndex == 2 ? "Đã trang bị Súng Cấp 3!" : "Đã đổi súng!";
        }

        SyncShooterStats();
        UpdateUI();
    }

    public void SelectWeapon(int index)
    {
        if (index == 1 && !weapon2Unlocked)
        {
            feedbackMessage = $"Chưa mở Súng Cấp 2 (cần {unlockWeapon2Cost}G).";
            UpdateUI();
            return;
        }

        if (index == 2 && !weapon3Unlocked)
        {
            feedbackMessage = $"Chưa mở Súng Cấp 3 (cần {unlockWeapon3Cost}G).";
            UpdateUI();
            return;
        }

        currentWeaponIndex = Mathf.Clamp(index, 0, 2);
        feedbackMessage = $"Đang dùng Súng Cấp {currentWeaponIndex + 1}.";
        SyncShooterStats();
        UpdateUI();
    }

    public void UpgradeDamage()
    {
        if (IsGameOver) return;

        if (gold < upgradeDamageCost)
        {
            feedbackMessage = $"Không đủ vàng! Cần {upgradeDamageCost}G.";
            UpdateUI();
            return;
        }

        int spent = upgradeDamageCost;
        gold -= spent;
        bonusDamage += 12f;
        upgradeDamageCost += 25;
        feedbackMessage = $"Tăng sát thương (-{spent}G)!";
        SyncShooterStats();
        UpdateUI();
    }

    public void UpgradeFireRate()
    {
        if (IsGameOver) return;

        if (gold < upgradeFireRateCost)
        {
            feedbackMessage = $"Không đủ vàng! Cần {upgradeFireRateCost}G.";
            UpdateUI();
            return;
        }

        int spent = upgradeFireRateCost;
        gold -= spent;
        bonusFireRate += 1.2f;
        upgradeFireRateCost += 25;
        feedbackMessage = $"Tăng tốc bắn (-{spent}G)!";
        SyncShooterStats();
        UpdateUI();
    }

    public void StartNextWaveButton()
    {
        if (IsGameOver || isSpawning || aliveEnemies > 0) return;

        if (currentWaveIndex + 1 < waves.Count)
        {
            currentWaveIndex++;
            StartCoroutine(RunWaveRoutine(currentWaveIndex));
        }
    }

    public void AddGold(int amount)
    {
        gold += Mathf.Max(0, amount);
        UpdateUI();
    }

    public void DamageVillage(int amount)
    {
        if (IsGameOver) return;

        villageHp = Mathf.Max(0, villageHp - Mathf.Max(0, amount));
        UpdateUI();

        if (villageHp <= 0)
        {
            ShowEndScreen(false);
        }
    }

    private void ShowEndScreen(bool won)
    {
        IsGameOver = true;
        if (shopPanel != null) shopPanel.SetActive(false);

        if (endOverlayPanel != null)
        {
            endOverlayPanel.SetActive(true);
            endOverlayPanel.transform.SetAsLastSibling();
            if (endTitleText != null)
            {
                endTitleText.text = won ? "CHIẾN THẮNG! BẢO VỆ TỔ ONG THÀNH CÔNG" : "THẤT BẠI! TỔ ONG ĐÃ BỊ PHÁ HỦY";
                endTitleText.color = won ? new Color(0.35f, 1f, 0.55f, 1f) : new Color(1f, 0.35f, 0.35f, 1f);
            }
            if (endSubText != null)
            {
                endSubText.text = $"Đợt đạt được: {currentWaveIndex + 1}/{waves.Count}  |  Máu còn: {villageHp}  |  Vàng còn: {gold}G";
            }
        }
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void SyncShooterStats()
    {
        if (shooter == null)
        {
            shooter = FindFirstObjectByType<BeeShooterAndBullet>();
        }

        if (shooter != null)
        {
            shooter.SetWeaponStats(currentWeaponIndex, bonusDamage, bonusFireRate);
        }
    }

    private void UpdateUI()
    {
        if (statusText != null)
        {
            string weaponLabel = shooter != null ? shooter.GetCurrentWeaponLabel() : $"Súng Cấp {currentWeaponIndex + 1}";
            int totalWaves = Mathf.Max(1, waves.Count);
            statusText.text = $"Đợt {currentWaveIndex + 1}/{totalWaves}  |  Máu: {villageHp}  |  Vàng: {gold}G  |  {weaponLabel}  |  Quái: {aliveEnemies}  |  {feedbackMessage}";
        }

        if (shopGoldHeaderText != null)
        {
            shopGoldHeaderText.text = $"Vàng hiện có: {gold}G";
        }

        if (btnWeapon2Text != null)
        {
            if (!weapon2Unlocked)
                btnWeapon2Text.text = $"Mua Súng Cấp 2 - Tia Đôi ({unlockWeapon2Cost}G)";
            else
                btnWeapon2Text.text = currentWeaponIndex == 1 ? "Súng Cấp 2 [Đang Trang Bị]" : "Trang Bị Súng Cấp 2 [Đã Mở]";
        }

        if (btnWeapon3Text != null)
        {
            if (!weapon3Unlocked)
                btnWeapon3Text.text = $"Mua Súng Cấp 3 - Chùm 3 Tia ({unlockWeapon3Cost}G)";
            else
                btnWeapon3Text.text = currentWeaponIndex == 2 ? "Súng Cấp 3 [Đang Trang Bị]" : "Trang Bị Súng Cấp 3 [Đã Mở]";
        }

        if (btnDamageText != null)
        {
            btnDamageText.text = $"Tăng Sát Thương +12 ({upgradeDamageCost}G)";
        }

        if (btnFireRateText != null)
        {
            btnFireRateText.text = $"Tăng Tốc Bắn +1.2 ({upgradeFireRateCost}G)";
        }
    }

    private static Sprite CreateHexagonHiveSprite()
    {
        int size = 64;
        Texture2D tex = new Texture2D(size, size);
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
        float maxR = size * 0.44f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x, y) - center;
                float qx = Mathf.Abs(p.x);
                float qy = Mathf.Abs(p.y);
                float d = Mathf.Max(qx * 0.866025f + qy * 0.5f, qy);

                if (d <= maxR)
                {
                    bool isBorder = d > maxR - 4f;
                    tex.SetPixel(x, y, isBorder ? new Color(0.45f, 0.25f, 0.05f, 1f) : Color.white);
                }
                else
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 48f);
    }
}