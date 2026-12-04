using System;
using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Minimal level and XP counter stub for Phase 1.
    /// Full stat allocation and level-up rewards will be implemented in Phase 3.
    /// </summary>
    public class PlayerStats : MonoBehaviour
    {
        [SerializeField] private int level = 1;
        [SerializeField] private int currentXp;
        [SerializeField] private int xpToNextLevel = 100;

        public int Level => level;
        public int CurrentXp => currentXp;
        public int XpToNextLevel => Mathf.Max(1, xpToNextLevel);

        public event Action<int, int> OnXpChanged;
        public event Action<int> OnLevelUp;

        /// <summary>
        /// Accumulates XP from slain monsters and triggers the Phase 3 level-up hook when threshold is reached.
        /// </summary>
        public void AddXp(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            currentXp += amount;
            OnXpChanged?.Invoke(currentXp, XpToNextLevel);

            if (currentXp >= XpToNextLevel)
            {
                HandleLevelUpHook();
            }
        }

        private void HandleLevelUpHook()
        {
            // TODO Phase 3: Increment level, scale XP threshold, grant stat/skill points, and play level-up feedback.
            OnLevelUp?.Invoke(level);
        }
    }
}
