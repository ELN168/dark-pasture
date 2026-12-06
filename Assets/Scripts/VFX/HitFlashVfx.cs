using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Zero-allocation hit-flash and tint controller across all child Renderers.
    /// Uses a shared opaque pure-white URP/Unlit material swap for guaranteed crisp white hit flashes
    /// across WebGL SkinnedMeshRenderers and MeshRenderers, plus MaterialPropertyBlock for persistent tints/dissolve.
    /// </summary>
    public class HitFlashVfx : MonoBehaviour
    {
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color FlashWhiteBase = new Color(2.0f, 2.0f, 2.0f, 1f);
        private static readonly Color FlashWhiteEmission = new Color(1.9f, 1.9f, 1.9f, 1f);

        private Renderer[] cachedRenderers;
        private Material[][] originalMaterials;
        private Material[][] flashMaterials;
        private MaterialPropertyBlock propertyBlock;
        private Color baseTint = Color.white;
        private float flashRemaining;
        private bool isFlashing;
        private bool isMaterialSwapped;

        public bool IsFlashing => isFlashing;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDisable()
        {
            RestoreOriginalMaterials();
            isFlashing = false;
            flashRemaining = 0f;
        }

        /// <summary>
        /// Refreshes cached child Renderers and pre-allocates zero-GC material swap arrays.
        /// </summary>
        public void RefreshRenderers()
        {
            RestoreOriginalMaterials();
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }

            BuildMaterialSwapCaches();
        }

        /// <summary>
        /// Sets the persistent tint color (e.g., variant color or boss telegraph) and applies it
        /// immediately unless a white hit-flash is currently active.
        /// </summary>
        public void SetBaseTint(Color color)
        {
            EnsureInitialized();
            baseTint = color;
            if (!isFlashing)
            {
                ApplyBlock(baseTint, Color.black);
            }
        }

        /// <summary>
        /// Triggers a crisp pure-white hit flash for the specified duration.
        /// </summary>
        public void TriggerFlash(float duration)
        {
            EnsureInitialized();
            if (duration <= 0f)
            {
                return;
            }

            flashRemaining = Mathf.Max(flashRemaining, duration);
            isFlashing = true;
            ApplyFlashMaterials();
            ApplyBlock(FlashWhiteBase, FlashWhiteEmission);
        }

        /// <summary>
        /// Steps the hit-flash timer and restores original materials + base tint when finished.
        /// </summary>
        public void TickFlash(float dt)
        {
            if (!isFlashing)
            {
                return;
            }

            flashRemaining -= dt;
            if (flashRemaining <= 0f)
            {
                flashRemaining = 0f;
                isFlashing = false;
                RestoreOriginalMaterials();
                ApplyBlock(baseTint, Color.black);
            }
        }

        /// <summary>
        /// Applies a dissolve/fade override color and emission during monster death shrink.
        /// </summary>
        public void ApplyDissolveColor(Color color, Color emission)
        {
            EnsureInitialized();
            RestoreOriginalMaterials();
            isFlashing = false;
            flashRemaining = 0f;
            ApplyBlock(color, emission);
        }

        /// <summary>
        /// Clears any active flash state and restores original materials and stored base tint.
        /// </summary>
        public void ResetToBaseTint()
        {
            EnsureInitialized();
            RestoreOriginalMaterials();
            isFlashing = false;
            flashRemaining = 0f;
            ApplyBlock(baseTint, Color.black);
        }

        private void EnsureInitialized()
        {
            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }

            if (cachedRenderers == null || cachedRenderers.Length == 0)
            {
                cachedRenderers = GetComponentsInChildren<Renderer>(true);
                BuildMaterialSwapCaches();
            }
        }

        private void BuildMaterialSwapCaches()
        {
            if (cachedRenderers == null)
            {
                originalMaterials = null;
                flashMaterials = null;
                return;
            }

            Material whiteMat = VfxShaders.GetHitFlashMaterial();
            int len = cachedRenderers.Length;
            originalMaterials = new Material[len][];
            flashMaterials = new Material[len][];

            for (int i = 0; i < len; i++)
            {
                Renderer r = cachedRenderers[i];
                if (r == null)
                {
                    continue;
                }

                Material[] orig = r.sharedMaterials;
                originalMaterials[i] = orig;

                if (whiteMat != null && orig != null && orig.Length > 0)
                {
                    var whiteArr = new Material[orig.Length];
                    for (int m = 0; m < orig.Length; m++)
                    {
                        whiteArr[m] = whiteMat;
                    }
                    flashMaterials[i] = whiteArr;
                }
            }
        }

        private void ApplyFlashMaterials()
        {
            if (isMaterialSwapped || cachedRenderers == null || flashMaterials == null)
            {
                return;
            }

            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                Renderer r = cachedRenderers[i];
                if (r != null && i < flashMaterials.Length && flashMaterials[i] != null)
                {
                    r.sharedMaterials = flashMaterials[i];
                }
            }

            isMaterialSwapped = true;
        }

        private void RestoreOriginalMaterials()
        {
            if (!isMaterialSwapped || cachedRenderers == null || originalMaterials == null)
            {
                isMaterialSwapped = false;
                return;
            }

            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                Renderer r = cachedRenderers[i];
                if (r != null && i < originalMaterials.Length && originalMaterials[i] != null)
                {
                    r.sharedMaterials = originalMaterials[i];
                }
            }

            isMaterialSwapped = false;
        }

        private void ApplyBlock(Color color, Color emission)
        {
            if (cachedRenderers == null)
            {
                return;
            }

            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                Renderer r = cachedRenderers[i];
                if (r == null)
                {
                    continue;
                }

                r.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(BaseColorPropId, color);
                propertyBlock.SetColor(ColorPropId, color);
                propertyBlock.SetColor(EmissionColorPropId, emission);
                r.SetPropertyBlock(propertyBlock);
            }
        }
    }
}
