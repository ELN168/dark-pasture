using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkPasture
{
    /// <summary>
    /// Coordinates run state (Playing / Paused / Victory / GameOver), counters, Endless mode,
    /// and runtime wiring of Phase 3 systems (LootManager, PlayerInventory, LevelUpFeedback).
    /// Singleton-lite without DontDestroyOnLoad so scene reloads stay clean.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public enum GameState
        {
            Title,
            Playing,
            Paused,
            Victory,
            GameOver
        }

        public static GameManager Instance { get; private set; }

        [Header("Scene References")]
        [SerializeField] private PlayerController playerController;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PlayerCombat playerCombat;
        [SerializeField] private PlayerStats playerStats;
        [SerializeField] private MonsterSpawner spawner;
        [SerializeField] private IsometricCameraFollow cameraFollow;
        [SerializeField] private PoolManager poolManager;
        [SerializeField] private LootManager lootManager;
        [SerializeField] private PlayerInventory playerInventory;

        public GameState CurrentState { get; private set; } = GameState.Title;
        public int KillCount { get; private set; }
        public int WaveCount { get; private set; }
        public float ElapsedTime { get; private set; }
        public int EndlessTier { get; private set; }
        public int BossesDefeated { get; private set; }

        public PlayerController PlayerController => playerController;
        public PlayerHealth PlayerHealth => playerHealth;
        public PlayerCombat PlayerCombat => playerCombat;
        public PlayerStats PlayerStats => playerStats;
        public PlayerInventory PlayerInventory => playerInventory;
        public MonsterSpawner Spawner => spawner;
        public IsometricCameraFollow CameraFollow => cameraFollow;
        public PoolManager PoolManager => poolManager;
        public LootManager LootManager => lootManager;

        public event Action<GameState> OnStateChanged;
        public event Action OnStatsChanged;
        public event Action<string, Color> OnAnnouncement;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            ResolveMissingReferences();
            EnsurePhase3RuntimeSystems();
        }

        private void OnEnable()
        {
            if (playerHealth != null)
            {
                playerHealth.OnDied += HandlePlayerDied;
            }
        }

        private void OnDisable()
        {
            Time.timeScale = 1f;
            if (playerHealth != null)
            {
                playerHealth.OnDied -= HandlePlayerDied;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Start()
        {
            Time.timeScale = 1f;
            CurrentState = GameState.Title;
            KillCount = 0;
            WaveCount = 0;
            ElapsedTime = 0f;
            EndlessTier = 0;
            BossesDefeated = 0;
            VfxManager.EnsureInstance();
            OnStateChanged?.Invoke(CurrentState);
            OnStatsChanged?.Invoke();
        }

        /// <summary>
        /// Transitions from the Title screen into active gameplay, starting the run timer, spawner, and BGM.
        /// </summary>
        public void StartRun()
        {
            if (CurrentState != GameState.Title)
            {
                return;
            }

            Time.timeScale = 1f;
            CurrentState = GameState.Playing;
            ElapsedTime = 0f;
            AudioManager.EnsureInstance().EnsureBgmPlaying();
            AudioManager.PlayUiClick();
            OnStateChanged?.Invoke(CurrentState);
            OnStatsChanged?.Invoke();
            NotifyAnnouncement("NIGHT FALLS — SURVIVE THE PASTURE!", new Color(0.95f, 0.85f, 0.45f, 1f));
        }

        private void Update()
        {
            if (CurrentState != GameState.Playing)
            {
                return;
            }

            ElapsedTime += Time.deltaTime;
        }

        /// <summary>
        /// Records a monster kill and forwards XP to the Phase 3 stub.
        /// </summary>
        public void RegisterKill(int xpReward)
        {
            if (CurrentState != GameState.Playing)
            {
                return;
            }

            KillCount++;
            if (playerStats != null && xpReward > 0)
            {
                playerStats.AddXp(xpReward);
            }

            OnStatsChanged?.Invoke();
        }

        /// <summary>
        /// Increments the wave/group counter when the spawner dispatches a group.
        /// </summary>
        public void RegisterWaveSpawned(int waveNumber)
        {
            WaveCount = Mathf.Max(WaveCount, waveNumber);
            OnStatsChanged?.Invoke();
        }

        /// <summary>
        /// Toggles pause state for the mobile Inventory drawer without overriding Victory or GameOver.
        /// </summary>
        public void SetPaused(bool paused)
        {
            if (CurrentState == GameState.Title || CurrentState == GameState.GameOver || CurrentState == GameState.Victory)
            {
                return;
            }

            GameState next = paused ? GameState.Paused : GameState.Playing;
            if (CurrentState == next)
            {
                return;
            }

            CurrentState = next;
            Time.timeScale = paused ? 0f : 1f;
            OnStateChanged?.Invoke(CurrentState);
        }

        /// <summary>
        /// Broadcasts a prominent banner announcement to HUD listeners.
        /// </summary>
        public void NotifyAnnouncement(string message, Color color)
        {
            if (!string.IsNullOrEmpty(message))
            {
                OnAnnouncement?.Invoke(message, color);
            }
        }

        /// <summary>
        /// Called by MonsterBoss on defeat. Triggers Victory on the core Final Boss or escalates Endless Tier.
        /// </summary>
        public void NotifyBossDefeated(bool isFinalBoss)
        {
            BossesDefeated++;
            OnStatsChanged?.Invoke();

            if (!isFinalBoss)
            {
                NotifyAnnouncement("VANGUARD DEFEATED! Collect your gear!", new Color(1f, 0.85f, 0.25f, 1f));
                return;
            }

            if (EndlessTier == 0)
            {
                Time.timeScale = 1f;
                CurrentState = GameState.Victory;
                if (spawner != null)
                {
                    spawner.StopSpawning();
                }

                OnStateChanged?.Invoke(CurrentState);
            }
            else
            {
                EndlessTier++;
                NotifyAnnouncement($"APEX BULL SLAIN! Endless Tier {EndlessTier}!", new Color(1f, 0.55f, 0.18f, 1f));
                OnStatsChanged?.Invoke();
            }
        }

        /// <summary>
        /// Transitions from the Victory screen into Endless Pasture mode with harder waves and recurring bosses.
        /// </summary>
        public void StartEndlessMode()
        {
            if (CurrentState != GameState.Victory)
            {
                return;
            }

            EndlessTier = Mathf.Max(1, EndlessTier + 1);
            Time.timeScale = 1f;
            CurrentState = GameState.Playing;

            if (playerHealth != null && !playerHealth.IsDead)
            {
                playerHealth.Heal(playerHealth.MaxHp * 0.5f);
            }

            if (playerCombat != null)
            {
                playerCombat.AddPotionCharge(1);
            }

            if (spawner != null)
            {
                spawner.OnEndlessModeStarted(EndlessTier);
            }

            OnStateChanged?.Invoke(CurrentState);
            OnStatsChanged?.Invoke();
            NotifyAnnouncement($"ENDLESS PASTURE — TIER {EndlessTier}!", new Color(1f, 0.52f, 0.16f, 1f));
        }

        /// <summary>
        /// Reloads the active gray-box scene for a clean restart.
        /// </summary>
        public void RestartRun()
        {
            Time.timeScale = 1f;
            Scene active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex);
        }

        private void HandlePlayerDied()
        {
            if (CurrentState == GameState.GameOver)
            {
                return;
            }

            Time.timeScale = 1f;
            CurrentState = GameState.GameOver;
            if (spawner != null)
            {
                spawner.StopSpawning();
            }

            OnStateChanged?.Invoke(CurrentState);
        }

        private void ResolveMissingReferences()
        {
            if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
            if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (playerCombat == null) playerCombat = FindFirstObjectByType<PlayerCombat>();
            if (playerStats == null) playerStats = FindFirstObjectByType<PlayerStats>();
            if (spawner == null) spawner = FindFirstObjectByType<MonsterSpawner>();
            if (cameraFollow == null) cameraFollow = FindFirstObjectByType<IsometricCameraFollow>();
            if (poolManager == null) poolManager = FindFirstObjectByType<PoolManager>();
            if (lootManager == null) lootManager = FindFirstObjectByType<LootManager>();
            if (playerInventory == null && playerController != null)
            {
                playerInventory = playerController.GetComponent<PlayerInventory>();
            }
        }

        private void EnsurePhase3RuntimeSystems()
        {
            if (playerController != null)
            {
                if (playerInventory == null)
                {
                    playerInventory = playerController.GetComponent<PlayerInventory>()
                        ?? playerController.gameObject.AddComponent<PlayerInventory>();
                }

                if (playerController.GetComponent<LevelUpFeedback>() == null)
                {
                    playerController.gameObject.AddComponent<LevelUpFeedback>();
                }
            }

            if (lootManager == null)
            {
                lootManager = GetComponent<LootManager>() ?? gameObject.AddComponent<LootManager>();
            }

            lootManager.InitializeDependencies(
                poolManager,
                playerController != null ? playerController.transform : null,
                playerInventory,
                playerStats,
                playerCombat);
        }
    }
}
