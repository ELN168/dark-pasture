using System;
using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Static combat damage helper: handles crit rolls, applies damage + knockback to monsters,
    /// and emits a hook for floating damage numbers.
    /// </summary>
    public static class DamageSystem
    {
        /// <summary>
        /// Emitted whenever damage is applied: (worldPosition, finalDamage, isCrit).
        /// Phase 2/3 damage-number UI can subscribe without modifying combat callers.
        /// </summary>
        public static event Action<Vector3, float, bool> OnDamageDealt;

        /// <summary>
        /// Optional trivial world-space TextMesh fallback (disabled by default to keep combat allocation-free).
        /// </summary>
        public static bool EnableWorldTextFallback = false;

        /// <summary>
        /// Applies base damage with default crit roll and directional knockback to a live monster.
        /// Returns the final damage dealt.
        /// </summary>
        public static float ApplyDamage(MonsterBase target, float baseAmount, Vector3 knockbackDir, float knockbackForce)
        {
            return ApplyDamage(target, baseAmount, knockbackDir, knockbackForce, BalanceConfig.CritChance);
        }

        /// <summary>
        /// Applies base damage with a caller-specified crit chance (from PlayerStats) and directional knockback.
        /// </summary>
        public static float ApplyDamage(
            MonsterBase target,
            float baseAmount,
            Vector3 knockbackDir,
            float knockbackForce,
            float critChance)
        {
            if (target == null || target.IsDead || baseAmount <= 0f)
            {
                return 0f;
            }

            float effectiveCrit = Mathf.Clamp01(critChance);
            bool isCrit = UnityEngine.Random.value < effectiveCrit;
            float finalDamage = isCrit ? baseAmount * BalanceConfig.CritMultiplier : baseAmount;

            Vector3 flatDir = new Vector3(knockbackDir.x, 0f, knockbackDir.z);
            if (flatDir.sqrMagnitude > 0.0001f)
            {
                flatDir.Normalize();
            }

            target.TakeDamage(finalDamage, flatDir, knockbackForce);

            Vector3 hitPos = target.transform.position + Vector3.up * BalanceConfig.ArrowSpawnHeight;
            OnDamageDealt?.Invoke(hitPos, finalDamage, isCrit);

            if (EnableWorldTextFallback)
            {
                SpawnWorldTextFallback(hitPos, finalDamage, isCrit);
            }

            return finalDamage;
        }

        private static void SpawnWorldTextFallback(Vector3 worldPos, float damage, bool isCrit)
        {
            var go = new GameObject("DmgText");
            go.transform.position = worldPos + Vector3.up * 0.4f;
            TextMesh mesh = go.AddComponent<TextMesh>();
            mesh.text = isCrit ? $"{Mathf.RoundToInt(damage)}!" : Mathf.RoundToInt(damage).ToString();
            mesh.characterSize = 0.14f;
            mesh.fontSize = isCrit ? 34 : 26;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.color = isCrit ? Color.yellow : Color.white;
            if (Camera.main != null)
            {
                go.transform.rotation = Camera.main.transform.rotation;
            }

            UnityEngine.Object.Destroy(go, BalanceConfig.FloatingTextDuration);
        }
    }
}
