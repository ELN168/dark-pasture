using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Zero-allocation MaterialPropertyBlock hit-flash and tint controller across all child Renderers.
    /// Supports single-mesh gray-box primitives, multi-part Boss meshes, and future rigged 3D models.
    /// </summary>
    public class HitFlashVfx : MonoBehaviour
    {
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color FlashWhiteBase = new Color(2.0f, 2.0f, 2.0f, 1f);
        private static readonly Color FlashWhiteEmission = new Color(1.9f, 1.9f, 1.9f, 1f);

        private Renderer[] cachedRenderers;
        private MaterialPropertyBlock propertyBlock;
        private Color baseTint = Color.gray;
        private float flashRemaining;
        private bool isFlashing;

        public bool IsFlashing => isFlashing;

        private void Awake()
        {
            EnsureInitialized();
        }

        /// <summary>
        /// Refreshes cached child Renderers (useful if child accents are attached after Awake).
        /// </summary>
        public void RefreshRenderers()
        {
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }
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
        /// Triggers a crisp white hit flash for the specified duration.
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
            ApplyBlock(FlashWhiteBase, FlashWhiteEmission);
        }

        /// <summary>
        /// Steps the hit-flash timer and restores the base tint when finished.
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
                ApplyBlock(baseTint, Color.black);
            }
        }

        /// <summary>
        /// Applies a dissolve/fade override color and emission during monster death shrink.
        /// </summary>
        public void ApplyDissolveColor(Color color, Color emission)
        {
            EnsureInitialized();
            isFlashing = false;
            flashRemaining = 0f;
            ApplyBlock(color, emission);
        }

        /// <summary>
        /// Clears any active flash state and restores the stored base tint.
        /// </summary>
        public void ResetToBaseTint()
        {
            EnsureInitialized();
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
            }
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
