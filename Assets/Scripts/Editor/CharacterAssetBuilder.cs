#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkPasture.Editor
{
    /// <summary>
    /// Generated bundle of 3D prefabs, AnimatorControllers, and URP materials for Step 3 integration.
    /// </summary>
    public sealed class CharacterAssetBundle
    {
        public Arrow ArrowPrefab;
        public MonsterChaser ChaserPrefab;
        public MonsterSkitter SkitterPrefab;
        public MonsterBrute BrutePrefab;
        public MonsterBoss BossPrefab;
        public RuntimeAnimatorController RangerController;
        public Material RogueMat;
        public Material SkeletonMat;
        public Material BruteSkeletonMat;
        public Material BossSkeletonMat;
        public Material HalloweenBitsMat;
        public Material ArrowGoldMat;
    }

    /// <summary>
    /// Deterministically generates URP materials, AnimatorControllers (retaining exact clip mappings),
    /// 3D character/projectile prefabs, Ranger visual assembly, and perimeter environment dressing.
    /// </summary>
    public static class CharacterAssetBuilder
    {
        private const string PrefabsFolder = "Assets/Prefabs";
        private const string MaterialsFolder = "Assets/Settings/CharacterMaterials";
        private const string ControllersFolder = "Assets/Art/Animations/Controllers";
        private const string RuntimeMaterialsFolder = "Assets/Resources/RuntimeMaterials";

        private const string RangerFbx = "Assets/Art/Models/Ranger/RogueHooded.fbx";
        private const string CrossbowFbx = "Assets/Art/Models/Ranger/crossbow_2handed.fbx";
        private const string QuiverFbx = "Assets/Art/Models/Ranger/quiver.fbx";
        private const string ArrowFbx = "Assets/Art/Models/Ranger/arrow.fbx";
        private const string RogueTexture = "Assets/Art/Models/Ranger/rogue_texture.png";

        private const string SkeletonRogueFbx = "Assets/Art/Models/Monsters/Skeleton_Rogue.fbx";
        private const string SpiderFbx = "Assets/Art/Models/Monsters/Spider.fbx";
        private const string SkeletonWarriorFbx = "Assets/Art/Models/Monsters/Skeleton_Warrior.fbx";
        private const string SkeletonAxeFbx = "Assets/Art/Models/Monsters/Skeleton_Axe.fbx";
        private const string SkeletonShieldFbx = "Assets/Art/Models/Monsters/Skeleton_Shield_Large_A.fbx";
        private const string SkeletonTexture = "Assets/Art/Models/Monsters/skeleton_texture.png";

        private const string Ual1Fbx = "Assets/Art/Animations/UAL1_Standard.fbx";

        private const string HalloweenTexture = "Assets/Art/Models/Environment/halloweenbits_texture.png";
        private const string EnvFolder = "Assets/Art/Models/Environment";

        private static readonly string[] RangerBakedWeaponNames =
        {
            "1H_Crossbow",
            "2H_Crossbow",
            "Knife",
            "Knife_Offhand",
            "Throwable"
        };

        /// <summary>
        /// Builds or updates all Step 3 materials, AnimatorControllers, and prefabs on disk.
        /// </summary>
        public static CharacterAssetBundle BuildAll()
        {
            EnsureFolder(PrefabsFolder);
            EnsureFolder(MaterialsFolder);
            EnsureFolder(ControllersFolder);
            EnsureRuntimeShaderKeeperMaterials();

            var bundle = new CharacterAssetBundle
            {
                RogueMat = CreateOrUpdateUrpMaterial("RogueMat", RogueTexture, Color.white, false),
                SkeletonMat = CreateOrUpdateUrpMaterial("SkeletonMat", SkeletonTexture, new Color(0.84f, 0.94f, 0.96f, 1f), false, enableEmissionKeyword: true),
                BruteSkeletonMat = CreateOrUpdateUrpMaterial("BruteSkeletonMat", SkeletonTexture, new Color(0.96f, 0.68f, 0.52f, 1f), false, enableEmissionKeyword: true),
                BossSkeletonMat = CreateOrUpdateUrpMaterial("BossSkeletonMat", SkeletonTexture, new Color(1.0f, 0.46f, 0.42f, 1f), false, enableEmissionKeyword: true),
                HalloweenBitsMat = CreateOrUpdateUrpMaterial("HalloweenBitsMat", HalloweenTexture, Color.white, false),
                ArrowGoldMat = CreateOrUpdateUrpMaterial("ArrowGoldMat", null, new Color(1f, 0.90f, 0.30f, 1f), true)
            };

            bundle.RangerController = BuildRangerController();
            RuntimeAnimatorController chaserController = BuildChaserController();
            RuntimeAnimatorController skitterController = BuildSkitterController();
            RuntimeAnimatorController bruteController = BuildBruteController();
            RuntimeAnimatorController bossController = BuildBossController();

            bundle.ArrowPrefab = BuildArrowPrefab(bundle.ArrowGoldMat);
            bundle.ChaserPrefab = BuildChaserPrefab(chaserController, bundle.SkeletonMat);
            bundle.SkitterPrefab = BuildSkitterPrefab(skitterController);
            bundle.BrutePrefab = BuildBrutePrefab(bruteController, bundle.BruteSkeletonMat);
            bundle.BossPrefab = BuildBossPrefab(bossController, bundle.BossSkeletonMat);

            AssetDatabase.SaveAssets();
            return bundle;
        }

        /// <summary>
        /// Replaces the gray-box capsule visuals on Player_Ranger with RogueHooded, 2H crossbow, quiver,
        /// RangerController, and RangerAnimatorDriver while keeping CharacterController and gameplay intact.
        /// </summary>
        public static void AttachRangerVisual(GameObject playerRoot, CharacterAssetBundle bundle)
        {
            if (playerRoot == null || bundle == null)
            {
                return;
            }

            MeshFilter primitiveFilter = playerRoot.GetComponent<MeshFilter>();
            if (primitiveFilter != null)
            {
                UnityEngine.Object.DestroyImmediate(primitiveFilter);
            }

            MeshRenderer primitiveRenderer = playerRoot.GetComponent<MeshRenderer>();
            if (primitiveRenderer != null)
            {
                UnityEngine.Object.DestroyImmediate(primitiveRenderer);
            }

            Transform existingVisual = playerRoot.transform.Find("RangerVisual");
            if (existingVisual != null)
            {
                UnityEngine.Object.DestroyImmediate(existingVisual.gameObject);
            }

            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RangerFbx);
            if (modelPrefab == null)
            {
                Debug.LogWarning("[CharacterAssetBuilder] Missing Ranger FBX at " + RangerFbx);
                return;
            }

            GameObject visual = InstantiateModelClean(modelPrefab, "RangerVisual", playerRoot.transform);
            visual.transform.localPosition = new Vector3(0f, -1.0f, 0f);
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = new Vector3(0.90f, 0.90f, 0.90f);

            // Disable the 5 baked weapon sub-meshes inside RogueHooded.fbx so only the equipped crossbow renders
            DisableNamedChildren(visual.transform, RangerBakedWeaponNames);

            ApplyMaterialToHierarchy(visual, bundle.RogueMat);
            AttachPropToBone(visual.transform, "handslot.r", CrossbowFbx, "Crossbow_2Handed",
                Vector3.zero, Quaternion.identity, Vector3.one, bundle.RogueMat);
            AttachPropToBone(visual.transform, "chest", QuiverFbx, "Ranger_Quiver",
                new Vector3(0f, 0.15f, -0.22f), Quaternion.Euler(0f, 180f, -15f), Vector3.one, bundle.RogueMat);

            Animator anim = visual.GetComponent<Animator>();
            if (anim == null)
            {
                anim = visual.AddComponent<Animator>();
            }
            anim.runtimeAnimatorController = bundle.RangerController;
            anim.applyRootMotion = false;

            RangerAnimatorDriver driver = playerRoot.GetComponent<RangerAnimatorDriver>();
            if (driver == null)
            {
                playerRoot.AddComponent<RangerAnimatorDriver>();
            }
        }

        /// <summary>
        /// Places dead trees, fences, rocks, and grass props outside the playable pasture perimeter (no colliders).
        /// </summary>
        public static void BuildPerimeterEnvironment(Transform arenaRoot, CharacterAssetBundle bundle)
        {
            if (arenaRoot == null || bundle == null)
            {
                return;
            }

            Transform existing = arenaRoot.Find("EnvironmentProps");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            GameObject envRoot = new GameObject("EnvironmentProps");
            envRoot.transform.SetParent(arenaRoot, false);

            float halfW = BalanceConfig.MapHalfWidth;
            float halfD = BalanceConfig.MapHalfDepth;
            float fenceOffsetW = halfW + 0.5f;
            float fenceOffsetD = halfD + 0.5f;

            // Perimeter fences (11 segments * 4m = 44m per side)
            for (int i = -5; i <= 5; i++)
            {
                float offset = i * 4.0f;
                string northFbx = i == 0 ? "fence_gate.fbx" : (Mathf.Abs(i) == 3 ? "fence_broken.fbx" : "fence.fbx");
                string southFbx = i == 0 ? "fence_gate.fbx" : (Mathf.Abs(i) == 2 ? "fence_broken.fbx" : "fence.fbx");
                string eastFbx = Mathf.Abs(i) == 4 ? "fence_broken.fbx" : "fence.fbx";
                string westFbx = Mathf.Abs(i) == 1 ? "fence_broken.fbx" : "fence.fbx";

                SpawnEnvironmentProp(envRoot.transform, EnvFolder + "/" + northFbx,
                    new Vector3(offset, 0f, fenceOffsetD), Quaternion.identity, Vector3.one, bundle.HalloweenBitsMat);
                SpawnEnvironmentProp(envRoot.transform, EnvFolder + "/" + southFbx,
                    new Vector3(offset, 0f, -fenceOffsetD), Quaternion.Euler(0f, 180f, 0f), Vector3.one, bundle.HalloweenBitsMat);
                SpawnEnvironmentProp(envRoot.transform, EnvFolder + "/" + eastFbx,
                    new Vector3(fenceOffsetW, 0f, offset), Quaternion.Euler(0f, 90f, 0f), Vector3.one, bundle.HalloweenBitsMat);
                SpawnEnvironmentProp(envRoot.transform, EnvFolder + "/" + westFbx,
                    new Vector3(-fenceOffsetW, 0f, offset), Quaternion.Euler(0f, -90f, 0f), Vector3.one, bundle.HalloweenBitsMat);
            }

            // Corner pillars
            Vector3[] corners =
            {
                new Vector3(fenceOffsetW, 0f, fenceOffsetD),
                new Vector3(-fenceOffsetW, 0f, fenceOffsetD),
                new Vector3(fenceOffsetW, 0f, -fenceOffsetD),
                new Vector3(-fenceOffsetW, 0f, -fenceOffsetD)
            };
            for (int i = 0; i < corners.Length; i++)
            {
                SpawnEnvironmentProp(envRoot.transform, EnvFolder + "/fence_pillar.fbx",
                    corners[i], Quaternion.identity, Vector3.one, bundle.HalloweenBitsMat);
            }

            // Dead trees & nature trees outside the fence ring (kept clear of South-West camera sightline)
            var rng = new System.Random(20261205);
            string[] deadTreeModels = { "tree_dead_large.fbx", "tree_dead_medium.fbx", "tree_dead_small.fbx" };
            string[] natureTreeModels = { "Tree1.fbx", "Tree2.fbx" };

            for (int i = 0; i < 36; i++)
            {
                int side = i % 4;
                if (side == 1 && i % 8 == 1)
                {
                    continue;
                }

                float along = Mathf.Lerp(-halfW - 2f, halfW + 2f, (float)rng.NextDouble());
                float outward = 2.5f + (float)rng.NextDouble() * 5.5f;
                Vector3 pos = GetPerimeterPoint(side, along, halfW + outward, halfD + outward);
                float yaw = (float)rng.NextDouble() * 360f;
                float scale = 0.85f + (float)rng.NextDouble() * 0.45f;

                bool useDead = rng.NextDouble() < 0.72;
                if (useDead)
                {
                    string model = deadTreeModels[rng.Next(deadTreeModels.Length)];
                    SpawnEnvironmentProp(envRoot.transform, EnvFolder + "/" + model,
                        pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, bundle.HalloweenBitsMat);
                }
                else
                {
                    string model = natureTreeModels[rng.Next(natureTreeModels.Length)];
                    SpawnEnvironmentProp(envRoot.transform, EnvFolder + "/" + model,
                        pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, null);
                }
            }

            // Rocks outside fence ring
            string[] rockModels = { "Rock1.fbx", "Rock2.fbx", "Rock3.fbx" };
            for (int i = 0; i < 24; i++)
            {
                int side = i % 4;
                float along = Mathf.Lerp(-halfW - 1f, halfW + 1f, (float)rng.NextDouble());
                float outward = 1.6f + (float)rng.NextDouble() * 3.5f;
                Vector3 pos = GetPerimeterPoint(side, along, halfW + outward, halfD + outward);
                float yaw = (float)rng.NextDouble() * 360f;
                float scale = 0.65f + (float)rng.NextDouble() * 0.55f;
                string model = rockModels[rng.Next(rockModels.Length)];
                SpawnEnvironmentProp(envRoot.transform, EnvFolder + "/" + model,
                    pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, null);
            }

            // Grass tufts along fence border (no colliders)
            string[] grassModels = { "Grass1.fbx", "Grass2.fbx", "Grass3.fbx" };
            for (int i = 0; i < 48; i++)
            {
                int side = i % 4;
                float along = Mathf.Lerp(-halfW, halfW, (float)rng.NextDouble());
                float outward = -0.3f + (float)rng.NextDouble() * 3.2f;
                Vector3 pos = GetPerimeterPoint(side, along, halfW + outward, halfD + outward);
                float yaw = (float)rng.NextDouble() * 360f;
                float scale = 3.2f + (float)rng.NextDouble() * 0.8f;
                string model = grassModels[rng.Next(grassModels.Length)];
                SpawnEnvironmentProp(envRoot.transform, EnvFolder + "/" + model,
                    pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, null);
            }

            // --- Interior Pasture Landmarks (visible from spawn and throughout the 44x44m arena; zero colliders) ---
            BuildInteriorPastureProps(envRoot.transform, bundle, rng, halfW, halfD,
                deadTreeModels, natureTreeModels, rockModels, grassModels);

            Debug.Log($"[CharacterAssetBuilder] Built EnvironmentProps: {envRoot.transform.childCount} landmarks placed (preserving FBX root scale).");
        }

        private static void BuildInteriorPastureProps(
            Transform envRoot,
            CharacterAssetBundle bundle,
            System.Random rng,
            float halfW,
            float halfD,
            string[] deadTreeModels,
            string[] natureTreeModels,
            string[] rockModels,
            string[] grassModels)
        {
            // Curated inner landmark ring (7..11.5m from spawn) guaranteed visible on frame 1 around the Ranger
            // while keeping the central 4.5m spawn clearing and SW camera sightline directly over spawn clear.
            Vector3[] curatedTreePositions =
            {
                new Vector3(7.5f, 0f, 6.8f),
                new Vector3(-7.2f, 0f, 8.2f),
                new Vector3(8.8f, 0f, -6.2f),
                new Vector3(-11.5f, 0f, -3.5f),
                new Vector3(2.5f, 0f, 11.2f),
                new Vector3(13.5f, 0f, 12.5f),
                new Vector3(-14.2f, 0f, 13.8f),
                new Vector3(14.8f, 0f, -13.2f),
                new Vector3(-13.8f, 0f, -14.0f),
                new Vector3(-3.5f, 0f, 16.5f),
                new Vector3(16.8f, 0f, 2.0f),
                new Vector3(-16.5f, 0f, 4.5f)
            };

            for (int i = 0; i < curatedTreePositions.Length; i++)
            {
                float yaw = (float)rng.NextDouble() * 360f;
                float scale = 0.78f + (float)rng.NextDouble() * 0.32f;
                bool useDead = i % 3 != 2;
                if (useDead)
                {
                    string model = deadTreeModels[i % deadTreeModels.Length];
                    SpawnEnvironmentProp(envRoot, EnvFolder + "/" + model,
                        curatedTreePositions[i], Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, bundle.HalloweenBitsMat);
                }
                else
                {
                    string model = natureTreeModels[i % natureTreeModels.Length];
                    SpawnEnvironmentProp(envRoot, EnvFolder + "/" + model,
                        curatedTreePositions[i], Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, null);
                }
            }

            // Weathered ruined pasture fence segments & stone pillars inside the arena
            Vector3[] ruinPositions =
            {
                new Vector3(5.8f, 0f, -2.6f),
                new Vector3(-6.4f, 0f, 3.2f),
                new Vector3(10.5f, 0f, 8.8f),
                new Vector3(-10.2f, 0f, -9.4f),
                new Vector3(1.5f, 0f, -12.5f),
                new Vector3(-12.8f, 0f, 9.6f)
            };
            float[] ruinYaws = { 28f, -35f, 75f, 140f, 12f, -68f };
            for (int i = 0; i < ruinPositions.Length; i++)
            {
                string model = i % 2 == 0 ? "fence_broken.fbx" : "fence_pillar.fbx";
                SpawnEnvironmentProp(envRoot, EnvFolder + "/" + model,
                    ruinPositions[i], Quaternion.Euler(0f, ruinYaws[i], 0f), Vector3.one * 0.92f, bundle.HalloweenBitsMat);
            }

            // Interior rocks & boulders (6 near spawn + 16 scattered across pasture)
            Vector3[] nearRocks =
            {
                new Vector3(4.8f, 0f, 3.4f),
                new Vector3(-5.2f, 0f, 1.8f),
                new Vector3(3.2f, 0f, -5.6f),
                new Vector3(-3.8f, 0f, -6.2f),
                new Vector3(7.4f, 0f, 1.2f),
                new Vector3(-2.4f, 0f, 7.0f)
            };
            for (int i = 0; i < nearRocks.Length; i++)
            {
                float yaw = (float)rng.NextDouble() * 360f;
                float scale = 0.58f + (float)rng.NextDouble() * 0.38f;
                string model = rockModels[i % rockModels.Length];
                SpawnEnvironmentProp(envRoot, EnvFolder + "/" + model,
                    nearRocks[i], Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, null);
            }

            for (int i = 0; i < 16; i++)
            {
                Vector3 pos = SampleInteriorPoint(rng, 7.5f, halfW - 2.2f, halfD - 2.2f);
                float yaw = (float)rng.NextDouble() * 360f;
                float scale = 0.55f + (float)rng.NextDouble() * 0.50f;
                string model = rockModels[rng.Next(rockModels.Length)];
                SpawnEnvironmentProp(envRoot, EnvFolder + "/" + model,
                    pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, null);
            }

            // Lush scattered dark-pasture grass tufts across the entire interior (zero colliders)
            for (int i = 0; i < 76; i++)
            {
                float minDist = i < 18 ? 2.6f : 5.0f;
                float maxExtent = i < 18 ? 11.5f : (halfW - 1.5f);
                Vector3 pos = SampleInteriorPoint(rng, minDist, maxExtent, Mathf.Min(maxExtent, halfD - 1.5f));
                float yaw = (float)rng.NextDouble() * 360f;
                float scale = 2.6f + (float)rng.NextDouble() * 1.1f;
                string model = grassModels[rng.Next(grassModels.Length)];
                SpawnEnvironmentProp(envRoot, EnvFolder + "/" + model,
                    pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, null);
            }
        }

        private static Vector3 SampleInteriorPoint(System.Random rng, float minRadiusFromCenter, float maxX, float maxZ)
        {
            float minSqr = minRadiusFromCenter * minRadiusFromCenter;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float x = Mathf.Lerp(-maxX, maxX, (float)rng.NextDouble());
                float z = Mathf.Lerp(-maxZ, maxZ, (float)rng.NextDouble());
                if (x * x + z * z >= minSqr)
                {
                    return new Vector3(x, 0f, z);
                }
            }

            return new Vector3(minRadiusFromCenter, 0f, 0f);
        }

        private static Vector3 GetPerimeterPoint(int side, float along, float extentX, float extentZ)
        {
            switch (side)
            {
                case 0: return new Vector3(along, 0f, extentZ);
                case 1: return new Vector3(along, 0f, -extentZ);
                case 2: return new Vector3(extentX, 0f, along);
                default: return new Vector3(-extentX, 0f, along);
            }
        }

        private static void SpawnEnvironmentProp(
            Transform parent, string assetPath, Vector3 pos, Quaternion rot, Vector3 scale, Material overrideMat)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (fbx == null)
            {
                Debug.LogWarning("[CharacterAssetBuilder] Missing environment FBX at " + assetPath);
                return;
            }

            string propName = Path.GetFileNameWithoutExtension(assetPath);
            // Wrap FBX inside a parent holder so the FBX root's imported localScale (100,100,100 for cm-unit FBX)
            // and localRotation are NEVER overwritten when positioning/scaling the prop.
            var holder = new GameObject(propName);
            holder.transform.SetParent(parent, false);
            holder.transform.position = pos;
            holder.transform.rotation = rot;
            holder.transform.localScale = scale;

            GameObject instance = InstantiateModelClean(fbx, propName + "_Mesh", holder.transform);

            if (overrideMat != null)
            {
                ApplyMaterialToHierarchy(instance, overrideMat);
            }
            else
            {
                UpgradeMaterialsToUrp(instance);
            }
        }

        private static Arrow BuildArrowPrefab(Material arrowMat)
        {
            string prefabPath = PrefabsFolder + "/Arrow_Projectile.prefab";
            var root = new GameObject("Arrow_Projectile");
            root.AddComponent<Arrow>();

            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ArrowFbx);
            if (fbx != null)
            {
                GameObject mesh = InstantiateModelClean(fbx, "ArrowMesh", root.transform);
                mesh.transform.localPosition = Vector3.zero;
                mesh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                mesh.transform.localScale = Vector3.one * 1.85f;
                ApplyMaterialToHierarchy(mesh, arrowMat);
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved != null ? saved.GetComponent<Arrow>() : null;
        }

        private static MonsterChaser BuildChaserPrefab(RuntimeAnimatorController controller, Material skeletonMat)
        {
            string prefabPath = PrefabsFolder + "/Monster_Chaser.prefab";
            GameObject root = CreateMonsterRoot<MonsterChaser>("Monster_Chaser", 1.1f);
            root.transform.localScale = BalanceConfig.ChaserScale;

            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(SkeletonRogueFbx);
            if (fbx != null)
            {
                GameObject visual = InstantiateModelClean(fbx, "SkeletonChaserVisual", root.transform);
                visual.transform.localPosition = new Vector3(0f, -0.5f, 0f);
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = new Vector3(0.85f, 0.85f, 0.85f);
                ApplyMaterialToHierarchy(visual, skeletonMat);
                AttachAnimator(visual, controller);
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved != null ? saved.GetComponent<MonsterChaser>() : null;
        }

        private static MonsterSkitter BuildSkitterPrefab(RuntimeAnimatorController controller)
        {
            string prefabPath = PrefabsFolder + "/Monster_Skitter.prefab";
            GameObject root = CreateMonsterRoot<MonsterSkitter>("Monster_Skitter", 1.0f);
            root.transform.localScale = BalanceConfig.SkitterScale;
            BoxCollider skitterCol = root.GetComponent<BoxCollider>();
            if (skitterCol != null)
            {
                skitterCol.size = new Vector3(1.1f, 1.8f, 1.1f);
                skitterCol.center = new Vector3(0f, 0.4f, 0f);
            }

            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(SpiderFbx);
            if (fbx != null)
            {
                GameObject visual = InstantiateModelClean(fbx, "SpiderVisual", root.transform);
                visual.transform.localPosition = new Vector3(0f, -0.5f, 0f);
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = new Vector3(0.42f, 0.44f, 0.42f);
                UpgradeMaterialsToUrp(visual, enableEmissionKeyword: true);
                AttachAnimator(visual, controller);
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved != null ? saved.GetComponent<MonsterSkitter>() : null;
        }

        private static MonsterBrute BuildBrutePrefab(RuntimeAnimatorController controller, Material skeletonMat)
        {
            string prefabPath = PrefabsFolder + "/Monster_Brute.prefab";
            GameObject root = CreateMonsterRoot<MonsterBrute>("Monster_Brute", 1.4f);
            root.transform.localScale = BalanceConfig.BruteScale;

            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(SkeletonWarriorFbx);
            if (fbx != null)
            {
                GameObject visual = InstantiateModelClean(fbx, "SkeletonBruteVisual", root.transform);
                visual.transform.localPosition = new Vector3(0f, -0.5f, 0f);
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = new Vector3(0.84f, 0.78f, 0.84f);
                ApplyMaterialToHierarchy(visual, skeletonMat);
                AttachPropToBone(visual.transform, "handslot.r", SkeletonAxeFbx, "Skeleton_Axe",
                    Vector3.zero, Quaternion.identity, Vector3.one, skeletonMat);
                AttachPropToBone(visual.transform, "handslot.l", SkeletonShieldFbx, "Brute_Shield",
                    Vector3.zero, Quaternion.identity, Vector3.one * 0.85f, skeletonMat);
                AttachAnimator(visual, controller);
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved != null ? saved.GetComponent<MonsterBrute>() : null;
        }

        private static MonsterBoss BuildBossPrefab(RuntimeAnimatorController controller, Material bossMat)
        {
            string prefabPath = PrefabsFolder + "/Monster_Boss.prefab";
            GameObject root = CreateMonsterRoot<MonsterBoss>("Monster_Boss", 1.5f);
            root.transform.localScale = BalanceConfig.FinalBossScale;
            root.AddComponent<BossAnimatorBridge>();

            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(SkeletonWarriorFbx);
            if (fbx != null)
            {
                GameObject visual = InstantiateModelClean(fbx, "SkeletonBossVisual", root.transform);
                visual.transform.localPosition = new Vector3(0f, -0.5f, 0f);
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = new Vector3(0.70f, 0.67f, 0.61f);
                ApplyMaterialToHierarchy(visual, bossMat);
                AttachPropToBone(visual.transform, "handslot.r", SkeletonAxeFbx, "Boss_Axe",
                    Vector3.zero, Quaternion.identity, Vector3.one, bossMat);
                AttachPropToBone(visual.transform, "handslot.l", SkeletonShieldFbx, "Boss_Shield",
                    Vector3.zero, Quaternion.identity, Vector3.one, bossMat);
                AttachAnimator(visual, controller);
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved != null ? saved.GetComponent<MonsterBoss>() : null;
        }

        private static GameObject CreateMonsterRoot<T>(string objName, float deathAnimDuration)
            where T : MonsterBase
        {
            var root = new GameObject(objName);
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = Vector3.one;

            T component = root.AddComponent<T>();
            SerializedObject so = new SerializedObject(component);
            SerializedProperty deathProp = so.FindProperty("deathAnimDuration");
            if (deathProp != null)
            {
                deathProp.floatValue = deathAnimDuration;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            return root;
        }

        private static RuntimeAnimatorController BuildRangerController()
        {
            string path = ControllersFolder + "/RangerController.controller";
            AnimatorController ctrl = ResetController(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Multishot", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Dodge", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Drink", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("IsDead", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimationClip idleClip = FindClip(RangerFbx, "Idle");
            AnimationClip runClip = FindClip(RangerFbx, "Running_A");
            AnimationClip shootClip = FindClip(RangerFbx, "2H_Ranged_Shoot");
            AnimationClip multiClip = FindClip(RangerFbx, "2H_Ranged_Shooting");
            AnimationClip dodgeClip = FindClip(Ual1Fbx, "Armature|Roll") ?? FindClip(RangerFbx, "Dodge_Forward");
            float dodgeSpeed = dodgeClip != null && dodgeClip.name.Contains("Roll") ? 3.2f : 1.5f;
            AnimationClip drinkClip = FindClip(RangerFbx, "Use_Item");
            AnimationClip hitClip = FindClip(RangerFbx, "Hit_A");
            AnimationClip dieClip = FindClip(RangerFbx, "Death_A");

            AnimatorState idle = AddState(sm, "Idle", idleClip, 1f, true);
            AnimatorState run = AddState(sm, "Run", runClip, 1f, false);
            AnimatorState shoot = AddState(sm, "Shoot", shootClip, 2.5f, false);
            AnimatorState multi = AddState(sm, "Multishot", multiClip, 2.2f, false);
            AnimatorState dodge = AddState(sm, "Dodge", dodgeClip, dodgeSpeed, false);
            AnimatorState drink = AddState(sm, "Drink", drinkClip, 1.6f, false);
            AnimatorState hit = AddState(sm, "Hit", hitClip, 1.4f, false);
            AnimatorState die = AddState(sm, "Die", dieClip, 1f, false);

            AddFloatTransition(idle, run, "Speed", AnimatorConditionMode.Greater, 0.1f, 0.08f);
            AddFloatTransition(run, idle, "Speed", AnimatorConditionMode.Less, 0.08f, 0.10f);

            AddAnyTriggerTransition(sm, shoot, "Shoot", false, 0.05f);
            AddAnyTriggerTransition(sm, multi, "Multishot", false, 0.05f);
            AddAnyTriggerTransition(sm, dodge, "Dodge", false, 0.04f);
            AddAnyTriggerTransition(sm, drink, "Drink", false, 0.06f);
            AddAnyTriggerTransition(sm, hit, "Hit", false, 0.05f);

            AnimatorStateTransition dieTr = sm.AddAnyStateTransition(die);
            dieTr.hasExitTime = false;
            dieTr.canTransitionToSelf = false;
            dieTr.duration = 0.06f;
            dieTr.AddCondition(AnimatorConditionMode.If, 0f, "Die");

            AddExitToLocomotion(shoot, idle, run);
            AddExitToLocomotion(multi, idle, run);
            AddExitToLocomotion(dodge, idle, run);
            AddExitToLocomotion(drink, idle, run);
            AddExitToLocomotion(hit, idle, run);

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static RuntimeAnimatorController BuildChaserController()
        {
            string path = ControllersFolder + "/ChaserController.controller";
            AnimatorController ctrl = ResetController(path);
            AddStandardMonsterParameters(ctrl);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState idle = AddState(sm, "Idle", FindClip(SkeletonRogueFbx, "Idle"), 1f, true);
            AnimatorState run = AddState(sm, "Run", FindClip(SkeletonRogueFbx, "Running_A"), 1f, false);
            AnimatorState attack = AddState(sm, "Attack", FindClip(SkeletonRogueFbx, "Unarmed_Melee_Attack_Punch_A"), 1.4f, false);
            AnimatorState hit = AddState(sm, "Hit", FindClip(SkeletonRogueFbx, "Hit_A"), 1.2f, false);
            AnimatorState die = AddState(sm, "Die", FindClip(SkeletonRogueFbx, "Death_A"), 1f, false);

            WireStandardMonsterTransitions(sm, idle, run, attack, hit, die);
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static RuntimeAnimatorController BuildSkitterController()
        {
            string path = ControllersFolder + "/SkitterController.controller";
            AnimatorController ctrl = ResetController(path);
            AddStandardMonsterParameters(ctrl);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState idle = AddState(sm, "Idle", FindClip(SpiderFbx, "SpiderArmature|Spider_Idle"), 1f, true);
            AnimatorState run = AddState(sm, "Walk", FindClip(SpiderFbx, "SpiderArmature|Spider_Walk"), 1.6f, false);
            AnimatorState attack = AddState(sm, "Attack", FindClip(SpiderFbx, "SpiderArmature|Spider_Attack"), 1.2f, false);
            AnimatorState die = AddState(sm, "Die", FindClip(SpiderFbx, "SpiderArmature|Spider_Death"), 1f, false);

            WireStandardMonsterTransitions(sm, idle, run, attack, null, die);
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static RuntimeAnimatorController BuildBruteController()
        {
            string path = ControllersFolder + "/BruteController.controller";
            AnimatorController ctrl = ResetController(path);
            AddStandardMonsterParameters(ctrl);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState idle = AddState(sm, "Idle", FindClip(SkeletonWarriorFbx, "Idle_Combat"), 1f, true);
            AnimatorState run = AddState(sm, "Walk", FindClip(SkeletonWarriorFbx, "Walking_D_Skeletons"), 1f, false);
            AnimatorState attack = AddState(sm, "Attack", FindClip(SkeletonWarriorFbx, "2H_Melee_Attack_Chop"), 1.2f, false);
            AnimatorState hit = AddState(sm, "Hit", FindClip(SkeletonWarriorFbx, "Hit_B"), 1.2f, false);
            AnimatorState die = AddState(sm, "Die", FindClip(SkeletonWarriorFbx, "Death_C_Skeletons"), 1.3f, false);

            WireStandardMonsterTransitions(sm, idle, run, attack, hit, die);
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static RuntimeAnimatorController BuildBossController()
        {
            string path = ControllersFolder + "/BossController.controller";
            AnimatorController ctrl = ResetController(path);
            AddStandardMonsterParameters(ctrl);
            ctrl.AddParameter("IsWindup", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsCharging", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState idle = AddState(sm, "Idle", FindClip(SkeletonWarriorFbx, "Idle_Combat"), 1f, true);
            AnimatorState chase = AddState(sm, "Chase", FindClip(SkeletonWarriorFbx, "Walking_C"), 1f, false);
            AnimatorState charge = AddState(sm, "Charge", FindClip(SkeletonWarriorFbx, "Running_C"), 1.5f, false);
            AnimatorState windup = AddState(sm, "Windup", FindClip(SkeletonWarriorFbx, "Taunt"), 1.2f, false);
            AnimatorState attack = AddState(sm, "Attack", FindClip(SkeletonWarriorFbx, "1H_Melee_Attack_Jump_Chop"), 1.15f, false);
            AnimatorState hit = AddState(sm, "Hit", FindClip(SkeletonWarriorFbx, "Hit_A"), 1.2f, false);
            AnimatorState die = AddState(sm, "Die", FindClip(SkeletonWarriorFbx, "Death_B"), 1.4f, false);

            WireStandardMonsterTransitions(sm, idle, chase, attack, hit, die);

            AnimatorStateTransition toWindup = sm.AddAnyStateTransition(windup);
            toWindup.hasExitTime = false;
            toWindup.canTransitionToSelf = false;
            toWindup.duration = 0.08f;
            toWindup.AddCondition(AnimatorConditionMode.If, 0f, "IsWindup");
            toWindup.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");

            AnimatorStateTransition windupToCharge = windup.AddTransition(charge);
            windupToCharge.hasExitTime = false;
            windupToCharge.duration = 0.06f;
            windupToCharge.AddCondition(AnimatorConditionMode.If, 0f, "IsCharging");

            AnimatorStateTransition windupExit = windup.AddTransition(idle);
            windupExit.hasExitTime = false;
            windupExit.duration = 0.1f;
            windupExit.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsWindup");
            windupExit.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCharging");

            AnimatorStateTransition chargeToIdle = charge.AddTransition(idle);
            chargeToIdle.hasExitTime = false;
            chargeToIdle.duration = 0.12f;
            chargeToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCharging");

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static AnimatorController ResetController(string assetPath)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(assetPath) != null)
            {
                AssetDatabase.DeleteAsset(assetPath);
            }

            return AnimatorController.CreateAnimatorControllerAtPath(assetPath);
        }

        private static void AddStandardMonsterParameters(AnimatorController ctrl)
        {
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("IsDead", AnimatorControllerParameterType.Bool);
        }

        private static void WireStandardMonsterTransitions(
            AnimatorStateMachine sm,
            AnimatorState idle,
            AnimatorState move,
            AnimatorState attack,
            AnimatorState hit,
            AnimatorState die)
        {
            AddFloatTransition(idle, move, "Speed", AnimatorConditionMode.Greater, 0.1f, 0.10f);
            AddFloatTransition(move, idle, "Speed", AnimatorConditionMode.Less, 0.08f, 0.12f);

            AddAnyTriggerTransition(sm, attack, "Attack", true, 0.06f);
            AddExitToLocomotion(attack, idle, move);

            if (hit != null)
            {
                AddAnyTriggerTransition(sm, hit, "Hit", true, 0.05f);
                AddExitToLocomotion(hit, idle, move);
            }

            AnimatorStateTransition dieTr = sm.AddAnyStateTransition(die);
            dieTr.hasExitTime = false;
            dieTr.canTransitionToSelf = false;
            dieTr.duration = 0.06f;
            dieTr.AddCondition(AnimatorConditionMode.If, 0f, "Die");
        }

        private static AnimatorState AddState(
            AnimatorStateMachine sm, string name, AnimationClip clip, float speed, bool isDefault)
        {
            AnimatorState state = sm.AddState(name);
            state.motion = clip;
            state.speed = speed;
            if (isDefault)
            {
                sm.defaultState = state;
            }
            return state;
        }

        private static void AddFloatTransition(
            AnimatorState from, AnimatorState to, string param, AnimatorConditionMode mode, float threshold, float duration)
        {
            AnimatorStateTransition tr = from.AddTransition(to);
            tr.hasExitTime = false;
            tr.duration = duration;
            tr.AddCondition(mode, threshold, param);
        }

        private static void AddAnyTriggerTransition(
            AnimatorStateMachine sm, AnimatorState to, string triggerParam, bool requireAlive, float duration)
        {
            AnimatorStateTransition tr = sm.AddAnyStateTransition(to);
            tr.hasExitTime = false;
            tr.canTransitionToSelf = false;
            tr.duration = duration;
            tr.AddCondition(AnimatorConditionMode.If, 0f, triggerParam);
            if (requireAlive)
            {
                tr.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");
            }
        }

        private static void AddExitToLocomotion(AnimatorState from, AnimatorState idle, AnimatorState move)
        {
            AnimatorStateTransition toMove = from.AddTransition(move);
            toMove.hasExitTime = true;
            toMove.exitTime = 0.85f;
            toMove.duration = 0.10f;
            toMove.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

            AnimatorStateTransition toIdle = from.AddTransition(idle);
            toIdle.hasExitTime = true;
            toIdle.exitTime = 0.85f;
            toIdle.duration = 0.10f;
        }

        private static AnimationClip FindClip(string fbxPath, string exactName)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            if (assets == null || assets.Length == 0)
            {
                return null;
            }

            AnimationClip suffixMatch = null;
            for (int i = 0; i < assets.Length; i++)
            {
                AnimationClip clip = assets[i] as AnimationClip;
                if (clip == null || clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                {
                    continue;
                }

                if (string.Equals(clip.name, exactName, StringComparison.Ordinal))
                {
                    return clip;
                }

                if (clip.name.EndsWith("|" + exactName, StringComparison.Ordinal) ||
                    exactName.EndsWith("|" + clip.name, StringComparison.Ordinal))
                {
                    suffixMatch = clip;
                }
            }

            return suffixMatch;
        }

        private static void AttachAnimator(GameObject target, RuntimeAnimatorController controller)
        {
            Animator anim = target.GetComponent<Animator>();
            if (anim == null)
            {
                anim = target.AddComponent<Animator>();
            }
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
        }

        private static void AttachPropToBone(
            Transform visualRoot,
            string boneName,
            string propFbxPath,
            string instanceName,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material material)
        {
            Transform bone = FindChildRecursive(visualRoot, boneName);
            if (bone == null)
            {
                Debug.LogWarning($"[CharacterAssetBuilder] Bone '{boneName}' not found under {visualRoot.name}");
                return;
            }

            GameObject propFbx = AssetDatabase.LoadAssetAtPath<GameObject>(propFbxPath);
            if (propFbx == null)
            {
                return;
            }

            // Wrap attached prop FBX in a holder so cm-scale FBX assets (e.g. Skeleton_Axe, Skeleton_Shield_Large_A)
            // preserve their imported root localScale (100,100,100) instead of shrinking 100x.
            var propHolder = new GameObject(instanceName);
            propHolder.transform.SetParent(bone, false);
            propHolder.transform.localPosition = localPos;
            propHolder.transform.localRotation = localRot;
            propHolder.transform.localScale = localScale;

            GameObject prop = InstantiateModelClean(propFbx, instanceName + "_Mesh", propHolder.transform);
            ApplyMaterialToHierarchy(prop, material);
        }

        private static void DisableNamedChildren(Transform root, string[] names)
        {
            if (root == null || names == null)
            {
                return;
            }

            for (int i = 0; i < names.Length; i++)
            {
                Transform child = FindChildRecursive(root, names[i]);
                if (child != null)
                {
                    child.gameObject.SetActive(false);
                }
            }
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (string.Equals(root.name, targetName, StringComparison.OrdinalIgnoreCase))
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static GameObject InstantiateModelClean(GameObject source, string instanceName, Transform parent)
        {
            GameObject instance = UnityEngine.Object.Instantiate(source, parent, false);
            instance.name = instanceName;

            Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                UnityEngine.Object.DestroyImmediate(colliders[i]);
            }

            return instance;
        }

        private static void ApplyMaterialToHierarchy(GameObject root, Material mat)
        {
            if (root == null || mat == null)
            {
                return;
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null)
                {
                    continue;
                }

                int count = Mathf.Max(1, r.sharedMaterials.Length);
                var mats = new Material[count];
                for (int m = 0; m < count; m++)
                {
                    mats[m] = mat;
                }
                r.sharedMaterials = mats;
            }
        }

        private static void UpgradeMaterialsToUrp(GameObject root, bool enableEmissionKeyword = false)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Standard");
            if (urpLit == null || root == null)
            {
                return;
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null)
                {
                    continue;
                }

                Material[] mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    mats = new Material[] { null };
                }

                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    string srcPath = src != null ? AssetDatabase.GetAssetPath(src) : string.Empty;
                    bool isEditableMatAsset = !string.IsNullOrEmpty(srcPath)
                        && srcPath.EndsWith(".mat", StringComparison.OrdinalIgnoreCase);

                    if (isEditableMatAsset && src.shader != null
                        && src.shader.name.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal))
                    {
                        if (enableEmissionKeyword && src.HasProperty("_EmissionColor"))
                        {
                            src.EnableKeyword("_EMISSION");
                            src.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                            src.SetColor("_EmissionColor", new Color(0.002f, 0.002f, 0.002f, 1f));
                            EditorUtility.SetDirty(src);
                        }
                        continue;
                    }

                    string matName = src != null ? src.name : "FallbackOpaque";
                    string safeName = SanitizeAssetName(root.name) + "_" + SanitizeAssetName(matName) + "_URP";
                    string assetPath = MaterialsFolder + "/" + safeName + ".mat";
                    Material urpMat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                    if (urpMat == null)
                    {
                        urpMat = new Material(urpLit);
                        Color baseColor = Color.white;
                        if (src != null)
                        {
                            if (src.HasProperty("_BaseColor")) baseColor = src.GetColor("_BaseColor");
                            else if (src.HasProperty("_Color")) baseColor = src.color;
                        }
                        baseColor.a = 1f;
                        Texture mainTex = null;
                        if (src != null)
                        {
                            if (src.HasProperty("_BaseMap")) mainTex = src.GetTexture("_BaseMap");
                            if (mainTex == null && src.HasProperty("_MainTex")) mainTex = src.mainTexture;
                        }
                        urpMat.color = baseColor;
                        if (urpMat.HasProperty("_BaseColor")) urpMat.SetColor("_BaseColor", baseColor);
                        if (mainTex != null)
                        {
                            urpMat.mainTexture = mainTex;
                            if (urpMat.HasProperty("_BaseMap")) urpMat.SetTexture("_BaseMap", mainTex);
                        }
                        if (urpMat.HasProperty("_Smoothness")) urpMat.SetFloat("_Smoothness", 0.25f);
                        AssetDatabase.CreateAsset(urpMat, assetPath);
                    }

                    if (enableEmissionKeyword && urpMat.HasProperty("_EmissionColor"))
                    {
                        urpMat.EnableKeyword("_EMISSION");
                        urpMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                        urpMat.SetColor("_EmissionColor", new Color(0.002f, 0.002f, 0.002f, 1f));
                        EditorUtility.SetDirty(urpMat);
                    }

                    mats[m] = urpMat;
                    changed = true;
                }

                if (changed)
                {
                    r.sharedMaterials = mats;
                }
            }
        }

        private static void EnsureRuntimeShaderKeeperMaterials()
        {
            EnsureFolder("Assets/Resources");
            EnsureFolder(RuntimeMaterialsFolder);

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            if (litShader == null)
            {
                Debug.LogError("[CharacterAssetBuilder] Universal Render Pipeline/Lit shader not found; check URP package & settings.");
            }
            else
            {
                CreateOrUpdateKeeperMaterial("URP_Lit", litShader, transparent: false, additive: false, enableEmission: true);
            }

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader != null)
            {
                CreateOrUpdateKeeperMaterial("URP_Unlit_Transparent", unlitShader, transparent: true, additive: true, enableEmission: false);
                CreateOrUpdateKeeperMaterial("HitFlash_White", unlitShader, transparent: false, additive: false, enableEmission: false);
                Material multiBolt = CreateOrUpdateKeeperMaterial("Multishot_Cyan", unlitShader, transparent: false, additive: false, enableEmission: false);
                if (multiBolt != null)
                {
                    Color cyanCore = new Color(0.55f, 0.96f, 1.0f, 1f);
                    multiBolt.color = cyanCore;
                    if (multiBolt.HasProperty("_BaseColor")) multiBolt.SetColor("_BaseColor", cyanCore);
                    EditorUtility.SetDirty(multiBolt);
                }
            }

            Shader particlesShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particlesShader != null)
            {
                CreateOrUpdateKeeperMaterial("URP_Particles_Unlit", particlesShader, transparent: true, additive: false, enableEmission: false);
                CreateOrUpdateKeeperMaterial("URP_Particles_Additive", particlesShader, transparent: true, additive: true, enableEmission: false);
            }
        }

        private static Material CreateOrUpdateKeeperMaterial(
            string matName, Shader shader, bool transparent, bool additive, bool enableEmission)
        {
            string assetPath = RuntimeMaterialsFolder + "/" + matName + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.color = Color.white;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);

            if (enableEmission && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.SetColor("_EmissionColor", new Color(0.002f, 0.002f, 0.002f, 1f));
            }

            if (transparent)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend"))
                {
                    mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                }
                if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                if (mat.HasProperty("_DstBlendAlpha"))
                {
                    mat.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                }
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateUrpMaterial(
            string matName, string texturePath, Color tint, bool emissive, bool enableEmissionKeyword = false)
        {
            string assetPath = MaterialsFolder + "/" + matName + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                    ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }

            Texture2D tex = !string.IsNullOrEmpty(texturePath)
                ? AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath)
                : null;

            mat.color = tint;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.22f);

            if (emissive || enableEmissionKeyword)
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.SetColor("_EmissionColor", emissive ? (tint * 0.95f) : new Color(0.002f, 0.002f, 0.002f, 1f));
                }
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static string SanitizeAssetName(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return "Material";
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            string cleaned = raw;
            for (int i = 0; i < invalid.Length; i++)
            {
                cleaned = cleaned.Replace(invalid[i], '_');
            }
            return cleaned.Replace('/', '_').Replace('\\', '_').Replace(' ', '_');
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
