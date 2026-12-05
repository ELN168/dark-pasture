using System;
using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Full Phase 3 Ranger progression and derived-stat hub (Levels 1-15).
    /// Combines BalanceConfig base stats, per-level growth, and equipped gear bonuses,
    /// while matching Phase 1 baseline stats exactly at Level 1 with no gear equipped.
    /// </summary>
    public class PlayerStats : MonoBehaviour
    {
        [SerializeField] private int level = 1;
        [SerializeField] private int currentXp;
        [SerializeField] private int xpToNextLevel = 90;

        private PlayerInventory playerInventory;
        private PlayerHealth playerHealth;
        private MultishotSystem multishotSystem;
        private EquipmentStatTotals gearTotals;

        public int Level => level;
        public int MaxLevel => BalanceConfig.MaxPlayerLevel;
        public bool IsMaxLevel => level >= BalanceConfig.MaxPlayerLevel;
        public int CurrentXp => currentXp;
        public int XpToNextLevel => IsMaxLevel ? 1 : Mathf.Max(1, xpToNextLevel);
        public float XpNormalized => IsMaxLevel ? 1f : Mathf.Clamp01((float)currentXp / XpToNextLevel);

        public PlayerInventory Inventory => playerInventory;
        public EquipmentStatTotals GearTotals => gearTotals;

        private int LevelSteps => Mathf.Max(0, level - 1);

        public float EffectiveMaxHp =>
            BalanceConfig.PlayerMaxHp
            + LevelSteps * BalanceConfig.LevelUpHpGain
            + gearTotals.MaxHp;

        public float EffectiveArrowDamage =>
            BalanceConfig.NormalArrowDamage
            + LevelSteps * BalanceConfig.LevelUpDamageGain
            + gearTotals.FlatDamage;

        public float EffectiveAttackSpeedMultiplier =>
            Mathf.Max(0.25f, 1f + LevelSteps * BalanceConfig.LevelUpAttackSpeedPctGain + gearTotals.AttackSpeedPct);

        public float EffectiveAttackCooldown =>
            Mathf.Max(BalanceConfig.MinAttackCooldownFloor, BalanceConfig.NormalAttackCooldown / EffectiveAttackSpeedMultiplier);

        public float EffectiveCritChance =>
            Mathf.Clamp(
                BalanceConfig.CritChance + LevelSteps * BalanceConfig.LevelUpCritChanceGain + gearTotals.CritChancePct,
                0f,
                BalanceConfig.MaxCritChanceCap);

        public float EffectiveMoveSpeed =>
            BalanceConfig.PlayerMoveSpeed
            * Mathf.Max(0.5f, 1f + LevelSteps * BalanceConfig.LevelUpMoveSpeedPctGain + gearTotals.MoveSpeedPct);

        public float EffectiveCooldownMultiplier =>
            1f - Mathf.Clamp(gearTotals.CooldownReductionPct, 0f, BalanceConfig.MaxCooldownReductionCap);

        public int EffectiveMultishotLevel
        {
            get
            {
                int baseTier = 1;
                int[] unlocks = BalanceConfig.MultishotUnlockLevels;
                for (int i = 0; i < unlocks.Length; i++)
                {
                    if (level >= unlocks[i])
                    {
                        baseTier = i + 1;
                    }
                }

                int maxTier = BalanceConfig.MultishotArrowCounts.Length;
                return Mathf.Clamp(baseTier + gearTotals.MultishotBonus, 1, maxTier);
            }
        }

        public event Action<int, int> OnXpChanged;
        public event Action<int> OnLevelUp;
        public event Action OnStatsRecalculated;

        private void Awake()
        {
            level = Mathf.Clamp(level, 1, BalanceConfig.MaxPlayerLevel);
            xpToNextLevel = GetXpThresholdForLevel(level);

            playerHealth = GetComponent<PlayerHealth>();
            multishotSystem = GetComponent<MultishotSystem>();
            playerInventory = GetComponent<PlayerInventory>();
            if (playerInventory == null)
            {
                playerInventory = gameObject.AddComponent<PlayerInventory>();
            }
        }

        private void OnEnable()
        {
            if (playerInventory != null)
            {
                playerInventory.OnInventoryChanged += HandleInventoryChanged;
            }
        }

        private void Start()
        {
            RecalculateDerivedStats(false);
            OnXpChanged?.Invoke(currentXp, XpToNextLevel);
        }

        private void OnDisable()
        {
            if (playerInventory != null)
            {
                playerInventory.OnInventoryChanged -= HandleInventoryChanged;
            }
        }

        /// <summary>
        /// Accumulates XP from slain monsters and processes level-ups up to MaxPlayerLevel.
        /// </summary>
        public void AddXp(int amount)
        {
            if (amount <= 0 || IsMaxLevel)
            {
                return;
            }

            currentXp += amount;

            while (!IsMaxLevel && currentXp >= xpToNextLevel)
            {
                currentXp -= xpToNextLevel;
                PerformLevelUp();
            }

            if (IsMaxLevel)
            {
                currentXp = 0;
            }

            OnXpChanged?.Invoke(currentXp, XpToNextLevel);
        }

        private void PerformLevelUp()
        {
            level = Mathf.Min(BalanceConfig.MaxPlayerLevel, level + 1);
            xpToNextLevel = GetXpThresholdForLevel(level);

            RecalculateDerivedStats(true);

            if (playerHealth != null && !playerHealth.IsDead)
            {
                playerHealth.Heal(EffectiveMaxHp * BalanceConfig.LevelUpHealPercent);
                playerHealth.GrantInvulnerability(BalanceConfig.LevelUpInvulnDuration);
            }

            OnLevelUp?.Invoke(level);
        }

        private void HandleInventoryChanged()
        {
            RecalculateDerivedStats(true);
        }

        private void RecalculateDerivedStats(bool healMaxHpDelta)
        {
            gearTotals = playerInventory != null ? playerInventory.ComputeEquippedTotals() : new EquipmentStatTotals();

            if (playerHealth != null)
            {
                playerHealth.SetMaxHp(EffectiveMaxHp, healMaxHpDelta);
            }

            if (multishotSystem != null)
            {
                multishotSystem.SetSkillLevel(EffectiveMultishotLevel);
                multishotSystem.SetCooldownMultiplier(EffectiveCooldownMultiplier);
            }

            OnStatsRecalculated?.Invoke();
        }

        private static int GetXpThresholdForLevel(int currentLevel)
        {
            if (currentLevel >= BalanceConfig.MaxPlayerLevel)
            {
                return 1;
            }

            int idx = Mathf.Clamp(currentLevel - 1, 0, BalanceConfig.XpToNextLevelTable.Length - 1);
            return Mathf.Max(1, BalanceConfig.XpToNextLevelTable[idx]);
        }
    }
}
