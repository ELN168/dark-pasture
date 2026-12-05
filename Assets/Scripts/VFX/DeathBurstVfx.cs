using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkPasture
{
    /// <summary>
    /// Pooled mobile-friendly particle burst spawned when a monster dies alongside its shrink/fade dissolve.
    /// Zero runtime allocations; uses a single shared soft-circle ParticleSystem material.
    /// </summary>
    public class DeathBurstVfx : MonoBehaviour
    {
        private ParticleSystem ps;
        private Action<DeathBurstVfx> onComplete;
        private float remainingLifetime;
        private bool isActive;

        public ParticleSystem ParticleSystem => ps;

        /// <summary>
        /// Configures the ParticleSystem once when created by the VfxManager pool.
        /// </summary>
        public void BuildVisuals()
        {
            ps = gameObject.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.50f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.44f);
            main.gravityModifier = 1.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;
            main.stopAction = ParticleSystemStopAction.None;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false; // Manual burst via Emit() for exact mobile count control

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.42f;

            ParticleSystem.SizeOverLifetimeModule sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            var sizeCurve = new AnimationCurve(
                new Keyframe(0f, 1.0f),
                new Keyframe(0.6f, 0.72f),
                new Keyframe(1f, 0.0f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            ParticleSystem.ColorOverLifetimeModule colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            var fadeGradient = new Gradient();
            fadeGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(0.85f, 0.85f, 0.85f), 0.55f),
                    new GradientColorKey(new Color(0.25f, 0.20f, 0.22f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.85f, 0.5f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorOverLife.color = new ParticleSystem.MinMaxGradient(fadeGradient);

            ParticleSystemRenderer renderer = GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                Material sharedMat = VfxShaders.GetParticleMaterial();
                if (sharedMat != null)
                {
                    renderer.sharedMaterial = sharedMat;
                }
            }
        }

        /// <summary>
        /// Fires a tinted particle burst at worldPos and automatically returns to pool once finished.
        /// </summary>
        public void PlayBurst(Vector3 worldPos, Color tintColor, bool isBoss, Action<DeathBurstVfx> releaseCallback)
        {
            if (ps == null)
            {
                BuildVisuals();
            }

            transform.position = worldPos;
            onComplete = releaseCallback;
            remainingLifetime = isBoss ? 0.75f : 0.58f;
            isActive = true;

            ps.Clear(true);

            ParticleSystem.MainModule main = ps.main;
            Color brightTint = Color.Lerp(tintColor, new Color(1f, 0.88f, 0.62f, 1f), 0.28f);
            brightTint.a = 1f;
            Color darkTint = Color.Lerp(tintColor, new Color(0.18f, 0.14f, 0.16f, 1f), 0.35f);
            darkTint.a = 1f;
            main.startColor = new ParticleSystem.MinMaxGradient(brightTint, darkTint);
            main.startSize = isBoss
                ? new ParticleSystem.MinMaxCurve(0.36f, 0.68f)
                : new ParticleSystem.MinMaxCurve(0.22f, 0.44f);
            main.startSpeed = isBoss
                ? new ParticleSystem.MinMaxCurve(3.4f, 7.2f)
                : new ParticleSystem.MinMaxCurve(2.4f, 5.4f);

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.radius = isBoss ? 0.9f : 0.42f;

            int burstCount = isBoss ? 28 : 14;
            ps.Emit(burstCount);
        }

        private void OnDisable()
        {
            isActive = false;
            onComplete = null;
            if (ps != null)
            {
                ps.Clear(true);
            }
        }

        private void Update()
        {
            if (!isActive)
            {
                return;
            }

            remainingLifetime -= Time.deltaTime;
            if (remainingLifetime <= 0f && (ps == null || !ps.IsAlive(true)))
            {
                isActive = false;
                Action<DeathBurstVfx> cb = onComplete;
                onComplete = null;
                cb?.Invoke(this);
            }
        }
    }
}
