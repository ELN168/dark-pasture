using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkPasture
{
    /// <summary>
    /// Self-bootstrapping mobile VFX coordinator managing pooled floating damage numbers,
    /// pooled monster death particle bursts, and a shared single-draw-call hit-spark emitter.
    /// Auto-spawns after scene load so BootstrapGrayBox.cs requires zero edits.
    /// </summary>
    public class VfxManager : MonoBehaviour
    {
        private const int DamageNumberInitialPool = 32;
        private const int DamageNumberMaxPool = 64;
        private const int DeathBurstInitialPool = 12;
        private const int DeathBurstMaxPool = 24;

        public static VfxManager Instance { get; private set; }

        private readonly Queue<DamageNumberVfx> damageNumberPool = new Queue<DamageNumberVfx>(DamageNumberMaxPool);
        private readonly Queue<DeathBurstVfx> deathBurstPool = new Queue<DeathBurstVfx>(DeathBurstMaxPool);

        private Transform damageNumbersRoot;
        private Transform deathBurstsRoot;
        private ParticleSystem hitSparkSystem;
        private Font uiFont;
        private int totalDamageNumbersCreated;
        private int totalDeathBurstsCreated;
        private bool poolsInitialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureInstance();
        }

        /// <summary>
        /// Returns the active VfxManager singleton, creating one in the active scene if needed.
        /// </summary>
        public static VfxManager EnsureInstance()
        {
            if (Instance != null)
            {
                return Instance;
            }

            VfxManager existing = FindFirstObjectByType<VfxManager>();
            if (existing != null)
            {
                Instance = existing;
                existing.InitializePoolsIfNeeded();
                return existing;
            }

            var go = new GameObject("[VfxManager]");
            Instance = go.AddComponent<VfxManager>();
            Instance.InitializePoolsIfNeeded();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            InitializePoolsIfNeeded();
        }

        private void OnEnable()
        {
            DamageSystem.OnDamageDealt += HandleDamageDealt;
            MonsterBase.OnMonsterDied += HandleMonsterDied;
        }

        private void OnDisable()
        {
            DamageSystem.OnDamageDealt -= HandleDamageDealt;
            MonsterBase.OnMonsterDied -= HandleMonsterDied;

            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Spawns a pooled floating damage number and a subtle impact spark at worldPos.
        /// </summary>
        public DamageNumberVfx SpawnDamageNumber(Vector3 worldPos, float damage, bool isCrit)
        {
            InitializePoolsIfNeeded();

            DamageNumberVfx item = AcquireDamageNumber();
            if (item != null)
            {
                item.gameObject.SetActive(true);
                item.Show(worldPos, damage, isCrit, ReleaseDamageNumber);
            }

            EmitHitSparks(worldPos, isCrit);
            return item;
        }

        /// <summary>
        /// Spawns a vivid green healing popup and upward emerald spark burst on potion use.
        /// </summary>
        public DamageNumberVfx SpawnHealNumber(Vector3 worldPos, float healAmount)
        {
            InitializePoolsIfNeeded();

            DamageNumberVfx item = AcquireDamageNumber();
            if (item != null)
            {
                item.gameObject.SetActive(true);
                item.ShowHeal(worldPos, healAmount, ReleaseDamageNumber);
            }

            if (hitSparkSystem != null)
            {
                var emitParams = new ParticleSystem.EmitParams
                {
                    position = worldPos,
                    startColor = new Color(0.32f, 1.0f, 0.48f, 1f),
                    startSize = 0.34f,
                    startLifetime = 0.38f,
                    applyShapeToPosition = false
                };

                for (int i = 0; i < 12; i++)
                {
                    float angle = (i / 12f) * Mathf.PI * 2f;
                    Vector3 vel = new Vector3(Mathf.Cos(angle) * 1.8f, UnityEngine.Random.Range(2.4f, 4.4f), Mathf.Sin(angle) * 1.8f);
                    emitParams.velocity = vel;
                    hitSparkSystem.Emit(emitParams, 1);
                }
            }

            return item;
        }

        /// <summary>
        /// Spawns a pooled death particle burst at worldPos tinted to the slain monster's color.
        /// </summary>
        public DeathBurstVfx SpawnDeathBurst(Vector3 worldPos, Color tintColor, bool isBoss)
        {
            InitializePoolsIfNeeded();

            DeathBurstVfx burst = AcquireDeathBurst();
            if (burst != null)
            {
                burst.gameObject.SetActive(true);
                burst.PlayBurst(worldPos, tintColor, isBoss, ReleaseDeathBurst);
            }

            return burst;
        }

        private void HandleDamageDealt(Vector3 worldPos, float finalDamage, bool isCrit)
        {
            SpawnDamageNumber(worldPos, finalDamage, isCrit);
        }

        private void HandleMonsterDied(MonsterBase monster)
        {
            if (monster == null)
            {
                return;
            }

            Vector3 burstPos = monster.transform.position + Vector3.up * 0.35f;
            SpawnDeathBurst(burstPos, monster.VariantColor, monster is MonsterBoss);
        }

        private void InitializePoolsIfNeeded()
        {
            if (poolsInitialized)
            {
                return;
            }

            poolsInitialized = true;
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var dmgRootGo = new GameObject("Pool_DamageNumbers");
            dmgRootGo.transform.SetParent(transform, false);
            damageNumbersRoot = dmgRootGo.transform;

            var burstRootGo = new GameObject("Pool_DeathBursts");
            burstRootGo.transform.SetParent(transform, false);
            deathBurstsRoot = burstRootGo.transform;

            for (int i = 0; i < DamageNumberInitialPool; i++)
            {
                DamageNumberVfx item = CreateDamageNumberInstance();
                item.gameObject.SetActive(false);
                damageNumberPool.Enqueue(item);
            }

            for (int i = 0; i < DeathBurstInitialPool; i++)
            {
                DeathBurstVfx burst = CreateDeathBurstInstance();
                burst.gameObject.SetActive(false);
                deathBurstPool.Enqueue(burst);
            }

            BuildSharedHitSparkSystem();
        }

        private DamageNumberVfx AcquireDamageNumber()
        {
            while (damageNumberPool.Count > 0)
            {
                DamageNumberVfx pooled = damageNumberPool.Dequeue();
                if (pooled != null)
                {
                    return pooled;
                }
            }

            if (totalDamageNumbersCreated >= DamageNumberMaxPool)
            {
                return null;
            }

            return CreateDamageNumberInstance();
        }

        private void ReleaseDamageNumber(DamageNumberVfx item)
        {
            if (item == null)
            {
                return;
            }

            item.gameObject.SetActive(false);
            damageNumberPool.Enqueue(item);
        }

        private DamageNumberVfx CreateDamageNumberInstance()
        {
            var go = new GameObject($"DmgNum_{totalDamageNumbersCreated}");
            go.transform.SetParent(damageNumbersRoot, false);
            DamageNumberVfx vfx = go.AddComponent<DamageNumberVfx>();
            vfx.BuildVisuals(uiFont);
            totalDamageNumbersCreated++;
            return vfx;
        }

        private DeathBurstVfx AcquireDeathBurst()
        {
            while (deathBurstPool.Count > 0)
            {
                DeathBurstVfx pooled = deathBurstPool.Dequeue();
                if (pooled != null)
                {
                    return pooled;
                }
            }

            if (totalDeathBurstsCreated >= DeathBurstMaxPool)
            {
                return null;
            }

            return CreateDeathBurstInstance();
        }

        private void ReleaseDeathBurst(DeathBurstVfx burst)
        {
            if (burst == null)
            {
                return;
            }

            burst.gameObject.SetActive(false);
            deathBurstPool.Enqueue(burst);
        }

        private DeathBurstVfx CreateDeathBurstInstance()
        {
            var go = new GameObject($"DeathBurst_{totalDeathBurstsCreated}");
            go.transform.SetParent(deathBurstsRoot, false);
            DeathBurstVfx burst = go.AddComponent<DeathBurstVfx>();
            burst.BuildVisuals();
            totalDeathBurstsCreated++;
            return burst;
        }

        private void BuildSharedHitSparkSystem()
        {
            var go = new GameObject("HitSparks_Shared");
            go.transform.SetParent(transform, false);

            hitSparkSystem = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = hitSparkSystem.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            main.maxParticles = 96;

            ParticleSystem.EmissionModule emission = hitSparkSystem.emission;
            emission.enabled = false;

            ParticleSystem.ShapeModule shape = hitSparkSystem.shape;
            shape.enabled = false;

            ParticleSystem.SizeOverLifetimeModule sizeOverLife = hitSparkSystem.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(1f, 0f)));

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                Material mat = VfxShaders.GetParticleMaterial();
                if (mat != null)
                {
                    renderer.sharedMaterial = mat;
                }
            }
        }

        /// <summary>
        /// Emits a fan-shaped cyan-gold muzzle spark burst when casting Multishot.
        /// </summary>
        public void EmitMultishotBurst(Vector3 worldPos, Vector3 aimDir)
        {
            InitializePoolsIfNeeded();
            if (hitSparkSystem == null)
            {
                return;
            }

            Vector3 flatAim = new Vector3(aimDir.x, 0f, aimDir.z);
            if (flatAim.sqrMagnitude < 0.0001f) flatAim = Vector3.forward;
            flatAim.Normalize();

            var emitParams = new ParticleSystem.EmitParams
            {
                position = worldPos,
                startColor = new Color(0.45f, 0.92f, 1.0f, 1f),
                startSize = 0.30f,
                startLifetime = 0.22f,
                applyShapeToPosition = false
            };

            for (int i = -3; i <= 3; i++)
            {
                Vector3 dir = Quaternion.AngleAxis(i * 9f, Vector3.up) * flatAim;
                dir.y = 0.15f;
                emitParams.velocity = dir.normalized * UnityEngine.Random.Range(4.0f, 6.8f);
                hitSparkSystem.Emit(emitParams, 1);
            }
        }

        private void EmitHitSparks(Vector3 worldPos, bool isCrit)
        {
            if (hitSparkSystem == null)
            {
                return;
            }

            int count = isCrit ? 10 : 6;
            Color sparkColor = isCrit
                ? new Color(1.0f, 0.86f, 0.22f, 1f)
                : new Color(1.0f, 0.96f, 0.82f, 1f);

            var emitParams = new ParticleSystem.EmitParams
            {
                position = worldPos,
                startColor = sparkColor,
                startSize = isCrit ? 0.34f : 0.24f,
                applyShapeToPosition = false
            };

            for (int i = 0; i < count; i++)
            {
                Vector3 dir = UnityEngine.Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.7f + 0.2f;
                emitParams.velocity = dir.normalized * UnityEngine.Random.Range(2.8f, isCrit ? 5.8f : 4.2f);
                hitSparkSystem.Emit(emitParams, 1);
            }
        }
    }
}
