using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
#endif

namespace DarkPasture
{
    /// <summary>
    /// ScriptableObject container holding serialized references to all Dark Pasture SFX variants and BGM tracks.
    /// Keeps all legacy single-clip fields intact for AudioLibraryAutoBuilder compatibility while adding
    /// full multi-variant arrays and Boss/Endless BGM synchronized automatically via AudioLibraryExtendedAutoBuilder.
    /// </summary>
    public class AudioLibrary : ScriptableObject
    {
        [Header("SFX (Legacy Primary References)")]
        public AudioClip bowShoot;
        public AudioClip arrowHit;
        public AudioClip monsterDeath;
        public AudioClip playerHurt;
        public AudioClip potionDrink;
        public AudioClip uiClick;
        public AudioClip waveHorn;

        [Header("Music")]
        public AudioClip bgmDarkPasture;
        public AudioClip bgmBossEndless;

        [Header("Bow & Arrow Variants")]
        public AudioClip[] bowShootVariants;
        public AudioClip[] bowMultishotVariants;
        public AudioClip[] bowDrawVariants;
        public AudioClip[] bowWhooshVariants;

        [Header("Arrow Impact & Crit Variants")]
        public AudioClip[] arrowHitBoneVariants;
        public AudioClip[] arrowHitFleshVariants;
        public AudioClip[] arrowHitArmorVariants;
        public AudioClip[] arrowCritVariants;

        [Header("Monster Death Variants")]
        public AudioClip[] monsterDeathNormalVariants;
        public AudioClip[] monsterDeathSmallVariants;
        public AudioClip[] monsterDeathHeavyVariants;
        public AudioClip monsterDeathBoss;

        [Header("Player & Progression Variants")]
        public AudioClip[] playerHurtVariants;
        public AudioClip[] dodgeRollVariants;
        public AudioClip[] potionDrinkVariants;
        public AudioClip[] levelUpVariants;

        [Header("Loot Rarity Variants")]
        public AudioClip[] lootCommonVariants;
        public AudioClip[] lootFineVariants;
        public AudioClip[] lootGildedVariants;
        public AudioClip lootRelic;

        [Header("UI, Waves & Boss Stingers")]
        public AudioClip[] uiClickVariants;
        public AudioClip[] waveHornVariants;
        public AudioClip[] bossSpawnVariants;
    }

#if UNITY_EDITOR
    /// <summary>
    /// Editor/build-time synchronizer for all expanded SFX variants and Boss/Endless BGM inside
    /// Assets/Resources/AudioLibrary.asset. Runs after AudioLibraryAutoBuilder (callbackOrder = 10)
    /// so GameCI WebGL builds package every variant without touching Editor/AudioLibraryAutoBuilder.cs.
    /// </summary>
    [InitializeOnLoad]
    public sealed class AudioLibraryExtendedAutoBuilder : IPreprocessBuildWithReport
    {
        private const string ResourcesFolderPath = "Assets/Resources";
        private const string LibraryAssetPath = "Assets/Resources/AudioLibrary.asset";

        public int callbackOrder => 10;

        static AudioLibraryExtendedAutoBuilder()
        {
            EditorApplication.delayCall += SyncQuiet;
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            SyncExtendedLibrary();
        }

        public static void SyncExtendedLibrary()
        {
            if (!AssetDatabase.IsValidFolder(ResourcesFolderPath))
            {
                AssetDatabase.CreateFolder("Assets", "Resources");
            }

            AudioLibrary library = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryAssetPath);
            bool created = false;
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(library, LibraryAssetPath);
                created = true;
            }

            bool dirty = created;

            dirty |= AssignClip(ref library.bowShoot, "Assets/Audio/SFX/bow_shoot.ogg");
            dirty |= AssignClip(ref library.arrowHit, "Assets/Audio/SFX/arrow_hit.ogg");
            dirty |= AssignClip(ref library.monsterDeath, "Assets/Audio/SFX/monster_death.ogg");
            dirty |= AssignClip(ref library.playerHurt, "Assets/Audio/SFX/player_hurt.ogg");
            dirty |= AssignClip(ref library.potionDrink, "Assets/Audio/SFX/potion_drink.ogg");
            dirty |= AssignClip(ref library.uiClick, "Assets/Audio/SFX/ui_click.ogg");
            dirty |= AssignClip(ref library.waveHorn, "Assets/Audio/SFX/wave_horn.ogg");

            dirty |= AssignClip(ref library.bgmDarkPasture, "Assets/Audio/Music/bgm_dark_pasture.ogg");
            dirty |= AssignClip(ref library.bgmBossEndless, "Assets/Audio/Music/bgm_boss_endless.ogg");

            dirty |= AssignArray(ref library.bowShootVariants, new[]
            {
                "Assets/Audio/SFX/bow_shoot.ogg",
                "Assets/Audio/SFX/bow_shoot_02.ogg",
                "Assets/Audio/SFX/bow_shoot_03.ogg"
            });
            dirty |= AssignArray(ref library.bowMultishotVariants, new[]
            {
                "Assets/Audio/SFX/bow_multishot_01.ogg",
                "Assets/Audio/SFX/bow_multishot_02.ogg"
            });
            dirty |= AssignArray(ref library.bowDrawVariants, new[]
            {
                "Assets/Audio/SFX/bow_draw_01.ogg",
                "Assets/Audio/SFX/bow_draw_02.ogg"
            });
            dirty |= AssignArray(ref library.bowWhooshVariants, new[]
            {
                "Assets/Audio/SFX/bow_whoosh_01.ogg",
                "Assets/Audio/SFX/bow_whoosh_02.ogg"
            });

