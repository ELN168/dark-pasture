using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Bridges Ranger gameplay events (movement, shooting, multishot, dodge, potion, hurt, death)
    /// to the child RogueHooded Animator without modifying core combat or health logic.
    /// </summary>
    public class RangerAnimatorDriver : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int ShootHash = Animator.StringToHash("Shoot");
        private static readonly int MultishotHash = Animator.StringToHash("Multishot");
        private static readonly int DodgeHash = Animator.StringToHash("Dodge");
        private static readonly int DrinkHash = Animator.StringToHash("Drink");
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private static readonly int DieHash = Animator.StringToHash("Die");
        private static readonly int IsDeadHash = Animator.StringToHash("IsDead");

        [SerializeField] private Animator animator;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private PlayerCombat playerCombat;
        [SerializeField] private PlayerHealth playerHealth;

        private float lastRecordedHp = -1f;

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();

            if (playerCombat != null)
            {
                playerCombat.OnNormalShot += HandleNormalShot;
                playerCombat.OnMultishot += HandleMultishot;
                playerCombat.OnDodge += HandleDodge;
                playerCombat.OnPotionUsed += HandlePotionUsed;
            }

            if (playerHealth != null)
            {
                lastRecordedHp = playerHealth.CurrentHp;
                playerHealth.OnHealthChanged += HandleHealthChanged;
                playerHealth.OnDied += HandleDied;
            }
        }

        private void OnDisable()
        {
            if (playerCombat != null)
            {
                playerCombat.OnNormalShot -= HandleNormalShot;
                playerCombat.OnMultishot -= HandleMultishot;
                playerCombat.OnDodge -= HandleDodge;
                playerCombat.OnPotionUsed -= HandlePotionUsed;
            }

            if (playerHealth != null)
            {
                playerHealth.OnHealthChanged -= HandleHealthChanged;
                playerHealth.OnDied -= HandleDied;
            }
        }

        private void Update()
        {
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
                if (animator == null)
                {
                    return;
                }
            }

            bool isDead = playerHealth != null && playerHealth.IsDead;
            bool isPaused = GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Playing;
            float normSpeed = (!isDead && !isPaused && playerController != null)
                ? playerController.NormalizedMoveSpeed
                : 0f;

            animator.SetFloat(SpeedHash, normSpeed);
        }

        private void ResolveReferences()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (playerController == null) playerController = GetComponent<PlayerController>();
            if (playerCombat == null) playerCombat = GetComponent<PlayerCombat>();
            if (playerHealth == null) playerHealth = GetComponent<PlayerHealth>();
        }

        private void HandleNormalShot()
        {
            if (animator != null) animator.SetTrigger(ShootHash);
        }

        private void HandleMultishot()
        {
            if (animator != null) animator.SetTrigger(MultishotHash);
        }

        private void HandleDodge()
        {
            if (animator != null) animator.SetTrigger(DodgeHash);
        }

        private void HandlePotionUsed()
        {
            if (animator != null) animator.SetTrigger(DrinkHash);
        }

        private void HandleHealthChanged(float currentHp, float maxHp)
        {
            if (lastRecordedHp >= 0f && currentHp < lastRecordedHp && currentHp > 0f && animator != null)
            {
                animator.SetTrigger(HitHash);
            }

            lastRecordedHp = currentHp;
        }

        private void HandleDied()
        {
            if (animator != null)
            {
                animator.SetBool(IsDeadHash, true);
                animator.SetTrigger(DieHash);
            }
        }
    }
}
