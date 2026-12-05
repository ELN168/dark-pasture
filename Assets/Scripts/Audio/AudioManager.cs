using System;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace DarkPasture
{
    /// <summary>
    /// Self-bootstrapping Unity AudioSource-based manager for Dark Pasture SFX and BGM.
    /// Auto-spawns after scene load via RuntimeInitializeOnLoadMethod so BootstrapGrayBox.cs
    /// needs zero edits. Uses a pooled array of 2D AudioSources with +/-8% pitch randomization
    /// for combat SFX, a low-volume looping BGM source, and a PlayerPrefs-backed mute toggle.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public const string MutePrefsKey = "DarkPasture_AudioMuted";

        private const int SfxPoolSize = 10;
        private const float DefaultPitchVariance = 0.08f;
        private const float DefaultBgmVolume = 0.24f;
        private const float DefaultSfxMasterVolume = 0.85f;

        private const float ArrowHitMinInterval = 0.035f;
        private const float MonsterDeathMinInterval = 0.045f;
        private const float WaveHornMinInterval = 6.0f;

        public static AudioManager Instance { get; private set; }

        [Header("Volume Tuning")]
        [SerializeField, Range(0f, 1f)] private float bgmVolume = DefaultBgmVolume;
        [SerializeField, Range(0f, 1f)] private float sfxMasterVolume = DefaultSfxMasterVolume;

        private AudioClip bowShootClip;
        private AudioClip arrowHitClip;
        private AudioClip monsterDeathClip;
        private AudioClip playerHurtClip;
        private AudioClip potionDrinkClip;
        private AudioClip uiClickClip;
        private AudioClip waveHornClip;
        private AudioClip bgmClip;

        private AudioSource bgmSource;
        private AudioSource[] sfxPool;
        private int nextPoolIndex;
        private bool isMuted;
        private bool clipsLoaded;

        private float lastArrowHitTime = -10f;
        private float lastMonsterDeathTime = -10f;
        private float lastWaveHornTime = -10f;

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

        private void OnEnable()
        {
            MonsterBase.OnMonsterDied += HandleMonsterDied;
            MonsterBoss.OnBossSpawned += HandleBossSpawned;
        }

        private void OnDisable()
        {
            MonsterBase.OnMonsterDied -= HandleMonsterDied;
            MonsterBoss.OnBossSpawned -= HandleBossSpawned;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.M))
            {
                ToggleMute();
            }

            // WebGL browsers block autoplay until the first user gesture; retry BGM playback smoothly.
            if (!isMuted && bgmSource != null && bgmSource.clip != null && !bgmSource.isPlaying)
            {
                if (Input.anyKeyDown || Input.GetMouseButtonDown(0) || Input.touchCount > 0)
                {
                    bgmSource.Play();
                }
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
            if (isMuted || clip == null || sfxPool == null || sfxPool.Length == 0)
            {
                return;
            }

            AudioSource src = AcquireSfxSource();
            if (src == null)
            {
                return;
            }

            float pitch = randomizePitch
                ? basePitch * UnityEngine.Random.Range(1f - DefaultPitchVariance, 1f + DefaultPitchVariance)
                : basePitch;

            src.clip = clip;
            src.volume = Mathf.Clamp01(volumeScale * sfxMasterVolume);
            src.pitch = Mathf.Clamp(pitch, 0.5f, 2.0f);
            src.Play();
        }

        /// <summary>
        /// Ensures BGM is started if clips are loaded and audio is not muted.
        /// Safe to call from GameManager.Start() on initial load or scene reload.
        /// </summary>
        public void EnsureBgmPlaying()
        {
            ApplyMuteState();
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
                PlaySFX(uiClickClip, 0.55f, 1f, false);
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

        // --- Convenience static gameplay hooks ---

        public static void PlayBowShoot(float volumeScale = 0.72f)
        {
            AudioManager mgr = EnsureInstance();
            mgr.PlaySFX(mgr.bowShootClip, volumeScale, 1f, true);
        }

        public static void PlayArrowHit(float volumeScale = 0.65f)
        {
            AudioManager mgr = EnsureInstance();
            float now = Time.time;
            if (now - mgr.lastArrowHitTime < ArrowHitMinInterval)
            {
                return;
            }

            mgr.lastArrowHitTime = now;
            mgr.PlaySFX(mgr.arrowHitClip, volumeScale, 1f, true);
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
            mgr.PlaySFX(mgr.monsterDeathClip, volumeScale, 1f, true);
        }

        public static void PlayPlayerHurt(float volumeScale = 0.85f)
        {
            AudioManager mgr = EnsureInstance();
            mgr.PlaySFX(mgr.playerHurtClip, volumeScale, 1f, true);
        }

        public static void PlayPotionDrink(float volumeScale = 0.80f)
        {
            AudioManager mgr = EnsureInstance();
            mgr.PlaySFX(mgr.potionDrinkClip, volumeScale, 1f, true);
        }

        public static void PlayUiClick(float volumeScale = 0.60f)
        {
            AudioManager mgr = EnsureInstance();
            mgr.PlaySFX(mgr.uiClickClip, volumeScale, 1f, true);
        }

        public static void PlayLootPickup(float volumeScale = 0.65f)
        {
            AudioManager mgr = EnsureInstance();
            mgr.PlaySFX(mgr.uiClickClip, volumeScale, 1.18f, true);
        }

        public static void PlayWaveHorn(bool isBoss = false)
        {
            AudioManager mgr = EnsureInstance();
            float now = Time.time;
            if (!isBoss && now - mgr.lastWaveHornTime < WaveHornMinInterval)
            {
                return;
            }

            mgr.lastWaveHornTime = now;
            float vol = isBoss ? 0.82f : 0.62f;
            float basePitch = isBoss ? 0.90f : 1.0f;
            mgr.PlaySFX(mgr.waveHornClip, vol, basePitch, !isBoss);
        }

        private void HandleMonsterDied(MonsterBase monster)
        {
            if (monster == null)
            {
                return;
            }

            float vol = monster is MonsterBoss ? 0.95f : 0.72f;
            PlayMonsterDeath(vol);
        }

        private void HandleBossSpawned(MonsterBoss boss)
        {
            if (boss == null)
            {
                return;
            }

            PlayWaveHorn(true);
        }

        private void InitializeAudioSources()
        {
            bgmSource = gameObject.AddComponent<AudioSource>();
            bgmSource.playOnAwake = false;
            bgmSource.loop = true;
            bgmSource.spatialBlend = 0f;
            bgmSource.volume = Mathf.Clamp01(bgmVolume);

            sfxPool = new AudioSource[SfxPoolSize];
            for (int i = 0; i < SfxPoolSize; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                sfxPool[i] = src;
            }
        }

        private AudioSource AcquireSfxSource()
        {
            for (int i = 0; i < sfxPool.Length; i++)
            {
                int idx = (nextPoolIndex + i) % sfxPool.Length;
                if (sfxPool[idx] != null && !sfxPool[idx].isPlaying)
                {
                    nextPoolIndex = (idx + 1) % sfxPool.Length;
                    return sfxPool[idx];
                }
            }

            AudioSource fallback = sfxPool[nextPoolIndex];
            nextPoolIndex = (nextPoolIndex + 1) % sfxPool.Length;
            return fallback;
        }

        private void LoadAudioClips()
        {
            if (clipsLoaded)
            {
                return;
            }

            clipsLoaded = true;

            // Primary path: Resources/AudioLibrary.asset (auto-generated by AudioLibraryAutoBuilder)
            AudioLibrary library = Resources.Load<AudioLibrary>("AudioLibrary");
            if (library != null)
            {
                bowShootClip = library.bowShoot;
                arrowHitClip = library.arrowHit;
                monsterDeathClip = library.monsterDeath;
                playerHurtClip = library.playerHurt;
                potionDrinkClip = library.potionDrink;
                uiClickClip = library.uiClick;
                waveHornClip = library.waveHorn;
                bgmClip = library.bgmDarkPasture;
            }

            // Fallback path: direct Resources/Audio/... lookup or Editor AssetDatabase lookup
            bowShootClip = ResolveClip(bowShootClip, "Audio/SFX/bow_shoot", "Assets/Audio/SFX/bow_shoot.ogg");
            arrowHitClip = ResolveClip(arrowHitClip, "Audio/SFX/arrow_hit", "Assets/Audio/SFX/arrow_hit.ogg");
            monsterDeathClip = ResolveClip(monsterDeathClip, "Audio/SFX/monster_death", "Assets/Audio/SFX/monster_death.ogg");
            playerHurtClip = ResolveClip(playerHurtClip, "Audio/SFX/player_hurt", "Assets/Audio/SFX/player_hurt.ogg");
            potionDrinkClip = ResolveClip(potionDrinkClip, "Audio/SFX/potion_drink", "Assets/Audio/SFX/potion_drink.ogg");
            uiClickClip = ResolveClip(uiClickClip, "Audio/SFX/ui_click", "Assets/Audio/SFX/ui_click.ogg");
            waveHornClip = ResolveClip(waveHornClip, "Audio/SFX/wave_horn", "Assets/Audio/SFX/wave_horn.ogg");
            bgmClip = ResolveClip(bgmClip, "Audio/Music/bgm_dark_pasture", "Assets/Audio/Music/bgm_dark_pasture.ogg");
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
            if (bgmSource == null || bgmClip == null)
            {
                return;
            }

            bgmSource.clip = bgmClip;
            bgmSource.loop = true;
            bgmSource.volume = Mathf.Clamp01(bgmVolume);
            bgmSource.mute = isMuted;

            if (!isMuted && !bgmSource.isPlaying)
            {
                bgmSource.Play();
            }
        }

        private void ApplyMuteState()
        {
            if (bgmSource != null)
            {
                bgmSource.mute = isMuted;
            }

            if (sfxPool != null)
            {
                for (int i = 0; i < sfxPool.Length; i++)
                {
                    if (sfxPool[i] != null)
                    {
                        sfxPool[i].mute = isMuted;
                    }
                }
            }
        }
    }
}
