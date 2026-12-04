using UnityEngine;
using UnityEngine.UI;

namespace DarkPasture
{
    /// <summary>
    /// Minimal gray-box portrait HUD: HP bar, potion count, kill count, elapsed time, wave counter,
    /// and a basic Game Over overlay with restart.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PlayerCombat playerCombat;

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

        private GameManager subscribedGameManager;
        private int lastShownSeconds = -1;
        private int lastPotionCharges = -1;

        private void Awake()
        {
            if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (playerCombat == null) playerCombat = FindFirstObjectByType<PlayerCombat>();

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
        }

        private void Start()
        {
            subscribedGameManager = GameManager.Instance;
            if (subscribedGameManager != null)
            {
                subscribedGameManager.OnStateChanged += HandleGameStateChanged;
                subscribedGameManager.OnStatsChanged += RefreshCounters;
            }

            if (playerHealth != null)
            {
                HandleHealthChanged(playerHealth.CurrentHp, playerHealth.MaxHp);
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

            if (subscribedGameManager != null)
            {
                subscribedGameManager.OnStateChanged -= HandleGameStateChanged;
                subscribedGameManager.OnStatsChanged -= RefreshCounters;
                subscribedGameManager = null;
            }
        }

        private void Update()
        {
            RefreshTimer(false);
            RefreshPotions();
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
                waveCountText.text = $"Wave: {gm.WaveCount}";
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
            bool isOver = state == GameManager.GameState.GameOver;
            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(isOver);
            }

            if (isOver && gameOverSummaryText != null && GameManager.Instance != null)
            {
                GameManager gm = GameManager.Instance;
                int totalSeconds = Mathf.FloorToInt(gm.ElapsedTime);
                gameOverSummaryText.text =
                    $"RUN ENDED\nKills: {gm.KillCount}  |  Wave: {gm.WaveCount}  |  Time: {totalSeconds / 60:00}:{totalSeconds % 60:00}";
            }
        }

        private static void OnRestartClicked()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.RestartRun();
            }
        }
    }
}
