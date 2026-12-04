using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// 45-degree pitch orthographic isometric follow camera with SmoothDamp and map-bounds clamping.
    /// Tuned for mobile portrait framing.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class IsometricCameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float pitchDegrees = BalanceConfig.CameraPitchDegrees;
        [SerializeField] private float yawDegrees = BalanceConfig.CameraYawDegrees;
        [SerializeField] private float followDistance = BalanceConfig.CameraFollowDistance;
        [SerializeField] private float orthoSize = BalanceConfig.CameraOrthoSize;
        [SerializeField] private float smoothTime = BalanceConfig.CameraSmoothTime;
        [SerializeField] private float mapHalfWidth = BalanceConfig.MapHalfWidth;
        [SerializeField] private float mapHalfDepth = BalanceConfig.MapHalfDepth;
        [SerializeField] private float boundsMargin = BalanceConfig.CameraBoundsMargin;

        private Camera cachedCamera;
        private Vector3 currentFocus;
        private Vector3 smoothVelocity;

        private void Awake()
        {
            cachedCamera = GetComponent<Camera>();
            ApplyCameraProjection();

            if (target == null)
            {
                PlayerController pc = FindFirstObjectByType<PlayerController>();
                if (pc != null) target = pc.transform;
            }

            if (target != null)
            {
                currentFocus = ClampFocusPoint(target.position);
                SnapToCurrentFocus();
            }
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            Vector3 desiredFocus = ClampFocusPoint(target.position);
            currentFocus = Vector3.SmoothDamp(currentFocus, desiredFocus, ref smoothVelocity, Mathf.Max(0.01f, smoothTime));
            SnapToCurrentFocus();
        }

        private void OnValidate()
        {
            if (cachedCamera == null) cachedCamera = GetComponent<Camera>();
            ApplyCameraProjection();
        }

        private void ApplyCameraProjection()
        {
            if (cachedCamera != null)
            {
                cachedCamera.orthographic = true;
                cachedCamera.orthographicSize = Mathf.Max(2f, orthoSize);
            }
        }

        private Vector3 ClampFocusPoint(Vector3 rawTargetPos)
        {
            float maxX = Mathf.Max(1f, mapHalfWidth - boundsMargin);
            float maxZ = Mathf.Max(1f, mapHalfDepth - boundsMargin);
            return new Vector3(
                Mathf.Clamp(rawTargetPos.x, -maxX, maxX),
                rawTargetPos.y,
                Mathf.Clamp(rawTargetPos.z, -maxZ, maxZ));
        }

        private void SnapToCurrentFocus()
        {
            Quaternion rot = Quaternion.Euler(pitchDegrees, yawDegrees, 0f);
            transform.rotation = rot;
            transform.position = currentFocus - (rot * Vector3.forward) * followDistance;
        }
    }
}
