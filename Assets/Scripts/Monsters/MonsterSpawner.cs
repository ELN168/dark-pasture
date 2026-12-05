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

        [Header("3D Prefabs (Optional)")]
        [SerializeField] private MonsterChaser chaserPrefab;
        [SerializeField] private MonsterSkitter skitterPrefab;
        [SerializeField] private MonsterBrute brutePrefab;
        [SerializeField] private MonsterBoss bossPrefab;

        private static readonly Color ChaserColor = new Color(0.78f, 0.24f, 0.20f, 1f);
        private static readonly Color SkitterColor = new Color(0.88f, 0.72f, 0.22f, 1f);
        private static readonly Color BruteColor = new Color(0.46f, 0.20f, 0.56f, 1f);
        private static readonly Color EliteBossColor = new Color(0.82f, 0.34f, 0.12f, 1f);
        private static readonly Color FinalBossColor = new Color(0.56f, 0.08f, 0.16f, 1f);
        private static readonly Color BossHornColor = new Color(0.92f, 0.84f, 0.62f, 1f);

        private Material sharedMonsterMaterial;
        private Material bossHornMaterial;
        private float spawnTimer;
        private int waveIndex;
        private bool isStopped;
        private bool midBossSpawned;
        private bool finalBossSpawned;
        private float nextEndlessBossTime;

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

            CheckBossTriggers();

            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f)
            {
                SpawnWaveGroup();
                float nextInterval = Mathf.Max(minInterval, initialInterval - waveIndex * intervalDecayPerWave);
                int endlessTier = GameManager.Instance != null ? GameManager.Instance.EndlessTier : 0;
                if (endlessTier > 0)
                {
                    nextInterval = Mathf.Max(0.85f, nextInterval * Mathf.Pow(0.92f, endlessTier));
                }
                spawnTimer = nextInterval;
            }
        }

        /// <summary>
        /// Resumes wave spawning and schedules the next Apex Boss when entering Endless Mode.
        /// </summary>
        public void OnEndlessModeStarted(int endlessTier)
        {
            isStopped = false;
            float now = GameManager.Instance != null ? GameManager.Instance.ElapsedTime : 0f;
            nextEndlessBossTime = now + BalanceConfig.EndlessBossIntervalSeconds;
            spawnTimer = 1.5f;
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

            float elapsed = GameManager.Instance != null ? GameManager.Instance.ElapsedTime : 0f;
            int endlessTier = GameManager.Instance != null ? GameManager.Instance.EndlessTier : 0;
            bool isEarlyPhase = endlessTier == 0 && elapsed < BalanceConfig.EarlyWaveDurationSeconds;

            int minCount = minGroupSize;
            int maxCount = maxGroupSize;
            if (isEarlyPhase)
            {
                if (waveIndex < 4)
                {
                    minCount = BalanceConfig.EarlyWaveMinGroupSize;
                    maxCount = BalanceConfig.EarlyWaveMaxGroupSize;
                }
                else
                {
                    float ramp = Mathf.Clamp01(elapsed / BalanceConfig.EarlyWaveDurationSeconds);
                    minCount = Mathf.RoundToInt(Mathf.Lerp(BalanceConfig.EarlyWaveMinGroupSize, minGroupSize, ramp));
                    maxCount = Mathf.RoundToInt(Mathf.Lerp(BalanceConfig.EarlyWaveMaxGroupSize, maxGroupSize, ramp));
                }
            }

            int groupCount = Mathf.Min(availableSlots, Random.Range(minCount, maxCount + 1));
            Vector3 anchor = PickRandomEdgeAnchor();

            waveIndex++;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterWaveSpawned(waveIndex);
            }

            AudioManager.PlayWaveHorn(false);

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
            GetCurrentWaveScaling(out float hpMult, out float dmgMult, out float xpMult, out int runTier);
            float elapsed = GameManager.Instance != null ? GameManager.Instance.ElapsedTime : 0f;
            bool isEarlyPhase = runTier == 1 && elapsed < BalanceConfig.EarlyWaveDurationSeconds;

            float wChaser = BalanceConfig.SpawnerWeightChaser;
            float wSkitter = waveIndex <= 1 ? 0f : BalanceConfig.SpawnerWeightSkitter;
            float wBrute = elapsed < BalanceConfig.BruteUnlockSeconds
                ? 0f
                : (isEarlyPhase
                    ? 0.10f
                    : (BalanceConfig.SpawnerWeightBrute + (runTier >= 3 ? 0.12f : 0f)));
            float totalWeight = wChaser + wSkitter + wBrute;
            float roll = Random.value * totalWeight;

            MonsterBase spawned;
            if (roll < wChaser)
            {
                Vector3 pos = new Vector3(groundPos.x, BalanceConfig.ChaserScale.y * 0.5f, groundPos.z);
                MonsterChaser monster = poolManager.Get<MonsterChaser>(pos, Quaternion.identity);
                Color tint = chaserPrefab != null ? Color.white : ChaserColor;
                if (monster != null) monster.OnSpawned(playerTarget, playerHealth, poolManager, tint);
                spawned = monster;
            }
            else if (roll < wChaser + wSkitter)
            {
                Vector3 pos = new Vector3(groundPos.x, BalanceConfig.SkitterScale.y * 0.5f, groundPos.z);
                MonsterSkitter monster = poolManager.Get<MonsterSkitter>(pos, Quaternion.identity);
                Color tint = skitterPrefab != null ? Color.white : SkitterColor;
                if (monster != null) monster.OnSpawned(playerTarget, playerHealth, poolManager, tint);
                spawned = monster;
            }
            else
            {
                Vector3 pos = new Vector3(groundPos.x, BalanceConfig.BruteScale.y * 0.5f, groundPos.z);
                MonsterBrute monster = poolManager.Get<MonsterBrute>(pos, Quaternion.identity);
                Color tint = brutePrefab != null ? Color.white : BruteColor;
                if (monster != null) monster.OnSpawned(playerTarget, playerHealth, poolManager, tint);
                spawned = monster;
            }

            if (spawned != null)
            {
                if (isEarlyPhase)
                {
                    float earlyT = Mathf.Clamp01(elapsed / BalanceConfig.EarlyWaveDurationSeconds);
                    float earlyHp = Mathf.Lerp(BalanceConfig.EarlyWaveHpMultiplier, 1f, earlyT);
                    float earlyDmg = Mathf.Lerp(BalanceConfig.EarlyWaveDamageMultiplier, 1f, earlyT);
                    spawned.ApplyWaveScaling(earlyHp, earlyDmg, 1f);
                }
                else if (runTier > 1)
                {
                    spawned.ApplyWaveScaling(hpMult, dmgMult, xpMult);
                }
            }
        }

        private void CheckBossTriggers()
        {
            if (GameManager.Instance == null || poolManager == null)
            {
                return;
            }

            if (MonsterBoss.ActiveBoss != null)
            {
                return;
            }

            float elapsed = GameManager.Instance.ElapsedTime;
            int endlessTier = GameManager.Instance.EndlessTier;

            if (endlessTier > 0)
            {
                if (nextEndlessBossTime > 0f && elapsed >= nextEndlessBossTime)
                {
                    nextEndlessBossTime = elapsed + BalanceConfig.EndlessBossIntervalSeconds;
                    SpawnBoss(true, $"APEX THORNBACK BULL (T{endlessTier})", endlessTier);
                }
                return;
            }

            if (!midBossSpawned && elapsed >= BalanceConfig.MidBossTriggerSeconds)
            {
                midBossSpawned = true;
                SpawnBoss(false, "THORNBACK VANGUARD", 0);
            }
            else if (!finalBossSpawned && elapsed >= BalanceConfig.FinalBossTriggerSeconds)
            {
                finalBossSpawned = true;
                SpawnBoss(true, "THORNBACK BULL", 0);
            }
        }

        private void SpawnBoss(bool isFinalBoss, string title, int endlessTier)
        {
            Vector3 anchor = PickRandomEdgeAnchor();
            MonsterBoss boss = poolManager.Get<MonsterBoss>(anchor, Quaternion.identity);
            if (boss == null)
            {
                return;
            }

            Color bossColor = bossPrefab != null
                ? (isFinalBoss ? new Color(1f, 0.72f, 0.72f, 1f) : new Color(1f, 0.88f, 0.76f, 1f))
                : (isFinalBoss ? FinalBossColor : EliteBossColor);
            boss.OnSpawned(playerTarget, playerHealth, poolManager, bossColor);

            float hpMult = 1f + endlessTier * BalanceConfig.EndlessHpScalePerTier;
            float dmgMult = 1f + endlessTier * BalanceConfig.EndlessDamageScalePerTier;
            float xpMult = 1f + endlessTier * BalanceConfig.EndlessXpScalePerTier;
            boss.ConfigureBoss(isFinalBoss, title, hpMult, dmgMult, xpMult);

            if (GameManager.Instance != null)
            {
                string alert = isFinalBoss
                    ? $"BOSS APPROACHING: {title}!"
                    : $"ELITE APPEARED: {title}!";
                Color alertColor = isFinalBoss
                    ? new Color(1f, 0.32f, 0.24f, 1f)
                    : new Color(1f, 0.72f, 0.22f, 1f);
                GameManager.Instance.NotifyAnnouncement(alert, alertColor);
            }
        }

        private void GetCurrentWaveScaling(out float hpMult, out float dmgMult, out float xpMult, out int runTier)
        {
            float elapsed = GameManager.Instance != null ? GameManager.Instance.ElapsedTime : 0f;
            int endlessTier = GameManager.Instance != null ? GameManager.Instance.EndlessTier : 0;

            if (endlessTier > 0)
            {
                runTier = 3 + endlessTier;
                hpMult = BalanceConfig.Tier3HpMultiplier + endlessTier * BalanceConfig.EndlessHpScalePerTier;
                dmgMult = BalanceConfig.Tier3DamageMultiplier + endlessTier * BalanceConfig.EndlessDamageScalePerTier;
                xpMult = BalanceConfig.Tier3XpMultiplier + endlessTier * BalanceConfig.EndlessXpScalePerTier;
                return;
            }

            if (elapsed >= BalanceConfig.Tier3StartSeconds)
            {
                runTier = 3;
                hpMult = BalanceConfig.Tier3HpMultiplier;
                dmgMult = BalanceConfig.Tier3DamageMultiplier;
                xpMult = BalanceConfig.Tier3XpMultiplier;
            }
            else if (elapsed >= BalanceConfig.Tier2StartSeconds)
            {
                runTier = 2;
                hpMult = BalanceConfig.Tier2HpMultiplier;
                dmgMult = BalanceConfig.Tier2DamageMultiplier;
                xpMult = BalanceConfig.Tier2XpMultiplier;
            }
            else
            {
                runTier = 1;
                hpMult = 1f;
                dmgMult = 1f;
                xpMult = 1f;
            }
        }

        private Vector3 PickRandomEdgeAnchor()
        {
            float edgeX = Mathf.Max(2f, BalanceConfig.MapHalfWidth - edgeInset);
            float edgeZ = Mathf.Max(2f, BalanceConfig.MapHalfDepth - edgeInset);
            float minSqrDist = BalanceConfig.MinSpawnDistanceFromPlayer * BalanceConfig.MinSpawnDistanceFromPlayer;

            Vector3 bestAnchor = SampleEdgePoint(edgeX, edgeZ);
            if (playerTarget == null)
            {
                return bestAnchor;
            }

            float bestSqrDist = HorizontalSqrDist(bestAnchor, playerTarget.position);
            if (bestSqrDist >= minSqrDist)
            {
                return bestAnchor;
            }

            for (int attempt = 0; attempt < 7; attempt++)
            {
                Vector3 candidate = SampleEdgePoint(edgeX, edgeZ);
                float sqrDist = HorizontalSqrDist(candidate, playerTarget.position);
                if (sqrDist >= minSqrDist)
                {
                    return candidate;
                }

                if (sqrDist > bestSqrDist)
                {
                    bestSqrDist = sqrDist;
                    bestAnchor = candidate;
                }
            }

            return bestAnchor;
        }

        private static Vector3 SampleEdgePoint(float edgeX, float edgeZ)
        {
            int side = Random.Range(0, 4);
            switch (side)
            {
                case 0: return new Vector3(Random.Range(-edgeX, edgeX), 0f, edgeZ);
                case 1: return new Vector3(Random.Range(-edgeX, edgeX), 0f, -edgeZ);
                case 2: return new Vector3(-edgeX, 0f, Random.Range(-edgeZ, edgeZ));
                default: return new Vector3(edgeX, 0f, Random.Range(-edgeZ, edgeZ));
            }
        }

        private static float HorizontalSqrDist(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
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
                    () => chaserPrefab != null
                        ? Instantiate(chaserPrefab)
                        : CreateMonsterBox<MonsterChaser>("Monster_Chaser", BalanceConfig.ChaserScale),
                    BalanceConfig.MonsterPoolInitialPerType,
                    BalanceConfig.MonsterPoolMaxPerType);
            }

            if (!poolManager.HasPool<MonsterSkitter>())
            {
                poolManager.RegisterPool(
                    () => skitterPrefab != null
                        ? Instantiate(skitterPrefab)
                        : CreateMonsterBox<MonsterSkitter>("Monster_Skitter", BalanceConfig.SkitterScale),
                    BalanceConfig.MonsterPoolInitialPerType,
                    BalanceConfig.MonsterPoolMaxPerType);
            }

            if (!poolManager.HasPool<MonsterBrute>())
            {
                poolManager.RegisterPool(
                    () => brutePrefab != null
                        ? Instantiate(brutePrefab)
                        : CreateMonsterBox<MonsterBrute>("Monster_Brute", BalanceConfig.BruteScale),
                    BalanceConfig.MonsterPoolInitialPerType,
                    BalanceConfig.MonsterPoolMaxPerType);
            }

            if (!poolManager.HasPool<MonsterBoss>())
            {
                poolManager.RegisterPool(
                    () => bossPrefab != null ? Instantiate(bossPrefab) : CreateBossBox(),
                    1,
                    2);
            }
        }

        private MonsterBoss CreateBossBox()
        {
            MonsterBoss boss = CreateMonsterBox<MonsterBoss>("Monster_Boss_Thornback", BalanceConfig.FinalBossScale);

            // Attach geometric gray-box horns and dorsal crest so the boss silhouette stands out clearly
            AddBossAccentPart(boss.transform, "Horn_Left", new Vector3(-0.48f, 0.42f, 0.44f), new Vector3(0.16f, 0.16f, 0.58f), new Vector3(-18f, -24f, 0f));
            AddBossAccentPart(boss.transform, "Horn_Right", new Vector3(0.48f, 0.42f, 0.44f), new Vector3(0.16f, 0.16f, 0.58f), new Vector3(-18f, 24f, 0f));
            AddBossAccentPart(boss.transform, "DorsalCrest", new Vector3(0f, 0.56f, -0.06f), new Vector3(0.24f, 0.22f, 0.72f), Vector3.zero);
            return boss;
        }

        private void AddBossAccentPart(Transform parent, string partName, Vector3 localPos, Vector3 localScale, Vector3 localEuler)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = partName;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = localScale;
            part.transform.localRotation = Quaternion.Euler(localEuler);

            Collider col = part.GetComponent<Collider>();
            if (col != null) Destroy(col);

            Renderer r = part.GetComponent<Renderer>();
            if (r != null && bossHornMaterial != null)
            {
                r.sharedMaterial = bossHornMaterial;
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
                if (sharedMonsterMaterial.HasProperty("_EmissionColor"))
                {
                    sharedMonsterMaterial.EnableKeyword("_EMISSION");
                    sharedMonsterMaterial.SetColor("_EmissionColor", Color.black);
                }

                bossHornMaterial = new Material(shader);
                bossHornMaterial.color = BossHornColor;
                if (bossHornMaterial.HasProperty("_BaseColor"))
                {
                    bossHornMaterial.SetColor("_BaseColor", BossHornColor);
                }
            }
        }
    }
}
