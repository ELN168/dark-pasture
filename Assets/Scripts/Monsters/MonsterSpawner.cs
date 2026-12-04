using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Spawns monster groups along the pasture edges at shrinking wave intervals,
    /// using PoolManager and distinct gray-box primitive scales/colors per variant.
    /// </summary>
    public class MonsterSpawner : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private Transform playerTarget;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PoolManager poolManager;

        [Header("Wave Tuning")]
        [SerializeField] private float initialDelay = BalanceConfig.SpawnerInitialDelay;
        [SerializeField] private float initialInterval = BalanceConfig.SpawnerInitialInterval;
        [SerializeField] private float minInterval = BalanceConfig.SpawnerMinInterval;
        [SerializeField] private float intervalDecayPerWave = BalanceConfig.SpawnerIntervalDecayPerWave;
        [SerializeField] private int minGroupSize = BalanceConfig.SpawnerMinGroupSize;
        [SerializeField] private int maxGroupSize = BalanceConfig.SpawnerMaxGroupSize;
        [SerializeField] private int maxLiveMonsters = BalanceConfig.SpawnerMaxLiveMonsters;
        [SerializeField] private float groupScatterRadius = BalanceConfig.SpawnerGroupScatterRadius;
        [SerializeField] private float edgeInset = BalanceConfig.SpawnerEdgeInset;

        private static readonly Color ChaserColor = new Color(0.78f, 0.24f, 0.20f, 1f);
        private static readonly Color SkitterColor = new Color(0.88f, 0.72f, 0.22f, 1f);
        private static readonly Color BruteColor = new Color(0.46f, 0.20f, 0.56f, 1f);

        private Material sharedMonsterMaterial;
        private float spawnTimer;
        private int waveIndex;
        private bool isStopped;

        private void Awake()
        {
            if (playerTarget == null)
            {
                PlayerController pc = FindFirstObjectByType<PlayerController>();
                if (pc != null) playerTarget = pc.transform;
            }

            if (playerHealth == null && playerTarget != null)
            {
                playerHealth = playerTarget.GetComponent<PlayerHealth>();
            }

            if (poolManager == null)
            {
                poolManager = FindFirstObjectByType<PoolManager>();
            }
        }

        private void Start()
        {
            if (poolManager == null && GameManager.Instance != null)
            {
                poolManager = GameManager.Instance.PoolManager;
            }

            EnsureSharedMaterial();
            RegisterMonsterPools();
            spawnTimer = initialDelay;
        }

        private void Update()
        {
            if (isStopped)
            {
                return;
            }

            if (playerHealth != null && playerHealth.IsDead)
            {
                StopSpawning();
                return;
            }

            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Playing)
            {
                return;
            }

            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f)
            {
                SpawnWaveGroup();
                float nextInterval = Mathf.Max(minInterval, initialInterval - waveIndex * intervalDecayPerWave);
                spawnTimer = nextInterval;
            }
        }

        /// <summary>
        /// Halts future group spawns (called on GameOver).
        /// </summary>
        public void StopSpawning()
        {
            isStopped = true;
        }

        private void SpawnWaveGroup()
        {
            int availableSlots = maxLiveMonsters - MonsterBase.ActiveMonsters.Count;
            if (availableSlots <= 0 || poolManager == null)
            {
                return;
            }

            int groupCount = Mathf.Min(availableSlots, Random.Range(minGroupSize, maxGroupSize + 1));
            Vector3 anchor = PickRandomEdgeAnchor();

            waveIndex++;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterWaveSpawned(waveIndex);
            }

            for (int i = 0; i < groupCount; i++)
            {
                Vector2 offset2D = Random.insideUnitCircle * groupScatterRadius;
                Vector3 spawnPos = anchor + new Vector3(offset2D.x, 0f, offset2D.y);
                float maxX = Mathf.Max(1f, BalanceConfig.MapHalfWidth - 0.9f);
                float maxZ = Mathf.Max(1f, BalanceConfig.MapHalfDepth - 0.9f);
                spawnPos.x = Mathf.Clamp(spawnPos.x, -maxX, maxX);
                spawnPos.z = Mathf.Clamp(spawnPos.z, -maxZ, maxZ);

                SpawnWeightedVariant(spawnPos);
            }
        }

        private void SpawnWeightedVariant(Vector3 groundPos)
        {
            float totalWeight = BalanceConfig.SpawnerWeightChaser
                + BalanceConfig.SpawnerWeightSkitter
                + BalanceConfig.SpawnerWeightBrute;
            float roll = Random.value * totalWeight;

            if (roll < BalanceConfig.SpawnerWeightChaser)
            {
                Vector3 pos = new Vector3(groundPos.x, BalanceConfig.ChaserScale.y * 0.5f, groundPos.z);
                MonsterChaser monster = poolManager.Get<MonsterChaser>(pos, Quaternion.identity);
                if (monster != null) monster.OnSpawned(playerTarget, playerHealth, poolManager, ChaserColor);
            }
            else if (roll < BalanceConfig.SpawnerWeightChaser + BalanceConfig.SpawnerWeightSkitter)
            {
                Vector3 pos = new Vector3(groundPos.x, BalanceConfig.SkitterScale.y * 0.5f, groundPos.z);
                MonsterSkitter monster = poolManager.Get<MonsterSkitter>(pos, Quaternion.identity);
                if (monster != null) monster.OnSpawned(playerTarget, playerHealth, poolManager, SkitterColor);
            }
            else
            {
                Vector3 pos = new Vector3(groundPos.x, BalanceConfig.BruteScale.y * 0.5f, groundPos.z);
                MonsterBrute monster = poolManager.Get<MonsterBrute>(pos, Quaternion.identity);
                if (monster != null) monster.OnSpawned(playerTarget, playerHealth, poolManager, BruteColor);
            }
        }

        private Vector3 PickRandomEdgeAnchor()
        {
            float edgeX = Mathf.Max(2f, BalanceConfig.MapHalfWidth - edgeInset);
            float edgeZ = Mathf.Max(2f, BalanceConfig.MapHalfDepth - edgeInset);
            int side = Random.Range(0, 4);

            switch (side)
            {
                case 0: return new Vector3(Random.Range(-edgeX, edgeX), 0f, edgeZ);
                case 1: return new Vector3(Random.Range(-edgeX, edgeX), 0f, -edgeZ);
                case 2: return new Vector3(-edgeX, 0f, Random.Range(-edgeZ, edgeZ));
                default: return new Vector3(edgeX, 0f, Random.Range(-edgeZ, edgeZ));
            }
        }

        private void RegisterMonsterPools()
        {
            if (poolManager == null)
            {
                return;
            }

            if (!poolManager.HasPool<MonsterChaser>())
            {
                poolManager.RegisterPool(
                    () => CreateMonsterBox<MonsterChaser>("Monster_Chaser", BalanceConfig.ChaserScale),
                    BalanceConfig.MonsterPoolInitialPerType,
                    BalanceConfig.MonsterPoolMaxPerType);
            }

            if (!poolManager.HasPool<MonsterSkitter>())
            {
                poolManager.RegisterPool(
                    () => CreateMonsterBox<MonsterSkitter>("Monster_Skitter", BalanceConfig.SkitterScale),
                    BalanceConfig.MonsterPoolInitialPerType,
                    BalanceConfig.MonsterPoolMaxPerType);
            }

            if (!poolManager.HasPool<MonsterBrute>())
            {
                poolManager.RegisterPool(
                    () => CreateMonsterBox<MonsterBrute>("Monster_Brute", BalanceConfig.BruteScale),
                    BalanceConfig.MonsterPoolInitialPerType,
                    BalanceConfig.MonsterPoolMaxPerType);
            }
        }

        private T CreateMonsterBox<T>(string objectName, Vector3 boxScale) where T : MonsterBase
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = objectName;
            go.transform.localScale = boxScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null && sharedMonsterMaterial != null)
            {
                renderer.sharedMaterial = sharedMonsterMaterial;
            }

            return go.AddComponent<T>();
        }

        private void EnsureSharedMaterial()
        {
            if (sharedMonsterMaterial != null)
            {
                return;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Standard");
            if (shader != null)
            {
                sharedMonsterMaterial = new Material(shader);
                sharedMonsterMaterial.color = Color.white;
                if (sharedMonsterMaterial.HasProperty("_BaseColor"))
                {
                    sharedMonsterMaterial.SetColor("_BaseColor", Color.white);
                }
            }
        }
    }
}
