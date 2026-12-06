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
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private static readonly int DieHash = Animator.StringToHash("Die");
        private static readonly int IsDeadHash = Animator.StringToHash("IsDead");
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

        [Header("3D Visuals & Animation")]
        [SerializeField] private float deathAnimDuration = 0f;

        protected PoolManager poolManager;
        protected Transform playerTarget;
        protected PlayerHealth playerHealth;

        private Collider cachedCollider;
        private Animator cachedAnimator;
        private HitFlashVfx hitFlashVfx;
        private Color defaultColor = Color.gray;
        private float currentHp;
        private float attackCooldownRemaining;
        private Vector3 lastFramePosition;
        private Vector3 knockbackVelocity;

        private bool isDissolving;
        private float dissolveElapsed;
        private float dissolveDuration;
        private Vector3 preDeathScale = Vector3.one;
        private float preDeathY;

        public bool IsDead { get; private set; }
        public bool IsDissolving => isDissolving;
        public float CurrentHp => currentHp;
        public float MaxHp => Mathf.Max(1f, maxHp);
        public float HealthNormalized => Mathf.Clamp01(currentHp / MaxHp);
        public Color VariantColor => defaultColor;
        public virtual float HitRadius => 0.72f;
        protected Color DefaultColor => defaultColor;

        protected virtual void Awake()
        {
            cachedCollider = GetComponent<Collider>();
            cachedAnimator = GetComponentInChildren<Animator>();
            hitFlashVfx = GetComponent<HitFlashVfx>() ?? gameObject.AddComponent<HitFlashVfx>();
            preDeathScale = transform.localScale;
            ApplyVariantDefaults();
        }

        /// <summary>
        /// Initializes stats and references whenever retrieved from the object pool.
        /// </summary>
        public virtual void OnSpawned(Transform target, PlayerHealth targetHealth, PoolManager pool, Color variantColor)
        {
            if (isDissolving)
            {
                isDissolving = false;
                transform.localScale = preDeathScale;
            }

            ApplyVariantDefaults();
            playerTarget = target;
            playerHealth = targetHealth;
            poolManager = pool;
            defaultColor = variantColor;

            currentHp = maxHp;
            IsDead = false;
            attackCooldownRemaining = 0f;
            knockbackVelocity = Vector3.zero;
            preDeathScale = transform.localScale;
            lastFramePosition = transform.position;

            if (cachedCollider == null)
            {
                cachedCollider = GetComponent<Collider>();
            }

            if (cachedCollider != null)
            {
                cachedCollider.enabled = true;
            }

            if (cachedAnimator == null)
            {
                cachedAnimator = GetComponentInChildren<Animator>();
            }

            if (cachedAnimator != null)
            {
                cachedAnimator.Rebind();
                cachedAnimator.Update(0f);
                cachedAnimator.SetBool(IsDeadHash, false);
                cachedAnimator.SetFloat(SpeedHash, 0f);
            }

            if (hitFlashVfx == null)
            {
                hitFlashVfx = GetComponent<HitFlashVfx>() ?? gameObject.AddComponent<HitFlashVfx>();
            }

            hitFlashVfx.RefreshRenderers();
            hitFlashVfx.SetBaseTint(defaultColor);
            hitFlashVfx.ResetToBaseTint();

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
            if (isDissolving)
            {
                isDissolving = false;
                transform.localScale = preDeathScale;
            }
        }

        protected virtual void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Playing)
            {
                return;
            }

            float dt = Time.deltaTime;

            if (isDissolving)
            {
                StepDeathDissolve(dt);
                return;
            }

            if (IsDead)
            {
                return;
            }

            UpdateHitFlash(dt);

            if (attackCooldownRemaining > 0f)
            {
                attackCooldownRemaining = Mathf.Max(0f, attackCooldownRemaining - dt);
            }

            UpdateMovementAndAttack(dt);
        }

        protected virtual void LateUpdate()
        {
            if (IsDead || cachedAnimator == null)
            {
                lastFramePosition = transform.position;
                return;
            }

            float dt = Time.deltaTime;
            if (dt > 0.0001f)
            {
                Vector3 delta = transform.position - lastFramePosition;
                delta.y = 0f;
                float horizSpeed = delta.magnitude / dt;
                float normSpeed = horizSpeed / Mathf.Max(0.1f, moveSpeed);
                cachedAnimator.SetFloat(SpeedHash, Mathf.Clamp(normSpeed, 0f, 2f));
            }

            lastFramePosition = transform.position;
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
            if (hitFlashVfx != null)
            {
                hitFlashVfx.TriggerFlash(hitFlashDuration);
            }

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
            else if (cachedAnimator != null)
            {
                cachedAnimator.SetTrigger(HitHash);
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

            if (cachedCollider != null)
            {
                cachedCollider.enabled = false;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterKill(xpReward);
            }

            OnMonsterDied?.Invoke(this);

            // Start death animation + shrink/fade dissolve instead of vanishing instantaneously
            preDeathScale = transform.localScale;
            preDeathY = transform.position.y;
            bool hasDeathClip = cachedAnimator != null && deathAnimDuration > 0f;
            dissolveDuration = hasDeathClip
                ? deathAnimDuration
                : (this is MonsterBoss ? 0.48f : 0.32f);
            dissolveElapsed = 0f;
            isDissolving = true;

            if (cachedAnimator != null)
            {
                cachedAnimator.SetBool(IsDeadHash, true);
                cachedAnimator.SetTrigger(DieHash);
            }

            StepDeathDissolve(0f);
        }

        /// <summary>
        /// Steps the monster death shrink/fade dissolve animation and releases to pool upon completion.
        /// </summary>
        public void StepDeathDissolve(float dt)
        {
            if (!isDissolving)
            {
                return;
            }

            dissolveElapsed += dt;
            float t = Mathf.Clamp01(dissolveElapsed / Mathf.Max(0.05f, dissolveDuration));
            bool hasDeathClip = cachedAnimator != null && deathAnimDuration > 0f;

            float scaleFactor;
            if (hasDeathClip)
            {
                // Play full skeletal/monster collapse before quick shrink at the end
                float shrinkT = Mathf.Clamp01((t - 0.72f) / 0.28f);
                scaleFactor = Mathf.Lerp(1.0f, 0.05f, shrinkT * shrinkT);
                transform.localScale = preDeathScale * scaleFactor;
            }
            else
            {
                // Brief pop out (0..15%) followed by smooth ease-in shrink toward zero
                scaleFactor = t < 0.15f
                    ? Mathf.Lerp(1.0f, 1.12f, t / 0.15f)
                    : Mathf.Lerp(1.12f, 0.02f, ((t - 0.15f) / 0.85f) * ((t - 0.15f) / 0.85f));
                transform.localScale = preDeathScale * scaleFactor;

                Vector3 pos = transform.position;
                pos.y = Mathf.Lerp(preDeathY, 0.05f, t);
                transform.position = pos;
            }

            if (hitFlashVfx != null)
            {
                // Preserve crisp white hit flash for the first 0.12s of a killing blow so 1-shot kills still flash white
                if (dissolveElapsed < 0.12f)
                {
                    hitFlashVfx.TriggerFlash(0.12f - dissolveElapsed);
                }
                else
                {
                    float fadeT = hasDeathClip ? Mathf.Clamp01((t - 0.70f) / 0.30f) : t;
                    Color ember = Color.Lerp(Color.white, defaultColor * 0.35f, Mathf.Clamp01(fadeT * 1.4f));
                    ember.a = Mathf.Clamp01(1f - fadeT);
                    Color emission = hasDeathClip
                        ? Color.black
                        : Color.Lerp(new Color(0.95f, 0.55f, 0.20f, 1f), Color.black, t);
                    hitFlashVfx.ApplyDissolveColor(ember, emission);
                }
            }

            if (t >= 1f)
            {
                isDissolving = false;
                transform.localScale = preDeathScale;
                if (hitFlashVfx != null)
                {
                    hitFlashVfx.ResetToBaseTint();
                }

                ReleaseToPool();
            }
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
            if (cachedAnimator != null)
            {
                cachedAnimator.SetTrigger(AttackHash);
            }
        }

        private void UpdateHitFlash(float dt)
        {
            if (hitFlashVfx != null)
            {
                hitFlashVfx.TickFlash(dt);
            }
        }

        protected void SetTint(Color color)
        {
            if (hitFlashVfx != null)
            {
                hitFlashVfx.SetBaseTint(color);
            }
        }
    }
}
