using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Lightweight gray-box level-up feedback on the Ranger:
    /// expands a golden pulse ring at the player's feet and broadcasts a HUD level-up banner.
    /// Zero dependency on Phase 2 VFX/audio assets.
    /// </summary>
    public class LevelUpFeedback : MonoBehaviour
    {
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");
        private static readonly Color GoldColor = new Color(1.0f, 0.86f, 0.24f, 1f);

        private PlayerStats playerStats;
        private GameObject ringGo;
        private Renderer ringRenderer;
        private MaterialPropertyBlock ringMpb;
        private float pulseRemaining;
        private const float PulseDuration = 0.75f;

        private void Awake()
        {
            playerStats = GetComponent<PlayerStats>();
            BuildPulseRing();
        }

        private void OnEnable()
        {
            if (playerStats != null)
            {
                playerStats.OnLevelUp += HandleLevelUp;
            }
        }

        private void OnDisable()
        {
            if (playerStats != null)
            {
                playerStats.OnLevelUp -= HandleLevelUp;
            }
        }

        private void Update()
        {
            if (pulseRemaining <= 0f || ringGo == null)
            {
                return;
            }

            pulseRemaining = Mathf.Max(0f, pulseRemaining - Time.deltaTime);
            float t = 1f - (pulseRemaining / PulseDuration);
            float radius = Mathf.Lerp(1.0f, 5.2f, t);
            ringGo.transform.localScale = new Vector3(radius, 0.06f, radius);

            if (ringRenderer != null && ringMpb != null)
            {
                Color c = GoldColor;
                c.a = Mathf.Clamp01((1f - t) * 0.75f);
                ringRenderer.GetPropertyBlock(ringMpb);
                ringMpb.SetColor(BaseColorPropId, c);
                ringMpb.SetColor(ColorPropId, c);
                ringRenderer.SetPropertyBlock(ringMpb);
            }

            if (pulseRemaining <= 0f)
            {
                ringGo.SetActive(false);
            }
        }

        private void HandleLevelUp(int newLevel)
        {
            pulseRemaining = PulseDuration;
            if (ringGo != null)
            {
                ringGo.SetActive(true);
                ringGo.transform.localScale = new Vector3(1.0f, 0.06f, 1.0f);
            }

            if (GameManager.Instance != null)
            {
                string extra = string.Empty;
                int[] unlocks = BalanceConfig.MultishotUnlockLevels;
                for (int i = 1; i < unlocks.Length; i++)
                {
                    if (newLevel == unlocks[i])
                    {
                        int arrows = BalanceConfig.MultishotArrowCounts[Mathf.Clamp(i, 0, BalanceConfig.MultishotArrowCounts.Length - 1)];
                        extra = $"  |  Multishot: {arrows} Arrows!";
                        break;
                    }
                }

                GameManager.Instance.NotifyAnnouncement($"LEVEL UP! Lv.{newLevel}{extra}", GoldColor);
            }
        }

        private void BuildPulseRing()
        {
            ringMpb = new MaterialPropertyBlock();
            ringGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ringGo.name = "LevelUpPulseRing";
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localPosition = new Vector3(0f, -0.92f, 0f);
            ringGo.transform.localScale = new Vector3(1f, 0.06f, 1f);

            Collider col = ringGo.GetComponent<Collider>();
            if (col != null) Destroy(col);

            ringRenderer = ringGo.GetComponent<Renderer>();
            if (ringRenderer != null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default")
                    ?? Shader.Find("Unlit/Color")
                    ?? Shader.Find("Standard");
                if (shader != null)
                {
                    Material mat = new Material(shader);
                    if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                    if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                    if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                    mat.renderQueue = 3000;
                    ringRenderer.sharedMaterial = mat;
                }
            }

            ringGo.SetActive(false);
        }
    }
}
