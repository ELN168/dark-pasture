using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace DarkPasture
{
    public enum ArrowHitMaterial
    {
        Bone = 0,
        Flesh = 1,
        Armor = 2
    }

    public enum MonsterDeathWeight
    {
        Normal = 0,
        Small = 1,
        Heavy = 2,
        Boss = 3
    }

    /// <summary>
    /// Premium WebGL-safe audio manager for Dark Pasture.
    /// Features:
    /// - Multi-variant non-repeating SFX playback with per-category pitch & volume micro-variation
    /// - Isometric camera-aligned stereo panning & smooth distance attenuation
    /// - 20-voice priority-aware SFX pool with real-time soft-knee bus compressor/limiter (anti-clipping)
    /// - Dual-deck equal-power crossfading BGM (Dark Pasture <-> Boss/Endless) with combat intensity swell & ducking
    /// - Zero-invasive subscriptions to DamageSystem, MonsterBase, MonsterBoss, PlayerCombat, PlayerStats,
    ///   LootManager, and GameManager events while keeping all legacy static hooks 100% compatible.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public const string MutePrefsKey = "DarkPasture_AudioMuted";

        private const int SfxPoolSize = 20;
        private const float DefaultPitchVariance = 0.08f;
        private const float DefaultBgmVolume = 0.25f;
        private const float DefaultSfxMasterVolume = 0.86f;

        private const float ArrowHitMinInterval = 0.030f;
        private const float ArrowCritMinInterval = 0.045f;
        private const float MonsterDeathMinInterval = 0.040f;
        private const float WaveHornMinInterval = 6.0f;

        // Spatialization tuning (isometric camera-relative stereo panning + distance attenuation)
        private const float PanFullSpreadMeters = 14.0f;
        private const float MaxStereoPan = 0.78f;
        private const float DistanceRefMeters = 13.0f;
        private const float DistanceRolloffExp = 1.30f;
        private const float MinDistanceAttenuation = 0.28f;

        // Real-time SFX bus compressor / soft-limiter (prevents distortion during dense swarm combat in WebGL)
        private const float BusCompressorThreshold = 1.15f;
        private const float BusCompressorMinGain = 0.44f;
        private const float BusCompressorAttackRate = 28f;
        private const float BusCompressorReleaseRate = 6.5f;

        // Dual-deck BGM crossfade & dynamic intensity tuning
        private const float BgmCrossfadeDuration = 1.8f;
        private const float SceneRebindInterval = 0.75f;

        private enum VoicePriority
        {
            Low = 0,      // Rapid arrow hits, small deaths
            Normal = 1,   // Bow shots, normal deaths, dodge, loot common
            High = 2,     // Crits, player hurt, potion, gilded loot
            Critical = 3  // Boss spawn, boss death, level up, relic loot, wave horn
        }

        private enum SfxGroup
        {
            BowShoot,
            BowMultishot,
            BowDraw,
            BowWhoosh,
            ArrowHitBone,
            ArrowHitFlesh,
            ArrowHitArmor,
            ArrowCrit,
            MonsterDeathNormal,
            MonsterDeathSmall,
            MonsterDeathHeavy,
            PlayerHurt,
            DodgeRoll,
            PotionDrink,
            LevelUp,
            LootCommon,
            LootFine,
            LootGilded,
            UiClick,
            WaveHorn,
            BossSpawn
        }

        private struct SfxVoiceState
        {
            public AudioSource Source;
            public float BaseVolume;
            public VoicePriority Priority;
            public float StartTime;
        }

        public static AudioManager Instance { get; private set; }

        [Header("Volume Tuning")]
        [SerializeField, Range(0f, 1f)] private float bgmVolume = DefaultBgmVolume;
        [SerializeField, Range(0f, 1f)] private float sfxMasterVolume = DefaultSfxMasterVolume;

        // Loaded clip banks
        private AudioClip[] bowShootClips;
        private AudioClip[] bowMultishotClips;
        private AudioClip[] bowDrawClips;
        private AudioClip[] bowWhooshClips;

        private AudioClip[] arrowHitBoneClips;
        private AudioClip[] arrowHitFleshClips;
        private AudioClip[] arrowHitArmorClips;
        private AudioClip[] arrowCritClips;

        private AudioClip[] monsterDeathNormalClips;
        private AudioClip[] monsterDeathSmallClips;
        private AudioClip[] monsterDeathHeavyClips;
        private AudioClip monsterDeathBossClip;

        private AudioClip[] playerHurtClips;
        private AudioClip[] dodgeRollClips;
        private AudioClip[] potionDrinkClips;
        private AudioClip[] levelUpClips;

        private AudioClip[] lootCommonClips;
        private AudioClip[] lootFineClips;
        private AudioClip[] lootGildedClips;
        private AudioClip lootRelicClip;

        private AudioClip[] uiClickClips;
        private AudioClip[] waveHornClips;
        private AudioClip[] bossSpawnClips;

        private AudioClip bgmPastureClip;
        private AudioClip bgmBossClip;

        // Audio sources
        private AudioSource bgmDeckA;
        private AudioSource bgmDeckB;
        private bool bgmActiveIsA = true;
        private bool bgmTargetIsBoss;
        private float bgmCrossfadeProgress = 1f;
        private float bgmStateGain = 1f;
        private float bgmStateTargetGain = 1f;
        private float bgmDuckGain = 1f;
        private float bgmDuckHoldTimer;
        private float combatIntensity;
        private float combatActivityPulse;

        private SfxVoiceState[] sfxVoices;
        private int nextPoolIndex;
        private float busCompressorGain = 1f;

        private readonly Dictionary<SfxGroup, int> lastVariantByGroup = new Dictionary<SfxGroup, int>(24);

        private bool isMuted;
        private bool clipsLoaded;

        // Rate-limiting & same-frame deduplication
        private float lastArrowHitTime = -10f;
        private float lastArrowCritTime = -10f;
        private float lastMonsterDeathTime = -10f;
        private float lastWaveHornTime = -10f;
        private int lastDamageEventFrame = -1;

        private MonsterBase lastDiedMonster;
        private Vector3 lastDiedPosition;
        private int lastDiedFrame = -1;

        private bool pendingGenericLootPickup;
        private float pendingGenericLootVolume = 0.65f;

        // Scene-local event bindings (safely rebound on scene reload)
        private GameManager boundGameManager;
        private PlayerCombat boundPlayerCombat;
        private PlayerStats boundPlayerStats;
        private LootManager boundLootManager;
        private Transform cachedPlayerTransform;
        private float nextSceneRebindTime;

        public bool IsMuted => isMuted;
        public event Action<bool> OnMuteChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureInstance();
        }

        /// <summary>
        /// Returns the active AudioManager singleton, creating and persisting it if needed.
        /// </summary>
        public static AudioManager EnsureInstance()
        {
            if (Instance != null)
            {
                return Instance;
            }

            AudioManager existing = FindFirstObjectByType<AudioManager>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            var go = new GameObject("[AudioManager]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<AudioManager>();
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
            DontDestroyOnLoad(gameObject);

            InitializeAudioSources();
            LoadAudioClips();

            isMuted = PlayerPrefs.GetInt(MutePrefsKey, 0) != 0;
            ApplyMuteState();
            StartBgmIfReady();
        }

        private void Start()
        {
            BindSceneEvents();
        }

        private void OnEnable()
        {
            DamageSystem.OnDamageDealt += HandleDamageDealt;
            MonsterBase.OnMonsterDied += HandleMonsterDied;
            MonsterBoss.OnBossSpawned += HandleBossSpawned;
            MonsterBoss.OnBossDefeated += HandleBossDefeated;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            DamageSystem.OnDamageDealt -= HandleDamageDealt;
            MonsterBase.OnMonsterDied -= HandleMonsterDied;
            MonsterBoss.OnBossSpawned -= HandleBossSpawned;
            MonsterBoss.OnBossDefeated -= HandleBossDefeated;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnbindSceneEvents();
        }

        private void OnDestroy()
        {
            UnbindSceneEvents();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (Input.GetKeyDown(KeyCode.M))
            {
                ToggleMute();
            }

            // Re-bind scene-local managers if they spawned after AudioManager or after RestartRun()
            if ((boundGameManager == null || boundPlayerCombat == null || boundPlayerStats == null || boundLootManager == null)
                && Time.unscaledTime >= nextSceneRebindTime)
            {
                nextSceneRebindTime = Time.unscaledTime + SceneRebindInterval;
                BindSceneEvents();
            }

            // WebGL browsers block autoplay until the first user gesture; retry active BGM deck smoothly.
            if (!isMuted && (Input.anyKeyDown || Input.GetMouseButtonDown(0) || Input.touchCount > 0))
            {
                EnsureActiveBgmDeckPlaying();
            }

            UpdateBgmDynamics(dt);
            UpdateSfxBusCompressor(dt);
        }

        private void LateUpdate()
        {
            // Flush fallback generic loot pickup only if LootManager.OnItemCollected did not handle it this frame.
            if (pendingGenericLootPickup)
            {
                pendingGenericLootPickup = false;
                PlayLootPickupInternal(ItemRarity.Common, pendingGenericLootVolume);
            }
        }

        /// <summary>
        /// Plays a one-shot SFX clip on an available pooled AudioSource with optional +/-8% random pitch variation.
        /// </summary>
        public void PlaySFX(AudioClip clip, float volumeScale = 1f, bool randomizePitch = true)
        {
            PlaySFX(clip, volumeScale, 1f, randomizePitch);
        }

        /// <summary>
        /// Plays a one-shot SFX clip with a custom base pitch and optional +/-8% random pitch variation.
        /// </summary>
        public void PlaySFX(AudioClip clip, float volumeScale, float basePitch, bool randomizePitch)
        {
            float variance = randomizePitch ? DefaultPitchVariance : 0f;
            PlaySFXInternal(clip, volumeScale, basePitch, variance, 0f, VoicePriority.Normal);
        }

        /// <summary>
        /// Ensures BGM is started if clips are loaded and audio is not muted.
        /// Safe to call from GameManager.Start() or StartRun() on initial load or scene reload.
        /// </summary>
        public void EnsureBgmPlaying()
        {
            BindSceneEvents();
            ApplyMuteState();
            RefreshBgmModeFromGameState();
            StartBgmIfReady();
        }

        /// <summary>
        /// Toggles global audio mute (BGM + SFX) and persists the choice via PlayerPrefs.
        /// </summary>
        public void ToggleMute()
        {
            SetMuted(!isMuted);
            if (!isMuted)
            {
                AudioClip clip = PickVariant(uiClickClips, SfxGroup.UiClick);
                PlaySFXInternal(clip, 0.58f, 1f, 0f, 0f, VoicePriority.High);
            }
        }

        /// <summary>
        /// Sets global audio mute state (BGM + SFX) and persists it in PlayerPrefs.
        /// </summary>
        public void SetMuted(bool muted)
        {
            if (isMuted == muted)
            {
                return;
            }

            isMuted = muted;
            PlayerPrefs.SetInt(MutePrefsKey, isMuted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyMuteState();

            if (!isMuted)
            {
                StartBgmIfReady();
            }

            OnMuteChanged?.Invoke(isMuted);
        }

        // --- Convenience static gameplay hooks (100% backwards-compatible signatures + new hooks) ---

        public static void PlayBowShoot(float volumeScale = 0.72f)
        {
            AudioManager mgr = EnsureInstance();
            AudioClip clip = mgr.PickVariant(mgr.bowShootClips, SfxGroup.BowShoot);
            float microVol = volumeScale * UnityEngine.Random.Range(0.95f, 1.05f);
            mgr.PlaySFXInternal(clip, microVol, 1f, 0.05f, 0f, VoicePriority.Normal);
            mgr.combatActivityPulse = Mathf.Min(1f, mgr.combatActivityPulse + 0.06f);
        }

        public static void PlayBowMultishot(float volumeScale = 0.86f)
        {
            AudioManager mgr = EnsureInstance();
            AudioClip clip = mgr.PickVariant(mgr.bowMultishotClips, SfxGroup.BowMultishot);
            mgr.PlaySFXInternal(clip, volumeScale, 1f, 0.045f, 0f, VoicePriority.High);
            mgr.combatActivityPulse = Mathf.Min(1f, mgr.combatActivityPulse + 0.16f);
        }

        public static void PlayBowDraw(float volumeScale = 0.55f)
        {
            AudioManager mgr = EnsureInstance();
            AudioClip clip = mgr.PickVariant(mgr.bowDrawClips, SfxGroup.BowDraw);
            mgr.PlaySFXInternal(clip, volumeScale, 1f, 0.05f, 0f, VoicePriority.Normal);
        }

        public static void PlayArrowWhoosh(float volumeScale = 0.52f, float stereoPan = 0f)
        {
            AudioManager mgr = EnsureInstance();
            AudioClip clip = mgr.PickVariant(mgr.bowWhooshClips, SfxGroup.BowWhoosh);
            mgr.PlaySFXInternal(clip, volumeScale, 1f, 0.07f, stereoPan, VoicePriority.Low);
        }

        public static void PlayArrowHit(float volumeScale = 0.65f)
        {
            AudioManager mgr = EnsureInstance();
            // Avoid double-trigger when Arrow.cs calls PlayArrowHit() right after DamageSystem.OnDamageDealt on the same frame
            if (mgr.lastDamageEventFrame == Time.frameCount)
            {
                return;
            }

            float now = Time.time;
            if (now - mgr.lastArrowHitTime < ArrowHitMinInterval)
            {
                return;
            }

            mgr.lastArrowHitTime = now;
            AudioClip clip = mgr.PickVariant(mgr.arrowHitBoneClips, SfxGroup.ArrowHitBone);
            mgr.PlaySFXInternal(clip, volumeScale, 1f, 0.09f, 0f, VoicePriority.Low);
        }

        public static void PlayArrowHitSpatial(Vector3 worldPos, ArrowHitMaterial material, bool isCrit, float volumeScale = 0.68f)
        {
            AudioManager mgr = EnsureInstance();
            mgr.PlayArrowHitSpatialInternal(worldPos, material, isCrit, volumeScale);
        }

        public static void PlayArrowCrit(Vector3 worldPos, float volumeScale = 0.86f)
        {
            AudioManager mgr = EnsureInstance();
            mgr.ComputeSpatialParams(worldPos, out float pan, out float atten);
            AudioClip clip = mgr.PickVariant(mgr.arrowCritClips, SfxGroup.ArrowCrit);
            mgr.PlaySFXInternal(clip, volumeScale * atten, 1f, 0.06f, pan, VoicePriority.High);
        }

        public static void PlayMonsterDeath(float volumeScale = 0.75f)
        {
            AudioManager mgr = EnsureInstance();
            float now = Time.time;
            if (now - mgr.lastMonsterDeathTime < MonsterDeathMinInterval)
            {
                return;
            }

            mgr.lastMonsterDeathTime = now;
            AudioClip clip = mgr.PickVariant(mgr.monsterDeathNormalClips, SfxGroup.MonsterDeathNormal);
            mgr.PlaySFXInternal(clip, volumeScale, 1f, 0.09f, 0f, VoicePriority.Normal);
        }

        public static void PlayMonsterDeathSpatial(Vector3 worldPos, MonsterDeathWeight weight, float volumeScale = 0.76f)
        {
            AudioManager mgr = EnsureInstance();
            mgr.PlayMonsterDeathSpatialInternal(worldPos, weight, volumeScale);
        }

        public static void PlayPlayerHurt(float volumeScale = 0.85f)
        {
            AudioManager mgr = EnsureInstance();
            AudioClip clip = mgr.PickVariant(mgr.playerHurtClips, SfxGroup.PlayerHurt);
            mgr.PlaySFXInternal(clip, volumeScale, 1f, 0.06f, 0f, VoicePriority.High);
        }

        public static void PlayDodgeRoll(float volumeScale = 0.72f)
        {
            AudioManager mgr = EnsureInstance();
            AudioClip clip = mgr.PickVariant(mgr.dodgeRollClips, SfxGroup.DodgeRoll);
            mgr.PlaySFXInternal(clip, volumeScale, 1f, 0.07f, 0f, VoicePriority.Normal);
        }

        public static void PlayPotionDrink(float volumeScale = 0.82f)
        {
            AudioManager mgr = EnsureInstance();
            AudioClip clip = mgr.PickVariant(mgr.potionDrinkClips, SfxGroup.PotionDrink);
            mgr.PlaySFXInternal(clip, volumeScale, 1f, 0.05f, 0f, VoicePriority.High);
        }

        public static void PlayLevelUp(float volumeScale = 0.88f)
        {
            AudioManager mgr = EnsureInstance();
            AudioClip clip = mgr.PickVariant(mgr.levelUpClips, SfxGroup.LevelUp);
            mgr.PlaySFXInternal(clip, volumeScale, 1f, 0.025f, 0f, VoicePriority.Critical);
            mgr.TriggerBgmDuck(0.66f, 1.25f);
        }

        public static void PlayUiClick(float volumeScale = 0.60f)
        {
            AudioManager mgr = EnsureInstance();
            AudioClip clip = mgr.PickVariant(mgr.uiClickClips, SfxGroup.UiClick);
            mgr.PlaySFXInternal(clip, volumeScale, 1f, 0.045f, 0f, VoicePriority.High);
        }

        public static void PlayLootPickup(float volumeScale = 0.65f)
        {
            AudioManager mgr = EnsureInstance();
            // When LootManager is bound, defer 1 call until OnItemCollected(LootItem) arrives on the very next line
            // so we play the exact rarity-tiered sound without doubling up.
            if (mgr.boundLootManager != null)
            {
                mgr.pendingGenericLootPickup = true;
                mgr.pendingGenericLootVolume = volumeScale;
                return;
            }

            mgr.PlayLootPickupInternal(ItemRarity.Common, volumeScale);
        }

        public static void PlayLootPickup(ItemRarity rarity, float volumeScale = 0.78f)
        {
            AudioManager mgr = EnsureInstance();
            mgr.pendingGenericLootPickup = false;
            mgr.PlayLootPickupInternal(rarity, volumeScale);
        }

        public static void PlayWaveHorn(bool isBoss = false)
        {
            AudioManager mgr = EnsureInstance();
            if (isBoss)
            {
                Vector3 pos = mgr.cachedPlayerTransform != null ? mgr.cachedPlayerTransform.position : Vector3.zero;
                PlayBossSpawn(pos, true);
                return;
            }

            float now = Time.time;
            if (now - mgr.lastWaveHornTime < WaveHornMinInterval)
            {
                return;
            }

            mgr.lastWaveHornTime = now;
            AudioClip clip = mgr.PickVariant(mgr.waveHornClips, SfxGroup.WaveHorn);
            mgr.PlaySFXInternal(clip, 0.60f, 1f, 0.04f, 0f, VoicePriority.Critical);
            mgr.TriggerBgmDuck(0.76f, 0.90f);
        }

        public static void PlayBossSpawn(Vector3 worldPos, bool isFinalBoss = true)
        {
            AudioManager mgr = EnsureInstance();
            mgr.ComputeSpatialParams(worldPos, out float pan, out float _);
            // Keep boss entrance commanding (subtle directional pan, full presence)
            AudioClip clip = mgr.PickVariant(mgr.bossSpawnClips, SfxGroup.BossSpawn);
            float basePitch = isFinalBoss ? 0.96f : 1.03f;
            float vol = isFinalBoss ? 0.90f : 0.80f;
            mgr.PlaySFXInternal(clip, vol, basePitch, 0.025f, pan * 0.45f, VoicePriority.Critical);
            mgr.TriggerBgmDuck(0.58f, 1.55f);
        }

        // --- Event handlers (zero gameplay script modifications required) ---

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            UnbindSceneEvents();
            BindSceneEvents();
            RefreshBgmModeFromGameState();
        }

        private void HandleDamageDealt(Vector3 hitPos, float finalDamage, bool isCrit)
        {
            lastDamageEventFrame = Time.frameCount;
            ArrowHitMaterial material = InferHitMaterial(hitPos);
            PlayArrowHitSpatialInternal(hitPos, material, isCrit, isCrit ? 0.76f : 0.66f);
            combatActivityPulse = Mathf.Min(1f, combatActivityPulse + (isCrit ? 0.14f : 0.08f));
        }

        private void HandleMonsterDied(MonsterBase monster)
        {
            if (monster == null)
            {
                return;
            }

            Vector3 pos = monster.transform.position;
            lastDiedMonster = monster;
            lastDiedPosition = pos;
            lastDiedFrame = Time.frameCount;

            MonsterDeathWeight weight;
            float vol;
            if (monster is MonsterBoss)
            {
                weight = MonsterDeathWeight.Boss;
                vol = 0.95f;
            }
            else if (monster is MonsterBrute)
            {
                weight = MonsterDeathWeight.Heavy;
                vol = 0.82f;
            }
            else if (monster is MonsterSkitter)
            {
                weight = MonsterDeathWeight.Small;
                vol = 0.68f;
            }
            else
            {
                weight = MonsterDeathWeight.Normal;
                vol = 0.74f;
            }

            PlayMonsterDeathSpatialInternal(pos, weight, vol);
            combatActivityPulse = Mathf.Min(1f, combatActivityPulse + 0.12f);
        }

        private void HandleBossSpawned(MonsterBoss boss)
        {
            if (boss == null)
            {
                return;
            }

            PlayBossSpawn(boss.transform.position, boss.IsFinalBoss);
            SetBgmTrack(useBossTrack: true);
        }

        private void HandleBossDefeated(MonsterBoss boss)
        {
            bool stayBossMusic = boundGameManager != null && boundGameManager.EndlessTier > 0;
            if (!stayBossMusic)
            {
                SetBgmTrack(useBossTrack: false);
            }
        }

        private void HandleMultishot()
        {
            // Layers the wide stereo archer-volley on top of PlayerCombat's lead PlayBowShoot()
            PlayBowMultishot(0.84f);
        }

        private void HandleDodge()
        {
            PlayDodgeRoll(0.74f);
        }

        private void HandleLevelUp(int newLevel)
        {
            PlayLevelUp(0.88f);
        }

        private void HandleItemCollected(LootItem item)
        {
            pendingGenericLootPickup = false;
            if (item == null)
            {
                PlayLootPickupInternal(ItemRarity.Common, 0.68f);
                return;
            }

            PlayLootPickupInternal(item.Rarity, 0.80f);
        }

        private void HandleGameStateChanged(GameManager.GameState state)
        {
            RefreshBgmModeFromGameState();
        }

        // --- Core spatialized playback & mixing internals ---

        private void PlayArrowHitSpatialInternal(Vector3 worldPos, ArrowHitMaterial material, bool isCrit, float volumeScale)
        {
            float now = Time.time;
            ComputeSpatialParams(worldPos, out float pan, out float atten);

            if (now - lastArrowHitTime >= ArrowHitMinInterval)
            {
                lastArrowHitTime = now;
                AudioClip hitClip;
                float pitchVar;
                switch (material)
                {
                    case ArrowHitMaterial.Flesh:
                        hitClip = PickVariant(arrowHitFleshClips, SfxGroup.ArrowHitFlesh);
                        pitchVar = 0.09f;
                        break;
                    case ArrowHitMaterial.Armor:
                        hitClip = PickVariant(arrowHitArmorClips, SfxGroup.ArrowHitArmor);
                        pitchVar = 0.07f;
                        break;
                    default:
                        hitClip = PickVariant(arrowHitBoneClips, SfxGroup.ArrowHitBone);
                        pitchVar = 0.09f;
                        break;
                }

                PlaySFXInternal(hitClip, volumeScale * atten, 1f, pitchVar, pan, VoicePriority.Low);
            }

            if (isCrit && now - lastArrowCritTime >= ArrowCritMinInterval)
            {
                lastArrowCritTime = now;
                AudioClip critClip = PickVariant(arrowCritClips, SfxGroup.ArrowCrit);
                // Crits stay slightly more prominent at distance so the player always feels juicy crits
                float critAtten = Mathf.Lerp(atten, 1f, 0.35f);
                PlaySFXInternal(critClip, 0.86f * critAtten, 1f, 0.06f, pan, VoicePriority.High);
            }
        }

        private void PlayMonsterDeathSpatialInternal(Vector3 worldPos, MonsterDeathWeight weight, float volumeScale)
        {
            float now = Time.time;
            if (weight != MonsterDeathWeight.Boss && now - lastMonsterDeathTime < MonsterDeathMinInterval)
            {
                return;
            }

            lastMonsterDeathTime = now;
            ComputeSpatialParams(worldPos, out float pan, out float atten);

            AudioClip clip;
            VoicePriority prio;
            float pitchVar;
            switch (weight)
            {
                case MonsterDeathWeight.Boss:
                    clip = monsterDeathBossClip != null
                        ? monsterDeathBossClip
                        : PickVariant(monsterDeathHeavyClips, SfxGroup.MonsterDeathHeavy);
                    prio = VoicePriority.Critical;
                    pitchVar = 0.03f;
                    atten = Mathf.Lerp(atten, 1f, 0.55f);
                    TriggerBgmDuck(0.62f, 1.35f);
                    break;
                case MonsterDeathWeight.Heavy:
                    clip = PickVariant(monsterDeathHeavyClips, SfxGroup.MonsterDeathHeavy);
                    prio = VoicePriority.Normal;
                    pitchVar = 0.07f;
                    break;
                case MonsterDeathWeight.Small:
                    clip = PickVariant(monsterDeathSmallClips, SfxGroup.MonsterDeathSmall);
                    prio = VoicePriority.Low;
                    pitchVar = 0.11f;
                    break;
                default:
                    clip = PickVariant(monsterDeathNormalClips, SfxGroup.MonsterDeathNormal);
                    prio = VoicePriority.Normal;
                    pitchVar = 0.09f;
                    break;
            }

            PlaySFXInternal(clip, volumeScale * atten, 1f, pitchVar, pan, prio);
        }

        private void PlayLootPickupInternal(ItemRarity rarity, float volumeScale)
        {
            AudioClip clip;
            float basePitch;
            float volBoost;
            VoicePriority prio;

            switch (rarity)
            {
                case ItemRarity.Relic:
                    clip = lootRelicClip != null
                        ? lootRelicClip
                        : PickVariant(lootGildedClips, SfxGroup.LootGilded);
                    basePitch = 1.0f;
                    volBoost = 1.15f;
                    prio = VoicePriority.Critical;
                    TriggerBgmDuck(0.68f, 1.15f);
                    break;
                case ItemRarity.Gilded:
                    clip = PickVariant(lootGildedClips, SfxGroup.LootGilded);
                    basePitch = 1.0f;
                    volBoost = 1.05f;
                    prio = VoicePriority.High;
                    break;
                case ItemRarity.Fine:
                    clip = PickVariant(lootFineClips, SfxGroup.LootFine);
                    basePitch = 1.02f;
                    volBoost = 0.96f;
                    prio = VoicePriority.Normal;
                    break;
                default:
                    clip = PickVariant(lootCommonClips, SfxGroup.LootCommon);
                    basePitch = 1.0f;
                    volBoost = 0.88f;
                    prio = VoicePriority.Normal;
                    break;
            }

            PlaySFXInternal(clip, volumeScale * volBoost, basePitch, 0.035f, 0f, prio);
        }

        private void PlaySFXInternal(
            AudioClip clip,
            float volumeScale,
            float basePitch,
            float pitchVariance,
            float stereoPan,
            VoicePriority priority)
        {
            if (isMuted || clip == null || sfxVoices == null || sfxVoices.Length == 0)
            {
                return;
            }

            int idx = AcquireSfxVoiceIndex(priority);
            if (idx < 0)
            {
                return;
            }

            AudioSource src = sfxVoices[idx].Source;
            if (src == null)
            {
                return;
            }

            float pitch = pitchVariance > 0.0001f
                ? basePitch * UnityEngine.Random.Range(1f - pitchVariance, 1f + pitchVariance)
                : basePitch;

            float baseVol = Mathf.Clamp01(volumeScale * sfxMasterVolume);
            sfxVoices[idx].BaseVolume = baseVol;
            sfxVoices[idx].Priority = priority;
            sfxVoices[idx].StartTime = Time.unscaledTime;

            src.clip = clip;
            src.panStereo = Mathf.Clamp(stereoPan, -MaxStereoPan, MaxStereoPan);
            src.pitch = Mathf.Clamp(pitch, 0.5f, 2.0f);
            src.priority = 128 - (int)priority * 24;
            src.volume = Mathf.Clamp01(baseVol * busCompressorGain);
            src.Play();
        }

        private int AcquireSfxVoiceIndex(VoicePriority requestedPriority)
        {
            // 1. Prefer any completely free voice (round-robin)
            for (int i = 0; i < sfxVoices.Length; i++)
            {
                int idx = (nextPoolIndex + i) % sfxVoices.Length;
                if (sfxVoices[idx].Source != null && !sfxVoices[idx].Source.isPlaying)
                {
                    nextPoolIndex = (idx + 1) % sfxVoices.Length;
                    return idx;
                }
            }

            // 2. Steal the oldest playing voice whose priority is <= requestedPriority
            int victim = -1;
            VoicePriority lowestPrio = VoicePriority.Critical;
            float oldestStart = float.MaxValue;

            for (int i = 0; i < sfxVoices.Length; i++)
            {
                if (sfxVoices[i].Source == null)
                {
                    continue;
                }

                VoicePriority p = sfxVoices[i].Priority;
                if (p > requestedPriority)
                {
                    continue;
                }

                if (victim < 0 || p < lowestPrio || (p == lowestPrio && sfxVoices[i].StartTime < oldestStart))
                {
                    victim = i;
                    lowestPrio = p;
                    oldestStart = sfxVoices[i].StartTime;
                }
            }

            if (victim >= 0)
            {
                nextPoolIndex = (victim + 1) % sfxVoices.Length;
            }

            return victim;
        }

        private void UpdateSfxBusCompressor(float dt)
        {
            if (sfxVoices == null)
            {
                return;
            }

            // Estimate concurrent SFX bus energy (sum of squares -> RMS pressure)
            float sumEnergy = 0f;
            int activeCount = 0;
            for (int i = 0; i < sfxVoices.Length; i++)
            {
                AudioSource src = sfxVoices[i].Source;
                if (src != null && src.isPlaying)
                {
                    float v = sfxVoices[i].BaseVolume;
                    sumEnergy += v * v;
                    activeCount++;
                }
            }

            float targetGain = 1f;
            if (activeCount > 1)
            {
                float rmsEnergy = Mathf.Sqrt(sumEnergy);
                if (rmsEnergy > BusCompressorThreshold)
                {
                    // Soft-knee bus compression above threshold
                    float excess = rmsEnergy - BusCompressorThreshold;
                    targetGain = Mathf.Max(BusCompressorMinGain, BusCompressorThreshold / (BusCompressorThreshold + excess * 0.85f));
                }
            }

            float rate = targetGain < busCompressorGain ? BusCompressorAttackRate : BusCompressorReleaseRate;
            busCompressorGain = Mathf.Lerp(busCompressorGain, targetGain, 1f - Mathf.Exp(-rate * dt));

            if (activeCount > 0)
            {
                for (int i = 0; i < sfxVoices.Length; i++)
                {
                    AudioSource src = sfxVoices[i].Source;
                    if (src != null && src.isPlaying)
                    {
                        src.volume = Mathf.Clamp01(sfxVoices[i].BaseVolume * busCompressorGain);
                    }
                }
            }
        }

        private void ComputeSpatialParams(Vector3 worldPos, out float stereoPan, out float distanceAtten)
        {
            Vector3 listenerPos = Vector3.zero;
            if (cachedPlayerTransform != null)
            {
                listenerPos = cachedPlayerTransform.position;
            }
            else if (Camera.main != null)
            {
                listenerPos = Camera.main.transform.position;
            }

            Vector3 delta = worldPos - listenerPos;
            delta.y = 0f;

            // Project onto isometric camera's horizontal right vector for intuitive left/right stereo panning
            Vector3 camRight = Vector3.right;
            Camera cam = Camera.main;
            if (cam != null)
            {
                camRight = cam.transform.right;
                camRight.y = 0f;
                if (camRight.sqrMagnitude > 0.0001f)
                {
                    camRight.Normalize();
                }
                else
                {
                    camRight = Vector3.right;
                }
            }

            float rightOffset = Vector3.Dot(delta, camRight);
            stereoPan = Mathf.Clamp(rightOffset / PanFullSpreadMeters, -MaxStereoPan, MaxStereoPan);

            float dist = delta.magnitude;
            float rolloff = 1f / (1f + Mathf.Pow(dist / DistanceRefMeters, DistanceRolloffExp));
            distanceAtten = Mathf.Clamp(rolloff, MinDistanceAttenuation, 1f);
        }

        private ArrowHitMaterial InferHitMaterial(Vector3 hitPos)
        {
            MonsterBase nearest = null;
            float bestSqr = 4.84f; // 2.2m search radius

            List<MonsterBase> active = MonsterBase.ActiveMonsters;
            for (int i = 0; i < active.Count; i++)
            {
                MonsterBase m = active[i];
                if (m == null)
                {
                    continue;
                }

                Vector3 mp = m.transform.position;
                float dx = mp.x - hitPos.x;
                float dz = mp.z - hitPos.z;
                float sqr = dx * dx + dz * dz;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    nearest = m;
                }
            }

            // If the hit killed the monster, OnMonsterDied fired right before OnDamageDealt on this same frame
            if (nearest == null && lastDiedMonster != null && Time.frameCount - lastDiedFrame <= 1)
            {
                float dx = lastDiedPosition.x - hitPos.x;
                float dz = lastDiedPosition.z - hitPos.z;
                if (dx * dx + dz * dz <= 4.84f)
                {
                    nearest = lastDiedMonster;
                }
            }

            if (nearest is MonsterBoss || nearest is MonsterBrute)
            {
                return ArrowHitMaterial.Armor;
            }

            if (nearest is MonsterSkitter)
            {
                return ArrowHitMaterial.Flesh;
            }

            return ArrowHitMaterial.Bone;
        }

        private AudioClip PickVariant(AudioClip[] pool, SfxGroup group)
        {
            if (pool == null || pool.Length == 0)
            {
                return null;
            }

            if (pool.Length == 1)
            {
                return pool[0];
            }

            int lastIdx = lastVariantByGroup.TryGetValue(group, out int prev) ? prev : -1;
            int chosen = UnityEngine.Random.Range(0, pool.Length);
            if (chosen == lastIdx)
            {
                chosen = (chosen + 1 + UnityEngine.Random.Range(0, pool.Length - 1)) % pool.Length;
            }

            // Guard against null entries
            for (int attempt = 0; attempt < pool.Length; attempt++)
            {
                int idx = (chosen + attempt) % pool.Length;
                if (pool[idx] != null)
                {
                    lastVariantByGroup[group] = idx;
                    return pool[idx];
                }
            }

            return null;
        }

        // --- Dual-deck BGM crossfader & dynamic intensity ---

        private void RefreshBgmModeFromGameState()
        {
            if (boundGameManager == null)
            {
                bgmStateTargetGain = 1f;
                return;
            }

            switch (boundGameManager.CurrentState)
            {
                case GameManager.GameState.Title:
                    bgmStateTargetGain = 0.52f;
                    SetBgmTrack(false);
                    break;
                case GameManager.GameState.Paused:
                    bgmStateTargetGain = 0.44f;
                    break;
                case GameManager.GameState.Victory:
                    bgmStateTargetGain = 0.62f;
                    SetBgmTrack(false);
                    break;
                case GameManager.GameState.GameOver:
                    bgmStateTargetGain = 0.34f;
                    break;
                default:
                    bgmStateTargetGain = 1.0f;
                    bool shouldBeBoss = MonsterBoss.ActiveBoss != null || boundGameManager.EndlessTier > 0;
                    SetBgmTrack(shouldBeBoss);
                    break;
            }
        }

        private void SetBgmTrack(bool useBossTrack)
        {
            AudioClip desiredClip = useBossTrack && bgmBossClip != null ? bgmBossClip : bgmPastureClip;
            if (desiredClip == null)
            {
                return;
            }

            AudioSource currentDeck = bgmActiveIsA ? bgmDeckA : bgmDeckB;
            if (bgmTargetIsBoss == useBossTrack && currentDeck != null && currentDeck.clip == desiredClip)
            {
                return;
            }

            bgmTargetIsBoss = useBossTrack;

            // Swap target deck and crossfade smoothly
            bgmActiveIsA = !bgmActiveIsA;
            AudioSource nextDeck = bgmActiveIsA ? bgmDeckA : bgmDeckB;
            if (nextDeck != null)
            {
                nextDeck.clip = desiredClip;
                nextDeck.loop = true;
                nextDeck.mute = isMuted;
                if (!isMuted)
                {
                    nextDeck.Play();
                }
            }

            bgmCrossfadeProgress = 0f;
        }

        private void TriggerBgmDuck(float duckMultiplier, float holdSeconds)
        {
            bgmDuckGain = Mathf.Min(bgmDuckGain, Mathf.Clamp(duckMultiplier, 0.35f, 1f));
            bgmDuckHoldTimer = Mathf.Max(bgmDuckHoldTimer, holdSeconds);
        }

        private void UpdateBgmDynamics(float dt)
        {
            if (bgmDeckA == null || bgmDeckB == null)
            {
                return;
            }

            // Smooth combat intensity (monster density + recent combat pulse) -> gentle musical swell
            int activeMonsters = MonsterBase.ActiveMonsters.Count;
            float monsterDensity = Mathf.Clamp01(activeMonsters / 18f);
            combatActivityPulse = Mathf.Max(0f, combatActivityPulse - dt * 0.22f);
            float targetIntensity = Mathf.Clamp01(monsterDensity * 0.65f + combatActivityPulse * 0.45f);
            combatIntensity = Mathf.Lerp(combatIntensity, targetIntensity, 1f - Mathf.Exp(-1.6f * dt));

            // Smooth state gain (Playing / Paused / Title / GameOver)
            bgmStateGain = Mathf.Lerp(bgmStateGain, bgmStateTargetGain, 1f - Mathf.Exp(-4.0f * dt));

            // Smooth duck recovery
            if (bgmDuckHoldTimer > 0f)
            {
                bgmDuckHoldTimer = Mathf.Max(0f, bgmDuckHoldTimer - dt);
            }
            else
            {
                bgmDuckGain = Mathf.Lerp(bgmDuckGain, 1f, 1f - Mathf.Exp(-3.2f * dt));
            }

            // Equal-power crossfade progress
            if (bgmCrossfadeProgress < 1f)
            {
                bgmCrossfadeProgress = Mathf.Min(1f, bgmCrossfadeProgress + dt / BgmCrossfadeDuration);
            }

            float dynamicSwell = Mathf.Lerp(0.88f, 1.12f, combatIntensity);
            float masterBgm = Mathf.Clamp01(bgmVolume * bgmStateGain * bgmDuckGain * dynamicSwell);

            float fadeAngle = bgmCrossfadeProgress * Mathf.PI * 0.5f;
            float activeWeight = Mathf.Sin(fadeAngle);
            float inactiveWeight = Mathf.Cos(fadeAngle);

            AudioSource activeDeck = bgmActiveIsA ? bgmDeckA : bgmDeckB;
            AudioSource inactiveDeck = bgmActiveIsA ? bgmDeckB : bgmDeckA;

            activeDeck.volume = masterBgm * activeWeight;
            inactiveDeck.volume = masterBgm * inactiveWeight;

            if (bgmCrossfadeProgress >= 1f && inactiveDeck.isPlaying)
            {
                inactiveDeck.Stop();
            }
        }

        private void EnsureActiveBgmDeckPlaying()
        {
            AudioSource activeDeck = bgmActiveIsA ? bgmDeckA : bgmDeckB;
            if (activeDeck != null && activeDeck.clip != null && !activeDeck.isPlaying)
            {
                activeDeck.Play();
            }
        }

        // --- Scene event wiring ---

        private void BindSceneEvents()
        {
            GameManager gm = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();
            if (gm != boundGameManager)
            {
                if (boundGameManager != null)
                {
                    boundGameManager.OnStateChanged -= HandleGameStateChanged;
                }

                boundGameManager = gm;
                if (boundGameManager != null)
                {
                    boundGameManager.OnStateChanged += HandleGameStateChanged;
                    RefreshBgmModeFromGameState();
                }
            }

            PlayerCombat pc = boundGameManager != null && boundGameManager.PlayerCombat != null
                ? boundGameManager.PlayerCombat
                : FindFirstObjectByType<PlayerCombat>();
            if (pc != boundPlayerCombat)
            {
                if (boundPlayerCombat != null)
                {
                    boundPlayerCombat.OnMultishot -= HandleMultishot;
                    boundPlayerCombat.OnDodge -= HandleDodge;
                }

                boundPlayerCombat = pc;
                if (boundPlayerCombat != null)
                {
                    boundPlayerCombat.OnMultishot += HandleMultishot;
                    boundPlayerCombat.OnDodge += HandleDodge;
                    cachedPlayerTransform = boundPlayerCombat.transform;
                }
            }

            PlayerStats ps = boundGameManager != null && boundGameManager.PlayerStats != null
                ? boundGameManager.PlayerStats
                : FindFirstObjectByType<PlayerStats>();
            if (ps != boundPlayerStats)
            {
                if (boundPlayerStats != null)
                {
                    boundPlayerStats.OnLevelUp -= HandleLevelUp;
                }

                boundPlayerStats = ps;
                if (boundPlayerStats != null)
                {
                    boundPlayerStats.OnLevelUp += HandleLevelUp;
                }
            }

            LootManager lm = LootManager.Instance != null
                ? LootManager.Instance
                : (boundGameManager != null ? boundGameManager.LootManager : FindFirstObjectByType<LootManager>());
            if (lm != boundLootManager)
            {
                if (boundLootManager != null)
                {
                    boundLootManager.OnItemCollected -= HandleItemCollected;
                }

                boundLootManager = lm;
                if (boundLootManager != null)
                {
                    boundLootManager.OnItemCollected += HandleItemCollected;
                }
            }

            if (cachedPlayerTransform == null)
            {
                PlayerController ctrl = boundGameManager != null && boundGameManager.PlayerController != null
                    ? boundGameManager.PlayerController
                    : FindFirstObjectByType<PlayerController>();
                if (ctrl != null)
                {
                    cachedPlayerTransform = ctrl.transform;
                }
            }
        }

        private void UnbindSceneEvents()
        {
            if (boundGameManager != null)
            {
                boundGameManager.OnStateChanged -= HandleGameStateChanged;
                boundGameManager = null;
            }

            if (boundPlayerCombat != null)
            {
                boundPlayerCombat.OnMultishot -= HandleMultishot;
                boundPlayerCombat.OnDodge -= HandleDodge;
                boundPlayerCombat = null;
            }

            if (boundPlayerStats != null)
            {
                boundPlayerStats.OnLevelUp -= HandleLevelUp;
                boundPlayerStats = null;
            }

            if (boundLootManager != null)
            {
                boundLootManager.OnItemCollected -= HandleItemCollected;
                boundLootManager = null;
            }

            cachedPlayerTransform = null;
        }

        // --- Initialization & clip loading ---

        private void InitializeAudioSources()
        {
            bgmDeckA = gameObject.AddComponent<AudioSource>();
            bgmDeckA.playOnAwake = false;
            bgmDeckA.loop = true;
            bgmDeckA.spatialBlend = 0f;
            bgmDeckA.priority = 0;
            bgmDeckA.volume = Mathf.Clamp01(bgmVolume);

            bgmDeckB = gameObject.AddComponent<AudioSource>();
            bgmDeckB.playOnAwake = false;
            bgmDeckB.loop = true;
            bgmDeckB.spatialBlend = 0f;
            bgmDeckB.priority = 0;
            bgmDeckB.volume = 0f;

            sfxVoices = new SfxVoiceState[SfxPoolSize];
            for (int i = 0; i < SfxPoolSize; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                sfxVoices[i] = new SfxVoiceState
                {
                    Source = src,
                    BaseVolume = 0f,
                    Priority = VoicePriority.Low,
                    StartTime = 0f
                };
            }
        }

        private void LoadAudioClips()
        {
            if (clipsLoaded)
            {
                return;
            }

            clipsLoaded = true;

            AudioLibrary library = Resources.Load<AudioLibrary>("AudioLibrary");

            bowShootClips = ResolveVariantArray(
                library != null ? library.bowShootVariants : null,
                library != null ? library.bowShoot : null,
                new[] { "Audio/SFX/bow_shoot", "Audio/SFX/bow_shoot_02", "Audio/SFX/bow_shoot_03" },
                new[] { "Assets/Audio/SFX/bow_shoot.ogg", "Assets/Audio/SFX/bow_shoot_02.ogg", "Assets/Audio/SFX/bow_shoot_03.ogg" });

            bowMultishotClips = ResolveVariantArray(
                library != null ? library.bowMultishotVariants : null,
                null,
                new[] { "Audio/SFX/bow_multishot_01", "Audio/SFX/bow_multishot_02" },
                new[] { "Assets/Audio/SFX/bow_multishot_01.ogg", "Assets/Audio/SFX/bow_multishot_02.ogg" },
                bowShootClips);

            bowDrawClips = ResolveVariantArray(
                library != null ? library.bowDrawVariants : null,
                null,
                new[] { "Audio/SFX/bow_draw_01", "Audio/SFX/bow_draw_02" },
                new[] { "Assets/Audio/SFX/bow_draw_01.ogg", "Assets/Audio/SFX/bow_draw_02.ogg" });

            bowWhooshClips = ResolveVariantArray(
                library != null ? library.bowWhooshVariants : null,
                null,
                new[] { "Audio/SFX/bow_whoosh_01", "Audio/SFX/bow_whoosh_02" },
                new[] { "Assets/Audio/SFX/bow_whoosh_01.ogg", "Assets/Audio/SFX/bow_whoosh_02.ogg" });

            arrowHitBoneClips = ResolveVariantArray(
                library != null ? library.arrowHitBoneVariants : null,
                library != null ? library.arrowHit : null,
                new[] { "Audio/SFX/arrow_hit", "Audio/SFX/arrow_hit_bone_02", "Audio/SFX/arrow_hit_bone_03" },
                new[] { "Assets/Audio/SFX/arrow_hit.ogg", "Assets/Audio/SFX/arrow_hit_bone_02.ogg", "Assets/Audio/SFX/arrow_hit_bone_03.ogg" });

            arrowHitFleshClips = ResolveVariantArray(
                library != null ? library.arrowHitFleshVariants : null,
                null,
                new[] { "Audio/SFX/arrow_hit_flesh_01", "Audio/SFX/arrow_hit_flesh_02" },
                new[] { "Assets/Audio/SFX/arrow_hit_flesh_01.ogg", "Assets/Audio/SFX/arrow_hit_flesh_02.ogg" },
                arrowHitBoneClips);

            arrowHitArmorClips = ResolveVariantArray(
                library != null ? library.arrowHitArmorVariants : null,
                null,
                new[] { "Audio/SFX/arrow_hit_armor_01", "Audio/SFX/arrow_hit_armor_02" },
                new[] { "Assets/Audio/SFX/arrow_hit_armor_01.ogg", "Assets/Audio/SFX/arrow_hit_armor_02.ogg" },
                arrowHitBoneClips);

            arrowCritClips = ResolveVariantArray(
                library != null ? library.arrowCritVariants : null,
                null,
                new[] { "Audio/SFX/arrow_crit_01", "Audio/SFX/arrow_crit_02" },
                new[] { "Assets/Audio/SFX/arrow_crit_01.ogg", "Assets/Audio/SFX/arrow_crit_02.ogg" },
                arrowHitArmorClips);

            monsterDeathNormalClips = ResolveVariantArray(
                library != null ? library.monsterDeathNormalVariants : null,
                library != null ? library.monsterDeath : null,
                new[] { "Audio/SFX/monster_death", "Audio/SFX/monster_death_02", "Audio/SFX/monster_death_03" },
                new[] { "Assets/Audio/SFX/monster_death.ogg", "Assets/Audio/SFX/monster_death_02.ogg", "Assets/Audio/SFX/monster_death_03.ogg" });

            monsterDeathSmallClips = ResolveVariantArray(
                library != null ? library.monsterDeathSmallVariants : null,
                null,
                new[] { "Audio/SFX/monster_death_small_01", "Audio/SFX/monster_death_small_02" },
                new[] { "Assets/Audio/SFX/monster_death_small_01.ogg", "Assets/Audio/SFX/monster_death_small_02.ogg" },
                monsterDeathNormalClips);

            monsterDeathHeavyClips = ResolveVariantArray(
                library != null ? library.monsterDeathHeavyVariants : null,
                null,
                new[] { "Audio/SFX/monster_death_heavy_01", "Audio/SFX/monster_death_heavy_02" },
                new[] { "Assets/Audio/SFX/monster_death_heavy_01.ogg", "Assets/Audio/SFX/monster_death_heavy_02.ogg" },
                monsterDeathNormalClips);

            monsterDeathBossClip = ResolveClip(
                library != null ? library.monsterDeathBoss : null,
                "Audio/SFX/monster_death_boss",
                "Assets/Audio/SFX/monster_death_boss.ogg");

            playerHurtClips = ResolveVariantArray(
                library != null ? library.playerHurtVariants : null,
                library != null ? library.playerHurt : null,
                new[] { "Audio/SFX/player_hurt", "Audio/SFX/player_hurt_02", "Audio/SFX/player_hurt_03" },
                new[] { "Assets/Audio/SFX/player_hurt.ogg", "Assets/Audio/SFX/player_hurt_02.ogg", "Assets/Audio/SFX/player_hurt_03.ogg" });

            dodgeRollClips = ResolveVariantArray(
                library != null ? library.dodgeRollVariants : null,
                null,
                new[] { "Audio/SFX/dodge_roll_01", "Audio/SFX/dodge_roll_02", "Audio/SFX/dodge_roll_03" },
                new[] { "Assets/Audio/SFX/dodge_roll_01.ogg", "Assets/Audio/SFX/dodge_roll_02.ogg", "Assets/Audio/SFX/dodge_roll_03.ogg" });

            potionDrinkClips = ResolveVariantArray(
                library != null ? library.potionDrinkVariants : null,
                library != null ? library.potionDrink : null,
                new[] { "Audio/SFX/potion_drink", "Audio/SFX/potion_drink_02" },
                new[] { "Assets/Audio/SFX/potion_drink.ogg", "Assets/Audio/SFX/potion_drink_02.ogg" });

            levelUpClips = ResolveVariantArray(
                library != null ? library.levelUpVariants : null,
                null,
                new[] { "Audio/SFX/level_up_01", "Audio/SFX/level_up_02" },
                new[] { "Assets/Audio/SFX/level_up_01.ogg", "Assets/Audio/SFX/level_up_02.ogg" });

            lootCommonClips = ResolveVariantArray(
                library != null ? library.lootCommonVariants : null,
                null,
                new[] { "Audio/SFX/loot_common_01", "Audio/SFX/loot_common_02" },
                new[] { "Assets/Audio/SFX/loot_common_01.ogg", "Assets/Audio/SFX/loot_common_02.ogg" });

            lootFineClips = ResolveVariantArray(
                library != null ? library.lootFineVariants : null,
                null,
                new[] { "Audio/SFX/loot_fine_01", "Audio/SFX/loot_fine_02" },
                new[] { "Assets/Audio/SFX/loot_fine_01.ogg", "Assets/Audio/SFX/loot_fine_02.ogg" },
                lootCommonClips);

            lootGildedClips = ResolveVariantArray(
                library != null ? library.lootGildedVariants : null,
                null,
                new[] { "Audio/SFX/loot_gilded_01", "Audio/SFX/loot_gilded_02" },
                new[] { "Assets/Audio/SFX/loot_gilded_01.ogg", "Assets/Audio/SFX/loot_gilded_02.ogg" },
                lootFineClips);

            lootRelicClip = ResolveClip(
                library != null ? library.lootRelic : null,
                "Audio/SFX/loot_relic",
                "Assets/Audio/SFX/loot_relic.ogg");

            uiClickClips = ResolveVariantArray(
                library != null ? library.uiClickVariants : null,
                library != null ? library.uiClick : null,
                new[] { "Audio/SFX/ui_click", "Audio/SFX/ui_click_02", "Audio/SFX/ui_click_03" },
                new[] { "Assets/Audio/SFX/ui_click.ogg", "Assets/Audio/SFX/ui_click_02.ogg", "Assets/Audio/SFX/ui_click_03.ogg" });

            waveHornClips = ResolveVariantArray(
                library != null ? library.waveHornVariants : null,
                library != null ? library.waveHorn : null,
                new[] { "Audio/SFX/wave_horn", "Audio/SFX/wave_horn_02" },
                new[] { "Assets/Audio/SFX/wave_horn.ogg", "Assets/Audio/SFX/wave_horn_02.ogg" });

            bossSpawnClips = ResolveVariantArray(
                library != null ? library.bossSpawnVariants : null,
                null,
                new[] { "Audio/SFX/boss_spawn_01", "Audio/SFX/boss_spawn_02" },
                new[] { "Assets/Audio/SFX/boss_spawn_01.ogg", "Assets/Audio/SFX/boss_spawn_02.ogg" },
                waveHornClips);

            bgmPastureClip = ResolveClip(
                library != null ? library.bgmDarkPasture : null,
                "Audio/Music/bgm_dark_pasture",
                "Assets/Audio/Music/bgm_dark_pasture.ogg");

            bgmBossClip = ResolveClip(
                library != null ? library.bgmBossEndless : null,
                "Audio/Music/bgm_boss_endless",
                "Assets/Audio/Music/bgm_boss_endless.ogg");
        }

        private static AudioClip[] ResolveVariantArray(
            AudioClip[] fromLibrary,
            AudioClip legacySingle,
            string[] resourcesPaths,
            string[] editorPaths,
            AudioClip[] fallbackArray = null)
        {
            List<AudioClip> results = new List<AudioClip>(resourcesPaths.Length);

            if (fromLibrary != null)
            {
                for (int i = 0; i < fromLibrary.Length; i++)
                {
                    if (fromLibrary[i] != null)
                    {
                        results.Add(fromLibrary[i]);
                    }
                }
            }

            if (results.Count == 0)
            {
                for (int i = 0; i < resourcesPaths.Length; i++)
                {
                    AudioClip c = ResolveClip(null, resourcesPaths[i], editorPaths[i]);
                    if (c != null)
                    {
                        results.Add(c);
                    }
                }
            }

            if (results.Count == 0 && legacySingle != null)
            {
                results.Add(legacySingle);
            }

            if (results.Count == 0 && fallbackArray != null && fallbackArray.Length > 0)
            {
                return fallbackArray;
            }

            return results.ToArray();
        }

        private static AudioClip ResolveClip(AudioClip current, string resourcesPath, string editorAssetPath)
        {
            if (current != null)
            {
                return current;
            }

            AudioClip fromResources = Resources.Load<AudioClip>(resourcesPath);
            if (fromResources != null)
            {
                return fromResources;
            }

#if UNITY_EDITOR
            return AssetDatabase.LoadAssetAtPath<AudioClip>(editorAssetPath);
#else
            return null;
#endif
        }

        private void StartBgmIfReady()
        {
            if (bgmDeckA == null || bgmPastureClip == null)
            {
                return;
            }

            AudioSource activeDeck = bgmActiveIsA ? bgmDeckA : bgmDeckB;
            if (activeDeck.clip == null)
            {
                activeDeck.clip = bgmTargetIsBoss && bgmBossClip != null ? bgmBossClip : bgmPastureClip;
                activeDeck.loop = true;
                activeDeck.volume = Mathf.Clamp01(bgmVolume * bgmStateGain);
                bgmCrossfadeProgress = 1f;
            }

            activeDeck.mute = isMuted;
            if (!isMuted && !activeDeck.isPlaying)
            {
                activeDeck.Play();
            }
        }

        private void ApplyMuteState()
        {
            if (bgmDeckA != null)
            {
                bgmDeckA.mute = isMuted;
            }

            if (bgmDeckB != null)
            {
                bgmDeckB.mute = isMuted;
            }

            if (sfxVoices != null)
            {
                for (int i = 0; i < sfxVoices.Length; i++)
                {
                    if (sfxVoices[i].Source != null)
                    {
                        sfxVoices[i].Source.mute = isMuted;
                    }
                }
            }
        }
    }
}
