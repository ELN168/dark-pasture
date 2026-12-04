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
        public const float PlayerHitInvulnDuration = 0.6f;

        // --- Normal Attack ---
        /// <summary>Minimum interval between consecutive normal shots (seconds).</summary>
        public const float NormalAttackCooldown = 0.32f;
        /// <summary>Auto-aim search radius for targeting the nearest monster (meters).</summary>
        public const float NormalAttackRange = 14f;
        /// <summary>Base damage dealt by a normal single arrow.</summary>
        public const float NormalArrowDamage = 18f;
        /// <summary>Flight speed of a normal arrow (meters/second).</summary>
        public const float NormalArrowSpeed = 24f;
        /// <summary>Number of monsters a normal arrow can hit before returning to pool.</summary>
        public const int NormalArrowPierce = 1;
        /// <summary>Maximum flight time before an arrow auto-releases to pool (seconds).</summary>
        public const float NormalArrowLifetime = 1.6f;
        /// <summary>Knockback impulse strength applied on normal arrow hit.</summary>
        public const float NormalArrowKnockbackForce = 3.5f;
        /// <summary>Sphere overlap radius for arrow hit detection (meters).</summary>
        public const float ArrowHitRadius = 0.45f;
        /// <summary>Vertical spawn offset above player origin for arrows (meters).</summary>
        public const float ArrowSpawnHeight = 1.0f;
        /// <summary>Forward spawn offset along aim direction for arrows (meters).</summary>
        public const float ArrowSpawnForwardOffset = 0.7f;

        // --- Multishot Fan Skill ---
        /// <summary>Arrow count per Multishot level (levels 1 to 4: 5 / 7 / 9 / 11).</summary>
        public static readonly int[] MultishotArrowCounts = { 5, 7, 9, 11 };
        /// <summary>Total fan spread angle in degrees per Multishot level (30 to 45 deg).</summary>
        public static readonly float[] MultishotSpreadAngles = { 30f, 35f, 40f, 45f };
        /// <summary>Monster pierce count per Multishot arrow by level.</summary>
        public static readonly int[] MultishotPierceCounts = { 2, 3, 3, 4 };
        /// <summary>Damage multiplier relative to NormalArrowDamage for each Multishot arrow.</summary>
        public const float MultishotDamageMultiplier = 0.85f;
        /// <summary>Flight speed of Multishot arrows (meters/second).</summary>
        public const float MultishotArrowSpeed = 26f;
        /// <summary>Cooldown duration between Multishot casts (seconds).</summary>
        public const float MultishotCooldown = 2.4f;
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
        public const float PotionHealAmount = 45f;
        /// <summary>Cooldown between potion uses (seconds).</summary>
        public const float PotionCooldown = 4.0f;

        // --- Damage & Crit ---
        /// <summary>Probability (0..1) of landing a critical strike.</summary>
        public const float CritChance = 0.12f;
        /// <summary>Damage multiplier applied on a critical strike.</summary>
        public const float CritMultiplier = 1.5f;
        /// <summary>Lifetime of optional world-space floating damage text fallback (seconds).</summary>
        public const float FloatingTextDuration = 0.55f;
        /// <summary>Upward float speed of optional world-space damage text (meters/second).</summary>
        public const float FloatingTextRiseSpeed = 1.8f;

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
        public const float MonsterHitFlashDuration = 0.10f;
        /// <summary>Exponential decay rate of knockback velocity on monsters (1/second).</summary>
        public const float MonsterKnockbackDecay = 12f;

        // Chaser (balanced)
        /// <summary>Chaser max health points.</summary>
        public const float ChaserMaxHp = 45f;
        /// <summary>Chaser chase movement speed (meters/second).</summary>
        public const float ChaserSpeed = 3.8f;
        /// <summary>Chaser contact attack damage.</summary>
        public const float ChaserDamage = 12f;
        /// <summary>Chaser knockback resistance (0 = full knockback, 1 = immune).</summary>
        public const float ChaserKnockbackResist = 0.15f;
        /// <summary>Chaser contact attack reach (meters).</summary>
        public const float ChaserAttackRange = 1.35f;
        /// <summary>Chaser cooldown between contact hits (seconds).</summary>
        public const float ChaserAttackCooldown = 1.1f;
        /// <summary>Chaser XP granted on kill (Phase 3 stub).</summary>
        public const int ChaserXpReward = 15;
        /// <summary>Chaser gray-box uniform scale.</summary>
        public static readonly Vector3 ChaserScale = new Vector3(1.0f, 1.0f, 1.0f);

        // Skitter (fast, fragile)
        /// <summary>Skitter max health points.</summary>
        public const float SkitterMaxHp = 22f;
        /// <summary>Skitter chase movement speed (meters/second).</summary>
        public const float SkitterSpeed = 5.8f;
        /// <summary>Skitter contact attack damage.</summary>
        public const float SkitterDamage = 7f;
        /// <summary>Skitter knockback resistance.</summary>
        public const float SkitterKnockbackResist = 0.0f;
        /// <summary>Skitter contact attack reach (meters).</summary>
        public const float SkitterAttackRange = 1.15f;
        /// <summary>Skitter cooldown between contact hits (seconds).</summary>
        public const float SkitterAttackCooldown = 0.85f;
        /// <summary>Skitter XP granted on kill (Phase 3 stub).</summary>
        public const int SkitterXpReward = 10;
        /// <summary>Skitter gray-box scale (low &amp; narrow).</summary>
        public static readonly Vector3 SkitterScale = new Vector3(0.7f, 0.55f, 0.7f);

        // Brute (slow, heavy)
        /// <summary>Brute max health points.</summary>
        public const float BruteMaxHp = 135f;
        /// <summary>Brute chase movement speed (meters/second).</summary>
        public const float BruteSpeed = 2.3f;
        /// <summary>Brute contact attack damage.</summary>
        public const float BruteDamage = 24f;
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
        public const float SpawnerInitialDelay = 1.0f;
        /// <summary>Starting interval between wave group spawns (seconds).</summary>
        public const float SpawnerInitialInterval = 4.2f;
        /// <summary>Minimum interval floor as waves accelerate (seconds).</summary>
        public const float SpawnerMinInterval = 1.4f;
        /// <summary>Interval reduction per spawned wave (seconds).</summary>
        public const float SpawnerIntervalDecayPerWave = 0.16f;
        /// <summary>Minimum monsters spawned per edge group.</summary>
        public const int SpawnerMinGroupSize = 4;
        /// <summary>Maximum monsters spawned per edge group.</summary>
        public const int SpawnerMaxGroupSize = 8;
        /// <summary>Maximum simultaneous live monsters allowed in the scene.</summary>
        public const int SpawnerMaxLiveMonsters = 45;
        /// <summary>Random scatter radius around a group's edge spawn anchor (meters).</summary>
        public const float SpawnerGroupScatterRadius = 3.2f;
        /// <summary>Inward distance from the arena walls where groups spawn (meters).</summary>
        public const float SpawnerEdgeInset = 1.8f;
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
    }
}
