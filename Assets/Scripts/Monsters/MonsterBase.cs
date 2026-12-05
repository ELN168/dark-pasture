using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Abstract base class for Phase 1 gray-box monsters.
    /// Handles straight-line chasing, contact attacks, knockback, MaterialPropertyBlock hit-flash, and pooling.
    /// </summary>
    public abstract class MonsterBase : MonoBehaviour
    {
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");

        /// <summary>
        /// Zero-allocation list of currently active, living monsters for auto-aim queries.
        /// </summary>
        public static readonly List<MonsterBase> ActiveMonsters = new List<MonsterBase>(64);

        /// <summary>
        /// Fired whenever any monster dies (used by Phase 3 LootManager).
        /// </summary>
        public static event Action<MonsterBase> OnMonsterDied;

        [Header("Base Stats")]
        [SerializeField] protected float maxHp = BalanceConfig.ChaserMaxHp;
        [SerializeField] protected float moveSpeed = BalanceConfig.ChaserSpeed;
        [SerializeField] protected float contactDamage = BalanceConfig.ChaserDamage;
        [SerializeField, Range(0f, 1f)] protected float knockbackResistance = BalanceConfig.ChaserKnockbackResist;
        [SerializeField] protected float attackRange = BalanceConfig.ChaserAttackRange;
        [SerializeField] protected float attackCooldown = BalanceConfig.ChaserAttackCooldown;
        [SerializeField] protected int xpReward = BalanceConfig.ChaserXpReward;

        [Header("Feedback & Physics")]
        [SerializeField] protected float hitFlashDuration = BalanceConfig.MonsterHitFlashDuration;
        [SerializeField] protected float knockbackDecay = BalanceConfig.MonsterKnockbackDecay;

        protected PoolManager poolManager;
        protected Transform playerTarget;
        protected PlayerHealth playerHealth;

        private Renderer cachedRenderer;
        private MaterialPropertyBlock propertyBlock;
        private Color defaultColor = Color.gray;
        private float currentHp;
        private float attackCooldownRemaining;
        private float flashRemaining;
        private Vector3 knockbackVelocity;

        public bool IsDead { get; private set; }
        public float CurrentHp => currentHp;
        public float MaxHp => Mathf.Max(1f, maxHp);
        public float HealthNormalized => Mathf.Clamp01(currentHp / MaxHp);
        protected Color DefaultColor => defaultColor;

        protected virtual void Awake()
        {
            cachedRenderer = GetComponentInChildren<Renderer>();
            propertyBlock = new MaterialPropertyBlock();
            ApplyVariantDefaults();
        }

        /// <summary>
        /// Initializes stats and references whenever retrieved from the object pool.
        /// </summary>
        public virtual void OnSpawned(Transform target, PlayerHealth targetHealth, PoolManager pool, Color variantColor)
        {
            ApplyVariantDefaults();
            playerTarget = target;
            playerHealth = targetHealth;
            poolManager = pool;
            defaultColor = variantColor;

            currentHp = maxHp;
            IsDead = false;
            attackCooldownRemaining = 0f;
            flashRemaining = 0f;
            knockbackVelocity = Vector3.zero;

            SetTint(defaultColor);

            if (!ActiveMonsters.Contains(this))
            {
                ActiveMonsters.Add(this);
            }
        }

        /// <summary>
        /// Applies Phase 3 wave/tier scaling multipliers after spawn without mutating BalanceConfig defaults.
        /// </summary>
        public void ApplyWaveScaling(float hpMult, float damageMult, float xpMult)
        {
            if (hpMult > 0f && !Mathf.Approximately(hpMult, 1f))
            {
                maxHp *= hpMult;
                currentHp = maxHp;
            }

            if (damageMult > 0f && !Mathf.Approximately(damageMult, 1f))
            {
                contactDamage *= damageMult;
            }

            if (xpMult > 0f && !Mathf.Approximately(xpMult, 1f))
            {
                xpReward = Mathf.Max(1, Mathf.RoundToInt(xpReward * xpMult));
            }
        }

        protected void ResetHpToMax()
        {
            currentHp = maxHp;
        }

        protected virtual void OnDisable()
        {
            ActiveMonsters.Remove(this);
        }

        protected virtual void Update()
        {
            if (IsDead)
            {
                return;
            }

            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Playing)
            {
                return;
            }

            float dt = Time.deltaTime;
            UpdateHitFlash(dt);

            if (attackCooldownRemaining > 0f)
            {
                attackCooldownRemaining = Mathf.Max(0f, attackCooldownRemaining - dt);
            }

            UpdateMovementAndAttack(dt);
        }

        /// <summary>
        /// Applies incoming damage, directional knockback, and a white flash-on-hit.
        /// </summary>
        public virtual void TakeDamage(float amount, Vector3 knockbackDirection, float knockbackForce)
        {
            if (IsDead || amount <= 0f)
            {
                return;
            }

            currentHp -= amount;
            flashRemaining = hitFlashDuration;
            SetTint(Color.white);

            float effectiveImpulse = knockbackForce * (1f - Mathf.Clamp01(knockbackResistance));
            if (effectiveImpulse > 0f && knockbackDirection.sqrMagnitude > 0.0001f)
            {
                Vector3 flatDir = new Vector3(knockbackDirection.x, 0f, knockbackDirection.z).normalized;
                knockbackVelocity += flatDir * effectiveImpulse;
            }

            if (currentHp <= 0f)
            {
                Die();
            }
        }

        protected abstract void ApplyVariantDefaults();
        protected abstract void ReleaseToPool();

        protected virtual void Die()
        {
            if (IsDead)
            {
                return;
            }

            IsDead = true;
            ActiveMonsters.Remove(this);
            SetTint(defaultColor);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterKill(xpReward);
            }

            OnMonsterDied?.Invoke(this);
            ReleaseToPool();
        }

        private void UpdateMovementAndAttack(float dt)
        {
            Vector3 totalStep = Vector3.zero;

            if (knockbackVelocity.sqrMagnitude > 0.001f)
            {
                totalStep += knockbackVelocity * dt;
                knockbackVelocity *= Mathf.Exp(-knockbackDecay * dt);
            }
            else
            {
                knockbackVelocity = Vector3.zero;
            }

            if (playerTarget != null && (playerHealth == null || !playerHealth.IsDead))
            {
                Vector3 toPlayer = playerTarget.position - transform.position;
                toPlayer.y = 0f;
                float sqrDist = toPlayer.sqrMagnitude;
                float attackRangeSqr = attackRange * attackRange;

                if (sqrDist > attackRangeSqr * 0.64f)
                {
                    Vector3 chaseDir = toPlayer.normalized;
                    totalStep += chaseDir * (moveSpeed * dt);
                    transform.rotation = Quaternion.LookRotation(chaseDir, Vector3.up);
                }

                if (sqrDist <= attackRangeSqr && attackCooldownRemaining <= 0f)
                {
                    TryAttackPlayer();
                }
            }

            if (totalStep.sqrMagnitude > 0f)
            {
                Vector3 nextPos = transform.position + totalStep;
                float limitX = Mathf.Max(1f, BalanceConfig.MapHalfWidth - 0.8f);
                float limitZ = Mathf.Max(1f, BalanceConfig.MapHalfDepth - 0.8f);
                nextPos.x = Mathf.Clamp(nextPos.x, -limitX, limitX);
                nextPos.z = Mathf.Clamp(nextPos.z, -limitZ, limitZ);
                transform.position = nextPos;
            }
        }

        private void TryAttackPlayer()
        {
            if (playerHealth == null || playerHealth.IsDead)
            {
                return;
            }

            playerHealth.TakeDamage(contactDamage);
            attackCooldownRemaining = Mathf.Max(0.1f, attackCooldown);
        }

        private void UpdateHitFlash(float dt)
        {
            if (flashRemaining <= 0f)
            {
                return;
            }

            flashRemaining -= dt;
            if (flashRemaining <= 0f)
            {
                flashRemaining = 0f;
                SetTint(defaultColor);
            }
        }

        protected void SetTint(Color color)
        {
            if (cachedRenderer == null)
            {
                return;
            }

            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }

            cachedRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(BaseColorPropId, color);
            propertyBlock.SetColor(ColorPropId, color);
            cachedRenderer.SetPropertyBlock(propertyBlock);
        }
    }
}
