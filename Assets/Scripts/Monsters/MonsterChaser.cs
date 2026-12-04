namespace DarkPasture
{
    /// <summary>
    /// Balanced gray-box monster variant.
    /// </summary>
    public class MonsterChaser : MonsterBase
    {
        protected override void ApplyVariantDefaults()
        {
            maxHp = BalanceConfig.ChaserMaxHp;
            moveSpeed = BalanceConfig.ChaserSpeed;
            contactDamage = BalanceConfig.ChaserDamage;
            knockbackResistance = BalanceConfig.ChaserKnockbackResist;
            attackRange = BalanceConfig.ChaserAttackRange;
            attackCooldown = BalanceConfig.ChaserAttackCooldown;
            xpReward = BalanceConfig.ChaserXpReward;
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
