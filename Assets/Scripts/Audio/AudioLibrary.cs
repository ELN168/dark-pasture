using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// ScriptableObject container holding serialized references to all Dark Pasture SFX and BGM clips.
    /// Automatically synced into Assets/Resources/AudioLibrary.asset by AudioLibraryAutoBuilder so
    /// AudioManager can load every clip at runtime via Resources.Load in both Editor and Player builds
    /// without editing BootstrapGrayBox.cs or relocating files out of Assets/Audio/.
    /// </summary>
    public class AudioLibrary : ScriptableObject
    {
        [Header("SFX")]
        public AudioClip bowShoot;
        public AudioClip arrowHit;
        public AudioClip monsterDeath;
        public AudioClip playerHurt;
        public AudioClip potionDrink;
        public AudioClip uiClick;
        public AudioClip waveHorn;

        [Header("Music")]
        public AudioClip bgmDarkPasture;
    }
}
