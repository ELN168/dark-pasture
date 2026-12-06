using System;
using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Phase 3 Elite / Mini-Boss ("Thornback Vanguard" / "Thornback Bull") built on MonsterBase.
    /// Features distinct gray-box bull horns/crest, telegraphed charge rush, Boss HP bar events,
    /// and guaranteed higher-rarity loot burst on defeat.
    /// </summary>
    public class MonsterBoss : MonsterBase
    {
        private enum BossActionState
        {
            Chasing,
            ChargeWindup,
            Charging
        }

        public static MonsterBoss ActiveBoss { get; private set; }
        public static event Action<MonsterBoss> OnBossSpawned;
        public static event Action<MonsterBoss> OnBossDamaged;
        public static event Action<MonsterBoss> OnBossDefeated;
        public static event Action<MonsterBoss> OnBossChargeWindup;

        private static readonly Color WindupFlashColor = new Color(1.0f, 0.72f, 0.16f, 1f);
        private static readonly Color ChargeGlowColor = new Color(1.0f, 0.28f, 0.12f, 1f);

        private BossActionState actionState = BossActionState.Chasing;
        private float chargeCooldownTimer;
        private float stateTimer;
        private Vector3 lockedChargeDir;
        private bool chargeHitPlayerThisRush;

        public bool IsFinalBoss { get; private set; }
        public string DisplayTitle { get; private set; } = "THORNBACK BULL";
        public bool IsWindingUpCharge => actionState == BossActionState.ChargeWindup;
        public override float HitRadius => IsFinalBoss ? 1.50f : 1.25f;

        /// <summary>
        /// Configures this pooled boss as either the Mid-Run Elite Vanguard or the Final Boss Bull.
        /// Call right after OnSpawned.
        /// </summary>
        public void ConfigureBoss(bool finalBoss, string title, float hpMult, float dmgMult, float xpMult)
        {
            IsFinalBoss = finalBoss;
            DisplayTitle = string.IsNullOrEmpty(title)
                ? (finalBoss ? "THORNBACK BULL" : "THORNBACK VANGUARD")
                : title;

            Vector3 targetScale = finalBoss ? BalanceConfig.FinalBossScale : BalanceConfig.EliteBossScale;
            transform.localScale = targetScale;

            Vector3 pos = transform.position;
            pos.y = targetScale.y * 0.5f;
            transform.position = pos;

            ApplyBossStats(finalBoss);
            ResetHpToMax();
            ApplyWaveScaling(hpMult, dmgMult, xpMult);

            actionState = BossActionState.Chasing;
            chargeCooldownTimer = BalanceConfig.BossChargeCooldown * 0.65f;
            stateTimer = 0f;
            chargeHitPlayerThisRush = false;

            ActiveBoss = this;
            OnBossSpawned?.Invoke(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (ActiveBoss == this)
            {
                ActiveBoss = null;
            }
        }

        protected override void ApplyVariantDefaults()
        {
            ApplyBossStats(IsFinalBoss);
        }

        private void ApplyBossStats(bool finalBoss)
        {
            if (finalBoss)
            {
                maxHp = BalanceConfig.FinalBossMaxHp;
                moveSpeed = BalanceConfig.FinalBossSpeed;
                contactDamage = BalanceConfig.FinalBossDamage;
                knockbackResistance = BalanceConfig.FinalBossKnockbackResist;
                attackRange = BalanceConfig.FinalBossAttackRange;
                attackCooldown = BalanceConfig.FinalBossAttackCooldown;
                xpReward = BalanceConfig.FinalBossXpReward;
            }
            else
            {
                maxHp = BalanceConfig.EliteBossMaxHp;
                moveSpeed = BalanceConfig.EliteBossSpeed;
                contactDamage = BalanceConfig.EliteBossDamage;
                knockbackResistance = BalanceConfig.EliteBossKnockbackResist;
                attackRange = BalanceConfig.EliteBossAttackRange;
                attackCooldown = BalanceConfig.EliteBossAttackCooldown;
                xpReward = BalanceConfig.EliteBossXpReward;
            }
        }

        protected override void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Playing)
            {
                return;
            }

            if (IsDissolving)
            {
                StepDeathDissolve(Time.deltaTime);
                return;
            }

            if (IsDead)
            {
                return;
            }

            float dt = Time.deltaTime;

            if (actionState == BossActionState.Chasing)
            {
                base.Update();

                chargeCooldownTimer -= dt;
                if (chargeCooldownTimer <= 0f && CanStartCharge())
                {
                    BeginChargeWindup();
                }
            }
            else if (actionState == BossActionState.ChargeWindup)
            {
                UpdateChargeWindup(dt);
            }
            else if (actionState == BossActionState.Charging)
            {
                UpdateChargeRush(dt);
            }
        }

        public override void TakeDamage(float amount, Vector3 knockbackDirection, float knockbackForce)
        {
            base.TakeDamage(amount, knockbackDirection, knockbackForce);
            if (!IsDead)
            {
                OnBossDamaged?.Invoke(this);
            }
        }

        protected override void Die()
        {
            if (IsDead)
            {
                return;
            }

            Vector3 deathPos = transform.position;
            bool wasFinal = IsFinalBoss;

            if (ActiveBoss == this)
            {
                ActiveBoss = null;
            }

            if (LootManager.Instance != null)
            {
                LootManager.Instance.SpawnBossLootBurst(deathPos, wasFinal);
            }

            OnBossDefeated?.Invoke(this);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.NotifyBossDefeated(wasFinal);
            }

            base.Die();
        }

        protected override void ReleaseToPool()
        {
            if (poolManager != null)
            {
                poolManager.Release(this);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private bool CanStartCharge()
        {
            if (playerTarget == null || (playerHealth != null && playerHealth.IsDead))
            {
                return false;
            }

            Vector3 delta = playerTarget.position - transform.position;
            delta.y = 0f;
            float distSqr = delta.sqrMagnitude;
            float minR = BalanceConfig.BossChargeMinRange;
            float maxR = BalanceConfig.BossChargeMaxRange;
            return distSqr >= minR * minR && distSqr <= maxR * maxR;
        }

        private void BeginChargeWindup()
        {
            actionState = BossActionState.ChargeWindup;
            stateTimer = BalanceConfig.BossChargeWindupDuration;
            chargeHitPlayerThisRush = false;

            Vector3 toPlayer = playerTarget.position - transform.position;
            toPlayer.y = 0f;
            lockedChargeDir = toPlayer.sqrMagnitude > 0.001f ? toPlayer.normalized : transform.forward;
            transform.rotation = Quaternion.LookRotation(lockedChargeDir, Vector3.up);
            OnBossChargeWindup?.Invoke(this);
        }

        private void UpdateChargeWindup(float dt)
        {
            stateTimer -= dt;

            // Track player slightly during early windup, then lock direction for fair dodging
            if (stateTimer > BalanceConfig.BossChargeWindupDuration * 0.45f && playerTarget != null)
            {
                Vector3 toPlayer = playerTarget.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.001f)
                {
                    lockedChargeDir = toPlayer.normalized;
                    transform.rotation = Quaternion.LookRotation(lockedChargeDir, Vector3.up);
                }
            }

            // Telegraph pulse between base color and bright amber
            float pulse = Mathf.PingPong(Time.time * 14f, 1f);
            SetTint(Color.Lerp(DefaultColor, WindupFlashColor, pulse));

            if (stateTimer <= 0f)
            {
                actionState = BossActionState.Charging;
                stateTimer = BalanceConfig.BossChargeDuration;
                SetTint(ChargeGlowColor);
            }
        }

        private void UpdateChargeRush(float dt)
        {
            stateTimer -= dt;

            float rushSpeed = moveSpeed * BalanceConfig.BossChargeSpeedMultiplier;
            Vector3 nextPos = transform.position + lockedChargeDir * (rushSpeed * dt);
            float limitX = Mathf.Max(1f, BalanceConfig.MapHalfWidth - 1.2f);
            float limitZ = Mathf.Max(1f, BalanceConfig.MapHalfDepth - 1.2f);
            nextPos.x = Mathf.Clamp(nextPos.x, -limitX, limitX);
            nextPos.z = Mathf.Clamp(nextPos.z, -limitZ, limitZ);
            transform.position = nextPos;

            if (!chargeHitPlayerThisRush && playerTarget != null && playerHealth != null && !playerHealth.IsDead)
            {
                Vector3 toPlayer = playerTarget.position - transform.position;
                toPlayer.y = 0f;
                float hitR = BalanceConfig.BossChargeHitRadius;
                if (toPlayer.sqrMagnitude <= hitR * hitR)
                {
                    chargeHitPlayerThisRush = true;
                    playerHealth.TakeDamage(contactDamage * BalanceConfig.BossChargeDamageMultiplier);
                }
            }

            if (stateTimer <= 0f)
            {
                actionState = BossActionState.Chasing;
                chargeCooldownTimer = BalanceConfig.BossChargeCooldown;
                SetTint(DefaultColor);
            }
        }
    }
}
