#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DarkPasture.Editor
{
    /// <summary>
    /// Builds Assets/Scenes/Main.unity entirely from code for Phase 1 gray-box testing.
    /// Re-runnable: creates a fresh scene, wires all references, saves Main.unity, and updates Build Settings.
    /// </summary>
    public static class BootstrapGrayBox
    {
        private const string SceneFolderPath = "Assets/Scenes";
        private const string SceneAssetPath = "Assets/Scenes/Main.unity";
        private const string MaterialsFolderPath = "Assets/Settings/GrayBoxMaterials";
        private const string UrpAssetPath = "Assets/Settings/Mobile_RPAsset.asset";

        [MenuItem("DarkPasture/Build Gray-Box Scene")]
        public static void BuildGrayBoxScene()
        {
            ApplyProjectPlayerSettings();
            EnsureUrpPipelineAssigned();
            EnsureFolder(SceneFolderPath);
            EnsureFolder(MaterialsFolderPath);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Material groundMat = CreateOrUpdatePastureGroundMaterial();
            Material wallMat = CreateOrUpdateMaterial("WallMat", new Color(0.28f, 0.30f, 0.32f, 1f));
            Material playerMat = CreateOrUpdateMaterial("PlayerMat", new Color(0.22f, 0.78f, 0.34f, 1f));

            CharacterAssetBundle assets = CharacterAssetBuilder.BuildAll();

            BuildLighting();
            BuildArena(groundMat, wallMat, assets);

            GameObject playerGo = BuildPlayer(playerMat, assets, out PlayerController playerController,
                out PlayerHealth playerHealth, out PlayerCombat playerCombat, out PlayerStats playerStats);

            GameObject systemsGo = new GameObject("GameSystems");
            GameManager gameManager = systemsGo.AddComponent<GameManager>();
            PoolManager poolManager = systemsGo.AddComponent<PoolManager>();
            MonsterSpawner spawner = systemsGo.AddComponent<MonsterSpawner>();

            IsometricCameraFollow cameraFollow = BuildMainCamera(playerGo.transform);

            BuildEventSystem();
            BuildUiCanvas(playerController, playerHealth, playerCombat,
                out TouchControls touchControls, out HUD hud);

            WireComponentReference(playerController, "playerHealth", playerHealth);
            WireComponentReference(playerCombat, "playerController", playerController);
            WireComponentReference(playerCombat, "playerHealth", playerHealth);
            WireComponentReference(playerCombat, "poolManager", poolManager);
            WireComponentReference(playerCombat, "arrowPrefab", assets != null ? assets.ArrowPrefab : null);
            WireComponentReference(spawner, "playerTarget", playerGo.transform);
            WireComponentReference(spawner, "playerHealth", playerHealth);
            WireComponentReference(spawner, "poolManager", poolManager);
            if (assets != null)
            {
                WireComponentReference(spawner, "chaserPrefab", assets.ChaserPrefab);
                WireComponentReference(spawner, "skitterPrefab", assets.SkitterPrefab);
                WireComponentReference(spawner, "brutePrefab", assets.BrutePrefab);
                WireComponentReference(spawner, "bossPrefab", assets.BossPrefab);
            }

            SerializedObject gmSo = new SerializedObject(gameManager);
            gmSo.FindProperty("playerController").objectReferenceValue = playerController;
            gmSo.FindProperty("playerHealth").objectReferenceValue = playerHealth;
            gmSo.FindProperty("playerCombat").objectReferenceValue = playerCombat;
            gmSo.FindProperty("playerStats").objectReferenceValue = playerStats;
            gmSo.FindProperty("spawner").objectReferenceValue = spawner;
            gmSo.FindProperty("cameraFollow").objectReferenceValue = cameraFollow;
            gmSo.FindProperty("poolManager").objectReferenceValue = poolManager;
            gmSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, SceneAssetPath);
            RegisterSceneInBuildSettings(SceneAssetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[DarkPasture] Gray-box scene built and saved at " + SceneAssetPath);
        }

        private static void ApplyProjectPlayerSettings()
        {
            PlayerSettings.companyName = "Dark Pasture";
            PlayerSettings.productName = "Dark Pasture";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
        }

        private static void EnsureUrpPipelineAssigned()
        {
            RenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(UrpAssetPath);
            if (urpAsset == null)
            {
                throw new System.InvalidOperationException(
                    "[DarkPasture] Missing URP asset at " + UrpAssetPath + " — aborting to prevent magenta WebGL build.");
            }

            GraphicsSettings.defaultRenderPipeline = urpAsset;

            int levelCount = QualitySettings.names != null ? QualitySettings.names.Length : 0;
            if (levelCount > 0)
            {
                int prevLevel = QualitySettings.GetQualityLevel();
                for (int i = 0; i < levelCount; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    QualitySettings.renderPipeline = urpAsset;
                }
                QualitySettings.SetQualityLevel(prevLevel, false);
            }
            else
            {
                QualitySettings.renderPipeline = urpAsset;
            }

            Debug.Log("[DarkPasture] Verified active URP pipeline: " + urpAsset.name);
        }

        private static void BuildLighting()
        {
            // Trilight moonlit night ambience gives low-poly facets clear sky/horizon/ground shading contrast
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.38f, 0.50f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.28f, 0.30f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.11f, 0.13f, 0.11f, 1f);

            // Subtle exponential night mist adds depth to the outer forest without obscuring combat
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.06f, 0.08f, 0.12f, 1f);
            RenderSettings.fogDensity = 0.010f;

            var lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.86f, 0.91f, 1.0f, 1f);
            dirLight.intensity = 1.25f;
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 0.72f;
            dirLight.shadowBias = 0.04f;
            dirLight.shadowNormalBias = 0.35f;
            lightGo.transform.rotation = Quaternion.Euler(52f, -38f, 0f);
        }

        private static void BuildArena(Material groundMat, Material wallMat, CharacterAssetBundle assets)
        {
            var arenaRoot = new GameObject("Arena");

            float width = BalanceConfig.MapHalfWidth * 2f;
            float depth = BalanceConfig.MapHalfDepth * 2f;

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(arenaRoot.transform, false);
            // Extend ground past the fence perimeter so outer forest trees sit on pasture earth instead of void
            ground.transform.localScale = new Vector3((width + 24f) / 10f, 1f, (depth + 24f) / 10f);
            AssignMaterial(ground, groundMat);

            float wallHeight = BalanceConfig.WallHeight;
            float wallThick = BalanceConfig.WallThickness;
            float halfW = BalanceConfig.MapHalfWidth + wallThick * 0.5f;
            float halfD = BalanceConfig.MapHalfDepth + wallThick * 0.5f;
            bool hideWallMeshes = assets != null;

            CreateWall(arenaRoot.transform, "Wall_North",
                new Vector3(0f, wallHeight * 0.5f, halfD),
                new Vector3(width + wallThick * 2f, wallHeight, wallThick), wallMat, hideWallMeshes);

            CreateWall(arenaRoot.transform, "Wall_South",
                new Vector3(0f, wallHeight * 0.5f, -halfD),
                new Vector3(width + wallThick * 2f, wallHeight, wallThick), wallMat, hideWallMeshes);

            CreateWall(arenaRoot.transform, "Wall_East",
                new Vector3(halfW, wallHeight * 0.5f, 0f),
                new Vector3(wallThick, wallHeight, depth), wallMat, hideWallMeshes);

            CreateWall(arenaRoot.transform, "Wall_West",
                new Vector3(-halfW, wallHeight * 0.5f, 0f),
                new Vector3(wallThick, wallHeight, depth), wallMat, hideWallMeshes);

            if (assets != null)
            {
                CharacterAssetBuilder.BuildPerimeterEnvironment(arenaRoot.transform, assets);
            }
        }

        private static void CreateWall(
            Transform parent, string wallName, Vector3 pos, Vector3 scale, Material mat, bool hideRenderer)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = wallName;
            wall.transform.SetParent(parent, false);
            wall.transform.position = pos;
            wall.transform.localScale = scale;
            AssignMaterial(wall, mat);
            if (hideRenderer)
            {
                MeshRenderer mr = wall.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;
            }
        }

        private static GameObject BuildPlayer(
            Material playerMat,
            CharacterAssetBundle assets,
            out PlayerController controller,
            out PlayerHealth health,
            out PlayerCombat combat,
            out PlayerStats stats)
        {
            GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player_Ranger";
            player.tag = "Player";
            player.transform.position = new Vector3(0f, 1.05f, 0f);
            AssignMaterial(player, playerMat);

            Collider capsuleCollider = player.GetComponent<Collider>();
            if (capsuleCollider != null)
            {
                Object.DestroyImmediate(capsuleCollider);
            }

            CharacterController cc = player.AddComponent<CharacterController>();
            cc.height = 2.0f;
            cc.radius = 0.5f;
            cc.center = Vector3.zero;

            health = player.AddComponent<PlayerHealth>();
            stats = player.AddComponent<PlayerStats>();
            MultishotSystem multishot = player.AddComponent<MultishotSystem>();
            controller = player.AddComponent<PlayerController>();
            combat = player.AddComponent<PlayerCombat>();

            WireComponentReference(combat, "multishotSystem", multishot);
            if (assets != null)
            {
                CharacterAssetBuilder.AttachRangerVisual(player, assets);
            }

            // Warm Ranger lantern point light creates a Diablo-like warm focal pool inside the moonlit pasture
            var lanternGo = new GameObject("RangerLanternLight");
            lanternGo.transform.SetParent(player.transform, false);
            lanternGo.transform.localPosition = new Vector3(0f, 1.15f, 0.35f);
            Light lantern = lanternGo.AddComponent<Light>();
            lantern.type = LightType.Point;
            lantern.color = new Color(1.0f, 0.80f, 0.48f, 1f);
            lantern.range = 8.5f;
            lantern.intensity = 2.0f;
            lantern.shadows = LightShadows.None;

            return player;
        }

        private static IsometricCameraFollow BuildMainCamera(Transform target)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.07f, 0.10f, 1f);
            cam.orthographic = true;
            cam.orthographicSize = BalanceConfig.CameraOrthoSize;
            camGo.AddComponent<AudioListener>();

            IsometricCameraFollow follow = camGo.AddComponent<IsometricCameraFollow>();
            WireComponentReference(follow, "target", target);

            Quaternion rot = Quaternion.Euler(BalanceConfig.CameraPitchDegrees, BalanceConfig.CameraYawDegrees, 0f);
            camGo.transform.rotation = rot;
            camGo.transform.position = target.position - (rot * Vector3.forward) * BalanceConfig.CameraFollowDistance;

            return follow;
        }

        private static void BuildEventSystem()
        {
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();
        }

        private static void BuildUiCanvas(
            PlayerController playerController,
            PlayerHealth playerHealth,
            PlayerCombat playerCombat,
            out TouchControls touchControls,
            out HUD hud)
        {
            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            Sprite knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var canvasGo = new GameObject("UI_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            touchControls = canvasGo.AddComponent<TouchControls>();
            hud = canvasGo.AddComponent<HUD>();

            // --- Left Virtual Joystick Area (compact bottom-left corner so desktop arena clicks shoot freely) ---
            RectTransform joyArea = CreateUiPanel("JoystickTouchArea", canvasGo.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(185f, 185f), new Vector2(280f, 280f),
                new Color(1f, 1f, 1f, 0.01f), null);
            EventTrigger joyTrigger = joyArea.gameObject.AddComponent<EventTrigger>();

            RectTransform joyBg = CreateUiPanel("JoystickBg", joyArea,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 220f),
                new Color(1f, 1f, 1f, 0.20f), knobSprite);
            joyBg.GetComponent<Image>().raycastTarget = false;

            RectTransform joyHandle = CreateUiPanel("JoystickHandle", joyBg,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f),
                new Color(1f, 1f, 1f, 0.55f), knobSprite);
            joyHandle.GetComponent<Image>().raycastTarget = false;

            // --- Right Combat Action Buttons ---
            RectTransform atkRect = CreateActionButtonBase("Btn_Attack", canvasGo.transform,
                new Vector2(-170f, 190f), new Vector2(210f, 210f),
                new Color(0.85f, 0.30f, 0.25f, 0.85f), "ATK", builtinFont, knobSprite, out _);
            EventTrigger atkTrigger = atkRect.gameObject.AddComponent<EventTrigger>();

            Button multiBtn = CreateSkillButton("Btn_Multishot", canvasGo.transform,
                new Vector2(-370f, 290f), new Vector2(150f, 150f),
                new Color(0.24f, 0.58f, 0.90f, 0.88f), "MULTI", builtinFont, knobSprite,
                out Image multiCdFill);

            Button dodgeBtn = CreateSkillButton("Btn_Dodge", canvasGo.transform,
                new Vector2(-210f, 430f), new Vector2(140f, 140f),
                new Color(0.26f, 0.72f, 0.46f, 0.88f), "DODGE", builtinFont, knobSprite,
                out Image dodgeCdFill);

            Button potionBtn = CreateSkillButton("Btn_Potion", canvasGo.transform,
                new Vector2(-400f, 120f), new Vector2(130f, 130f),
                new Color(0.75f, 0.26f, 0.62f, 0.88f), "HEAL", builtinFont, knobSprite,
                out Image potionCdFill);

            Text potionBadge = CreateUiText("PotionBadge", potionBtn.transform,
                new Vector2(0f, -38f), new Vector2(90f, 36f), "3", 26, TextAnchor.MiddleCenter, builtinFont);

            SerializedObject tcSo = new SerializedObject(touchControls);
            tcSo.FindProperty("playerController").objectReferenceValue = playerController;
            tcSo.FindProperty("playerCombat").objectReferenceValue = playerCombat;
            tcSo.FindProperty("joystickTouchArea").objectReferenceValue = joyArea;
            tcSo.FindProperty("joystickBackground").objectReferenceValue = joyBg;
            tcSo.FindProperty("joystickHandle").objectReferenceValue = joyHandle;
            tcSo.FindProperty("joystickTouchTrigger").objectReferenceValue = joyTrigger;
            tcSo.FindProperty("attackTrigger").objectReferenceValue = atkTrigger;
            tcSo.FindProperty("multishotButton").objectReferenceValue = multiBtn;
            tcSo.FindProperty("dodgeButton").objectReferenceValue = dodgeBtn;
            tcSo.FindProperty("potionButton").objectReferenceValue = potionBtn;
            tcSo.FindProperty("multishotCooldownFill").objectReferenceValue = multiCdFill;
            tcSo.FindProperty("dodgeCooldownFill").objectReferenceValue = dodgeCdFill;
            tcSo.FindProperty("potionCooldownFill").objectReferenceValue = potionCdFill;
            tcSo.FindProperty("potionCountText").objectReferenceValue = potionBadge;
            tcSo.ApplyModifiedPropertiesWithoutUndo();

            // --- Top HUD (non-interactive panels must not block mouse shooting) ---
            RectTransform topBar = CreateUiPanel("TopHUD", canvasGo.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero,
                new Color(0f, 0f, 0f, 0.40f), uiSprite);
            topBar.offsetMin = new Vector2(24f, -210f);
            topBar.offsetMax = new Vector2(-24f, -24f);
            topBar.GetComponent<Image>().raycastTarget = false;

            RectTransform hpBg = CreateUiPanel("HPBarBg", topBar,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -44f), new Vector2(0f, 44f),
                new Color(0.15f, 0.15f, 0.15f, 0.9f), uiSprite);
            hpBg.offsetMin = new Vector2(24f, -68f);
            hpBg.offsetMax = new Vector2(-24f, -20f);
            hpBg.GetComponent<Image>().raycastTarget = false;

            RectTransform hpFillRect = CreateUiPanel("HPBarFill", hpBg,
                new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero,
                new Color(0.82f, 0.20f, 0.22f, 1f), uiSprite);
            hpFillRect.offsetMin = new Vector2(4f, 4f);
            hpFillRect.offsetMax = new Vector2(-4f, -4f);
            Image hpFillImg = hpFillRect.GetComponent<Image>();
            hpFillImg.raycastTarget = false;
            hpFillImg.type = Image.Type.Filled;
            hpFillImg.fillMethod = Image.FillMethod.Horizontal;
            hpFillImg.fillOrigin = 0;

            Text hpText = CreateAnchoredText("HPText", hpBg, Vector2.zero, Vector2.one,
                "HP 100/100", 26, TextAnchor.MiddleCenter, builtinFont);

            Text killsText = CreateAnchoredText("KillsText", topBar,
                new Vector2(0.02f, 0.05f), new Vector2(0.35f, 0.50f),
                "Kills: 0", 30, TextAnchor.MiddleLeft, builtinFont);

            Text waveText = CreateAnchoredText("WaveText", topBar,
                new Vector2(0.35f, 0.05f), new Vector2(0.65f, 0.50f),
                "Wave: 0", 30, TextAnchor.MiddleCenter, builtinFont);

            Text timerText = CreateAnchoredText("TimerText", topBar,
                new Vector2(0.65f, 0.05f), new Vector2(0.98f, 0.50f),
                "00:00", 30, TextAnchor.MiddleRight, builtinFont);

            Text potionHudText = CreateAnchoredText("PotionHudText", topBar,
                new Vector2(0.02f, -0.35f), new Vector2(0.45f, 0.05f),
                "Potions: 3/3", 26, TextAnchor.MiddleLeft, builtinFont);

            // --- Game Over Overlay ---
            RectTransform gameOverPanel = CreateUiPanel("GameOverPanel", canvasGo.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0f, 0f, 0f, 0.78f), uiSprite);

            Text summaryText = CreateUiText("GameOverSummary", gameOverPanel,
                new Vector2(0f, 120f), new Vector2(840f, 220f),
                "RUN ENDED", 42, TextAnchor.MiddleCenter, builtinFont);

            RectTransform restartRect = CreateUiPanel("Btn_Restart", gameOverPanel,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -80f), new Vector2(360f, 110f),
                new Color(0.24f, 0.65f, 0.35f, 1f), uiSprite);
            Button restartBtn = restartRect.gameObject.AddComponent<Button>();
            CreateAnchoredText("RestartLabel", restartRect, Vector2.zero, Vector2.one,
                "RESTART", 36, TextAnchor.MiddleCenter, builtinFont);

            gameOverPanel.gameObject.SetActive(false);

            SerializedObject hudSo = new SerializedObject(hud);
            hudSo.FindProperty("playerHealth").objectReferenceValue = playerHealth;
            hudSo.FindProperty("playerCombat").objectReferenceValue = playerCombat;
            hudSo.FindProperty("hpFillImage").objectReferenceValue = hpFillImg;
            hudSo.FindProperty("hpText").objectReferenceValue = hpText;
            hudSo.FindProperty("potionText").objectReferenceValue = potionHudText;
            hudSo.FindProperty("killCountText").objectReferenceValue = killsText;
            hudSo.FindProperty("waveCountText").objectReferenceValue = waveText;
            hudSo.FindProperty("timerText").objectReferenceValue = timerText;
            hudSo.FindProperty("gameOverPanel").objectReferenceValue = gameOverPanel.gameObject;
            hudSo.FindProperty("gameOverSummaryText").objectReferenceValue = summaryText;
            hudSo.FindProperty("restartButton").objectReferenceValue = restartBtn;
            hudSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static RectTransform CreateActionButtonBase(
            string name, Transform parent, Vector2 anchoredPos, Vector2 size,
            Color color, string label, Font font, Sprite sprite, out Image bgImage)
        {
            RectTransform rect = CreateUiPanel(name, parent,
                new Vector2(1f, 0f), new Vector2(1f, 0f), anchoredPos, size, color, sprite);
            bgImage = rect.GetComponent<Image>();
            CreateAnchoredText(name + "_Label", rect, Vector2.zero, Vector2.one,
                label, 30, TextAnchor.MiddleCenter, font);
            return rect;
        }

        private static Button CreateSkillButton(
            string name, Transform parent, Vector2 anchoredPos, Vector2 size,
            Color color, string label, Font font, Sprite sprite, out Image cooldownFill)
        {
            RectTransform rect = CreateActionButtonBase(
                name, parent, anchoredPos, size, color, label, font, sprite, out Image bgImage);
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = bgImage;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            RectTransform cdRect = CreateUiPanel(name + "_CooldownFill", rect,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0f, 0f, 0f, 0.65f), sprite);
            cdRect.offsetMin = Vector2.zero;
            cdRect.offsetMax = Vector2.zero;
            cooldownFill = cdRect.GetComponent<Image>();
            cooldownFill.raycastTarget = false;
            cooldownFill.type = Image.Type.Filled;
            cooldownFill.fillMethod = Image.FillMethod.Radial360;
            cooldownFill.fillOrigin = (int)Image.Origin360.Top;
            cooldownFill.fillClockwise = false;
            cooldownFill.fillAmount = 0f;

            return button;
        }

        private static RectTransform CreateUiPanel(
            string name, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax,
            Vector2 anchoredPos, Vector2 sizeDelta,
            Color color, Sprite sprite)
        {
            var go = new GameObject(name);
            RectTransform rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = sizeDelta;

            Image img = go.AddComponent<Image>();
            img.color = color;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
            }

            return rect;
        }

        private static Text CreateUiText(
            string name, Transform parent, Vector2 anchoredPos, Vector2 size,
            string content, int fontSize, TextAnchor alignment, Font font)
        {
            var go = new GameObject(name);
            RectTransform rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            Text txt = go.AddComponent<Text>();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.alignment = alignment;
            txt.color = Color.white;
            txt.raycastTarget = false;
            if (font != null) txt.font = font;
            return txt;
        }

        private static Text CreateAnchoredText(
            string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            string content, int fontSize, TextAnchor alignment, Font font)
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
            txt.color = Color.white;
            txt.raycastTarget = false;
            if (font != null) txt.font = font;
            return txt;
        }

        private static Material CreateOrUpdatePastureGroundMaterial()
        {
            Material mat = CreateOrUpdateMaterial("GroundMat", Color.white);
            Texture2D groundTex = CreateOrUpdatePastureGroundTexture();
            if (groundTex != null)
            {
                Vector2 tiling = new Vector2(14f, 14f);
                mat.mainTexture = groundTex;
                mat.mainTextureScale = tiling;
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", groundTex);
                    mat.SetTextureScale("_BaseMap", tiling);
                }
            }
            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", 0.08f);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D CreateOrUpdatePastureGroundTexture()
        {
            string texPath = $"{MaterialsFolderPath}/PastureGroundTex.png";
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];

            Color deepMoss = new Color(0.10f, 0.15f, 0.11f, 1f);
            Color midGrass = new Color(0.16f, 0.23f, 0.16f, 1f);
            Color warmTurf = new Color(0.22f, 0.28f, 0.18f, 1f);
            Color darkEarth = new Color(0.23f, 0.19f, 0.15f, 1f);
            Color stoneFleck = new Color(0.36f, 0.37f, 0.34f, 1f);

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float nLarge = TileableNoise(u, v, 4f, 11);
                    float nMed = TileableNoise(u, v, 10f, 37);
                    float nFine = TileableNoise(u, v, 28f, 73);
                    float nDirt = TileableNoise(u, v, 3f, 109);

                    Color c = Color.Lerp(deepMoss, midGrass, nLarge);
                    c = Color.Lerp(c, warmTurf, Mathf.Clamp01((nMed - 0.35f) * 1.4f) * 0.55f);

                    // Organic dirt/earth patches for strong visual ground landmarks during WASD movement
                    float dirtMask = Mathf.SmoothStep(0.58f, 0.78f, nDirt * 0.7f + nMed * 0.3f);
                    c = Color.Lerp(c, darkEarth, dirtMask * 0.85f);

                    // Subtle grass blade grain & occasional pale pasture pebbles
                    float grain = (nFine - 0.5f) * 0.09f;
                    c.r = Mathf.Clamp01(c.r + grain);
                    c.g = Mathf.Clamp01(c.g + grain * 1.2f);
                    c.b = Mathf.Clamp01(c.b + grain * 0.8f);

                    if (nFine > 0.90f && nMed > 0.65f)
                    {
                        c = Color.Lerp(c, stoneFleck, 0.75f);
                    }

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);

            byte[] pngBytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), texPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            File.WriteAllBytes(fullPath, pngBytes);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        private static float TileableNoise(float u, float v, float period, int seed)
        {
            float px = u * period;
            float py = v * period;
            int p = Mathf.Max(1, Mathf.RoundToInt(period));
            int x0 = Mathf.FloorToInt(px) % p;
            int y0 = Mathf.FloorToInt(py) % p;
            if (x0 < 0) x0 += p;
            if (y0 < 0) y0 += p;
            int x1 = (x0 + 1) % p;
            int y1 = (y0 + 1) % p;

            float fx = px - Mathf.Floor(px);
            float fy = py - Mathf.Floor(py);
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);

            float v00 = Hash2D(x0, y0, seed);
            float v10 = Hash2D(x1, y0, seed);
            float v01 = Hash2D(x0, y1, seed);
            float v11 = Hash2D(x1, y1, seed);

            float ix0 = Mathf.Lerp(v00, v10, fx);
            float ix1 = Mathf.Lerp(v01, v11, fx);
            return Mathf.Lerp(ix0, ix1, fy);
        }

        private static float Hash2D(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0x7FFFFFFF) / (float)0x7FFFFFFF;
            }
        }

        private static Material CreateOrUpdateMaterial(string matName, Color color)
        {
            string assetPath = $"{MaterialsFolderPath}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                    ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }

            mat.color = color;
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void AssignMaterial(GameObject target, Material mat)
        {
            Renderer renderer = target.GetComponent<Renderer>();
            if (renderer != null && mat != null)
            {
                renderer.sharedMaterial = mat;
            }
        }

        private static void WireComponentReference(Object targetObj, string propertyName, Object value)
        {
            SerializedObject so = new SerializedObject(targetObj);
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i].path == scenePath)
                {
                    existing[i].enabled = true;
                    EditorBuildSettings.scenes = existing;
                    return;
                }
            }

            var updated = new EditorBuildSettingsScene[existing.Length + 1];
            updated[0] = new EditorBuildSettingsScene(scenePath, true);
            for (int i = 0; i < existing.Length; i++)
            {
                updated[i + 1] = existing[i];
            }

            EditorBuildSettings.scenes = updated;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath))
            {
                return;
            }

            string normalized = assetFolderPath.Replace('\\', '/');
            string[] parts = normalized.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
#endif
