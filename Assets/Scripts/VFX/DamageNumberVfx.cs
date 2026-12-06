using System;
using UnityEngine;
using UnityEngine.UI;

namespace DarkPasture
{
    /// <summary>
    /// Pooled world-space floating damage number built on UGUI Text + Outline.
    /// Zero per-frame allocations (pre-cached integer labels up to 999), billboarded to Camera.main,
    /// rises and fades smoothly, and highlights crits larger in vivid gold-orange.
    /// </summary>
    public class DamageNumberVfx : MonoBehaviour
    {
        private const int PrewarmedLabelCount = 1000;
        private const float WorldUnitsPerPixel = 0.028f;
        private const float NormalScale = 1.0f;
        private const float CritScale = 1.48f;
        private const float CritDurationScale = 1.30f;

        private static readonly Color NormalColor = new Color(1.0f, 0.99f, 0.92f, 1f);
        private static readonly Color CritColor = new Color(1.0f, 0.86f, 0.14f, 1f);
        private static readonly Color HealColor = new Color(0.32f, 1.0f, 0.48f, 1f);
        private static readonly Color OutlineColor = new Color(0.03f, 0.03f, 0.06f, 1.0f);

        private static string[] normalLabels;
        private static string[] critLabels;

        private Canvas worldCanvas;
        private Text labelText;
        private Outline labelOutline;
        private Action<DamageNumberVfx> onComplete;

        private Color baseColor;
        private Vector3 velocity;
        private float elapsed;
        private float duration;
        private float targetScale;
        private bool isActive;
        private Camera cachedCamera;

        /// <summary>
        /// Builds the lightweight WorldSpace Canvas + Text hierarchy once when created by the pool.
        /// </summary>
        public void BuildVisuals(Font font)
        {
            EnsureLabelCache();

            worldCanvas = gameObject.AddComponent<Canvas>();
            worldCanvas.renderMode = RenderMode.WorldSpace;
            worldCanvas.overrideSorting = true;
            worldCanvas.sortingOrder = 100;

            RectTransform rt = GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(260f, 96f);
            rt.localScale = Vector3.one * WorldUnitsPerPixel;

            var textGo = new GameObject("Label");
            RectTransform textRt = textGo.AddComponent<RectTransform>();
            textRt.SetParent(rt, false);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;

            labelText = textGo.AddComponent<Text>();
            labelText.alignment = TextAnchor.MiddleCenter;
            labelText.horizontalOverflow = HorizontalWrapMode.Overflow;
            labelText.verticalOverflow = VerticalWrapMode.Overflow;
            labelText.fontSize = 48;
            labelText.fontStyle = FontStyle.Bold;
            labelText.raycastTarget = false;
            if (font != null)
            {
                labelText.font = font;
            }

            labelOutline = textGo.AddComponent<Outline>();
            labelOutline.effectColor = OutlineColor;
            labelOutline.effectDistance = new Vector2(3.0f, -3.0f);
        }

        /// <summary>
        /// Activates this pooled floating number at worldPos with rise, fade, and crit styling.
        /// </summary>
        public void Show(Vector3 worldPos, float damage, bool isCrit, Action<DamageNumberVfx> releaseCallback)
        {
            int rounded = Mathf.Max(1, Mathf.RoundToInt(damage));
            if (labelText != null)
            {
                labelText.text = FormatDamageLabel(rounded, isCrit);
                labelText.fontSize = isCrit ? 64 : 48;
            }

            baseColor = isCrit ? CritColor : NormalColor;
            targetScale = isCrit ? CritScale : NormalScale;
            duration = Mathf.Max(0.35f, BalanceConfig.FloatingTextDuration * (isCrit ? CritDurationScale : 1f));
            elapsed = 0f;
            onComplete = releaseCallback;
            isActive = true;

            if (cachedCamera == null)
            {
                cachedCamera = Camera.main;
            }

            if (worldCanvas != null && cachedCamera != null)
            {
                worldCanvas.worldCamera = cachedCamera;
            }

            float jitterX = UnityEngine.Random.Range(-0.36f, 0.36f);
            float jitterZ = UnityEngine.Random.Range(-0.24f, 0.24f);
            // Pull slightly toward the orthographic camera so damage numbers are never depth-occluded by 3D monster/tree meshes
            Vector3 towardCamera = cachedCamera != null ? (-cachedCamera.transform.forward * 1.8f) : Vector3.zero;
            transform.position = worldPos + new Vector3(jitterX, 0.55f, jitterZ) + towardCamera;
            velocity = new Vector3(jitterX * 0.6f, BalanceConfig.FloatingTextRiseSpeed * (isCrit ? 1.15f : 1.0f), jitterZ * 0.6f);

            ApplyVisualState(0f);
            FaceCamera();
        }

