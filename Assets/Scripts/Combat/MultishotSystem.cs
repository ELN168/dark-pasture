using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Fires an evenly spaced fan of piercing pooled arrows toward the player's aim direction.
    /// Arrow counts (5/7/9/11), spread angles, pierce counts, speed, and cooldown come from BalanceConfig.
    /// </summary>
    public class MultishotSystem : MonoBehaviour
    {
        [SerializeField, Range(1, 4)] private int skillLevel = 1;
        [SerializeField] private float arrowSpeed = BalanceConfig.MultishotArrowSpeed;
        [SerializeField] private float damageMultiplier = BalanceConfig.MultishotDamageMultiplier;
        [SerializeField] private float cooldown = BalanceConfig.MultishotCooldown;
        [SerializeField] private float knockbackForce = BalanceConfig.MultishotKnockbackForce;
        [SerializeField] private float arrowLifetime = BalanceConfig.MultishotArrowLifetime;

        private float cooldownRemaining;
        private float cooldownMultiplier = 1f;

        public int SkillLevel => Mathf.Clamp(skillLevel, 1, BalanceConfig.MultishotArrowCounts.Length);
        public int ArrowCount => BalanceConfig.MultishotArrowCounts[SkillLevel - 1];
        public float SpreadAngle => BalanceConfig.MultishotSpreadAngles[SkillLevel - 1];
        public int PierceCount => BalanceConfig.MultishotPierceCounts[SkillLevel - 1];
        public float CooldownDuration => Mathf.Max(0.25f, cooldown * cooldownMultiplier);
        public float CooldownRemaining => Mathf.Max(0f, cooldownRemaining);
        public float CooldownNormalized => CooldownRemaining / CooldownDuration;
        public bool IsReady => cooldownRemaining <= 0f;

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Playing)
            {
                return;
            }

            if (cooldownRemaining > 0f)
            {
                cooldownRemaining = Mathf.Max(0f, cooldownRemaining - Time.deltaTime);
            }
        }

        /// <summary>
        /// Sets the Multishot level (1..4) to scale arrow count (5/7/9/11), spread, and pierce.
        /// </summary>
        public void SetSkillLevel(int level)
        {
            skillLevel = Mathf.Clamp(level, 1, BalanceConfig.MultishotArrowCounts.Length);
        }

        /// <summary>
        /// Scales Multishot cooldown via equipment cooldown reduction (clamped).
        /// </summary>
        public void SetCooldownMultiplier(float multiplier)
        {
            cooldownMultiplier = Mathf.Clamp(multiplier, 0.35f, 1.5f);
        }

        /// <summary>
        /// Attempts to fire a Multishot fan from origin along aimDirection using the shared PoolManager.
        /// </summary>
        public bool TryFire(Vector3 origin, Vector3 aimDirection, float baseArrowDamage, PoolManager pool, float critChanceOverride = -1f)
        {
            if (!IsReady || pool == null)
            {
                return false;
            }

            Vector3 flatAim = new Vector3(aimDirection.x, 0f, aimDirection.z);
            if (flatAim.sqrMagnitude < 0.0001f)
            {
                flatAim = Vector3.forward;
            }
            flatAim.Normalize();

            int count = ArrowCount;
            float totalSpread = SpreadAngle;
            int pierce = PierceCount;
            float perArrowDamage = baseArrowDamage * damageMultiplier;

            float startAngle = count > 1 ? -totalSpread * 0.5f : 0f;
            float stepAngle = count > 1 ? totalSpread / (count - 1) : 0f;

            for (int i = 0; i < count; i++)
            {
                float angle = startAngle + stepAngle * i;
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * flatAim;
                Vector3 spawnPos = origin + dir * BalanceConfig.ArrowSpawnForwardOffset;
                spawnPos.y = BalanceConfig.ArrowSpawnHeight;

                Arrow arrow = pool.Get<Arrow>(spawnPos, Quaternion.LookRotation(dir, Vector3.up));
                if (arrow == null)
                {
                    break;
                }

                arrow.Launch(
                    spawnPos,
                    dir,
                    arrowSpeed,
                    perArrowDamage,
                    pierce,
                    knockbackForce,
                    arrowLifetime,
                    pool,
                    critChanceOverride,
                    isMultishot: true);
            }

            if (VfxManager.Instance != null)
            {
                Vector3 muzzlePos = origin + flatAim * BalanceConfig.ArrowSpawnForwardOffset;
                muzzlePos.y = BalanceConfig.ArrowSpawnHeight;
                VfxManager.Instance.EmitMultishotBurst(muzzlePos, flatAim);
            }

            cooldownRemaining = CooldownDuration;
            return true;
        }
    }
}
