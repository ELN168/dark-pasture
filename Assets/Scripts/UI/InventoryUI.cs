using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DarkPasture
{
    /// <summary>
    /// Original mobile-portrait Equipment &amp; Inventory UI built as a slide-up bottom-sheet card drawer
    /// (4-slot horizontal ribbon + live stat summary + vertical scrollable bag cards with inline diffs).
    /// Self-constructs on the active UI Canvas at runtime with zero edits to BootstrapGrayBox.
    /// </summary>
    public class InventoryUI : MonoBehaviour
    {
        private PlayerInventory playerInventory;
        private PlayerStats playerStats;
        private Font uiFont;

        private Button gearToggleButton;
        private Text gearToggleLabel;
        private GameObject upgradeBadgeDot;

        private GameObject drawerBackdrop;
        private Text drawerTitleText;
        private Text packCountText;
        private Text statStripText;
        private RectTransform bagListContent;

        private readonly Image[] slotBorders = new Image[BalanceConfig.EquipmentSlotCount];
        private readonly Text[] slotItemTexts = new Text[BalanceConfig.EquipmentSlotCount];
        private readonly Text[] slotStatTexts = new Text[BalanceConfig.EquipmentSlotCount];
        private readonly Button[] slotUnequipButtons = new Button[BalanceConfig.EquipmentSlotCount];
        private readonly GameObject[] slotUnequipButtonObjects = new GameObject[BalanceConfig.EquipmentSlotCount];

        private readonly List<GameObject> spawnedBagCards = new List<GameObject>(16);

        private bool isOpen;
        private bool isBuilt;

        public bool IsOpen => isOpen;

        private void Awake()
        {
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void Start()
        {
            ResolveReferences();
            BuildUiIfNeeded();
            SubscribeEvents();
            RefreshAll();
            if (GameManager.Instance != null)
            {
                SyncOverlayOrder(GameManager.Instance.CurrentState);
            }
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.Tab))
            {
                ToggleDrawer();
            }
            else if (isOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                SetDrawerOpen(false);
            }
        }

        public void ToggleDrawer()
        {
            SetDrawerOpen(!isOpen);
        }

        public void SetDrawerOpen(bool open)
        {
            GameManager gm = GameManager.Instance;
            bool isEndScreen = false;
            if (gm != null)
            {
                GameManager.GameState st = gm.CurrentState;
                if (open && st == GameManager.GameState.Title)
                {
                    return;
                }

                isEndScreen = st == GameManager.GameState.GameOver || st == GameManager.GameState.Victory;
            }

            bool changed = isOpen != open;
            isOpen = open;
            if (drawerBackdrop != null)
            {
                drawerBackdrop.SetActive(isOpen);
                if (isOpen)
                {
                    drawerBackdrop.transform.SetAsLastSibling();
                }
            }

            if (drawerTitleText != null)
            {
                drawerTitleText.text = isEndScreen ? "FINAL LOADOUT" : "RANGER LOADOUT  •  PAUSED";
            }

            // Pause gameplay (Time.timeScale = 0) when opening bag during active play; never overwrite GameOver/Victory
            if (gm != null && !isEndScreen)
            {
                gm.SetPaused(isOpen);
            }

            if (changed)
            {
                AudioManager.PlayUiClick();
            }

            if (isOpen)
            {
                RefreshAll();
            }
            else if (gm != null)
            {
                SyncOverlayOrder(gm.CurrentState);
            }
        }

        /// <summary>
        /// Ensures GEAR button stays accessible above GameOver/Victory overlays and hidden on Title screen.
        /// </summary>
        public void SyncOverlayOrder(GameManager.GameState state)
        {
            if (gearToggleButton != null)
            {
                bool showButton = state != GameManager.GameState.Title;
                gearToggleButton.gameObject.SetActive(showButton);
                if (showButton && (state == GameManager.GameState.GameOver || state == GameManager.GameState.Victory))
                {
                    gearToggleButton.transform.SetAsLastSibling();
                }
            }

            if (isOpen && drawerBackdrop != null)
            {
                drawerBackdrop.transform.SetAsLastSibling();
            }
        }

        private void ResolveReferences()
        {
            if (GameManager.Instance != null)
            {
                playerInventory = GameManager.Instance.PlayerInventory;
                playerStats = GameManager.Instance.PlayerStats;
            }

            if (playerInventory == null) playerInventory = FindFirstObjectByType<PlayerInventory>();
            if (playerStats == null) playerStats = FindFirstObjectByType<PlayerStats>();
        }

        private void SubscribeEvents()
        {
            if (playerInventory != null)
            {
                playerInventory.OnInventoryChanged += RefreshAll;
            }

            if (playerStats != null)
            {
                playerStats.OnStatsRecalculated += RefreshAll;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnStateChanged += HandleGameStateChanged;
            }
        }

        private void UnsubscribeEvents()
        {
            if (playerInventory != null)
            {
                playerInventory.OnInventoryChanged -= RefreshAll;
            }

            if (playerStats != null)
            {
                playerStats.OnStatsRecalculated -= RefreshAll;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnStateChanged -= HandleGameStateChanged;
            }
        }

        private void HandleGameStateChanged(GameManager.GameState state)
        {
            if (state == GameManager.GameState.Title && isOpen)
            {
                isOpen = false;
                if (drawerBackdrop != null)
                {
                    drawerBackdrop.SetActive(false);
                }
            }

            SyncOverlayOrder(state);
        }

        private void BuildUiIfNeeded()
        {
            if (isBuilt)
            {
                return;
            }

            isBuilt = true;
            Transform root = transform;

            // --- Compact Top-Right GEAR Toggle Button (aligned beside PotionHudText, clear of thumb controls) ---
            RectTransform gearBtnRect = CreateRect("Btn_GearDrawer", root,
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-144f, -245f), new Vector2(240f, 60f));
            Image gearBtnImg = gearBtnRect.gameObject.AddComponent<Image>();
            gearBtnImg.color = new Color(0.14f, 0.22f, 0.30f, 0.92f);
            gearToggleButton = gearBtnRect.gameObject.AddComponent<Button>();
            gearToggleButton.targetGraphic = gearBtnImg;
            gearToggleButton.navigation = new Navigation { mode = Navigation.Mode.None };
            gearToggleButton.onClick.AddListener(ToggleDrawer);

            gearToggleLabel = CreateAnchoredText("GearBtnLabel", gearBtnRect,
                Vector2.zero, Vector2.one, "GEAR 0/12", 26, TextAnchor.MiddleCenter, Color.white);
            gearToggleLabel.fontStyle = FontStyle.Bold;

            RectTransform dotRect = CreateRect("UpgradeDot", gearBtnRect,
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -16f), new Vector2(22f, 22f));
            Image dotImg = dotRect.gameObject.AddComponent<Image>();
            dotImg.color = new Color(0.28f, 0.94f, 0.42f, 1f);
            dotImg.raycastTarget = false;
            upgradeBadgeDot = dotRect.gameObject;
            upgradeBadgeDot.SetActive(false);

            // --- Fullscreen Soft Dim Backdrop ---
            RectTransform backdropRect = CreateRect("InventoryDrawerBackdrop", root,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image backdropImg = backdropRect.gameObject.AddComponent<Image>();
            backdropImg.color = new Color(0.03f, 0.04f, 0.07f, 0.72f);
            drawerBackdrop = backdropRect.gameObject;

            // Tap dimmed upper region to close drawer
            Button backdropDismiss = backdropRect.gameObject.AddComponent<Button>();
            backdropDismiss.transition = Selectable.Transition.None;
            backdropDismiss.onClick.AddListener(() => SetDrawerOpen(false));

            // --- Portrait Bottom-Sheet Card (bottom 80% of screen) ---
            RectTransform sheet = CreateRect("InventoryBottomSheet", backdropRect,
                new Vector2(0.03f, 0.02f), new Vector2(0.97f, 0.82f), Vector2.zero, Vector2.zero);
            sheet.offsetMin = Vector2.zero;
            sheet.offsetMax = Vector2.zero;
            Image sheetImg = sheet.gameObject.AddComponent<Image>();
            sheetImg.color = new Color(0.09f, 0.11f, 0.15f, 0.98f);

            // --- Header Row ---
            RectTransform header = CreateStretchPanel("SheetHeader", sheet,
                new Vector2(0f, 0.91f), new Vector2(1f, 1f), new Color(0.13f, 0.16f, 0.22f, 1f));
            drawerTitleText = CreateAnchoredText("Title", header,
                new Vector2(0.04f, 0f), new Vector2(0.54f, 1f),
                "RANGER LOADOUT  •  PAUSED", 32, TextAnchor.MiddleLeft, new Color(0.95f, 0.93f, 0.86f, 1f));
            drawerTitleText.fontStyle = FontStyle.Bold;

            packCountText = CreateAnchoredText("PackCount", header,
                new Vector2(0.54f, 0f), new Vector2(0.76f, 1f),
                "PACK 0/12", 26, TextAnchor.MiddleCenter, new Color(0.75f, 0.82f, 0.90f, 1f));

            RectTransform closeRect = CreateStretchPanel("Btn_CloseDrawer", header,
                new Vector2(0.78f, 0.14f), new Vector2(0.97f, 0.86f), new Color(0.68f, 0.24f, 0.24f, 1f));
            Button closeBtn = closeRect.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = closeRect.GetComponent<Image>();
            closeBtn.onClick.AddListener(() => SetDrawerOpen(false));
            Text closeTxt = CreateAnchoredText("CloseLabel", closeRect,
                Vector2.zero, Vector2.one, "CLOSE", 26, TextAnchor.MiddleCenter, Color.white);
            closeTxt.fontStyle = FontStyle.Bold;

            // --- 4-Slot Horizontal Equipped Ribbon ---
            RectTransform ribbon = CreateStretchPanel("EquippedRibbon", sheet,
                new Vector2(0.02f, 0.68f), new Vector2(0.98f, 0.89f), new Color(0.06f, 0.08f, 0.11f, 0.9f));

            for (int i = 0; i < BalanceConfig.EquipmentSlotCount; i++)
            {
                EquipmentSlot slot = (EquipmentSlot)i;
                float xMin = i * 0.25f + 0.01f;
                float xMax = (i + 1) * 0.25f - 0.01f;

                RectTransform card = CreateStretchPanel($"SlotCard_{slot}", ribbon,
                    new Vector2(xMin, 0.06f), new Vector2(xMax, 0.94f), new Color(0.16f, 0.19f, 0.25f, 1f));
                slotBorders[i] = card.GetComponent<Image>();

                RectTransform inner = CreateStretchPanel("Inner", card,
                    new Vector2(0.03f, 0.03f), new Vector2(0.97f, 0.97f), new Color(0.11f, 0.13f, 0.18f, 1f));

                Text slotHeader = CreateAnchoredText("SlotHeader", inner,
                    new Vector2(0.05f, 0.78f), new Vector2(0.95f, 0.97f),
                    LootItem.GetSlotLabel(slot), 21, TextAnchor.MiddleCenter, new Color(0.68f, 0.76f, 0.86f, 1f));
                slotHeader.fontStyle = FontStyle.Bold;

                slotItemTexts[i] = CreateAnchoredText("ItemName", inner,
                    new Vector2(0.06f, 0.44f), new Vector2(0.94f, 0.77f),
                    "Empty", 20, TextAnchor.MiddleCenter, new Color(0.55f, 0.58f, 0.64f, 1f));

                slotStatTexts[i] = CreateAnchoredText("ItemStat", inner,
                    new Vector2(0.06f, 0.24f), new Vector2(0.94f, 0.44f),
                    "-", 19, TextAnchor.MiddleCenter, new Color(0.84f, 0.90f, 0.96f, 1f));

                RectTransform unequipRect = CreateStretchPanel("Btn_Unequip", inner,
                    new Vector2(0.10f, 0.04f), new Vector2(0.90f, 0.22f), new Color(0.32f, 0.36f, 0.44f, 1f));
                Button unequipBtn = unequipRect.gameObject.AddComponent<Button>();
                unequipBtn.targetGraphic = unequipRect.GetComponent<Image>();
                EquipmentSlot capturedSlot = slot;
                unequipBtn.onClick.AddListener(() => OnUnequipClicked(capturedSlot));
                CreateAnchoredText("UnequipLbl", unequipRect,
                    Vector2.zero, Vector2.one, "UNEQUIP", 18, TextAnchor.MiddleCenter, Color.white);

                slotUnequipButtons[i] = unequipBtn;
                slotUnequipButtonObjects[i] = unequipRect.gameObject;
            }

            // --- Live Stat Summary Pill Bar ---
            RectTransform statBar = CreateStretchPanel("StatSummaryBar", sheet,
                new Vector2(0.02f, 0.60f), new Vector2(0.98f, 0.665f), new Color(0.14f, 0.18f, 0.24f, 1f));
            statStripText = CreateAnchoredText("StatStripText", statBar,
                new Vector2(0.02f, 0f), new Vector2(0.98f, 1f),
                "ATK 18  |  HP 100  |  CRIT 12%  |  SPD 7.2  |  MULTI 5",
                22, TextAnchor.MiddleCenter, new Color(0.92f, 0.96f, 0.84f, 1f));
            statStripText.fontStyle = FontStyle.Bold;

            // --- Scrollable Bag Card List ---
            RectTransform scrollArea = CreateStretchPanel("BagScrollView", sheet,
                new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.585f), new Color(0.06f, 0.08f, 0.11f, 0.95f));
            ScrollRect scrollRect = scrollArea.gameObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.scrollSensitivity = 35f;

            RectTransform viewport = CreateStretchPanel("Viewport", scrollArea,
                Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.01f));
            Mask mask = viewport.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            scrollRect.viewport = viewport;

            var contentGo = new GameObject("BagContent");
            bagListContent = contentGo.AddComponent<RectTransform>();
            bagListContent.SetParent(viewport, false);
            bagListContent.anchorMin = new Vector2(0f, 1f);
            bagListContent.anchorMax = new Vector2(1f, 1f);
            bagListContent.pivot = new Vector2(0.5f, 1f);
            bagListContent.anchoredPosition = Vector2.zero;
            bagListContent.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 14, 14);
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.content = bagListContent;

            drawerBackdrop.SetActive(false);
        }

        private void RefreshAll()
        {
            if (!isBuilt)
            {
                return;
            }

            if (playerInventory == null || playerStats == null)
            {
                ResolveReferences();
            }

            RefreshToggleButton();

            if (!isOpen)
            {
                return;
            }

            RefreshEquippedRibbon();
            RefreshStatStrip();
            RefreshBagCards();
        }

        private void RefreshToggleButton()
        {
            int count = playerInventory != null ? playerInventory.BagCount : 0;
            int cap = playerInventory != null ? playerInventory.BagCapacity : BalanceConfig.InventoryBagCapacity;

            if (gearToggleLabel != null)
            {
                gearToggleLabel.text = $"GEAR {count}/{cap}";
            }

            if (packCountText != null)
            {
                packCountText.text = $"PACK {count}/{cap}";
            }

            if (upgradeBadgeDot != null)
            {
                upgradeBadgeDot.SetActive(playerInventory != null && playerInventory.HasUpgradeInBag());
            }
        }

        private void RefreshEquippedRibbon()
        {
            for (int i = 0; i < BalanceConfig.EquipmentSlotCount; i++)
            {
                EquipmentSlot slot = (EquipmentSlot)i;
                LootItem item = playerInventory != null ? playerInventory.GetEquipped(slot) : null;

                if (item != null)
                {
                    Color rarityCol = LootItem.GetRarityColor(item.Rarity);
                    if (slotBorders[i] != null) slotBorders[i].color = rarityCol;
                    if (slotItemTexts[i] != null)
                    {
                        slotItemTexts[i].text = item.DisplayName;
                        slotItemTexts[i].color = rarityCol;
                    }
                    if (slotStatTexts[i] != null)
                    {
                        slotStatTexts[i].text = item.ImplicitAffix.FormatShort();
                    }
                    if (slotUnequipButtonObjects[i] != null)
                    {
                        slotUnequipButtonObjects[i].SetActive(true);
                    }
                    if (slotUnequipButtons[i] != null)
                    {
                        slotUnequipButtons[i].interactable = playerInventory != null && !playerInventory.IsBagFull;
                    }
                }
                else
                {
                    if (slotBorders[i] != null) slotBorders[i].color = new Color(0.24f, 0.28f, 0.34f, 1f);
                    if (slotItemTexts[i] != null)
                    {
                        slotItemTexts[i].text = "Empty";
                        slotItemTexts[i].color = new Color(0.50f, 0.54f, 0.60f, 1f);
                    }
                    if (slotStatTexts[i] != null)
                    {
                        slotStatTexts[i].text = "-";
                    }
                    if (slotUnequipButtonObjects[i] != null)
                    {
                        slotUnequipButtonObjects[i].SetActive(false);
                    }
                }
            }
        }

        private void RefreshStatStrip()
        {
            if (statStripText == null || playerStats == null)
            {
                return;
            }

            int atk = Mathf.RoundToInt(playerStats.EffectiveArrowDamage);
            int hp = Mathf.RoundToInt(playerStats.EffectiveMaxHp);
            int crit = Mathf.RoundToInt(playerStats.EffectiveCritChance * 100f);
            float spd = playerStats.EffectiveMoveSpeed;
            int multiIdx = Mathf.Clamp(playerStats.EffectiveMultishotLevel - 1, 0, BalanceConfig.MultishotArrowCounts.Length - 1);
            int arrows = BalanceConfig.MultishotArrowCounts[multiIdx];

            statStripText.text = $"Lv.{playerStats.Level}  |  ATK {atk}  |  HP {hp}  |  CRIT {crit}%  |  SPD {spd:0.0}  |  MULTI {arrows}";
        }

        private void RefreshBagCards()
        {
            for (int i = 0; i < spawnedBagCards.Count; i++)
            {
                if (spawnedBagCards[i] != null)
                {
                    Destroy(spawnedBagCards[i]);
                }
            }
            spawnedBagCards.Clear();

            if (bagListContent == null || playerInventory == null)
            {
                return;
            }

            IReadOnlyList<LootItem> bag = playerInventory.BagItems;
            if (bag.Count == 0)
            {
                GameObject emptyCard = CreateEmptyBagPlaceholder(bagListContent);
                spawnedBagCards.Add(emptyCard);
                return;
            }

            for (int i = 0; i < bag.Count; i++)
            {
                LootItem item = bag[i];
                if (item == null)
                {
                    continue;
                }

                GameObject card = CreateBagItemCard(bagListContent, item, i);
                spawnedBagCards.Add(card);
            }
        }

        private GameObject CreateEmptyBagPlaceholder(Transform parent)
        {
            var go = new GameObject("EmptyPackNotice");
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(0f, 140f);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.minHeight = 140f;
            le.preferredHeight = 140f;

            CreateAnchoredText("NoticeText", rt, Vector2.zero, Vector2.one,
                "Pack is empty.\nSlay monsters & elites to collect gear!",
                26, TextAnchor.MiddleCenter, new Color(0.62f, 0.68f, 0.76f, 1f));
            return go;
        }

        private GameObject CreateBagItemCard(Transform parent, LootItem item, int bagIndex)
        {
            Color rarityCol = LootItem.GetRarityColor(item.Rarity);
            LootItem equippedInSlot = playerInventory.GetEquipped(item.Slot);
            bool isUpgrade = item.PowerScore > (equippedInSlot != null ? equippedInSlot.PowerScore : 0f) + 0.05f;

            var cardGo = new GameObject($"BagCard_{bagIndex}");
            RectTransform cardRect = cardGo.AddComponent<RectTransform>();
            cardRect.SetParent(parent, false);
            cardRect.sizeDelta = new Vector2(0f, 152f);

            LayoutElement le = cardGo.AddComponent<LayoutElement>();
            le.minHeight = 152f;
            le.preferredHeight = 152f;

            Image cardBg = cardGo.AddComponent<Image>();
            cardBg.color = new Color(0.13f, 0.16f, 0.22f, 1f);

            // Left rarity stripe
            CreateStretchPanel("RarityStripe", cardRect,
                new Vector2(0f, 0f), new Vector2(0.022f, 1f), rarityCol);

            // Title row: [SLOT] Item Name + UPGRADE badge
            string titleSuffix = isUpgrade ? "  ▲" : string.Empty;
            Text nameTxt = CreateAnchoredText("ItemTitle", cardRect,
                new Vector2(0.04f, 0.64f), new Vector2(0.68f, 0.95f),
                $"[{LootItem.GetSlotLabel(item.Slot)}] {item.DisplayName}{titleSuffix}",
                25, TextAnchor.MiddleLeft, rarityCol);
            nameTxt.fontStyle = FontStyle.Bold;

            // Affix summary line
            Text affixTxt = CreateAnchoredText("AffixLine", cardRect,
                new Vector2(0.04f, 0.33f), new Vector2(0.68f, 0.64f),
                BuildAffixLine(item), 21, TextAnchor.MiddleLeft, new Color(0.88f, 0.91f, 0.96f, 1f));
            affixTxt.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Inline comparison delta line vs currently equipped item in same slot
            string deltaStr = BuildDeltaString(item, equippedInSlot, out Color deltaColor);
            CreateAnchoredText("DeltaLine", cardRect,
                new Vector2(0.04f, 0.06f), new Vector2(0.68f, 0.33f),
                deltaStr, 20, TextAnchor.MiddleLeft, deltaColor);

            // Right-side thumb buttons: EQUIP / SWAP and DROP
            RectTransform equipRect = CreateStretchPanel("Btn_Equip", cardRect,
                new Vector2(0.70f, 0.44f), new Vector2(0.97f, 0.88f),
                isUpgrade ? new Color(0.20f, 0.64f, 0.34f, 1f) : new Color(0.24f, 0.46f, 0.74f, 1f));
            Button equipBtn = equipRect.gameObject.AddComponent<Button>();
            equipBtn.targetGraphic = equipRect.GetComponent<Image>();
            int capturedIdx = bagIndex;
            equipBtn.onClick.AddListener(() => OnEquipClicked(capturedIdx));
            Text equipLbl = CreateAnchoredText("EquipLbl", equipRect,
                Vector2.zero, Vector2.one,
                equippedInSlot != null ? "SWAP" : "EQUIP", 24, TextAnchor.MiddleCenter, Color.white);
            equipLbl.fontStyle = FontStyle.Bold;

            RectTransform dropRect = CreateStretchPanel("Btn_Drop", cardRect,
                new Vector2(0.70f, 0.10f), new Vector2(0.97f, 0.38f),
                new Color(0.45f, 0.22f, 0.24f, 1f));
            Button dropBtn = dropRect.gameObject.AddComponent<Button>();
            dropBtn.targetGraphic = dropRect.GetComponent<Image>();
            dropBtn.onClick.AddListener(() => OnDiscardClicked(capturedIdx));
            CreateAnchoredText("DropLbl", dropRect,
                Vector2.zero, Vector2.one, "DROP", 20, TextAnchor.MiddleCenter, Color.white);

            return cardGo;
        }

        private void OnEquipClicked(int bagIndex)
        {
            if (playerInventory != null && playerInventory.EquipFromBag(bagIndex))
            {
                AudioManager.PlayUiClick();
            }
        }

        private void OnUnequipClicked(EquipmentSlot slot)
        {
            if (playerInventory != null && playerInventory.UnequipSlot(slot))
            {
                AudioManager.PlayUiClick();
            }
        }

        private void OnDiscardClicked(int bagIndex)
        {
            if (playerInventory != null && playerInventory.DiscardFromBag(bagIndex))
            {
                AudioManager.PlayUiClick();
            }
        }

        private static string BuildAffixLine(LootItem item)
        {
            var sb = new StringBuilder(64);
            sb.Append(item.ImplicitAffix.FormatShort());
            for (int i = 0; i < item.Affixes.Count; i++)
            {
                sb.Append("   ");
                sb.Append(item.Affixes[i].FormatShort());
            }
            return sb.ToString();
        }

        private static string BuildDeltaString(LootItem candidate, LootItem equipped, out Color color)
        {
            if (equipped == null)
            {
                color = new Color(0.36f, 0.92f, 0.48f, 1f);
                return "Empty slot — direct upgrade";
            }

            EquipmentStatTotals c = candidate.ComputeStatTotals();
            EquipmentStatTotals e = equipped.ComputeStatTotals();

            var sb = new StringBuilder(64);
            AppendDeltaInt(sb, "ATK", Mathf.RoundToInt(c.FlatDamage - e.FlatDamage));
            AppendDeltaPct(sb, "ASPD", c.AttackSpeedPct - e.AttackSpeedPct);
            AppendDeltaPct(sb, "CRIT", c.CritChancePct - e.CritChancePct);
            AppendDeltaInt(sb, "HP", Mathf.RoundToInt(c.MaxHp - e.MaxHp));
            AppendDeltaPct(sb, "SPD", c.MoveSpeedPct - e.MoveSpeedPct);
            AppendDeltaPct(sb, "CD", c.CooldownReductionPct - e.CooldownReductionPct);
            AppendDeltaInt(sb, "MULTI", c.MultishotBonus - e.MultishotBonus);

            if (sb.Length == 0)
            {
                color = new Color(0.70f, 0.74f, 0.80f, 1f);
                return "Same stats as equipped";
            }

            float scoreDiff = candidate.PowerScore - equipped.PowerScore;
            if (scoreDiff > 0.05f)
            {
                color = new Color(0.38f, 0.92f, 0.50f, 1f);
            }
            else if (scoreDiff < -0.05f)
            {
                color = new Color(0.96f, 0.44f, 0.40f, 1f);
            }
            else
            {
                color = new Color(0.88f, 0.84f, 0.52f, 1f);
            }

            return "vs Equipped: " + sb;
        }

        private static void AppendDeltaInt(StringBuilder sb, string label, int delta)
        {
            if (delta == 0) return;
            if (sb.Length > 0) sb.Append("  ");
            sb.Append(delta > 0 ? "+" : "");
            sb.Append(delta);
            sb.Append(' ');
            sb.Append(label);
        }

        private static void AppendDeltaPct(StringBuilder sb, string label, float delta)
        {
            int pct = Mathf.RoundToInt(delta * 100f);
            if (pct == 0) return;
            if (sb.Length > 0) sb.Append("  ");
            sb.Append(pct > 0 ? "+" : "");
            sb.Append(pct);
            sb.Append("% ");
            sb.Append(label);
        }

        private static RectTransform CreateRect(
            string name, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax,
            Vector2 anchoredPos, Vector2 sizeDelta)
        {
            var go = new GameObject(name);
            RectTransform rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = sizeDelta;
            return rect;
        }

        private static RectTransform CreateStretchPanel(
            string name, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            var go = new GameObject(name);
            RectTransform rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Image img = go.AddComponent<Image>();
            img.color = color;
            return rect;
        }

        private Text CreateAnchoredText(
            string name, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax,
            string content, int fontSize, TextAnchor alignment, Color color)
        {
            var go = new GameObject(name);
            RectTransform rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Text txt = go.AddComponent<Text>();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.alignment = alignment;
            txt.color = color;
            txt.raycastTarget = false;
            if (uiFont != null) txt.font = uiFont;
            return txt;
        }
    }
}
