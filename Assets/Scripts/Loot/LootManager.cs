using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Coordinates pooled loot drops, boss guaranteed rewards, potion refills, and loot notifications.
    /// Automatically created/wired by GameManager at runtime if not already present in the scene.
    /// </summary>
    public class LootManager : MonoBehaviour
    {
        public static LootManager Instance { get; private set; }

        private readonly List<LootDrop> activeDrops = new List<LootDrop>(32);

        private PoolManager poolManager;
        private Transform playerTransform;
        private PlayerInventory playerInventory;
        private PlayerStats playerStats;
        private PlayerCombat playerCombat;

        private Material coreMaterial;
        private Material beamMaterial;

        public ItemRarity BestRarityFound { get; private set; } = ItemRarity.Common;
        public int TotalItemsCollected { get; private set; }

        public event Action<LootItem> OnItemCollected;
        public event Action<string, Color> OnLootToast;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            CreateSharedMaterials();
        }

        private void OnEnable()
        {
            MonsterBase.OnMonsterDied += HandleMonsterDied;
        }

        private void OnDisable()
        {
            MonsterBase.OnMonsterDied -= HandleMonsterDied;
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Start()
        {
            ResolveDependencies();
            RegisterLootPool();
        }

        public void InitializeDependencies(
            PoolManager pool,
            Transform player,
            PlayerInventory inventory,
            PlayerStats stats,
            PlayerCombat combat)
        {
            poolManager = pool;
            playerTransform = player;
            playerInventory = inventory;
            playerStats = stats;
            playerCombat = combat;
            RegisterLootPool();
        }

        public void NotifyBagFull()
        {
            OnLootToast?.Invoke("Pack Full! Open GEAR to swap or drop.", new Color(1f, 0.65f, 0.25f, 1f));
        }

        /// <summary>
        /// Spawns guaranteed higher-rarity drops for the Mid-Run Elite or Final Boss.
        /// </summary>
        public void SpawnBossLootBurst(Vector3 worldPos, bool isFinalBoss)
        {
            ResolveDependencies();
            RegisterLootPool();

            int itemLevel = GetCurrentDropItemLevel() + (isFinalBoss ? 2 : 1);
            int endlessTier = GameManager.Instance != null ? GameManager.Instance.EndlessTier : 0;

            ItemRarity guaranteedRarity = LootGenerator.RollBossGuaranteedRarity(isFinalBoss, endlessTier);
            LootItem primaryItem = LootGenerator.GenerateItem(itemLevel, guaranteedRarity);
            SpawnDropAt(primaryItem, worldPos);

            int bonusCount = isFinalBoss ? BalanceConfig.FinalBossBonusDropCount : BalanceConfig.EliteBossBonusDropCount;
            for (int i = 0; i < bonusCount; i++)
            {
                ItemRarity bonusRarity = LootGenerator.RollFineOrBetterRarity(endlessTier);
                LootItem bonusItem = LootGenerator.GenerateItem(itemLevel, bonusRarity);
                SpawnDropAt(bonusItem, ScatterPosition(worldPos, BalanceConfig.LootDropScatterRadius));
            }

            if (playerCombat != null && playerCombat.AddPotionCharge(1))
            {
                OnLootToast?.Invoke("+1 Healing Potion Refilled!", new Color(0.95f, 0.45f, 0.80f, 1f));
            }
        }

        private void HandleMonsterDied(MonsterBase monster)
        {
            if (monster == null)
            {
                return;
            }

            // Bosses spawn their own guaranteed burst in MonsterBoss.Die()
            if (monster is MonsterBoss)
            {
                return;
            }

            ResolveDependencies();
            RegisterLootPool();

            Vector3 dropPos = monster.transform.position;

            // Occasional potion refill on normal kills to sustain 5-10 min runs
            if (playerCombat != null
                && playerCombat.PotionCharges < playerCombat.MaxPotionCharges
                && UnityEngine.Random.value < BalanceConfig.LootPotionRefillChance)
            {
                if (playerCombat.AddPotionCharge(1))
                {
                    OnLootToast?.Invoke("+1 Potion Charge", new Color(0.95f, 0.45f, 0.80f, 1f));
                }
            }

            float dropChance = GetNormalDropChance(monster);
            if (UnityEngine.Random.value > dropChance)
            {
                return;
            }

            int endlessTier = GameManager.Instance != null ? GameManager.Instance.EndlessTier : 0;
            ItemRarity rarity = LootGenerator.RollNormalRarity(endlessTier);
            LootItem item = LootGenerator.GenerateItem(GetCurrentDropItemLevel(), rarity);
            SpawnDropAt(item, ScatterPosition(dropPos, 0.7f));
        }

        private void SpawnDropAt(LootItem item, Vector3 worldPos)
        {
            if (item == null || poolManager == null)
            {
                return;
            }

            // Enforce max active ground drops by recycling the oldest lowest-rarity drop first
            if (activeDrops.Count >= BalanceConfig.MaxActiveGroundDrops)
            {
                RecycleLowestPriorityDrop();
            }

            Vector3 clampedPos = ClampInsideArena(worldPos);
            LootDrop drop = poolManager.Get<LootDrop>(clampedPos, Quaternion.identity);
            if (drop == null)
            {
                return;
            }

            activeDrops.Add(drop);
            drop.Initialize(item, clampedPos, playerTransform, playerInventory, HandleDropFinished);
        }

        private void HandleDropFinished(LootDrop drop, bool collected)
        {
            if (drop == null)
            {
                return;
            }

            LootItem item = drop.Item;
            activeDrops.Remove(drop);

            if (collected && item != null)
            {
                TotalItemsCollected++;
                if ((int)item.Rarity > (int)BestRarityFound)
                {
                    BestRarityFound = item.Rarity;
                }

                AudioManager.PlayLootPickup();
                OnItemCollected?.Invoke(item);
                string tag = LootItem.GetRarityLabel(item.Rarity);
                OnLootToast?.Invoke($"Looted [{tag}] {item.DisplayName}", LootItem.GetRarityColor(item.Rarity));
            }

            if (poolManager != null)
            {
                poolManager.Release(drop);
            }
            else
            {
                drop.gameObject.SetActive(false);
            }
        }

        private void RecycleLowestPriorityDrop()
        {
            if (activeDrops.Count == 0)
            {
                return;
            }

            int victimIdx = 0;
            ItemRarity lowest = ItemRarity.Relic;
            for (int i = 0; i < activeDrops.Count; i++)
            {
                LootDrop candidate = activeDrops[i];
                if (candidate == null || candidate.Item == null)
                {
                    victimIdx = i;
                    break;
                }

                if (candidate.Item.Rarity < lowest)
                {
                    lowest = candidate.Item.Rarity;
                    victimIdx = i;
                }
            }

            LootDrop victim = activeDrops[victimIdx];
            activeDrops.RemoveAt(victimIdx);
            if (victim != null)
            {
                if (poolManager != null) poolManager.Release(victim);
                else victim.gameObject.SetActive(false);
            }
        }

        private int GetCurrentDropItemLevel()
        {
            int level = playerStats != null ? playerStats.Level : 1;
            int endless = GameManager.Instance != null ? GameManager.Instance.EndlessTier : 0;
            return Mathf.Max(1, level + endless * 2);
        }

        private static float GetNormalDropChance(MonsterBase monster)
        {
            if (monster is MonsterBrute) return BalanceConfig.LootDropChanceBrute;
            if (monster is MonsterSkitter) return BalanceConfig.LootDropChanceSkitter;
            return BalanceConfig.LootDropChanceChaser;
        }

        private static Vector3 ScatterPosition(Vector3 center, float radius)
        {
            Vector2 offset = UnityEngine.Random.insideUnitCircle * radius;
            return new Vector3(center.x + offset.x, 0f, center.z + offset.y);
        }

        private static Vector3 ClampInsideArena(Vector3 pos)
        {
            float maxX = Mathf.Max(1f, BalanceConfig.MapHalfWidth - 1.4f);
            float maxZ = Mathf.Max(1f, BalanceConfig.MapHalfDepth - 1.4f);
            return new Vector3(Mathf.Clamp(pos.x, -maxX, maxX), 0f, Mathf.Clamp(pos.z, -maxZ, maxZ));
        }

        private void RegisterLootPool()
        {
            if (poolManager == null || poolManager.HasPool<LootDrop>())
            {
                return;
            }

            poolManager.RegisterPool(
                CreateLootDropInstance,
                BalanceConfig.LootPoolInitialSize,
                BalanceConfig.LootPoolMaxSize);
        }

        private LootDrop CreateLootDropInstance()
        {
            var go = new GameObject("LootDrop");
            LootDrop drop = go.AddComponent<LootDrop>();
            drop.BuildVisuals(coreMaterial, beamMaterial);
            return drop;
        }

        private void ResolveDependencies()
        {
            if (poolManager == null)
            {
                poolManager = GameManager.Instance != null
                    ? GameManager.Instance.PoolManager
                    : FindFirstObjectByType<PoolManager>();
            }

            if (playerTransform == null)
            {
                PlayerController pc = GameManager.Instance != null
                    ? GameManager.Instance.PlayerController
                    : FindFirstObjectByType<PlayerController>();
                if (pc != null) playerTransform = pc.transform;
            }

            if (playerInventory == null && playerTransform != null)
            {
                playerInventory = playerTransform.GetComponent<PlayerInventory>()
                    ?? playerTransform.gameObject.AddComponent<PlayerInventory>();
            }

            if (playerStats == null && playerTransform != null)
            {
                playerStats = playerTransform.GetComponent<PlayerStats>();
            }

            if (playerCombat == null && playerTransform != null)
            {
                playerCombat = playerTransform.GetComponent<PlayerCombat>();
            }
        }

        private void CreateSharedMaterials()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Standard");
            if (litShader != null)
            {
                coreMaterial = new Material(litShader);
                coreMaterial.color = Color.white;
                if (coreMaterial.HasProperty("_BaseColor"))
                {
                    coreMaterial.SetColor("_BaseColor", Color.white);
                }
            }

            Shader beamShader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Unlit/Color")
                ?? litShader;
            if (beamShader != null)
            {
                beamMaterial = new Material(beamShader);
                // Configure URP Unlit for clean additive/alpha beam appearance if supported
                if (beamMaterial.HasProperty("_Surface"))
                {
                    beamMaterial.SetFloat("_Surface", 1f);
                }
                if (beamMaterial.HasProperty("_SrcBlend"))
                {
                    beamMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                }
                if (beamMaterial.HasProperty("_DstBlend"))
                {
                    beamMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                }
                if (beamMaterial.HasProperty("_ZWrite"))
                {
                    beamMaterial.SetFloat("_ZWrite", 0f);
                }
                beamMaterial.renderQueue = 3000;
            }
        }
    }
}
