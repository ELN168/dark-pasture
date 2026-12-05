using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Bridges MonsterBoss charge windup and rush states to the Boss Animator without modifying MonsterBoss.cs.
    /// </summary>
    public class BossAnimatorBridge : MonoBehaviour
    {
        private static readonly int IsWindupHash = Animator.StringToHash("IsWindup");
        private static readonly int IsChargingHash = Animator.StringToHash("IsCharging");

        [SerializeField] private MonsterBoss boss;
        [SerializeField] private Animator animator;

        private Vector3 lastPosition;
        private bool hasLastPosition;

        private void Awake()
        {
            if (boss == null) boss = GetComponent<MonsterBoss>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        private void OnEnable()
        {
            hasLastPosition = false;
            lastPosition = transform.position;
        }

        private void LateUpdate()
        {
            if (boss == null || animator == null)
            {
                return;
            }

            Vector3 currentPos = transform.position;
            float dt = Time.deltaTime;
            float xzSpeed = 0f;
            if (hasLastPosition && dt > 0.0001f)
            {
                Vector3 delta = currentPos - lastPosition;
                delta.y = 0f;
                xzSpeed = delta.magnitude / dt;
            }

            lastPosition = currentPos;
            hasLastPosition = true;

            bool isWindup = !boss.IsDead && boss.IsWindingUpCharge;
            bool isCharging = !boss.IsDead && !isWindup && xzSpeed > BalanceConfig.FinalBossSpeed * 1.6f;

            animator.SetBool(IsWindupHash, isWindup);
            animator.SetBool(IsChargingHash, isCharging);
        }
    }
}
