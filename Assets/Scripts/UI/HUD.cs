using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DarkPasture
{
    /// <summary>
    /// Portrait HUD controller: HP bar, XP bar &amp; level badge, Boss HP bar, floating announcements/loot toasts,
    /// potion/kill/wave/timer counters, Game Over overlay, and Phase 3 Victory + Endless overlay.
    /// Runtime-constructs Phase 3 UI additions so BootstrapGrayBox needs zero scene/character edits.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PlayerCombat playerCombat;
        [SerializeField] private PlayerStats playerStats;

        [Header("Top HUD Elements")]
        [SerializeField] private Image hpFillImage;
        [SerializeField] private Text hpText;
        [SerializeField] private Text potionText;
        [SerializeField] private Text killCountText;
        [SerializeField] private Text waveCountText;
        [SerializeField] private Text timerText;

        [Header("Game Over Overlay")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private Text gameOverSummaryText;
        [SerializeField] private Button restartButton;

        // --- Runtime-built Phase 3 HUD Elements ---
        private Font uiFont;
        private Image xpFillImage;
        private Text xpText;

        private GameObject bossBarRoot;
        private Text bossNameText;
        private Image bossHpFillImage;
        private Text bossHpValueText;

        private GameObject bannerRoot;
        private Image bannerBgImage;
        private Text bannerText;
        private float bannerRemaining;
        private const float BannerDuration = 2.8f;

        private GameObject startScreenPanel;
        private GameObject victoryPanel;
        private Text victorySummaryText;

        private Image muteButtonBg;
        private Text muteButtonLabel;

        private GameManager subscribedGameManager;
        private LootManager subscribedLootManager;
        private AudioManager subscribedAudioManager;
        private InventoryUI inventoryUi;
        private int lastShownSeconds = -1;
        private int lastPotionCharges = -1;

        private void Awake()
        {
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (playerCombat == null) playerCombat = FindFirstObjectByType<PlayerCombat>();
            if (playerStats == null) playerStats = FindFirstObjectByType<PlayerStats>();

            if (restartButton != null)
            {
                restartButton.onClick.AddListener(OnRestartClicked);
            }

            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (playerHealth != null)
            {
                playerHealth.OnHealthChanged += HandleHealthChanged;
            }

            if (playerCombat != null)
            {
                playerCombat.OnPotionUsed += HandlePotionUsed;
            }

            if (playerStats != null)
            {
                playerStats.OnXpChanged += HandleXpChanged;
                playerStats.OnLevelUp += HandleLevelUp;
            }

            MonsterBoss.OnBossSpawned += HandleBossSpawned;
            MonsterBoss.OnBossDamaged += HandleBossDamaged;
            MonsterBoss.OnBossDefeated += HandleBossDefeated;
        }

        private void Start()
        {
            BuildPhase3HudExtensions();

            inventoryUi = GetComponent<InventoryUI>();
            if (inventoryUi == null)
            {
                inventoryUi = gameObject.AddComponent<InventoryUI>();
            }

            subscribedGameManager = GameManager.Instance;
            if (subscribedGameManager != null)
            {
                subscribedGameManager.OnStateChanged += HandleGameStateChanged;
                subscribedGameManager.OnStatsChanged += RefreshCounters;
                subscribedGameManager.OnAnnouncement += ShowBanner;
                HandleGameStateChanged(subscribedGameManager.CurrentState);
            }

            subscribedLootManager = LootManager.Instance;
            if (subscribedLootManager != null)
            {
                subscribedLootManager.OnLootToast += ShowBanner;
            }

            subscribedAudioManager = AudioManager.EnsureInstance();
            if (subscribedAudioManager != null)
            {
                subscribedAudioManager.OnMuteChanged += HandleMuteChanged;
                HandleMuteChanged(subscribedAudioManager.IsMuted);
            }

            if (playerHealth != null)
            {
                HandleHealthChanged(playerHealth.CurrentHp, playerHealth.MaxHp);
            }

            if (playerStats != null)
            {
                HandleXpChanged(playerStats.CurrentXp, playerStats.XpToNextLevel);
            }

            if (MonsterBoss.ActiveBoss != null)
            {
                HandleBossSpawned(MonsterBoss.ActiveBoss);
            }

            RefreshCounters();
            RefreshTimer(true);
            RefreshPotions();
        }

        private void OnDisable()
        {
            if (playerHealth != null)
            {
                playerHealth.OnHealthChanged -= HandleHealthChanged;
            }

            if (playerCombat != null)
            {
                playerCombat.OnPotionUsed -= HandlePotionUsed;
            }

            if (playerStats != null)
            {
                playerStats.OnXpChanged -= HandleXpChanged;
                playerStats.OnLevelUp -= HandleLevelUp;
            }

            MonsterBoss.OnBossSpawned -= HandleBossSpawned;
            MonsterBoss.OnBossDamaged -= HandleBossDamaged;
            MonsterBoss.OnBossDefeated -= HandleBossDefeated;

            if (subscribedGameManager != null)
            {
                subscribedGameManager.OnStateChanged -= HandleGameStateChanged;
                subscribedGameManager.OnStatsChanged -= RefreshCounters;
                subscribedGameManager.OnAnnouncement -= ShowBanner;
                subscribedGameManager = null;
            }

            if (subscribedLootManager != null)
            {
                subscribedLootManager.OnLootToast -= ShowBanner;
                subscribedLootManager = null;
            }

            if (subscribedAudioManager != null)
            {
                subscribedAudioManager.OnMuteChanged -= HandleMuteChanged;
                subscribedAudioManager = null;
            }
        }

        private void Update()
        {
            if (startScreenPanel != null && startScreenPanel.activeSelf
                && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)))
            {
                OnStartClicked();
            }

            RefreshTimer(false);
            RefreshPotions();
            UpdateBannerTimer();
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (hpFillImage != null)
            {
                hpFillImage.fillAmount = Mathf.Clamp01(current / Mathf.Max(1f, max));
            }

            if (hpText != null)
            {
                hpText.text = $"HP {Mathf.CeilToInt(current)}/{Mathf.CeilToInt(max)}";
            }
        }

        private void HandlePotionUsed()
        {
            RefreshPotions();
            int remaining = playerCombat != null ? playerCombat.PotionCharges : 0;
            int max = playerCombat != null ? playerCombat.MaxPotionCharges : BalanceConfig.PotionMaxCharges;
            ShowBanner($"POTION USED! +{Mathf.RoundToInt(BalanceConfig.PotionHealAmount)} HP  ({remaining}/{max})",
                new Color(0.35f, 0.96f, 0.50f, 1f));
        }

        private void HandleXpChanged(int currentXp, int xpToNext)
        {
            if (playerStats == null)
            {
                return;
            }

            if (xpFillImage != null)
            {
                xpFillImage.fillAmount = playerStats.XpNormalized;
            }

            if (xpText != null)
            {
                xpText.text = playerStats.IsMaxLevel
                    ? $"Lv.{playerStats.Level}  MAX"
                    : $"Lv.{playerStats.Level}  XP {currentXp}/{xpToNext}";
            }
        }

        private void HandleLevelUp(int newLevel)
        {
            if (playerStats != null)
            {
                HandleXpChanged(playerStats.CurrentXp, playerStats.XpToNextLevel);
            }
        }

        private void HandleBossSpawned(MonsterBoss boss)
        {
            if (boss == null || bossBarRoot == null)
            {
                return;
            }

            bossBarRoot.SetActive(true);
            if (bossNameText != null)
            {
                bossNameText.text = boss.DisplayTitle;
            }

            RefreshBossHp(boss);
        }

        private void HandleBossDamaged(MonsterBoss boss)
        {
            RefreshBossHp(boss);
        }

        private void HandleBossDefeated(MonsterBoss boss)
        {
            if (bossBarRoot != null)
            {
                bossBarRoot.SetActive(false);
            }
        }

        private void RefreshBossHp(MonsterBoss boss)
        {
            if (boss == null)
            {
                return;
            }

            if (bossHpFillImage != null)
            {
                bossHpFillImage.fillAmount = boss.HealthNormalized;
            }

            if (bossHpValueText != null)
            {
                bossHpValueText.text = $"{Mathf.CeilToInt(Mathf.Max(0f, boss.CurrentHp))} / {Mathf.CeilToInt(boss.MaxHp)}";
            }
        }

        private void ShowBanner(string message, Color accentColor)
        {
            if (bannerRoot == null || bannerText == null)
            {
                return;
            }

            bannerText.text = message;
            bannerText.color = accentColor;
            bannerRemaining = BannerDuration;
            bannerRoot.SetActive(true);
        }

        private void UpdateBannerTimer()
        {
            if (bannerRemaining <= 0f || bannerRoot == null)
            {
                return;
            }

            bannerRemaining -= Time.deltaTime;
            if (bannerRemaining <= 0f)
            {
                bannerRemaining = 0f;
                bannerRoot.SetActive(false);
                return;
            }

            float alpha = Mathf.Clamp01(bannerRemaining / 0.55f);
            if (bannerBgImage != null)
            {
                Color bg = bannerBgImage.color;
                bg.a = 0.78f * alpha;
                bannerBgImage.color = bg;
            }

            if (bannerText != null)
            {
                Color tc = bannerText.color;
                tc.a = alpha;
                bannerText.color = tc;
            }
        }

        private void RefreshCounters()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null)
            {
                return;
            }

            if (killCountText != null)
            {
                killCountText.text = $"Kills: {gm.KillCount}";
            }

            if (waveCountText != null)
            {
                waveCountText.text = gm.EndlessTier > 0
                    ? $"Wave: {gm.WaveCount} (E{gm.EndlessTier})"
                    : $"Wave: {gm.WaveCount}";
            }
        }

        private void RefreshTimer(bool force)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || timerText == null)
            {
                return;
            }

            int totalSeconds = Mathf.FloorToInt(gm.ElapsedTime);
            if (!force && totalSeconds == lastShownSeconds)
            {
                return;
            }

            lastShownSeconds = totalSeconds;
            int mins = totalSeconds / 60;
            int secs = totalSeconds % 60;
            timerText.text = $"{mins:00}:{secs:00}";
        }

        private void RefreshPotions()
        {
            if (playerCombat == null || potionText == null)
            {
                return;
            }

            if (lastPotionCharges == playerCombat.PotionCharges)
            {
                return;
            }

            lastPotionCharges = playerCombat.PotionCharges;
            potionText.text = $"Potions: {lastPotionCharges}/{playerCombat.MaxPotionCharges}";
        }

        private void HandleGameStateChanged(GameManager.GameState state)
        {
            bool isTitle = state == GameManager.GameState.Title;
            bool isOver = state == GameManager.GameState.GameOver;
            bool isVictory = state == GameManager.GameState.Victory;

            if (startScreenPanel != null)
            {
                startScreenPanel.SetActive(isTitle);
                if (isTitle) startScreenPanel.transform.SetAsLastSibling();
            }

            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(isOver);
                if (isOver) gameOverPanel.transform.SetAsLastSibling();
            }

            if (victoryPanel != null)
            {
                victoryPanel.SetActive(isVictory);
                if (isVictory) victoryPanel.transform.SetAsLastSibling();
            }

            if (inventoryUi != null)
            {
                inventoryUi.SyncOverlayOrder(state);
            }

            GameManager gm = GameManager.Instance;
            if (gm == null)
            {
                return;
            }

            int totalSeconds = Mathf.FloorToInt(gm.ElapsedTime);
            int level = playerStats != null ? playerStats.Level : 1;
            string bestRarity = LootManager.Instance != null && LootManager.Instance.TotalItemsCollected > 0
                ? LootItem.GetRarityLabel(LootManager.Instance.BestRarityFound)
                : "NONE";

            if (isOver && gameOverSummaryText != null)
            {
                gameOverSummaryText.text =
                    $"RUN ENDED\n" +
                    $"Lv.{level}  |  Kills: {gm.KillCount}  |  Wave: {gm.WaveCount}\n" +
                    $"Time: {totalSeconds / 60:00}:{totalSeconds % 60:00}  |  Best Loot: {bestRarity}";
            }

            if (isVictory && victorySummaryText != null)
            {
                victorySummaryText.text =
                    $"THORNBACK BULL VANQUISHED!\n\n" +
                    $"Time: {totalSeconds / 60:00}:{totalSeconds % 60:00}   |   Level: {level}\n" +
                    $"Kills: {gm.KillCount}   |   Waves: {gm.WaveCount}\n" +
                    $"Best Gear Found: {bestRarity}";
            }
        }

        private void BuildPhase3HudExtensions()
        {
            Transform canvasTransform = transform;
            Sprite fillSprite = hpFillImage != null && hpFillImage.sprite != null
                ? hpFillImage.sprite
                : Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(0.5f, 0.5f));

            // --- Compact Top-Right Audio Mute Toggle (aligned beside GEAR button, follows persisted mute setting) ---
            var muteGo = new GameObject("Btn_AudioMute");
            RectTransform muteBtnRect = muteGo.AddComponent<RectTransform>();
            muteBtnRect.SetParent(canvasTransform, false);
            muteBtnRect.anchorMin = new Vector2(1f, 1f);
            muteBtnRect.anchorMax = new Vector2(1f, 1f);
            muteBtnRect.anchoredPosition = new Vector2(-346f, -245f);
            muteBtnRect.sizeDelta = new Vector2(144f, 60f);
            muteButtonBg = muteGo.AddComponent<Image>();
            muteButtonBg.color = new Color(0.14f, 0.22f, 0.30f, 0.92f);
            Button muteBtn = muteGo.AddComponent<Button>();
            muteBtn.targetGraphic = muteButtonBg;
            muteBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            muteBtn.onClick.AddListener(OnMuteToggleClicked);
            muteButtonLabel = CreateAnchoredText("MuteBtnLabel", muteBtnRect,
                Vector2.zero, Vector2.one, "AUDIO ON", 22, TextAnchor.MiddleCenter, Color.white);
            muteButtonLabel.fontStyle = FontStyle.Bold;

            // --- XP Progress Bar tucked cleanly below PotionHudText & GEAR button ---
            RectTransform xpBg = CreateAnchoredPanel("XPBarBg", canvasTransform,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(24f, -314f), new Vector2(-24f, -282f),
                new Color(0.10f, 0.12f, 0.18f, 0.90f));
            xpBg.GetComponent<Image>().raycastTarget = false;

            RectTransform xpFillRect = CreateStretchPanel("XPBarFill", xpBg,
                Vector2.zero, Vector2.one, new Color(0.32f, 0.62f, 0.96f, 1f));
            xpFillRect.offsetMin = new Vector2(3f, 3f);
            xpFillRect.offsetMax = new Vector2(-3f, -3f);
            xpFillImage = xpFillRect.GetComponent<Image>();
            xpFillImage.raycastTarget = false;
            xpFillImage.sprite = fillSprite;
            xpFillImage.type = Image.Type.Filled;
            xpFillImage.fillMethod = Image.FillMethod.Horizontal;
            xpFillImage.fillOrigin = 0;
            xpFillImage.fillAmount = 0f;

            xpText = CreateAnchoredText("XPText", xpBg, Vector2.zero, Vector2.one,
                "Lv.1  XP 0/90", 20, TextAnchor.MiddleCenter, Color.white);
            xpText.fontStyle = FontStyle.Bold;

            // --- Boss HP Bar (hidden until Elite / Boss spawns) ---
            RectTransform bossPanel = CreateAnchoredPanel("BossHpBarPanel", canvasTransform,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(48f, -390f), new Vector2(-48f, -324f),
                new Color(0.10f, 0.05f, 0.07f, 0.92f));
            bossPanel.GetComponent<Image>().raycastTarget = false;
            bossBarRoot = bossPanel.gameObject;

            bossNameText = CreateAnchoredText("BossTitle", bossPanel,
                new Vector2(0.03f, 0.50f), new Vector2(0.97f, 0.98f),
                "THORNBACK BULL", 22, TextAnchor.MiddleCenter, new Color(1f, 0.78f, 0.30f, 1f));
            bossNameText.fontStyle = FontStyle.Bold;

            RectTransform bossFillBg = CreateStretchPanel("BossFillBg", bossPanel,
                new Vector2(0.03f, 0.08f), new Vector2(0.97f, 0.48f),
                new Color(0.18f, 0.10f, 0.12f, 1f));
            bossFillBg.GetComponent<Image>().raycastTarget = false;

            RectTransform bossFillRect = CreateStretchPanel("BossFill", bossFillBg,
                Vector2.zero, Vector2.one, new Color(0.86f, 0.18f, 0.22f, 1f));
            bossFillRect.offsetMin = new Vector2(2f, 2f);
            bossFillRect.offsetMax = new Vector2(-2f, -2f);
            bossHpFillImage = bossFillRect.GetComponent<Image>();
            bossHpFillImage.raycastTarget = false;
            bossHpFillImage.sprite = fillSprite;
            bossHpFillImage.type = Image.Type.Filled;
            bossHpFillImage.fillMethod = Image.FillMethod.Horizontal;
            bossHpFillImage.fillOrigin = 0;

            bossHpValueText = CreateAnchoredText("BossHpValue", bossFillBg,
                Vector2.zero, Vector2.one, "2450 / 2450", 18, TextAnchor.MiddleCenter, Color.white);
            bossBarRoot.SetActive(false);

            // --- Non-blocking Announcement / Loot Toast Banner ---
            RectTransform toastRect = CreateAnchoredPanel("Phase3Banner", canvasTransform,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(64f, -454f), new Vector2(-64f, -398f),
                new Color(0.06f, 0.08f, 0.12f, 0.80f));
            bannerBgImage = toastRect.GetComponent<Image>();
            bannerBgImage.raycastTarget = false;
            bannerText = CreateAnchoredText("BannerText", toastRect,
                new Vector2(0.03f, 0f), new Vector2(0.97f, 1f),
                string.Empty, 24, TextAnchor.MiddleCenter, Color.white);
            bannerText.fontStyle = FontStyle.Bold;
            bannerRoot = toastRect.gameObject;
            bannerRoot.SetActive(false);

            // --- Portrait Victory Overlay (with Endless Mode + New Run) ---
            RectTransform vOverlay = CreateStretchPanel("VictoryPanel", canvasTransform,
                Vector2.zero, Vector2.one, new Color(0.04f, 0.05f, 0.08f, 0.84f));
            victoryPanel = vOverlay.gameObject;

            RectTransform vCard = CreateStretchPanel("VictoryCard", vOverlay,
                new Vector2(0.08f, 0.24f), new Vector2(0.92f, 0.78f),
                new Color(0.11f, 0.14f, 0.19f, 0.98f));

            CreateStretchPanel("VictoryTopAccent", vCard,
                new Vector2(0f, 0.96f), new Vector2(1f, 1f),
                new Color(1.0f, 0.78f, 0.22f, 1f));

            Text vHeader = CreateAnchoredText("VictoryHeader", vCard,
                new Vector2(0.06f, 0.78f), new Vector2(0.94f, 0.93f),
                "PASTURE CLEARED!", 44, TextAnchor.MiddleCenter, new Color(1.0f, 0.86f, 0.28f, 1f));
            vHeader.fontStyle = FontStyle.Bold;

            victorySummaryText = CreateAnchoredText("VictorySummary", vCard,
                new Vector2(0.06f, 0.42f), new Vector2(0.94f, 0.76f),
                "THORNBACK BULL VANQUISHED!", 28, TextAnchor.MiddleCenter, Color.white);

            // Primary portrait button: Continue into Endless (Harder Waves)
            RectTransform endlessBtnRect = CreateStretchPanel("Btn_Endless", vCard,
                new Vector2(0.10f, 0.23f), new Vector2(0.90f, 0.37f),
                new Color(0.86f, 0.46f, 0.14f, 1f));
            Button endlessBtn = endlessBtnRect.gameObject.AddComponent<Button>();
            endlessBtn.targetGraphic = endlessBtnRect.GetComponent<Image>();
            endlessBtn.onClick.AddListener(OnEndlessClicked);
            Text endlessLbl = CreateAnchoredText("EndlessLbl", endlessBtnRect,
                Vector2.zero, Vector2.one, "ENDLESS PASTURE (HARDER WAVES)", 28, TextAnchor.MiddleCenter, Color.white);
            endlessLbl.fontStyle = FontStyle.Bold;

            // Secondary portrait button: Start Fresh Run
            RectTransform newRunBtnRect = CreateStretchPanel("Btn_NewRun", vCard,
                new Vector2(0.10f, 0.06f), new Vector2(0.90f, 0.19f),
                new Color(0.22f, 0.62f, 0.36f, 1f));
            Button newRunBtn = newRunBtnRect.gameObject.AddComponent<Button>();
            newRunBtn.targetGraphic = newRunBtnRect.GetComponent<Image>();
            newRunBtn.onClick.AddListener(OnRestartClicked);
            Text newRunLbl = CreateAnchoredText("NewRunLbl", newRunBtnRect,
                Vector2.zero, Vector2.one, "PLAY AGAIN (NEW RUN)", 28, TextAnchor.MiddleCenter, Color.white);
            newRunLbl.fontStyle = FontStyle.Bold;

            victoryPanel.SetActive(false);

            // --- Start Screen Overlay (blocks gameplay until Start is clicked) ---
            RectTransform startOverlay = CreateStretchPanel("StartScreenPanel", canvasTransform,
                Vector2.zero, Vector2.one, new Color(0.03f, 0.04f, 0.07f, 0.78f));
            startScreenPanel = startOverlay.gameObject;

            RectTransform startCard = CreateStretchPanel("StartCard", startOverlay,
                new Vector2(0.08f, 0.24f), new Vector2(0.92f, 0.78f),
                new Color(0.10f, 0.13f, 0.18f, 0.96f));

            CreateStretchPanel("StartTopAccent", startCard,
                new Vector2(0f, 0.96f), new Vector2(1f, 1f),
                new Color(0.28f, 0.76f, 0.42f, 1f));

            Text titleTxt = CreateAnchoredText("StartTitle", startCard,
                new Vector2(0.06f, 0.74f), new Vector2(0.94f, 0.92f),
                "DARK PASTURE", 56, TextAnchor.MiddleCenter, new Color(1.0f, 0.86f, 0.30f, 1f));
            titleTxt.fontStyle = FontStyle.Bold;

            Text subTxt = CreateAnchoredText("StartSubtitle", startCard,
                new Vector2(0.06f, 0.60f), new Vector2(0.94f, 0.73f),
                "SURVIVE THE NIGHT  •  VANQUISH THE THORNBACK BULL", 24, TextAnchor.MiddleCenter, new Color(0.84f, 0.88f, 0.94f, 1f));
            subTxt.fontStyle = FontStyle.Bold;

            CreateAnchoredText("StartControls", startCard,
                new Vector2(0.08f, 0.30f), new Vector2(0.92f, 0.58f),
                "MOVE: WASD / Arrows / Left Touch Stick\n" +
                "SHOOT: Hold Left Click / J / ATK Button\n" +
                "MULTISHOT: Space / Right Click  |  DODGE: Shift  |  HEAL: Q / E\n" +
                "GEAR BAG: I / Tab",
                24, TextAnchor.MiddleCenter, new Color(0.76f, 0.82f, 0.88f, 1f));

            RectTransform startBtnRect = CreateStretchPanel("Btn_Start", startCard,
                new Vector2(0.14f, 0.08f), new Vector2(0.86f, 0.25f),
                new Color(0.22f, 0.68f, 0.36f, 1f));
            Button startBtn = startBtnRect.gameObject.AddComponent<Button>();
            startBtn.targetGraphic = startBtnRect.GetComponent<Image>();
            startBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            startBtn.onClick.AddListener(OnStartClicked);
            Text startLbl = CreateAnchoredText("StartLbl", startBtnRect,
                Vector2.zero, Vector2.one, "START", 38, TextAnchor.MiddleCenter, Color.white);
            startLbl.fontStyle = FontStyle.Bold;

            startScreenPanel.SetActive(false);
        }

        private static RectTransform CreateAnchoredPanel(
            string name, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var go = new GameObject(name);
            RectTransform rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;

            Image img = go.AddComponent<Image>();
            img.color = color;
            return rect;
        }

        private static RectTransform CreateStretchPanel(
            string name, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            var go = new GameObject(name);
            RectTransform rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Image img = go.AddComponent<Image>();
            img.color = color;
            return rect;
        }

        private Text CreateAnchoredText(
            string name, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax,
            string content, int fontSize, TextAnchor alignment, Color color)
        {
            var go = new GameObject(name);
            RectTransform rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Text txt = go.AddComponent<Text>();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.alignment = alignment;
            txt.color = color;
            txt.raycastTarget = false;
            if (uiFont != null) txt.font = uiFont;
            return txt;
        }

        private void HandleMuteChanged(bool isMuted)
        {
            if (muteButtonLabel != null)
            {
                muteButtonLabel.text = isMuted ? "MUTED" : "AUDIO ON";
            }

            if (muteButtonBg != null)
            {
                muteButtonBg.color = isMuted
                    ? new Color(0.45f, 0.18f, 0.20f, 0.92f)
                    : new Color(0.14f, 0.22f, 0.30f, 0.92f);
            }
        }

        private static void OnMuteToggleClicked()
        {
            AudioManager.EnsureInstance().ToggleMute();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private static void OnStartClicked()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (GameManager.Instance != null)
            {
                GameManager.Instance.StartRun();
            }
        }

        private static void OnRestartClicked()
        {
            AudioManager.PlayUiClick();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.RestartRun();
            }
        }

        private static void OnEndlessClicked()
        {
            AudioManager.PlayUiClick();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.StartEndlessMode();
            }
        }
    }
}
