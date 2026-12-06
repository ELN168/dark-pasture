using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Single central place for all Phase 1 gray-box gameplay tuning constants.
    /// </summary>
    public static class BalanceConfig
    {
        // --- Map & Arena ---
        /// <summary>Half-width of the playable pasture arena along world X (meters).</summary>
        public const float MapHalfWidth = 22f;
        /// <summary>Half-depth of the playable pasture arena along world Z (meters).</summary>
        public const float MapHalfDepth = 22f;
        /// <summary>Height of the gray-box perimeter walls (meters).</summary>
        public const float WallHeight = 1.5f;
        /// <summary>Thickness of the gray-box perimeter walls (meters).</summary>
        public const float WallThickness = 1f;
        /// <summary>Minimum inward padding from map edges for player clamping (meters).</summary>
        public const float PlayerBoundsPadding = 1.2f;

        // --- Isometric Camera ---
        /// <summary>Fixed pitch angle of the isometric camera (degrees).</summary>
        public const float CameraPitchDegrees = 45f;
        /// <summary>Fixed yaw angle around Y for the isometric view (degrees).</summary>
        public const float CameraYawDegrees = 45f;
        /// <summary>Distance from follow target along camera backward vector (meters).</summary>
        public const float CameraFollowDistance = 18f;
        /// <summary>Orthographic half-height size tuned for mobile portrait framing.</summary>
        public const float CameraOrthoSize = 11f;
        /// <summary>SmoothDamp time for camera follow lag (seconds).</summary>
        public const float CameraSmoothTime = 0.14f;
        /// <summary>Inset margin when clamping camera focus inside map bounds (meters).</summary>
        public const float CameraBoundsMargin = 5f;

        // --- Player (Ranger) ---
        /// <summary>Base horizontal movement speed of the Ranger (meters/second).</summary>
        public const float PlayerMoveSpeed = 7.2f;
        /// <summary>Rotation slerp responsiveness for facing movement or aim direction.</summary>
        public const float PlayerTurnSpeed = 14f;
        /// <summary>Downward gravity applied via CharacterController (meters/second^2).</summary>
        public const float PlayerGravity = -20f;
        /// <summary>Maximum health points of the Ranger.</summary>
        public const float PlayerMaxHp = 100f;
        /// <summary>Brief invulnerability window after taking monster contact damage (seconds).</summary>
        public const float PlayerHitInvulnDuration = 1.05f;

        // --- Normal Attack ---
        /// <summary>Minimum interval between consecutive normal shots (seconds).</summary>
        public const float NormalAttackCooldown = 0.30f;
        /// <summary>Auto-aim search radius for targeting the nearest monster (meters).</summary>
        public const float NormalAttackRange = 15f;
        /// <summary>Base damage dealt by a normal single arrow.</summary>
        public const float NormalArrowDamage = 22f;
        /// <summary>Flight speed of a normal arrow (meters/second).</summary>
        public const float NormalArrowSpeed = 24f;
        /// <summary>Number of monsters a normal arrow can hit before returning to pool.</summary>
        public const int NormalArrowPierce = 1;
        /// <summary>Maximum flight time before an arrow auto-releases to pool (seconds).</summary>
        public const float NormalArrowLifetime = 1.6f;
        /// <summary>Knockback impulse strength applied on normal arrow hit.</summary>
        public const float NormalArrowKnockbackForce = 3.5f;
        /// <summary>Horizontal swept collision radius for arrow hit detection (meters).</summary>
        public const float ArrowHitRadius = 0.55f;
        /// <summary>Soft aim-assist cone half-angle in degrees when mouse-aiming.</summary>
        public const float MouseAimAssistHalfAngle = 18f;
        /// <summary>Vertical spawn offset above player origin for arrows (meters).</summary>
        public const float ArrowSpawnHeight = 0.90f;
        /// <summary>Forward spawn offset along aim direction for arrows (meters).</summary>
        public const float ArrowSpawnForwardOffset = 0.65f;

        // --- Multishot Fan Skill ---
        /// <summary>Arrow count per Multishot level (levels 1 to 4: 5 / 7 / 9 / 11).</summary>
        public static readonly int[] MultishotArrowCounts = { 5, 7, 9, 11 };
        /// <summary>Total fan spread angle in degrees per Multishot level (30 to 45 deg).</summary>
        public static readonly float[] MultishotSpreadAngles = { 52f, 60f, 68f, 76f };
        /// <summary>Monster pierce count per Multishot arrow by level.</summary>
        public static readonly int[] MultishotPierceCounts = { 2, 3, 3, 4 };
        /// <summary>Damage multiplier relative to NormalArrowDamage for each Multishot arrow.</summary>
        public const float MultishotDamageMultiplier = 0.85f;
        /// <summary>Flight speed of Multishot arrows (meters/second).</summary>
        public const float MultishotArrowSpeed = 17.5f;
        /// <summary>Maximum flight time of Multishot arrows (seconds).</summary>
        public const float MultishotArrowLifetime = 1.9f;
        /// <summary>Cooldown duration between Multishot casts (seconds).</summary>
        public const float MultishotCooldown = 2.0f;
        /// <summary>Knockback impulse strength applied by each Multishot arrow.</summary>
        public const float MultishotKnockbackForce = 6.5f;

        // --- Dodge Roll ---
        /// <summary>Speed multiplier over PlayerMoveSpeed during a dodge burst.</summary>
        public const float DodgeSpeedMultiplier = 2.4f;
        /// <summary>Duration of the forced dodge movement burst (seconds).</summary>
        public const float DodgeDuration = 0.24f;
        /// <summary>Invulnerability duration granted when triggering dodge (seconds).</summary>
        public const float DodgeInvulnDuration = 0.30f;
        /// <summary>Cooldown between dodge rolls (seconds).</summary>
        public const float DodgeCooldown = 2.8f;

        // --- Potion ---
        /// <summary>Starting / maximum potion charges per run in Phase 1.</summary>
        public const int PotionMaxCharges = 3;
        /// <summary>HP restored when consuming one potion charge.</summary>
        public const float PotionHealAmount = 50f;
        /// <summary>Cooldown between potion uses (seconds).</summary>
        public const float PotionCooldown = 4.0f;

        // --- Damage & Crit ---
        /// <summary>Probability (0..1) of landing a critical strike.</summary>
        public const float CritChance = 0.12f;
        /// <summary>Damage multiplier applied on a critical strike.</summary>
        public const float CritMultiplier = 1.5f;
        /// <summary>Lifetime of floating damage text (seconds).</summary>
        public const float FloatingTextDuration = 0.90f;
        /// <summary>Upward float speed of floating damage text (meters/second).</summary>
        public const float FloatingTextRiseSpeed = 2.0f;

        // --- Object Pooling ---
        /// <summary>Pre-warmed arrow pool count at startup.</summary>
        public const int ArrowPoolInitialSize = 48;
        /// <summary>Maximum expanded arrow pool capacity.</summary>
        public const int ArrowPoolMaxSize = 160;
        /// <summary>Pre-warmed pool count per monster variant at startup.</summary>
        public const int MonsterPoolInitialPerType = 16;
        /// <summary>Maximum expanded pool capacity per monster variant.</summary>
        public const int MonsterPoolMaxPerType = 64;

        // --- Monster Variants ---
        /// <summary>Duration of white material flash when any monster takes damage (seconds).</summary>
        public const float MonsterHitFlashDuration = 0.18f;
        /// <summary>Exponential decay rate of knockback velocity on monsters (1/second).</summary>
        public const float MonsterKnockbackDecay = 12f;

        // Chaser (balanced)
        /// <summary>Chaser max health points.</summary>
        public const float ChaserMaxHp = 45f;
        /// <summary>Chaser chase movement speed (meters/second).</summary>
        public const float ChaserSpeed = 2.9f;
        /// <summary>Chaser contact attack damage.</summary>
        public const float ChaserDamage = 8f;
        /// <summary>Chaser knockback resistance (0 = full knockback, 1 = immune).</summary>
        public const float ChaserKnockbackResist = 0.15f;
        /// <summary>Chaser contact attack reach (meters).</summary>
        public const float ChaserAttackRange = 1.35f;
        /// <summary>Chaser cooldown between contact hits (seconds).</summary>
        public const float ChaserAttackCooldown = 1.35f;
        /// <summary>Chaser XP granted on kill (Phase 3 stub).</summary>
        public const int ChaserXpReward = 15;
        /// <summary>Chaser gray-box uniform scale.</summary>
        public static readonly Vector3 ChaserScale = new Vector3(1.0f, 1.0f, 1.0f);

        // Skitter (fast, fragile)
        /// <summary>Skitter max health points.</summary>
        public const float SkitterMaxHp = 22f;
        /// <summary>Skitter chase movement speed (meters/second).</summary>
        public const float SkitterSpeed = 4.1f;
        /// <summary>Skitter contact attack damage.</summary>
        public const float SkitterDamage = 5f;
        /// <summary>Skitter knockback resistance.</summary>
        public const float SkitterKnockbackResist = 0.0f;
        /// <summary>Skitter contact attack reach (meters).</summary>
        public const float SkitterAttackRange = 1.15f;
        /// <summary>Skitter cooldown between contact hits (seconds).</summary>
        public const float SkitterAttackCooldown = 1.15f;
        /// <summary>Skitter XP granted on kill (Phase 3 stub).</summary>
        public const int SkitterXpReward = 10;
        /// <summary>Skitter gray-box scale (low &amp; narrow).</summary>
        public static readonly Vector3 SkitterScale = new Vector3(0.7f, 0.55f, 0.7f);

        // Brute (slow, heavy)
        /// <summary>Brute max health points.</summary>
        public const float BruteMaxHp = 110f;
        /// <summary>Brute chase movement speed (meters/second).</summary>
        public const float BruteSpeed = 2.2f;
        /// <summary>Brute contact attack damage.</summary>
        public const float BruteDamage = 16f;
        /// <summary>Brute knockback resistance.</summary>
        public const float BruteKnockbackResist = 0.70f;
        /// <summary>Brute contact attack reach (meters).</summary>
        public const float BruteAttackRange = 1.65f;
        /// <summary>Brute cooldown between contact hits (seconds).</summary>
        public const float BruteAttackCooldown = 1.6f;
        /// <summary>Brute XP granted on kill (Phase 3 stub).</summary>
        public const int BruteXpReward = 35;
        /// <summary>Brute gray-box scale (tall &amp; wide).</summary>
        public static readonly Vector3 BruteScale = new Vector3(1.55f, 1.75f, 1.55f);

        // --- Monster Spawner ---
        /// <summary>Delay before spawning the very first wave (seconds).</summary>
        public const float SpawnerInitialDelay = 4.0f;
        /// <summary>Starting interval between wave group spawns (seconds).</summary>
        public const float SpawnerInitialInterval = 15.0f;
        /// <summary>Minimum interval floor as waves accelerate (seconds).</summary>
        public const float SpawnerMinInterval = 4.0f;
        /// <summary>Interval reduction per spawned wave (seconds).</summary>
        public const float SpawnerIntervalDecayPerWave = 0.55f;
        /// <summary>Minimum monsters spawned per edge group.</summary>
        public const int SpawnerMinGroupSize = 4;
        /// <summary>Maximum monsters spawned per edge group.</summary>
        public const int SpawnerMaxGroupSize = 7;
        /// <summary>Maximum simultaneous live monsters allowed in the scene.</summary>
        public const int SpawnerMaxLiveMonsters = 45;
        /// <summary>Random scatter radius around a group's edge spawn anchor (meters).</summary>
        public const float SpawnerGroupScatterRadius = 3.2f;
        /// <summary>Inward distance from the arena walls where groups spawn (meters).</summary>
        public const float SpawnerEdgeInset = 0.9f;
        /// <summary>Duration of the eased early-game onboarding curve before Tier 2 escalation (seconds).</summary>
        public const float EarlyWaveDurationSeconds = 120f;
        /// <summary>Elapsed time before Brute monsters can begin spawning (seconds).</summary>
        public const float BruteUnlockSeconds = 85f;
        /// <summary>Minimum group size during the opening waves.</summary>
        public const int EarlyWaveMinGroupSize = 2;
        /// <summary>Maximum group size during the opening waves.</summary>
        public const int EarlyWaveMaxGroupSize = 3;
        /// <summary>Starting monster damage multiplier at run start (ramps to 1.0 by EarlyWaveDurationSeconds).</summary>
        public const float EarlyWaveDamageMultiplier = 0.40f;
        /// <summary>Starting monster HP multiplier at run start (ramps to 1.0 by EarlyWaveDurationSeconds).</summary>
        public const float EarlyWaveHpMultiplier = 0.72f;
        /// <summary>Preferred minimum distance from the player when selecting an edge spawn anchor (meters).</summary>
        public const float MinSpawnDistanceFromPlayer = 18.0f;
        /// <summary>Spawn weight for Chaser monsters.</summary>
        public const float SpawnerWeightChaser = 0.45f;
        /// <summary>Spawn weight for Skitter monsters.</summary>
        public const float SpawnerWeightSkitter = 0.35f;
        /// <summary>Spawn weight for Brute monsters.</summary>
        public const float SpawnerWeightBrute = 0.20f;

        // --- Touch UI ---
        /// <summary>Maximum drag radius in pixels/canvas units for the dynamic virtual joystick.</summary>
        public const float JoystickMaxRadius = 90f;
        /// <summary>Normalized dead-zone threshold (0..1) below which joystick outputs zero.</summary>
        public const float JoystickDeadZone = 0.12f;

        // =========================================================================
        // PHASE 3: LEVELING, LOOT, EQUIPMENT, MINI-BOSS & 5-10 MIN RUN LOOP
        // =========================================================================

        // --- Leveling (Lv 1 to 15) ---
        /// <summary>Maximum achievable Ranger level.</summary>
        public const int MaxPlayerLevel = 15;
        /// <summary>XP required to advance from level (index + 1) to (index + 2).</summary>
        public static readonly int[] XpToNextLevelTable =
        {
            90, 140, 200, 270, 350, 440, 540,
            660, 790, 940, 1100, 1280, 1480, 1700
        };
        /// <summary>Ranger levels that automatically unlock Multishot tiers 1..4 (5/7/9/11 arrows).</summary>
        public static readonly int[] MultishotUnlockLevels = { 1, 4, 8, 12 };
        /// <summary>Bonus max HP gained per level above 1.</summary>
        public const float LevelUpHpGain = 14f;
        /// <summary>Bonus base arrow damage gained per level above 1.</summary>
        public const float LevelUpDamageGain = 2.4f;
        /// <summary>Bonus attack speed fraction (+2.5%) gained per level above 1.</summary>
        public const float LevelUpAttackSpeedPctGain = 0.025f;
        /// <summary>Bonus crit chance (+1%) gained per level above 1.</summary>
        public const float LevelUpCritChanceGain = 0.01f;
        /// <summary>Bonus movement speed fraction (+1.2%) gained per level above 1.</summary>
        public const float LevelUpMoveSpeedPctGain = 0.012f;
        /// <summary>Fraction of max HP restored immediately upon leveling up.</summary>
        public const float LevelUpHealPercent = 0.35f;
        /// <summary>Brief invulnerability grace duration granted on level-up (seconds).</summary>
        public const float LevelUpInvulnDuration = 1.0f;
        /// <summary>Maximum allowed crit chance cap (0..1).</summary>
        public const float MaxCritChanceCap = 0.75f;
        /// <summary>Maximum allowed cooldown reduction cap (0..1).</summary>
        public const float MaxCooldownReductionCap = 0.45f;
        /// <summary>Minimum floor for normal attack cooldown after attack speed scaling (seconds).</summary>
        public const float MinAttackCooldownFloor = 0.11f;

        // --- Inventory & Equipment ---
        /// <summary>Number of equipment slots (Bow, Quiver, Cloak, Charm).</summary>
        public const int EquipmentSlotCount = 4;
        /// <summary>Maximum unequipped items held in the Ranger's pack.</summary>
        public const int InventoryBagCapacity = 12;

        // --- Loot Drops & Rarities ---
        /// <summary>Probability a slain Chaser drops an equipment item.</summary>
        public const float LootDropChanceChaser = 0.24f;
        /// <summary>Probability a slain Skitter drops an equipment item.</summary>
        public const float LootDropChanceSkitter = 0.18f;
        /// <summary>Probability a slain Brute drops an equipment item.</summary>
        public const float LootDropChanceBrute = 0.45f;
        /// <summary>Guaranteed first loot drop by this many normal kills if none dropped yet.</summary>
        public const int GuaranteedFirstLootKillCount = 3;
        /// <summary>Probability any slain non-boss monster restores +1 potion charge if below max.</summary>
        public const float LootPotionRefillChance = 0.045f;

        /// <summary>Base rarity weights for normal monster drops: Common, Fine, Gilded, Relic.</summary>
        public const float RarityWeightCommon = 0.56f;
        public const float RarityWeightFine = 0.30f;
        public const float RarityWeightGilded = 0.11f;
        public const float RarityWeightRelic = 0.03f;

        /// <summary>Guaranteed high-rarity drop chance of Relic (vs Gilded) on Mid-Run Elite.</summary>
        public const float EliteBossRelicChance = 0.22f;
        /// <summary>Guaranteed high-rarity drop chance of Relic (vs Gilded) on Final Boss.</summary>
        public const float FinalBossRelicChance = 0.55f;
        /// <summary>Extra Fine+ bonus drops spawned by Mid-Run Elite.</summary>
        public const int EliteBossBonusDropCount = 1;
        /// <summary>Extra Fine+ bonus drops spawned by Final Boss.</summary>
        public const int FinalBossBonusDropCount = 2;

        /// <summary>Affix count ranges per rarity (min, max inclusive).</summary>
        public const int AffixCountCommonMin = 0;
        public const int AffixCountCommonMax = 0;
        public const int AffixCountFineMin = 1;
        public const int AffixCountFineMax = 1;
        public const int AffixCountGildedMin = 2;
        public const int AffixCountGildedMax = 3;
        public const int AffixCountRelicMin = 3;
        public const int AffixCountRelicMax = 4;

        /// <summary>Item base stat &amp; affix roll scales by rarity (Common/Fine/Gilded/Relic).</summary>
        public static readonly float[] RarityPowerMultipliers = { 1.0f, 1.25f, 1.55f, 1.95f };
        /// <summary>Loot beam vertical height in meters per rarity (Common/Fine/Gilded/Relic).</summary>
        public static readonly float[] LootBeamHeights = { 2.8f, 4.2f, 5.6f, 7.2f };

        /// <summary>Base slot implicit values at Item Level 1 (scaled by item level &amp; rarity).</summary>
        public const float BaseBowFlatDamage = 3.5f;
        public const float BaseBowDamagePerItemLevel = 1.4f;
        public const float BaseQuiverAttackSpeedPct = 0.05f;
        public const float BaseQuiverAttackSpeedPerItemLevel = 0.012f;
        public const float BaseCloakMaxHp = 18f;
        public const float BaseCloakMaxHpPerItemLevel = 6.5f;
        public const float BaseCharmCritChancePct = 0.03f;
        public const float BaseCharmCritPerItemLevel = 0.008f;

        /// <summary>Affix roll base ranges at Item Level 1 (min, max) and per-item-level scaling.</summary>
        public const float AffixFlatDamageMin = 2.0f;
        public const float AffixFlatDamageMax = 4.5f;
        public const float AffixFlatDamagePerLevel = 0.9f;
        public const float AffixAttackSpeedMin = 0.04f;
        public const float AffixAttackSpeedMax = 0.09f;
        public const float AffixAttackSpeedPerLevel = 0.008f;
        public const float AffixCritChanceMin = 0.025f;
        public const float AffixCritChanceMax = 0.055f;
        public const float AffixCritChancePerLevel = 0.005f;
        public const float AffixMaxHpMin = 12f;
        public const float AffixMaxHpMax = 24f;
        public const float AffixMaxHpPerLevel = 4.5f;
        public const float AffixMoveSpeedMin = 0.03f;
        public const float AffixMoveSpeedMax = 0.07f;
        public const float AffixMoveSpeedPerLevel = 0.005f;
        public const float AffixCooldownReductionMin = 0.04f;
        public const float AffixCooldownReductionMax = 0.08f;
        public const float AffixCooldownReductionPerLevel = 0.006f;

        /// <summary>Loot pooling, pickup magnet, and lifetime settings.</summary>
        public const int LootPoolInitialSize = 18;
        public const int LootPoolMaxSize = 48;
        public const int MaxActiveGroundDrops = 24;
        public const float LootMagnetRadius = 3.6f;
        public const float LootPickupRadius = 1.25f;
        public const float LootMagnetSpeed = 11.5f;
        public const float LootDespawnSeconds = 80f;
        public const float LootDropScatterRadius = 1.4f;

        // --- Elite & Final Mini-Boss (Thornback Vanguard / Thornback Bull) ---
        public const float EliteBossMaxHp = 900f;
        public const float EliteBossSpeed = 3.25f;
        public const float EliteBossDamage = 24f;
        public const float EliteBossKnockbackResist = 0.85f;
        public const float EliteBossAttackRange = 2.0f;
        public const float EliteBossAttackCooldown = 1.35f;
        public const int EliteBossXpReward = 220;
        public static readonly Vector3 EliteBossScale = new Vector3(1.95f, 2.05f, 2.25f);

        public const float FinalBossMaxHp = 2450f;
        public const float FinalBossSpeed = 3.45f;
        public const float FinalBossDamage = 32f;
        public const float FinalBossKnockbackResist = 0.92f;
        public const float FinalBossAttackRange = 2.35f;
        public const float FinalBossAttackCooldown = 1.25f;
        public const int FinalBossXpReward = 550;
        public static readonly Vector3 FinalBossScale = new Vector3(2.45f, 2.55f, 2.85f);

        /// <summary>Telegraphed charge rush tuning for MonsterBoss.</summary>
        public const float BossChargeCooldown = 6.2f;
        public const float BossChargeMinRange = 4.0f;
        public const float BossChargeMaxRange = 14.5f;
        public const float BossChargeWindupDuration = 0.85f;
        public const float BossChargeDuration = 0.55f;
        public const float BossChargeSpeedMultiplier = 3.5f;
        public const float BossChargeDamageMultiplier = 1.45f;
        public const float BossChargeHitRadius = 1.85f;

        // --- 5-10 Minute Run Loop & Wave Escalation ---
        /// <summary>Elapsed time (seconds) when Tier 2 wave escalation starts (1:30).</summary>
        public const float Tier2StartSeconds = 120f;
        /// <summary>Elapsed time (seconds) when the Mid-Run Elite Vanguard spawns (2:30).</summary>
        public const float MidBossTriggerSeconds = 150f;
        /// <summary>Elapsed time (seconds) when Tier 3 wave escalation starts (3:30).</summary>
        public const float Tier3StartSeconds = 210f;
        /// <summary>Elapsed time (seconds) when the Final Boss Thornback Bull spawns (5:15).</summary>
        public const float FinalBossTriggerSeconds = 315f;
        /// <summary>Interval between recurring Apex Bosses during Endless mode (seconds).</summary>
        public const float EndlessBossIntervalSeconds = 150f;

        /// <summary>Monster scaling multipliers per run tier (Tier 1 / Tier 2 / Tier 3).</summary>
        public const float Tier2HpMultiplier = 1.30f;
        public const float Tier2DamageMultiplier = 1.15f;
        public const float Tier2XpMultiplier = 1.15f;
        public const float Tier3HpMultiplier = 1.75f;
        public const float Tier3DamageMultiplier = 1.30f;
        public const float Tier3XpMultiplier = 1.30f;

        /// <summary>Per-tier additive scaling applied in Endless mode after Victory.</summary>
        public const float EndlessHpScalePerTier = 0.45f;
        public const float EndlessDamageScalePerTier = 0.25f;
        public const float EndlessXpScalePerTier = 0.30f;
        public const float EndlessRelicBonusPerTier = 0.04f;
    }
}
