namespace DarkPasture
{
    /// <summary>
    /// Fast, low-HP, low-damage gray-box monster variant.
    /// </summary>
    public class MonsterSkitter : MonsterBase
    {
        public override float HitRadius => 0.62f;

        protected override void ApplyVariantDefaults()
        {
            maxHp = BalanceConfig.SkitterMaxHp;
            moveSpeed = BalanceConfig.SkitterSpeed;
            contactDamage = BalanceConfig.SkitterDamage;
            knockbackResistance = BalanceConfig.SkitterKnockbackResist;
            attackRange = BalanceConfig.SkitterAttackRange;
            attackCooldown = BalanceConfig.SkitterAttackCooldown;
            xpReward = BalanceConfig.SkitterXpReward;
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
