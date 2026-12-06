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
        private const float NormalTrailTime = 0.22f;
        private const float NormalStartWidth = 0.30f;
        private const float NormalEndWidth = 0.04f;
        private const float MultishotTrailTime = 0.42f;
        private const float MultishotStartWidth = 0.26f;
        private const float MultishotEndWidth = 0.04f;
        private const float DefaultMinVertexDistance = 0.06f;

        private static Gradient normalGradient;
        private static Gradient multishotGradient;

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

            trail.time = NormalTrailTime;
            trail.minVertexDistance = DefaultMinVertexDistance;
            trail.startWidth = NormalStartWidth;
            trail.endWidth = NormalEndWidth;
            trail.numCapVertices = 3;
            trail.numCornerVertices = 2;
            trail.autodestruct = false;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;

            var widthCurve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.55f, 0.65f),
                new Keyframe(1f, 0.12f));
            trail.widthCurve = widthCurve;

            EnsureGradients();
            trail.colorGradient = normalGradient;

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
            OnArrowLaunched(false);
        }

        /// <summary>
        /// Configures normal golden vs vivid electric-cyan Multishot ribbon and begins emitting.
        /// </summary>
        public void OnArrowLaunched(bool isMultishot)
        {
            EnsureConfigured();
            if (trail == null)
            {
                return;
            }

            EnsureGradients();
            trail.time = isMultishot ? MultishotTrailTime : NormalTrailTime;
            trail.startWidth = isMultishot ? MultishotStartWidth : NormalStartWidth;
            trail.endWidth = isMultishot ? MultishotEndWidth : NormalEndWidth;
            trail.colorGradient = isMultishot ? multishotGradient : normalGradient;

            trail.Clear();
            trail.emitting = true;
        }

        private static void EnsureGradients()
        {
            if (normalGradient == null)
            {
                normalGradient = new Gradient();
                normalGradient.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1.0f, 0.99f, 0.85f), 0f),
                        new GradientColorKey(new Color(1.0f, 0.82f, 0.25f), 0.45f),
                        new GradientColorKey(new Color(0.98f, 0.48f, 0.12f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(1.0f, 0f),
                        new GradientAlphaKey(0.75f, 0.55f),
                        new GradientAlphaKey(0.0f, 1f)
                    });
            }

            if (multishotGradient == null)
            {
                multishotGradient = new Gradient();
                multishotGradient.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(0.92f, 1.0f, 1.0f), 0f),
                        new GradientColorKey(new Color(0.32f, 0.86f, 1.0f), 0.45f),
                        new GradientColorKey(new Color(0.18f, 0.46f, 1.0f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(1.0f, 0f),
                        new GradientAlphaKey(0.85f, 0.55f),
                        new GradientAlphaKey(0.0f, 1f)
                    });
            }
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
