using System;
using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Pooled world-space loot pickup with rarity-colored core, vertical loot beam,
    /// billboarded name label, and mobile-friendly magnet/auto-pickup behavior.
    /// </summary>
    public class LootDrop : MonoBehaviour
    {
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");

        private Renderer coreRenderer;
        private Renderer beamRenderer;
        private Renderer baseRingRenderer;
        private Transform beamTransform;
        private Transform coreTransform;
        private TextMesh labelMesh;
        private Transform labelTransform;
        private MaterialPropertyBlock coreMpb;
        private MaterialPropertyBlock beamMpb;

        private LootItem itemData;
        private Transform playerTransform;
        private PlayerInventory playerInventory;
        private Action<LootDrop, bool> onCollectedOrExpired;

        private float aliveTimer;
        private float spawnBounceTimer;
        private float bagFullCooldown;
        private Vector3 groundAnchor;
        private bool isActiveDrop;

        public LootItem Item => itemData;

        /// <summary>
        /// Builds the lightweight gray-box visual hierarchy once when created by the pool factory.
        /// </summary>
        public void BuildVisuals(Material coreMaterial, Material beamMaterial)
        {
            coreMpb = new MaterialPropertyBlock();
            beamMpb = new MaterialPropertyBlock();

            GameObject coreGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            coreGo.name = "LootCore";
            coreGo.transform.SetParent(transform, false);
            coreGo.transform.localPosition = new Vector3(0f, 0.32f, 0f);
            coreGo.transform.localScale = new Vector3(0.42f, 0.42f, 0.42f);
            coreGo.transform.localRotation = Quaternion.Euler(25f, 45f, 25f);
            Collider coreCol = coreGo.GetComponent<Collider>();
            if (coreCol != null) Destroy(coreCol);
            coreRenderer = coreGo.GetComponent<Renderer>();
            if (coreRenderer != null && coreMaterial != null) coreRenderer.sharedMaterial = coreMaterial;
            coreTransform = coreGo.transform;

            GameObject beamGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beamGo.name = "LootBeam";
            beamGo.transform.SetParent(transform, false);
            Collider beamCol = beamGo.GetComponent<Collider>();
            if (beamCol != null) Destroy(beamCol);
            beamRenderer = beamGo.GetComponent<Renderer>();
            if (beamRenderer != null && beamMaterial != null) beamRenderer.sharedMaterial = beamMaterial;
            beamTransform = beamGo.transform;

            GameObject ringGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ringGo.name = "LootBaseRing";
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            ringGo.transform.localScale = new Vector3(1.15f, 0.03f, 1.15f);
            Collider ringCol = ringGo.GetComponent<Collider>();
            if (ringCol != null) Destroy(ringCol);
            baseRingRenderer = ringGo.GetComponent<Renderer>();
            if (baseRingRenderer != null && beamMaterial != null) baseRingRenderer.sharedMaterial = beamMaterial;

            var labelGo = new GameObject("LootLabel");
            labelGo.transform.SetParent(transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            labelMesh = labelGo.AddComponent<TextMesh>();
            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtinFont != null)
            {
                labelMesh.font = builtinFont;
                MeshRenderer labelRenderer = labelGo.GetComponent<MeshRenderer>();
                if (labelRenderer != null && builtinFont.material != null)
                {
                    labelRenderer.sharedMaterial = builtinFont.material;
                }
            }
            labelMesh.anchor = TextAnchor.MiddleCenter;
            labelMesh.alignment = TextAlignment.Center;
            labelMesh.characterSize = 0.11f;
            labelMesh.fontSize = 40;
            labelMesh.fontStyle = FontStyle.Bold;
            labelTransform = labelGo.transform;
        }

        /// <summary>
        /// Activates this pooled drop with a specific item, beam height, and name label.
        /// </summary>
        public void Initialize(
            LootItem item,
            Vector3 worldGroundPos,
            Transform player,
            PlayerInventory inventory,
            Action<LootDrop, bool> onFinished)
        {
            itemData = item;
            playerTransform = player;
            playerInventory = inventory;
            onCollectedOrExpired = onFinished;

            groundAnchor = new Vector3(worldGroundPos.x, 0f, worldGroundPos.z);
            transform.position = groundAnchor;
            aliveTimer = 0f;
            spawnBounceTimer = 0f;
            bagFullCooldown = 0f;
            isActiveDrop = true;

            ApplyRarityVisuals(item);
        }

        private void OnDisable()
        {
            isActiveDrop = false;
            itemData = null;
        }

        private void Update()
        {
            if (!isActiveDrop || itemData == null)
            {
                return;
            }

            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Playing)
            {
                return;
            }

            float dt = Time.deltaTime;
            aliveTimer += dt;
            spawnBounceTimer += dt;
            if (bagFullCooldown > 0f) bagFullCooldown -= dt;

            if (aliveTimer >= BalanceConfig.LootDespawnSeconds)
            {
                FinishDrop(false);
                return;
            }

            // Gentle idle spin & bob
            if (coreTransform != null)
            {
                coreTransform.Rotate(0f, 95f * dt, 0f, Space.World);
                float bob = Mathf.Sin(aliveTimer * 3.6f) * 0.08f;
                float dropPop = spawnBounceTimer < 0.25f ? Mathf.Sin((spawnBounceTimer / 0.25f) * Mathf.PI) * 0.75f : 0f;
                coreTransform.localPosition = new Vector3(0f, 0.34f + bob + dropPop, 0f);
            }

            // Billboard label toward isometric camera
            if (labelTransform != null && Camera.main != null)
            {
                labelTransform.rotation = Camera.main.transform.rotation;
            }

            // Magnet pull + auto-pickup once the pop arc settles
            if (spawnBounceTimer >= 0.22f && playerTransform != null)
            {
                Vector3 toPlayer = playerTransform.position - transform.position;
                toPlayer.y = 0f;
                float sqrDist = toPlayer.sqrMagnitude;
                float pickupR = BalanceConfig.LootPickupRadius;
                float magnetR = BalanceConfig.LootMagnetRadius;

                if (sqrDist <= pickupR * pickupR)
                {
                    TryCollect();
                }
                else if (sqrDist <= magnetR * magnetR && (playerInventory == null || !playerInventory.IsBagFull))
                {
                    Vector3 dir = toPlayer.normalized;
                    transform.position += dir * (BalanceConfig.LootMagnetSpeed * dt);
                }
            }
        }

        private void TryCollect()
        {
            if (playerInventory == null)
            {
                FinishDrop(false);
                return;
            }

            if (playerInventory.TryAddItem(itemData))
            {
                FinishDrop(true);
            }
            else if (bagFullCooldown <= 0f)
            {
                bagFullCooldown = 2.0f;
                if (LootManager.Instance != null)
                {
                    LootManager.Instance.NotifyBagFull();
                }
            }
        }

        private void FinishDrop(bool collected)
        {
            if (!isActiveDrop)
            {
                return;
            }

            isActiveDrop = false;
            Action<LootDrop, bool> cb = onCollectedOrExpired;
            onCollectedOrExpired = null;
            cb?.Invoke(this, collected);
        }

        private void ApplyRarityVisuals(LootItem item)
        {
            Color rarityColor = LootItem.GetRarityColor(item.Rarity);
            int rarityIdx = Mathf.Clamp((int)item.Rarity, 0, BalanceConfig.LootBeamHeights.Length - 1);
            float beamHeight = BalanceConfig.LootBeamHeights[rarityIdx];

            if (coreRenderer != null)
            {
                coreRenderer.GetPropertyBlock(coreMpb);
                coreMpb.SetColor(BaseColorPropId, rarityColor);
                coreMpb.SetColor(ColorPropId, rarityColor);
                coreMpb.SetColor(EmissionColorPropId, rarityColor * 0.85f);
                coreRenderer.SetPropertyBlock(coreMpb);
            }

            if (beamTransform != null && beamRenderer != null)
            {
                float beamWidth = item.Rarity == ItemRarity.Relic ? 0.44f
                    : item.Rarity == ItemRarity.Gilded ? 0.34f
                    : item.Rarity == ItemRarity.Fine ? 0.26f : 0.20f;
                beamTransform.localScale = new Vector3(beamWidth, beamHeight * 0.5f, beamWidth);
                beamTransform.localPosition = new Vector3(0f, beamHeight * 0.5f, 0f);

                Color beamColor = rarityColor;
                beamColor.a = item.Rarity == ItemRarity.Common ? 0.48f
                    : item.Rarity == ItemRarity.Fine ? 0.64f
                    : item.Rarity == ItemRarity.Gilded ? 0.78f : 0.92f;

                beamRenderer.GetPropertyBlock(beamMpb);
                beamMpb.SetColor(BaseColorPropId, beamColor);
                beamMpb.SetColor(ColorPropId, beamColor);
                beamRenderer.SetPropertyBlock(beamMpb);

                if (baseRingRenderer != null)
                {
                    baseRingRenderer.SetPropertyBlock(beamMpb);
                }
            }

            if (labelMesh != null)
            {
                string rarityPrefix = item.Rarity >= ItemRarity.Gilded ? $"[{LootItem.GetRarityLabel(item.Rarity)}] " : string.Empty;
                labelMesh.text = $"{rarityPrefix}{item.DisplayName}";
                labelMesh.color = rarityColor;
                labelTransform.localPosition = new Vector3(0f, Mathf.Min(2.4f, 1.15f + rarityIdx * 0.30f), 0f);
            }
        }
    }
}
