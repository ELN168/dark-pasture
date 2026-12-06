using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DarkPasture
{
    /// <summary>
    /// Handles Ranger combat actions: auto-aimed normal shots, Multishot fan, dodge roll, and potions.
    /// Pre-warms and uses the Arrow object pool with zero runtime Instantiate/Destroy in combat.
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private PlayerController playerController;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PlayerStats playerStats;
        [SerializeField] private MultishotSystem multishotSystem;
        [SerializeField] private PoolManager poolManager;

        [Header("Normal Attack")]
        [SerializeField] private float normalAttackCooldown = BalanceConfig.NormalAttackCooldown;
        [SerializeField] private float normalAttackRange = BalanceConfig.NormalAttackRange;
        [SerializeField] private float normalArrowDamage = BalanceConfig.NormalArrowDamage;
        [SerializeField] private float normalArrowSpeed = BalanceConfig.NormalArrowSpeed;
        [SerializeField] private int normalArrowPierce = BalanceConfig.NormalArrowPierce;
        [SerializeField] private float normalArrowLifetime = BalanceConfig.NormalArrowLifetime;
        [SerializeField] private float normalArrowKnockback = BalanceConfig.NormalArrowKnockbackForce;

        [Header("Dodge Roll")]
        [SerializeField] private float dodgeSpeedMultiplier = BalanceConfig.DodgeSpeedMultiplier;
        [SerializeField] private float dodgeDuration = BalanceConfig.DodgeDuration;
        [SerializeField] private float dodgeInvulnDuration = BalanceConfig.DodgeInvulnDuration;
        [SerializeField] private float dodgeCooldown = BalanceConfig.DodgeCooldown;

        [Header("Potion")]
        [SerializeField] private int maxPotionCharges = BalanceConfig.PotionMaxCharges;
        [SerializeField] private float potionHealAmount = BalanceConfig.PotionHealAmount;
        [SerializeField] private float potionCooldown = BalanceConfig.PotionCooldown;

        [Header("Visual Prefabs")]
        [SerializeField] private Arrow arrowPrefab;

        public event Action OnNormalShot;
        public event Action OnMultishot;
        public event Action OnDodge;
        public event Action OnPotionUsed;

        private float normalCooldownRemaining;
        private float dodgeCooldownRemaining;
        private float potionCooldownRemaining;
        private float bowDrawAudioCooldown;
        private int currentPotionCharges;
        private bool touchAttackHeld;
        private bool wasFireHeldLastFrame;
        private bool wasPlayingLastFrame;
        private Material arrowSharedMaterial;

        public int PotionCharges => currentPotionCharges;
        public int MaxPotionCharges => maxPotionCharges;
        public float MultishotCooldownNormalized => multishotSystem != null ? multishotSystem.CooldownNormalized : 0f;
        public float DodgeCooldownNormalized => Mathf.Clamp01(dodgeCooldownRemaining / Mathf.Max(0.05f, GetEffectiveDodgeCooldown()));
        public float PotionCooldownNormalized => Mathf.Clamp01(potionCooldownRemaining / Mathf.Max(0.05f, potionCooldown));

        private void Awake()
        {
            if (playerController == null) playerController = GetComponent<PlayerController>();
            if (playerHealth == null) playerHealth = GetComponent<PlayerHealth>();
            if (playerStats == null) playerStats = GetComponent<PlayerStats>();
            if (multishotSystem == null) multishotSystem = GetComponent<MultishotSystem>();
            if (poolManager == null) poolManager = FindFirstObjectByType<PoolManager>();

            currentPotionCharges = maxPotionCharges;
        }

        private void Start()
        {
            if (poolManager == null && GameManager.Instance != null)
            {
                poolManager = GameManager.Instance.PoolManager;
            }

            if (poolManager != null && !poolManager.HasPool<Arrow>())
            {
                poolManager.RegisterPool(
                    CreateArrowInstance,
                    BalanceConfig.ArrowPoolInitialSize,
                    BalanceConfig.ArrowPoolMaxSize);
            }
        }

        private void Update()
        {
            if (playerHealth != null && playerHealth.IsDead)
            {
                return;
            }

            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Playing)
            {
                wasPlayingLastFrame = false;
                wasFireHeldLastFrame = false;
                return;
            }

            bool justEnteredPlaying = !wasPlayingLastFrame;
            wasPlayingLastFrame = true;

            float dt = Time.deltaTime;
            if (normalCooldownRemaining > 0f) normalCooldownRemaining = Mathf.Max(0f, normalCooldownRemaining - dt);
            if (dodgeCooldownRemaining > 0f) dodgeCooldownRemaining = Mathf.Max(0f, dodgeCooldownRemaining - dt);
            if (potionCooldownRemaining > 0f) potionCooldownRemaining = Mathf.Max(0f, potionCooldownRemaining - dt);
            if (bowDrawAudioCooldown > 0f) bowDrawAudioCooldown = Mathf.Max(0f, bowDrawAudioCooldown - dt);

            if (!justEnteredPlaying)
            {
                HandleDesktopTestInput();
            }

            bool desktopFireHeld = Input.GetKey(KeyCode.J)
                || (Input.GetMouseButton(0) && !IsPointerOverUi());
            bool fireHeld = touchAttackHeld || desktopFireHeld;

            if (fireHeld)
            {
                if (!wasFireHeldLastFrame && bowDrawAudioCooldown <= 0f)
                {
                    AudioManager.PlayBowDraw(0.50f);
                    bowDrawAudioCooldown = 0.75f;
                }

                bool useMouseAim = desktopFireHeld && Input.GetMouseButton(0) && !touchAttackHeld;
                TryFireNormalArrow(useMouseAim);
            }

            wasFireHeldLastFrame = fireHeld;
        }

        /// <summary>
        /// Called by TouchControls when the player holds or releases the Attack button.
        /// </summary>
        public void SetAttackHeld(bool isHeld)
        {
            touchAttackHeld = isHeld;
        }

        /// <summary>
        /// Triggers a Multishot fan cast toward the best available aim direction.
        /// </summary>
        public bool TriggerMultishot(bool preferMouseAim = false)
        {
            if (!CanAct() || multishotSystem == null || poolManager == null)
            {
                return false;
            }

            Vector3 aimDir = ResolveAimDirection(preferMouseAim);
            float effectiveDamage = playerStats != null ? playerStats.EffectiveArrowDamage : normalArrowDamage;
            float effectiveCrit = playerStats != null ? playerStats.EffectiveCritChance : BalanceConfig.CritChance;
            if (!multishotSystem.TryFire(transform.position, aimDir, effectiveDamage, poolManager, effectiveCrit))
            {
                return false;
            }

            // Audio Hook 2: single bow draw + clean stereo pair whoosh (avoids 5-11x overlapping whoosh spam)
            AudioManager.PlayBowDraw(0.60f);
            bowDrawAudioCooldown = 0.75f;
            AudioManager.PlayBowShoot(0.88f);
            AudioManager.PlayArrowWhoosh(0.52f, -0.35f);
            AudioManager.PlayArrowWhoosh(0.52f, 0.35f);
            OnMultishot?.Invoke();

            if (playerController != null)
            {
                playerController.SetAimOverride(aimDir, 0.18f);
            }

            return true;
        }

        /// <summary>
        /// Triggers a dodge roll burst with invulnerability frames.
        /// </summary>
        public bool TriggerDodge()
        {
            if (!CanAct() || dodgeCooldownRemaining > 0f || playerController == null)
            {
                return false;
            }

            Vector3 dodgeDir = playerController.GetMoveOrFacingDirection();
            float baseMoveSpeed = playerStats != null ? playerStats.EffectiveMoveSpeed : BalanceConfig.PlayerMoveSpeed;
            float burstSpeed = baseMoveSpeed * dodgeSpeedMultiplier;
            playerController.StartDodge(dodgeDir, burstSpeed, dodgeDuration);

            if (playerHealth != null)
            {
                playerHealth.GrantInvulnerability(dodgeInvulnDuration);
            }

            dodgeCooldownRemaining = GetEffectiveDodgeCooldown();
            OnDodge?.Invoke();
            return true;
        }

        /// <summary>
        /// Restores potion charges (from loot/boss refills) up to MaxPotionCharges.
        /// </summary>
        public bool AddPotionCharge(int amount = 1)
        {
            if (amount <= 0 || currentPotionCharges >= maxPotionCharges)
            {
                return false;
            }

            currentPotionCharges = Mathf.Min(maxPotionCharges, currentPotionCharges + amount);
            return true;
        }

        private float GetEffectiveDodgeCooldown()
        {
            float scale = playerStats != null ? playerStats.EffectiveCooldownMultiplier : 1f;
            return Mathf.Max(0.5f, dodgeCooldown * scale);
        }

        /// <summary>
        /// Consumes one potion charge to heal the Ranger if missing HP and off cooldown.
        /// </summary>
        public bool TriggerPotion()
        {
            if (!CanAct() || potionCooldownRemaining > 0f || currentPotionCharges <= 0 || playerHealth == null)
            {
                return false;
            }

            if (!playerHealth.Heal(potionHealAmount))
            {
                return false;
            }

            currentPotionCharges--;
            potionCooldownRemaining = potionCooldown;
            playerHealth.GrantInvulnerability(0.55f);
            AudioManager.PlayPotionDrink();
            if (VfxManager.Instance != null)
            {
                VfxManager.Instance.SpawnHealNumber(transform.position + Vector3.up * 1.4f, potionHealAmount);
            }
            OnPotionUsed?.Invoke();
            return true;
        }

        private void HandleDesktopTestInput()
        {
            // Check both GetKeyDown and GetKey (cooldown-gated) so fast key taps are never dropped at low WebGL FPS
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKey(KeyCode.Space)
                || (Input.GetMouseButtonDown(1) && !IsPointerOverUi()))
            {
                TriggerMultishot(true);
            }

            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
            {
                TriggerDodge();
            }

            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKey(KeyCode.Q)
                || Input.GetKeyDown(KeyCode.E) || Input.GetKey(KeyCode.E)
                || Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKey(KeyCode.Alpha1))
            {
                TriggerPotion();
            }
        }

        private void TryFireNormalArrow(bool preferMouseAim)
        {
            if (normalCooldownRemaining > 0f || poolManager == null)
            {
                return;
            }

            Vector3 aimDir = ResolveAimDirection(preferMouseAim);
            Vector3 spawnPos = transform.position + aimDir * BalanceConfig.ArrowSpawnForwardOffset;
            spawnPos.y = BalanceConfig.ArrowSpawnHeight;

            Arrow arrow = poolManager.Get<Arrow>(spawnPos, Quaternion.LookRotation(aimDir, Vector3.up));
            if (arrow == null)
            {
                return;
            }

            float effectiveDamage = playerStats != null ? playerStats.EffectiveArrowDamage : normalArrowDamage;
            float effectiveCrit = playerStats != null ? playerStats.EffectiveCritChance : BalanceConfig.CritChance;
            float effectiveCooldown = playerStats != null ? playerStats.EffectiveAttackCooldown : normalAttackCooldown;

            arrow.Launch(
                spawnPos,
                aimDir,
                normalArrowSpeed,
                effectiveDamage,
                normalArrowPierce,
                normalArrowKnockback,
                normalArrowLifetime,
                poolManager,
                effectiveCrit);

            // Audio Hook 2: subtle bow draw on draw cadence + directional arrow whoosh on release
            if (bowDrawAudioCooldown <= 0f)
            {
                AudioManager.PlayBowDraw(0.42f);
                bowDrawAudioCooldown = 0.85f;
            }

            AudioManager.PlayBowShoot();
            float stereoPan = ComputeAimStereoPan(aimDir);
            AudioManager.PlayArrowWhoosh(0.46f, stereoPan);
            OnNormalShot?.Invoke();

            if (playerController != null)
            {
                playerController.SetAimOverride(aimDir, 0.16f);
            }

            normalCooldownRemaining = Mathf.Max(0.05f, effectiveCooldown);
        }

        private Vector3 ResolveAimDirection(bool preferMouseAim)
        {
            if (preferMouseAim && TryGetMouseWorldDirection(out Vector3 mouseDir))
            {
                MonsterBase assisted = FindBestMonsterInCone(mouseDir, normalAttackRange + 4f, BalanceConfig.MouseAimAssistHalfAngle);
                if (assisted != null)
                {
                    Vector3 toAssisted = assisted.transform.position - transform.position;
                    toAssisted.y = 0f;
                    if (toAssisted.sqrMagnitude > 0.0001f)
                    {
                        return toAssisted.normalized;
                    }
                }

                return mouseDir;
            }

            MonsterBase nearest = FindNearestMonsterInRange(normalAttackRange);
            if (nearest != null)
            {
                Vector3 toTarget = nearest.transform.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.0001f)
                {
                    return toTarget.normalized;
                }
            }

            if (playerController != null)
            {
                Vector3 facing = playerController.FacingDirection;
                facing.y = 0f;
                if (facing.sqrMagnitude > 0.0001f)
                {
                    return facing.normalized;
                }
            }

            return Vector3.forward;
        }

        private MonsterBase FindBestMonsterInCone(Vector3 aimDir, float maxRange, float halfAngleDeg)
        {
            List<MonsterBase> active = MonsterBase.ActiveMonsters;
            if (active.Count == 0)
            {
                return null;
            }

            float minDot = Mathf.Cos(halfAngleDeg * Mathf.Deg2Rad);
            float maxRangeSqr = maxRange * maxRange;
            Vector3 selfPos = transform.position;
            MonsterBase best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < active.Count; i++)
            {
                MonsterBase candidate = active[i];
                if (candidate == null || candidate.IsDead || !candidate.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Vector3 delta = candidate.transform.position - selfPos;
                delta.y = 0f;
                float sqr = delta.sqrMagnitude;
                if (sqr < 0.0001f || sqr > maxRangeSqr)
                {
                    continue;
                }

                float dist = Mathf.Sqrt(sqr);
                float dot = Vector3.Dot(aimDir, delta / dist);
                if (dot < minDot)
                {
                    continue;
                }

                // Prefer monsters tightly aligned with cursor ray, breaking ties by proximity
                float angularPenalty = (1f - dot) * 40f;
                float score = angularPenalty + dist * 0.25f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            return best;
        }

        private MonsterBase FindNearestMonsterInRange(float maxRange)
        {
            List<MonsterBase> active = MonsterBase.ActiveMonsters;
            float bestSqr = maxRange * maxRange;
            MonsterBase best = null;
            Vector3 selfPos = transform.position;

            for (int i = 0; i < active.Count; i++)
            {
                MonsterBase candidate = active[i];
                if (candidate == null || candidate.IsDead || !candidate.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Vector3 delta = candidate.transform.position - selfPos;
                delta.y = 0f;
                float sqr = delta.sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = candidate;
                }
            }

            return best;
        }

        private bool TryGetMouseWorldDirection(out Vector3 direction)
        {
            direction = Vector3.forward;
            Camera cam = Camera.main;
            if (cam == null)
            {
                return false;
            }

            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            // Intersect near monster torso height (0.50m) instead of player capsule center (1.05m)
            // to eliminate the isometric 45-degree NE aim offset when hovering low monsters.
            Plane groundPlane = new Plane(Vector3.up, new Vector3(0f, 0.50f, 0f));
            if (!groundPlane.Raycast(ray, out float enter))
            {
                return false;
            }

            Vector3 hitPoint = ray.GetPoint(enter);
            Vector3 delta = hitPoint - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.01f)
            {
                return false;
            }

            direction = delta.normalized;
            return true;
        }

        private static float ComputeAimStereoPan(Vector3 aimDir)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                return 0f;
            }

            Vector3 camRight = cam.transform.right;
            camRight.y = 0f;
            if (camRight.sqrMagnitude < 0.0001f)
            {
                return 0f;
            }

            return Mathf.Clamp(Vector3.Dot(aimDir, camRight.normalized) * 0.45f, -0.5f, 0.5f);
        }

        private bool CanAct()
        {
            if (playerHealth != null && playerHealth.IsDead)
            {
                return false;
            }

            return GameManager.Instance == null || GameManager.Instance.CurrentState == GameManager.GameState.Playing;
        }

        private static bool IsPointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private Arrow CreateArrowInstance()
        {
            if (arrowPrefab != null)
            {
                return Instantiate(arrowPrefab);
            }

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "ArrowProjectile";
            go.transform.localScale = new Vector3(0.14f, 0.14f, 0.85f);

            Collider primitiveCollider = go.GetComponent<Collider>();
            if (primitiveCollider != null)
            {
                Destroy(primitiveCollider);
            }

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                if (arrowSharedMaterial == null)
                {
                    Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                        ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                        ?? Shader.Find("Standard");
                    if (shader != null)
                    {
                        arrowSharedMaterial = new Material(shader);
                        Color arrowColor = new Color(1f, 0.88f, 0.25f, 1f);
                        arrowSharedMaterial.color = arrowColor;
                        if (arrowSharedMaterial.HasProperty("_BaseColor"))
                        {
                            arrowSharedMaterial.SetColor("_BaseColor", arrowColor);
                        }
                    }
                }

                if (arrowSharedMaterial != null)
                {
                    renderer.sharedMaterial = arrowSharedMaterial;
                }
            }

            return go.AddComponent<Arrow>();
        }
    }
}
