#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DarkPasture.Editor
{
    /// <summary>
    /// Keeps Assets/Resources/AudioLibrary.asset synchronized with the audio clips under
    /// Assets/Audio/SFX/ and Assets/Audio/Music/ on Editor load and before any player build.
    /// Avoids editing BootstrapGrayBox.cs while ensuring WebGL/Mobile builds include all audio.
    /// </summary>
    [InitializeOnLoad]
    public sealed class AudioLibraryAutoBuilder : IPreprocessBuildWithReport
    {
        private const string ResourcesFolderPath = "Assets/Resources";
        private const string LibraryAssetPath = "Assets/Resources/AudioLibrary.asset";

        public int callbackOrder => 0;

        static AudioLibraryAutoBuilder()
        {
            EditorApplication.delayCall += SyncAudioLibraryQuiet;
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            SyncAudioLibrary();
        }

        [MenuItem("DarkPasture/Sync Audio Library")]
        public static void SyncAudioLibrary()
        {
            EnsureResourcesFolder();

            AudioLibrary library = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryAssetPath);
            bool created = false;
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(library, LibraryAssetPath);
                created = true;
            }

            AudioClip bowShoot = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/bow_shoot.ogg");
            AudioClip arrowHit = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/arrow_hit.ogg");
            AudioClip monsterDeath = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/monster_death.ogg");
            AudioClip playerHurt = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/player_hurt.ogg");
            AudioClip potionDrink = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/potion_drink.ogg");
            AudioClip uiClick = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/ui_click.ogg");
            AudioClip waveHorn = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/wave_horn.ogg");
            AudioClip bgm = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Music/bgm_dark_pasture.ogg");

            bool dirty = created
                || library.bowShoot != bowShoot
                || library.arrowHit != arrowHit
                || library.monsterDeath != monsterDeath
                || library.playerHurt != playerHurt
                || library.potionDrink != potionDrink
                || library.uiClick != uiClick
                || library.waveHorn != waveHorn
                || library.bgmDarkPasture != bgm;

            if (!dirty)
            {
                return;
            }

            library.bowShoot = bowShoot;
            library.arrowHit = arrowHit;
            library.monsterDeath = monsterDeath;
            library.playerHurt = playerHurt;
            library.potionDrink = potionDrink;
            library.uiClick = uiClick;
            library.waveHorn = waveHorn;
            library.bgmDarkPasture = bgm;

            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkPasture] Synced AudioLibrary at " + LibraryAssetPath);
        }

        private static void SyncAudioLibraryQuiet()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            SyncAudioLibrary();
        }

        private static void EnsureResourcesFolder()
        {
            if (!AssetDatabase.IsValidFolder(ResourcesFolderPath))
            {
                AssetDatabase.CreateFolder("Assets", "Resources");
            }
        }
    }
}
#endif
