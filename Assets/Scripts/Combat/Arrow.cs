using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Pooled straight-line arrow projectile with configurable pierce count and lifetime.
    /// Zero allocations during flight or hit detection.
    /// </summary>
    public class Arrow : MonoBehaviour
    {
        private const int MaxOverlapResults = 16;
        private const int MaxTrackedHits = 16;

        [SerializeField] private float hitRadius = BalanceConfig.ArrowHitRadius;
        [SerializeField] private LayerMask monsterLayerMask = ~0;

        private readonly Collider[] overlapBuffer = new Collider[MaxOverlapResults];
        private readonly int[] hitInstanceIds = new int[MaxTrackedHits];

        private PoolManager poolManager;
        private ArrowTrailVfx trailVfx;
        private Vector3 moveDirection;
        private float flightSpeed;
        private float baseDamage;
        private float critChance = BalanceConfig.CritChance;
        private float knockbackForce;
        private int remainingPierce;
        private float remainingLifetime;
        private int hitCount;
        private bool isLaunched;

        private void Awake()
        {
            EnsureTrailVfx();
        }

        /// <summary>
        /// Initializes and fires this pooled arrow along a flat XZ straight-line path.
        /// </summary>
        public void Launch(
            Vector3 origin,
            Vector3 direction,
            float speed,
            float damage,
            int pierceCount,
            float knockback,
            float lifetime,
            PoolManager pool,
            float critChanceOverride = -1f)
        {
            Vector3 flatDir = new Vector3(direction.x, 0f, direction.z);
            if (flatDir.sqrMagnitude < 0.0001f)
            {
                flatDir = Vector3.forward;
            }
            flatDir.Normalize();

            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(flatDir, Vector3.up));

            moveDirection = flatDir;
            flightSpeed = speed;
            baseDamage = damage;
            critChance = critChanceOverride >= 0f ? critChanceOverride : BalanceConfig.CritChance;
            knockbackForce = knockback;
            remainingPierce = Mathf.Max(1, pierceCount);
            remainingLifetime = lifetime;
            poolManager = pool;
            hitCount = 0;
            isLaunched = true;

            EnsureTrailVfx();
            if (trailVfx != null)
            {
                trailVfx.OnArrowLaunched();
            }
        }

        private void OnDisable()
        {
            isLaunched = false;
            hitCount = 0;
            if (trailVfx != null)
            {
                trailVfx.OnArrowReleased();
            }
        }

        private void EnsureTrailVfx()
        {
            if (trailVfx == null)
            {
                trailVfx = GetComponent<ArrowTrailVfx>() ?? gameObject.AddComponent<ArrowTrailVfx>();
            }
        }

        private void Update()
        {
            if (!isLaunched)
            {
                return;
            }

            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Playing)
            {
                return;
            }

            float dt = Time.deltaTime;
            transform.position += moveDirection * (flightSpeed * dt);
            remainingLifetime -= dt;

            if (remainingLifetime <= 0f || IsOutOfArenaBounds())
            {
                ReleaseSelf();
                return;
            }

            CheckHits();
        }

        private void CheckHits()
        {
            int count = Physics.OverlapSphereNonAlloc(
                transform.position,
                hitRadius,
                overlapBuffer,
                monsterLayerMask.value,
                QueryTriggerInteraction.Collide);

            for (int i = 0; i < count; i++)
            {
                Collider col = overlapBuffer[i];
                if (col == null)
                {
                    continue;
                }

                MonsterBase monster = col.GetComponentInParent<MonsterBase>();
                if (monster == null || monster.IsDead)
                {
                    continue;
                }

                int id = monster.GetInstanceID();
                if (HasAlreadyHit(id))
                {
                    continue;
                }

                RecordHit(id);
                float dealt = DamageSystem.ApplyDamage(monster, baseDamage, moveDirection, knockbackForce, critChance);
                if (dealt > 0f)
                {
                    AudioManager.PlayArrowHit();
                }

                remainingPierce--;
                if (remainingPierce <= 0)
                {
                    ReleaseSelf();
                    return;
                }
            }
        }

        private bool HasAlreadyHit(int instanceId)
        {
            for (int i = 0; i < hitCount; i++)
            {
                if (hitInstanceIds[i] == instanceId)
                {
                    return true;
                }
            }

            return false;
        }

        private void RecordHit(int instanceId)
        {
            if (hitCount < MaxTrackedHits)
            {
                hitInstanceIds[hitCount] = instanceId;
                hitCount++;
            }
        }

        private bool IsOutOfArenaBounds()
        {
            Vector3 pos = transform.position;
            return Mathf.Abs(pos.x) > BalanceConfig.MapHalfWidth + 1f
                || Mathf.Abs(pos.z) > BalanceConfig.MapHalfDepth + 1f;
        }

        private void ReleaseSelf()
        {
            isLaunched = false;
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
