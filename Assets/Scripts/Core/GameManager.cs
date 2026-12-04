using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkPasture
{
    /// <summary>
    /// Coordinates run state (Playing / GameOver), counters, and references to core scene systems.
    /// Singleton-lite without DontDestroyOnLoad so scene reloads stay clean.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public enum GameState
        {
            Playing,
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

        public GameState CurrentState { get; private set; } = GameState.Playing;
        public int KillCount { get; private set; }
        public int WaveCount { get; private set; }
        public float ElapsedTime { get; private set; }

        public PlayerController PlayerController => playerController;
        public PlayerHealth PlayerHealth => playerHealth;
        public PlayerCombat PlayerCombat => playerCombat;
        public PlayerStats PlayerStats => playerStats;
        public MonsterSpawner Spawner => spawner;
        public IsometricCameraFollow CameraFollow => cameraFollow;
        public PoolManager PoolManager => poolManager;

        public event Action<GameState> OnStateChanged;
        public event Action OnStatsChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            ResolveMissingReferences();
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
            CurrentState = GameState.Playing;
            KillCount = 0;
            WaveCount = 0;
            ElapsedTime = 0f;
            OnStateChanged?.Invoke(CurrentState);
            OnStatsChanged?.Invoke();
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
        /// Reloads the active gray-box scene for a clean restart.
        /// </summary>
        public void RestartRun()
        {
            Scene active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex);
        }

        private void HandlePlayerDied()
        {
            if (CurrentState == GameState.GameOver)
            {
                return;
            }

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
        }
    }
}