        /// <summary>
        /// Activates this pooled floating number as a vivid green healing popup (e.g. "+50 HP").
        /// </summary>
        public void ShowHeal(Vector3 worldPos, float healAmount, Action<DamageNumberVfx> releaseCallback)
        {
            int rounded = Mathf.Max(1, Mathf.RoundToInt(healAmount));
            if (labelText != null)
            {
                labelText.text = "+" + rounded + " HP";
                labelText.fontSize = 54;
            }

            baseColor = HealColor;
            targetScale = 1.25f;
            duration = Mathf.Max(0.85f, BalanceConfig.FloatingTextDuration * 1.15f);
            elapsed = 0f;
            onComplete = releaseCallback;
            isActive = true;

            if (cachedCamera == null)
            {
                cachedCamera = Camera.main;
            }

            if (worldCanvas != null && cachedCamera != null)
            {
                worldCanvas.worldCamera = cachedCamera;
            }

            Vector3 towardCamera = cachedCamera != null ? (-cachedCamera.transform.forward * 1.8f) : Vector3.zero;
            transform.position = worldPos + new Vector3(0f, 0.65f, 0f) + towardCamera;
            velocity = new Vector3(0f, BalanceConfig.FloatingTextRiseSpeed * 1.1f, 0f);

            ApplyVisualState(0f);
            FaceCamera();
        }

        /// <summary>
        /// Advances animation deterministically by dt (also callable from Editor preview/capture tools).
        /// </summary>
        public void Step(float dt)
        {
            if (!isActive)
            {
                return;
            }

            elapsed += dt;
            if (elapsed >= duration)
            {
                isActive = false;
                Action<DamageNumberVfx> cb = onComplete;
                onComplete = null;
                cb?.Invoke(this);
                return;
            }

            transform.position += velocity * dt;
            velocity.y *= Mathf.Exp(-1.6f * dt);

            float t = Mathf.Clamp01(elapsed / duration);
            ApplyVisualState(t);
            FaceCamera();
        }

        private void OnDisable()
        {
            isActive = false;
            onComplete = null;
        }

        private void Update()
        {
            if (!isActive)
            {
                return;
            }

            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Playing)
            {
                return;
            }

            Step(Time.deltaTime);
        }

        private void ApplyVisualState(float normalizedTime)
        {
            // Punchy pop-in during the first 18% of lifetime, then steady settle
            float pop = normalizedTime < 0.18f
                ? Mathf.Lerp(1.38f, 1.0f, normalizedTime / 0.18f)
                : 1.0f;
            transform.localScale = Vector3.one * (WorldUnitsPerPixel * targetScale * pop);

            // Hold solid alpha for the first 55%, then fade smoothly to 0
            float alpha = normalizedTime < 0.55f
                ? 1f
                : Mathf.Clamp01(1f - (normalizedTime - 0.55f) / 0.45f);

            if (labelText != null)
            {
                Color c = baseColor;
                c.a = alpha;
                labelText.color = c;
            }

            if (labelOutline != null)
            {
                Color oc = OutlineColor;
                oc.a = OutlineColor.a * alpha;
                labelOutline.effectColor = oc;
            }
        }

        private void FaceCamera()
        {
            if (cachedCamera == null)
            {
                cachedCamera = Camera.main;
            }

            if (cachedCamera != null)
            {
                transform.rotation = cachedCamera.transform.rotation;
            }
        }

        private static void EnsureLabelCache()
        {
            if (normalLabels != null)
            {
                return;
            }

            normalLabels = new string[PrewarmedLabelCount];
            critLabels = new string[PrewarmedLabelCount];
            for (int i = 0; i < PrewarmedLabelCount; i++)
            {
                string s = i.ToString();
                normalLabels[i] = s;
                critLabels[i] = s + "!";
            }
        }

        private static string FormatDamageLabel(int value, bool isCrit)
        {
            EnsureLabelCache();
            if (value >= 0 && value < PrewarmedLabelCount)
            {
                return isCrit ? critLabels[value] : normalLabels[value];
            }

            return isCrit ? (value.ToString() + "!") : value.ToString();
        }
    }
}
