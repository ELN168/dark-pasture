using System.Collections.Generic;
using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Pooled straight-line arrow projectile with configurable pierce count and lifetime.
    /// Uses zero-allocation 2D XZ swept segment-vs-circle hit detection against MonsterBase.ActiveMonsters
    /// so arrows never miss low monsters (e.g., spiders), never tunnel at low WebGL FPS, and never suffer
    /// from PhysX static collider sync lag.
    /// </summary>
    public class Arrow : MonoBehaviour
    {
        private const int MaxTrackedHits = 16;
        private const int MaxFrameCandidates = 16;

        [SerializeField] private float hitRadius = BalanceConfig.ArrowHitRadius;

        private readonly int[] hitInstanceIds = new int[MaxTrackedHits];
        private readonly MonsterBase[] candidateMonsters = new MonsterBase[MaxFrameCandidates];
        private readonly float[] candidateParamT = new float[MaxFrameCandidates];

        private PoolManager poolManager;
        private ArrowTrailVfx trailVfx;
        private Renderer[] arrowRenderers;
        private Material[][] defaultArrowMaterials;
        private Vector3 defaultScale = Vector3.one;
        private bool visualsCached;
        private Vector3 moveDirection;
        private Vector3 previousPosition;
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
            CacheArrowVisuals();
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
            float critChanceOverride = -1f,
            bool isMultishot = false)
        {
            Vector3 flatDir = new Vector3(direction.x, 0f, direction.z);
            if (flatDir.sqrMagnitude < 0.0001f)
            {
                flatDir = Vector3.forward;
            }
            flatDir.Normalize();

            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(flatDir, Vector3.up));

            moveDirection = flatDir;
            // Start the first sweep from the Ranger's body so monsters in melee range are never skipped
            previousPosition = origin - flatDir * BalanceConfig.ArrowSpawnForwardOffset;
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
            ApplyArrowStyle(isMultishot);
            if (trailVfx != null)
            {
                trailVfx.OnArrowLaunched(isMultishot);
            }
        }

        private void CacheArrowVisuals()
        {
            if (visualsCached)
            {
                return;
            }

            visualsCached = true;
            defaultScale = transform.localScale;
            arrowRenderers = GetComponentsInChildren<Renderer>(true);
            if (arrowRenderers != null && arrowRenderers.Length > 0)
            {
                defaultArrowMaterials = new Material[arrowRenderers.Length][];
                for (int i = 0; i < arrowRenderers.Length; i++)
                {
                    if (arrowRenderers[i] != null && !(arrowRenderers[i] is TrailRenderer))
                    {
                        defaultArrowMaterials[i] = arrowRenderers[i].sharedMaterials;
                    }
                }
            }
        }

        private void ApplyArrowStyle(bool isMultishot)
        {
            CacheArrowVisuals();
            transform.localScale = isMultishot ? defaultScale * 1.45f : defaultScale;

            if (arrowRenderers == null || defaultArrowMaterials == null)
            {
                return;
            }

            Material multiMat = isMultishot ? VfxShaders.GetMultishotBoltMaterial() : null;
            for (int i = 0; i < arrowRenderers.Length; i++)
            {
                Renderer r = arrowRenderers[i];
                if (r == null || r is TrailRenderer)
                {
                    continue;
                }

                if (isMultishot && multiMat != null)
                {
                    r.sharedMaterial = multiMat;
                }
                else if (defaultArrowMaterials[i] != null)
                {
                    r.sharedMaterials = defaultArrowMaterials[i];
                }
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
            Vector3 segStart = previousPosition;
            Vector3 segEnd = transform.position + moveDirection * (flightSpeed * dt);
            transform.position = segEnd;
            previousPosition = segEnd;
            remainingLifetime -= dt;

            if (CheckSweptHits(segStart, segEnd))
            {
                return;
            }

            if (remainingLifetime <= 0f || IsOutOfArenaBounds())
            {
                ReleaseSelf();
            }
        }

        /// <summary>
        /// Sweeps the XZ segment [segStart, segEnd] against all active living monsters,
        /// resolving impacts in order of travel along the segment. Returns true if arrow was released.
        /// </summary>
        private bool CheckSweptHits(Vector3 segStart, Vector3 segEnd)
        {
            List<MonsterBase> active = MonsterBase.ActiveMonsters;
            int activeCount = active.Count;
            if (activeCount == 0)
            {
                return false;
            }

            float segDx = segEnd.x - segStart.x;
            float segDz = segEnd.z - segStart.z;
            float segLenSqr = segDx * segDx + segDz * segDz;
            float arrowRad = Mathf.Max(0.25f, hitRadius);

            int candidateCount = 0;
            for (int i = 0; i < activeCount; i++)
            {
                MonsterBase monster = active[i];
                if (monster == null || monster.IsDead || !monster.gameObject.activeInHierarchy)
                {
                    continue;
                }

                int id = monster.GetInstanceID();
                if (HasAlreadyHit(id))
                {
                    continue;
                }

                Vector3 mPos = monster.transform.position;
                float toMx = mPos.x - segStart.x;
                float toMz = mPos.z - segStart.z;

                float t = 0f;
                if (segLenSqr > 0.000001f)
                {
                    t = Mathf.Clamp01((toMx * segDx + toMz * segDz) / segLenSqr);
                }

                float closestX = segStart.x + segDx * t;
                float closestZ = segStart.z + segDz * t;
                float diffX = mPos.x - closestX;
                float diffZ = mPos.z - closestZ;
                float combinedRadius = arrowRad + monster.HitRadius;

                if (diffX * diffX + diffZ * diffZ <= combinedRadius * combinedRadius)
                {
                    if (candidateCount < MaxFrameCandidates)
                    {
                        // Insertion-sort by t so the closest monster along flight path is hit first
                        int insertIdx = candidateCount;
                        while (insertIdx > 0 && candidateParamT[insertIdx - 1] > t)
                        {
                            candidateMonsters[insertIdx] = candidateMonsters[insertIdx - 1];
                            candidateParamT[insertIdx] = candidateParamT[insertIdx - 1];
                            insertIdx--;
                        }

                        candidateMonsters[insertIdx] = monster;
                        candidateParamT[insertIdx] = t;
                        candidateCount++;
                    }
                }
            }

            for (int i = 0; i < candidateCount; i++)
            {
                MonsterBase monster = candidateMonsters[i];
                candidateMonsters[i] = null;

                if (monster == null || monster.IsDead)
                {
                    continue;
                }

                RecordHit(monster.GetInstanceID());
                float dealt = DamageSystem.ApplyDamage(monster, baseDamage, moveDirection, knockbackForce, critChance);
                if (dealt > 0f)
                {
                    AudioManager.PlayArrowHit();
                }

                remainingPierce--;
                if (remainingPierce <= 0)
                {
                    ReleaseSelf();
                    return true;
                }
            }

            return false;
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
