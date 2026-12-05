namespace DarkPasture
{
    /// <summary>
    /// Slow, high-HP, high-damage, knockback-resistant gray-box monster variant.
    /// </summary>
    public class MonsterBrute : MonsterBase
    {
        public override float HitRadius => 1.05f;

        protected override void ApplyVariantDefaults()
        {
            maxHp = BalanceConfig.BruteMaxHp;
            moveSpeed = BalanceConfig.BruteSpeed;
            contactDamage = BalanceConfig.BruteDamage;
            knockbackResistance = BalanceConfig.BruteKnockbackResist;
            attackRange = BalanceConfig.BruteAttackRange;
            attackCooldown = BalanceConfig.BruteAttackCooldown;
            xpReward = BalanceConfig.BruteXpReward;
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
    }
}
