using UnityEngine;
using UnityEngine.Rendering;

namespace DarkPasture
{
    /// <summary>
    /// Mobile-friendly pooled TrailRenderer wrapper attached to every Arrow projectile.
    /// Clears ribbon history on launch and disable so recycled arrows never streak across the arena.
    /// </summary>
    public class ArrowTrailVfx : MonoBehaviour
    {
        private const float DefaultTrailTime = 0.14f;
        private const float DefaultStartWidth = 0.18f;
        private const float DefaultEndWidth = 0.01f;
        private const float DefaultMinVertexDistance = 0.08f;

        private TrailRenderer trail;
        private bool configured;

        private void Awake()
        {
            EnsureConfigured();
        }

        /// <summary>
        /// Ensures the TrailRenderer exists and is configured with a shared mobile-friendly material.
        /// </summary>
        public void EnsureConfigured()
        {
            if (configured && trail != null)
            {
                return;
            }

            trail = GetComponent<TrailRenderer>();
            if (trail == null)
            {
                trail = gameObject.AddComponent<TrailRenderer>();
            }

            trail.time = DefaultTrailTime;
            trail.minVertexDistance = DefaultMinVertexDistance;
            trail.startWidth = DefaultStartWidth;
            trail.endWidth = DefaultEndWidth;
            trail.numCapVertices = 2;
            trail.numCornerVertices = 1;
            trail.autodestruct = false;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;

            var widthCurve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.55f, 0.55f),
                new Keyframe(1f, 0.05f));
            trail.widthCurve = widthCurve;

            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.0f, 0.96f, 0.72f), 0f),
                    new GradientColorKey(new Color(1.0f, 0.78f, 0.28f), 0.45f),
                    new GradientColorKey(new Color(0.95f, 0.46f, 0.14f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.92f, 0f),
                    new GradientAlphaKey(0.55f, 0.5f),
                    new GradientAlphaKey(0.0f, 1f)
                });
            trail.colorGradient = gradient;

            Material sharedMat = VfxShaders.GetTrailMaterial();
            if (sharedMat != null)
            {
                trail.sharedMaterial = sharedMat;
            }

            trail.emitting = false;
            configured = true;
        }

        /// <summary>
        /// Called immediately after a pooled arrow is positioned and launched.
        /// </summary>
        public void OnArrowLaunched()
        {
            EnsureConfigured();
            if (trail == null)
            {
                return;
            }

            trail.Clear();
            trail.emitting = true;
        }

        /// <summary>
        /// Called when the arrow is disabled or returned to the object pool.
        /// </summary>
        public void OnArrowReleased()
        {
            if (trail == null)
            {
                return;
            }

            trail.emitting = false;
            trail.Clear();
        }
    }
}
