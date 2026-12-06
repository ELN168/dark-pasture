using System;
using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Manages Ranger HP, brief post-hit / dodge invulnerability windows, healing, and death events.
    /// </summary>
    public class PlayerHealth : MonoBehaviour
    {
        [SerializeField] private float maxHp = BalanceConfig.PlayerMaxHp;
        [SerializeField] private float hitInvulnDuration = BalanceConfig.PlayerHitInvulnDuration;

        private float currentHp;
        private float invulnRemaining;

        public float MaxHp => Mathf.Max(1f, maxHp);
        public float CurrentHp => currentHp;
        public float HealthNormalized => currentHp / MaxHp;
        public bool IsDead { get; private set; }
        public bool IsInvulnerable => invulnRemaining > 0f;

        public event Action<float, float> OnHealthChanged;
        public event Action OnDied;

        private void Awake()
        {
            currentHp = MaxHp;
            IsDead = false;
        }

        private void Start()
        {
            OnHealthChanged?.Invoke(currentHp, MaxHp);
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Playing)
            {
                return;
            }

            if (invulnRemaining > 0f)
            {
                invulnRemaining = Mathf.Max(0f, invulnRemaining - Time.deltaTime);
            }
        }

        /// <summary>
        /// Grants invulnerability frames for at least the given duration (used by dodge roll).
        /// </summary>
        public void GrantInvulnerability(float duration)
        {
            if (IsDead || duration <= 0f)
            {
                return;
            }

            invulnRemaining = Mathf.Max(invulnRemaining, duration);
        }

        /// <summary>
        /// Applies damage unless dead or currently invulnerable.
        /// </summary>
        public bool TakeDamage(float amount)
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Playing)
            {
                return false;
            }

            if (IsDead || IsInvulnerable || amount <= 0f)
            {
                return false;
            }

            currentHp = Mathf.Max(0f, currentHp - amount);
            invulnRemaining = Mathf.Max(invulnRemaining, hitInvulnDuration);
            AudioManager.PlayPlayerHurt();
            OnHealthChanged?.Invoke(currentHp, MaxHp);

            if (currentHp <= 0f)
            {
                IsDead = true;
                OnDied?.Invoke();
            }

            return true;
        }

        /// <summary>
        /// Restores health points up to MaxHp. Returns true if any HP was restored.
        /// </summary>
        public bool Heal(float amount)
        {
            if (IsDead || amount <= 0f || currentHp >= MaxHp)
            {
                return false;
            }

            currentHp = Mathf.Min(MaxHp, currentHp + amount);
            OnHealthChanged?.Invoke(currentHp, MaxHp);
            return true;
        }

        /// <summary>
        /// Updates maximum HP (from level growth or equipped gear), optionally granting the positive HP delta.
        /// </summary>
        public void SetMaxHp(float newMaxHp, bool healIncrease)
        {
            float clampedMax = Mathf.Max(1f, newMaxHp);
            float previousMax = MaxHp;
            if (Mathf.Approximately(previousMax, clampedMax))
            {
                return;
            }

            maxHp = clampedMax;
            if (!IsDead)
            {
                float delta = clampedMax - previousMax;
                if (healIncrease && delta > 0f)
                {
                    currentHp = Mathf.Min(clampedMax, currentHp + delta);
                }
                else
                {
                    currentHp = Mathf.Min(clampedMax, currentHp);
                }
            }

            OnHealthChanged?.Invoke(currentHp, MaxHp);
        }
    }
}