            dirty |= AssignArray(ref library.arrowHitBoneVariants, new[]
            {
                "Assets/Audio/SFX/arrow_hit.ogg",
                "Assets/Audio/SFX/arrow_hit_bone_02.ogg",
                "Assets/Audio/SFX/arrow_hit_bone_03.ogg"
            });
            dirty |= AssignArray(ref library.arrowHitFleshVariants, new[]
            {
                "Assets/Audio/SFX/arrow_hit_flesh_01.ogg",
                "Assets/Audio/SFX/arrow_hit_flesh_02.ogg"
            });
            dirty |= AssignArray(ref library.arrowHitArmorVariants, new[]
            {
                "Assets/Audio/SFX/arrow_hit_armor_01.ogg",
                "Assets/Audio/SFX/arrow_hit_armor_02.ogg"
            });
            dirty |= AssignArray(ref library.arrowCritVariants, new[]
            {
                "Assets/Audio/SFX/arrow_crit_01.ogg",
                "Assets/Audio/SFX/arrow_crit_02.ogg"
            });

            dirty |= AssignArray(ref library.monsterDeathNormalVariants, new[]
            {
                "Assets/Audio/SFX/monster_death.ogg",
                "Assets/Audio/SFX/monster_death_02.ogg",
                "Assets/Audio/SFX/monster_death_03.ogg"
            });
            dirty |= AssignArray(ref library.monsterDeathSmallVariants, new[]
            {
                "Assets/Audio/SFX/monster_death_small_01.ogg",
                "Assets/Audio/SFX/monster_death_small_02.ogg"
            });
            dirty |= AssignArray(ref library.monsterDeathHeavyVariants, new[]
            {
                "Assets/Audio/SFX/monster_death_heavy_01.ogg",
                "Assets/Audio/SFX/monster_death_heavy_02.ogg"
            });
            dirty |= AssignClip(ref library.monsterDeathBoss, "Assets/Audio/SFX/monster_death_boss.ogg");

            dirty |= AssignArray(ref library.playerHurtVariants, new[]
            {
                "Assets/Audio/SFX/player_hurt.ogg",
                "Assets/Audio/SFX/player_hurt_02.ogg",
                "Assets/Audio/SFX/player_hurt_03.ogg"
            });
            dirty |= AssignArray(ref library.dodgeRollVariants, new[]
            {
                "Assets/Audio/SFX/dodge_roll_01.ogg",
                "Assets/Audio/SFX/dodge_roll_02.ogg",
                "Assets/Audio/SFX/dodge_roll_03.ogg"
            });
            dirty |= AssignArray(ref library.potionDrinkVariants, new[]
            {
                "Assets/Audio/SFX/potion_drink.ogg",
                "Assets/Audio/SFX/potion_drink_02.ogg"
            });
            dirty |= AssignArray(ref library.levelUpVariants, new[]
            {
                "Assets/Audio/SFX/level_up_01.ogg",
                "Assets/Audio/SFX/level_up_02.ogg"
            });

            dirty |= AssignArray(ref library.lootCommonVariants, new[]
            {
                "Assets/Audio/SFX/loot_common_01.ogg",
                "Assets/Audio/SFX/loot_common_02.ogg"
            });
            dirty |= AssignArray(ref library.lootFineVariants, new[]
            {
                "Assets/Audio/SFX/loot_fine_01.ogg",
                "Assets/Audio/SFX/loot_fine_02.ogg"
            });
            dirty |= AssignArray(ref library.lootGildedVariants, new[]
            {
                "Assets/Audio/SFX/loot_gilded_01.ogg",
                "Assets/Audio/SFX/loot_gilded_02.ogg"
            });
            dirty |= AssignClip(ref library.lootRelic, "Assets/Audio/SFX/loot_relic.ogg");

            dirty |= AssignArray(ref library.uiClickVariants, new[]
            {
                "Assets/Audio/SFX/ui_click.ogg",
                "Assets/Audio/SFX/ui_click_02.ogg",
                "Assets/Audio/SFX/ui_click_03.ogg"
            });
            dirty |= AssignArray(ref library.waveHornVariants, new[]
            {
                "Assets/Audio/SFX/wave_horn.ogg",
                "Assets/Audio/SFX/wave_horn_02.ogg"
            });
            dirty |= AssignArray(ref library.bossSpawnVariants, new[]
            {
                "Assets/Audio/SFX/boss_spawn_01.ogg",
                "Assets/Audio/SFX/boss_spawn_02.ogg"
            });

            if (dirty)
            {
                EditorUtility.SetDirty(library);
                AssetDatabase.SaveAssets();
                Debug.Log("[DarkPasture] Synced extended AudioLibrary variants & Boss BGM at " + LibraryAssetPath);
            }
        }

        private static void SyncQuiet()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            SyncExtendedLibrary();
        }

        private static bool AssignClip(ref AudioClip target, string assetPath)
        {
            AudioClip loaded = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
            if (loaded != null && target != loaded)
            {
                target = loaded;
                return true;
            }

            return false;
        }

        private static bool AssignArray(ref AudioClip[] target, string[] paths)
        {
            AudioClip[] loaded = new AudioClip[paths.Length];
            int validCount = 0;
            for (int i = 0; i < paths.Length; i++)
            {
                loaded[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(paths[i]);
                if (loaded[i] != null)
                {
                    validCount++;
                }
            }

            if (validCount == 0)
            {
                return false;
            }

            if (target != null && target.Length == loaded.Length)
            {
                bool same = true;
                for (int i = 0; i < loaded.Length; i++)
                {
                    if (target[i] != loaded[i])
                    {
                        same = false;
                        break;
                    }
                }

                if (same)
                {
                    return false;
                }
            }

            target = loaded;
            return true;
        }
    }
#endif
}
