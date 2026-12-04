using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DarkPasture
{
    /// <summary>
    /// Portrait touch + mouse UI controller: dynamic left virtual joystick and right action buttons
    /// (hold Attack, Multishot, Dodge, Potion) with radial cooldown fills.
    /// </summary>
    public class TouchControls : MonoBehaviour
    {
        [Header("Player References")]
        [SerializeField] private PlayerController playerController;
        [SerializeField] private PlayerCombat playerCombat;

        [Header("Dynamic Virtual Joystick")]
        [SerializeField] private RectTransform joystickTouchArea;
        [SerializeField] private RectTransform joystickBackground;
        [SerializeField] private RectTransform joystickHandle;
        [SerializeField] private EventTrigger joystickTouchTrigger;
        [SerializeField] private float maxRadius = BalanceConfig.JoystickMaxRadius;
        [SerializeField] private float deadZone = BalanceConfig.JoystickDeadZone;

        [Header("Action Buttons")]
        [SerializeField] private EventTrigger attackTrigger;
        [SerializeField] private Button multishotButton;
        [SerializeField] private Button dodgeButton;
        [SerializeField] private Button potionButton;

        [Header("Cooldown Radial Fills & Labels")]
        [SerializeField] private Image multishotCooldownFill;
        [SerializeField] private Image dodgeCooldownFill;
        [SerializeField] private Image potionCooldownFill;
        [SerializeField] private Text potionCountText;

        private Vector2 defaultJoystickPosition;
        private Vector2 currentOriginLocal;
        private int activeJoystickPointerId = int.MinValue;
        private int cachedPotionCharges = -1;

        private void Awake()
        {
            if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
            if (playerCombat == null) playerCombat = FindFirstObjectByType<PlayerCombat>();

            if (joystickBackground != null)
            {
                defaultJoystickPosition = joystickBackground.anchoredPosition;
            }

            WireJoystickEvents();
            WireActionEvents();
        }

        private void Update()
        {
            if (playerCombat == null)
            {
                return;
            }

            if (multishotCooldownFill != null)
            {
                multishotCooldownFill.fillAmount = playerCombat.MultishotCooldownNormalized;
            }

            if (dodgeCooldownFill != null)
            {
                dodgeCooldownFill.fillAmount = playerCombat.DodgeCooldownNormalized;
            }

            if (potionCooldownFill != null)
            {
                potionCooldownFill.fillAmount = playerCombat.PotionCooldownNormalized;
            }

            if (potionCountText != null && cachedPotionCharges != playerCombat.PotionCharges)
            {
                cachedPotionCharges = playerCombat.PotionCharges;
                potionCountText.text = cachedPotionCharges.ToString();
            }
        }

        private void OnDisable()
        {
            ResetJoystick();
            if (playerCombat != null)
            {
                playerCombat.SetAttackHeld(false);
            }
        }

        private void WireJoystickEvents()
        {
            if (joystickTouchTrigger == null)
            {
                return;
            }

            AddTriggerEntry(joystickTouchTrigger, EventTriggerType.PointerDown, OnJoystickPointerDown);
            AddTriggerEntry(joystickTouchTrigger, EventTriggerType.Drag, OnJoystickDrag);
            AddTriggerEntry(joystickTouchTrigger, EventTriggerType.PointerUp, OnJoystickPointerUp);
            AddTriggerEntry(joystickTouchTrigger, EventTriggerType.PointerExit, OnJoystickPointerExit);
        }

        private void WireActionEvents()
        {
            if (attackTrigger != null)
            {
                AddTriggerEntry(attackTrigger, EventTriggerType.PointerDown, _ =>
                {
                    if (playerCombat != null) playerCombat.SetAttackHeld(true);
                });
                AddTriggerEntry(attackTrigger, EventTriggerType.PointerUp, _ =>
                {
                    if (playerCombat != null) playerCombat.SetAttackHeld(false);
                });
                AddTriggerEntry(attackTrigger, EventTriggerType.PointerExit, _ =>
                {
                    if (playerCombat != null) playerCombat.SetAttackHeld(false);
                });
            }

            if (multishotButton != null)
            {
                multishotButton.onClick.AddListener(() =>
                {
                    if (playerCombat != null) playerCombat.TriggerMultishot(false);
                });
            }

            if (dodgeButton != null)
            {
                dodgeButton.onClick.AddListener(() =>
                {
                    if (playerCombat != null) playerCombat.TriggerDodge();
                });
            }

            if (potionButton != null)
            {
                potionButton.onClick.AddListener(() =>
                {
                    if (playerCombat != null) playerCombat.TriggerPotion();
                });
            }
        }

        private static void AddTriggerEntry(
            EventTrigger trigger,
            EventTriggerType eventType,
            UnityEngine.Events.UnityAction<BaseEventData> callback)
        {
            var entry = new EventTrigger.Entry { eventID = eventType };
            entry.callback.AddListener(callback);
            trigger.triggers.Add(entry);
        }

        private void OnJoystickPointerDown(BaseEventData rawData)
        {
            var data = rawData as PointerEventData;
            if (data == null || joystickTouchArea == null)
            {
                return;
            }

            if (activeJoystickPointerId != int.MinValue)
            {
                return;
            }

            activeJoystickPointerId = data.pointerId;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                joystickTouchArea, data.position, data.pressEventCamera, out Vector2 localPoint))
            {
                currentOriginLocal = localPoint;
                if (joystickBackground != null)
                {
                    joystickBackground.anchoredPosition = localPoint;
                }

                if (joystickHandle != null)
                {
                    joystickHandle.anchoredPosition = Vector2.zero;
                }
            }
        }

        private void OnJoystickDrag(BaseEventData rawData)
        {
            var data = rawData as PointerEventData;
            if (data == null || joystickTouchArea == null || data.pointerId != activeJoystickPointerId)
            {
                return;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                joystickTouchArea, data.position, data.pressEventCamera, out Vector2 localPoint))
            {
                return;
            }

            float radius = Mathf.Max(10f, maxRadius);
            Vector2 delta = localPoint - currentOriginLocal;
            Vector2 clampedDelta = Vector2.ClampMagnitude(delta, radius);

            if (joystickHandle != null)
            {
                joystickHandle.anchoredPosition = clampedDelta;
            }

            Vector2 normalized = clampedDelta / radius;
            if (normalized.magnitude < deadZone)
            {
                normalized = Vector2.zero;
            }

            if (playerController != null)
            {
                playerController.SetJoystickInput(normalized);
            }
        }

        private void OnJoystickPointerUp(BaseEventData rawData)
        {
            var data = rawData as PointerEventData;
            if (data == null || data.pointerId == activeJoystickPointerId)
            {
                ResetJoystick();
            }
        }

        private void OnJoystickPointerExit(BaseEventData rawData)
        {
            var data = rawData as PointerEventData;
            if (data != null && !data.dragging && data.pointerId == activeJoystickPointerId)
            {
                ResetJoystick();
            }
        }

        private void ResetJoystick()
        {
            activeJoystickPointerId = int.MinValue;
            if (joystickBackground != null)
            {
                joystickBackground.anchoredPosition = defaultJoystickPosition;
            }

            if (joystickHandle != null)
            {
                joystickHandle.anchoredPosition = Vector2.zero;
            }

            if (playerController != null)
            {
                playerController.SetJoystickInput(Vector2.zero);
            }
        }
    }
}
