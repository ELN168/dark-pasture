using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// CharacterController-based Ranger movement supporting virtual joystick + WASD/Arrow keys,
    /// isometric 45-degree camera-aligned steering, dodge bursts, smooth facing, and arena clamping.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = BalanceConfig.PlayerMoveSpeed;
        [SerializeField] private float turnSpeed = BalanceConfig.PlayerTurnSpeed;
        [SerializeField] private float gravity = BalanceConfig.PlayerGravity;
        [SerializeField] private float mapHalfWidth = BalanceConfig.MapHalfWidth;
        [SerializeField] private float mapHalfDepth = BalanceConfig.MapHalfDepth;
        [SerializeField] private float boundsPadding = BalanceConfig.PlayerBoundsPadding;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PlayerStats playerStats;

        private CharacterController characterController;
        private Vector2 joystickInput;
        private Vector3 lastMoveDirection = Vector3.forward;
        private Vector3 aimOverrideDirection;
        private float aimOverrideTimer;
        private Vector3 dodgeDirection;
        private float dodgeSpeed;
        private float dodgeRemaining;
        private float verticalVelocity;

        public bool IsDodging => dodgeRemaining > 0f;
        public Vector3 FacingDirection => transform.forward;
        public float NormalizedMoveSpeed { get; private set; }

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            if (playerHealth == null)
            {
                playerHealth = GetComponent<PlayerHealth>();
            }
            if (playerStats == null)
            {
                playerStats = GetComponent<PlayerStats>();
            }
        }

        private void Update()
        {
            if (playerHealth != null && playerHealth.IsDead)
            {
                NormalizedMoveSpeed = 0f;
                return;
            }

            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Playing)
            {
                NormalizedMoveSpeed = 0f;
                return;
            }

            float dt = Time.deltaTime;
            if (aimOverrideTimer > 0f)
            {
                aimOverrideTimer = Mathf.Max(0f, aimOverrideTimer - dt);
            }

            Vector3 desiredMove = ComputeDesiredHorizontalVelocity(dt);
            float effectiveSpeed = playerStats != null ? playerStats.EffectiveMoveSpeed : moveSpeed;
            float horizSpeed = new Vector2(desiredMove.x, desiredMove.z).magnitude;
            NormalizedMoveSpeed = Mathf.Clamp01(horizSpeed / Mathf.Max(0.1f, effectiveSpeed));

            ApplyVerticalGravity(dt);
            desiredMove.y = verticalVelocity;

            characterController.Move(desiredMove * dt);
            ClampToArenaBounds();
            UpdateFacing(dt);
        }

        /// <summary>
        /// Receives normalized 2D input from the virtual touch joystick.
        /// </summary>
        public void SetJoystickInput(Vector2 input)
        {
            joystickInput = Vector2.ClampMagnitude(input, 1f);
        }

        /// <summary>
        /// Returns the current camera-aligned world movement direction (or last non-zero facing).
        /// </summary>
        public Vector3 GetMoveOrFacingDirection()
        {
            Vector3 inputDir = ReadCombinedWorldDirection();
            if (inputDir.sqrMagnitude > 0.001f)
            {
                return inputDir.normalized;
            }

            return lastMoveDirection;
        }

        /// <summary>
        /// Triggers a fixed-duration dodge movement burst along the given world XZ direction.
        /// </summary>
        public void StartDodge(Vector3 worldDirection, float speed, float duration)
        {
            Vector3 flatDir = new Vector3(worldDirection.x, 0f, worldDirection.z);
            if (flatDir.sqrMagnitude < 0.0001f)
            {
                flatDir = lastMoveDirection;
            }
            flatDir.Normalize();

            dodgeDirection = flatDir;
            dodgeSpeed = speed;
            dodgeRemaining = Mathf.Max(0.01f, duration);
            lastMoveDirection = flatDir;
        }

        /// <summary>
        /// Temporarily biases facing toward an attack aim direction without rotation snapping.
        /// </summary>
        public void SetAimOverride(Vector3 worldDirection, float duration)
        {
            Vector3 flatDir = new Vector3(worldDirection.x, 0f, worldDirection.z);
            if (flatDir.sqrMagnitude < 0.0001f)
            {
                return;
            }

            aimOverrideDirection = flatDir.normalized;
            aimOverrideTimer = Mathf.Max(aimOverrideTimer, duration);
        }

        private Vector3 ComputeDesiredHorizontalVelocity(float dt)
        {
            if (dodgeRemaining > 0f)
            {
                dodgeRemaining = Mathf.Max(0f, dodgeRemaining - dt);
                return dodgeDirection * dodgeSpeed;
            }

            Vector3 inputDir = ReadCombinedWorldDirection();
            if (inputDir.sqrMagnitude > 0.0001f)
            {
                lastMoveDirection = inputDir.normalized;
                float effectiveSpeed = playerStats != null ? playerStats.EffectiveMoveSpeed : moveSpeed;
                return inputDir * effectiveSpeed;
            }

            return Vector3.zero;
        }

        private Vector3 ReadCombinedWorldDirection()
        {
            Vector2 combined = joystickInput;

            float keyX = 0f;
            float keyY = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) keyX -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) keyX += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) keyY -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) keyY += 1f;

            if (keyX != 0f || keyY != 0f)
            {
                combined += new Vector2(keyX, keyY);
            }

            if (combined.sqrMagnitude > 1f)
            {
                combined.Normalize();
            }

            if (combined.sqrMagnitude < 0.0001f)
            {
                return Vector3.zero;
            }

            Vector3 screenAligned = new Vector3(combined.x, 0f, combined.y);
            Quaternion camYaw = Quaternion.Euler(0f, BalanceConfig.CameraYawDegrees, 0f);
            return camYaw * screenAligned;
        }

        private void ApplyVerticalGravity(float dt)
        {
            if (characterController.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }
            else
            {
                verticalVelocity += gravity * dt;
            }
        }

        private void ClampToArenaBounds()
        {
            float maxX = Mathf.Max(1f, mapHalfWidth - boundsPadding);
            float maxZ = Mathf.Max(1f, mapHalfDepth - boundsPadding);
            Vector3 pos = transform.position;
            float clampedX = Mathf.Clamp(pos.x, -maxX, maxX);
            float clampedZ = Mathf.Clamp(pos.z, -maxZ, maxZ);

            if (!Mathf.Approximately(clampedX, pos.x) || !Mathf.Approximately(clampedZ, pos.z))
            {
                bool wasEnabled = characterController.enabled;
                characterController.enabled = false;
                transform.position = new Vector3(clampedX, pos.y, clampedZ);
                characterController.enabled = wasEnabled;
            }
        }

        private void UpdateFacing(float dt)
        {
            Vector3 targetDir = aimOverrideTimer > 0f ? aimOverrideDirection : lastMoveDirection;
            if (targetDir.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Quaternion targetRot = Quaternion.LookRotation(targetDir, Vector3.up);
            float t = 1f - Mathf.Exp(-turnSpeed * dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, t);
        }
    }
}
