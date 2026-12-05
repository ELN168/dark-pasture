#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkPasture.Editor
{
    /// <summary>
    /// Batch-mode visual verification tool for Step 4 VFX.
    /// Loads Assets/Scenes/Main.unity (building it first if absent), stages each VFX cleanly
    /// in front of the isometric camera, and writes 4 PNG stills to /tmp/ without modifying Main.unity.
    /// </summary>
    public static class VfxScreenshotCapture
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const int CaptureWidth = 900;
        private const int CaptureHeight = 900;

        [MenuItem("DarkPasture/Capture VFX Stills")]
        public static void CaptureAll()
        {
            if (!File.Exists(ScenePath))
            {
                BootstrapGrayBox.BuildGrayBoxScene();
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            Camera cam = Camera.main ?? Object.FindFirstObjectByType<Camera>();
            if (cam == null)
            {
                Debug.LogError("[VfxScreenshotCapture] No Camera found in scene.");
                return;
            }

            // Frame tightly around the Ranger and combat staging zone
            cam.orthographic = true;
            cam.orthographicSize = 5.2f;
            Quaternion camRot = Quaternion.Euler(BalanceConfig.CameraPitchDegrees, BalanceConfig.CameraYawDegrees, 0f);
            Vector3 focus = new Vector3(1.5f, 0.6f, 1.5f);
            cam.transform.rotation = camRot;
            cam.transform.position = focus - (camRot * Vector3.forward) * BalanceConfig.CameraFollowDistance;

            // Hide ScreenSpaceOverlay HUD canvas if present so world VFX stay unobstructed
            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i].renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    canvases[i].gameObject.SetActive(false);
                }
            }

            VfxManager vfx = VfxManager.EnsureInstance();
            var tempObjects = new List<GameObject>();

            try
            {
                // 1) Arrow Trails (normal + multishot fan)
                CaptureArrowTrail(cam, tempObjects, "/tmp/vfx_arrow_trail.png");
                CleanupTemp(tempObjects);

                // 2) Hit Flash (normal reference monster vs white-flashing hit monster + hit sparks)
                CaptureHitFlash(cam, vfx, tempObjects, "/tmp/vfx_hit_flash.png");
                CleanupTemp(tempObjects);

                // 3) Damage Numbers (normal rising/fading numbers + big gold crit)
                CaptureDamageNumbers(cam, vfx, tempObjects, "/tmp/vfx_damage_numbers.png");
                CleanupTemp(tempObjects);

                // 4) Monster Death Dissolve (reference monster + shrinking/fading dying monster + particle burst)
                CaptureMonsterDeath(cam, vfx, tempObjects, "/tmp/vfx_death.png");
                CleanupTemp(tempObjects);
            }
            finally
            {
                CleanupTemp(tempObjects);
                if (vfx != null)
                {
                    Object.DestroyImmediate(vfx.gameObject);
                }
            }

            Debug.Log("[VfxScreenshotCapture] Captured all 4 VFX stills to /tmp/vfx_*.png");
        }

        private static void CaptureArrowTrail(Camera cam, List<GameObject> tempObjects, string outPath)
        {
            // Spawn a target monster in the distance and a 3-arrow volley with live TrailRenderer ribbons
            GameObject target = CreateTestMonster("Preview_Target", new Vector3(4.2f, 0.5f, 4.2f),
                BalanceConfig.ChaserScale, new Color(0.78f, 0.24f, 0.20f, 1f), tempObjects);
            target.GetComponent<HitFlashVfx>().SetBaseTint(new Color(0.78f, 0.24f, 0.20f, 1f));

            float[] angles = { -16f, 0f, 16f };
            Vector3 baseDir = new Vector3(1f, 0f, 1f).normalized;
            Vector3 origin = new Vector3(0.4f, BalanceConfig.ArrowSpawnHeight, 0.4f);

            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 dir = Quaternion.AngleAxis(angles[i], Vector3.up) * baseDir;
                float flightDist = i == 1 ? 4.0f : 3.4f;
                Vector3 tipPos = origin + dir * flightDist;

                GameObject arrowGo = CreateTestArrow(tipPos, dir, tempObjects);
                ArrowTrailVfx trailVfx = arrowGo.GetComponent<ArrowTrailVfx>();
                trailVfx.OnArrowLaunched();

                TrailRenderer tr = arrowGo.GetComponent<TrailRenderer>();
                if (tr != null)
                {
                    // Populate the real TrailRenderer with 12 points along the arrow's recent path
                    const int pts = 12;
                    var positions = new Vector3[pts];
                    float trailLen = 3.2f;
                    for (int p = 0; p < pts; p++)
                    {
                        float frac = (float)p / (pts - 1);
                        positions[p] = tipPos - dir * (trailLen * (1f - frac));
                    }

                    tr.Clear();
                    tr.AddPositions(positions);
                }
            }

            RenderCameraToPng(cam, outPath);
        }

        private static void CaptureHitFlash(Camera cam, VfxManager vfx, List<GameObject> tempObjects, string outPath)
        {
            // Left monster: unhit red Chaser (baseline); Right monster: Chaser mid-white-flash with arrow impact
            Color chaserRed = new Color(0.78f, 0.24f, 0.20f, 1f);
            Color brutePurple = new Color(0.46f, 0.20f, 0.56f, 1f);

            GameObject unhit = CreateTestMonster("Unhit_Chaser", new Vector3(0.8f, 0.5f, 3.6f),
                BalanceConfig.ChaserScale, chaserRed, tempObjects);
            unhit.GetComponent<HitFlashVfx>().SetBaseTint(chaserRed);

            GameObject hitMonster = CreateTestMonster("Hit_Chaser", new Vector3(3.1f, 0.5f, 2.2f),
                BalanceConfig.ChaserScale, chaserRed, tempObjects);
            HitFlashVfx hitFlash = hitMonster.GetComponent<HitFlashVfx>();
            hitFlash.SetBaseTint(chaserRed);
            hitFlash.TriggerFlash(BalanceConfig.MonsterHitFlashDuration);

            GameObject hitBrute = CreateTestMonster("Hit_Brute", new Vector3(3.8f, 0.875f, 4.1f),
                BalanceConfig.BruteScale, brutePurple, tempObjects);
            HitFlashVfx bruteFlash = hitBrute.GetComponent<HitFlashVfx>();
            bruteFlash.SetBaseTint(brutePurple);
            bruteFlash.TriggerFlash(BalanceConfig.MonsterHitFlashDuration);

            // Incoming arrow right at the flashed Chaser
            Vector3 dir = (hitMonster.transform.position - new Vector3(0f, 1f, 0f));
            dir.y = 0f;
            dir.Normalize();
            Vector3 arrowPos = hitMonster.transform.position - dir * 0.65f;
            arrowPos.y = BalanceConfig.ArrowSpawnHeight;
            GameObject arrowGo = CreateTestArrow(arrowPos, dir, tempObjects);
            TrailRenderer tr = arrowGo.GetComponent<TrailRenderer>();
            if (tr != null)
            {
                var pts = new Vector3[8];
                for (int i = 0; i < pts.Length; i++)
                {
                    pts[i] = arrowPos - dir * (2.2f * (1f - (float)i / (pts.Length - 1)));
                }
                tr.Clear();
                tr.AddPositions(pts);
            }

            // Trigger hit sparks at impact point
            vfx.SpawnDamageNumber(hitMonster.transform.position + Vector3.up * 1.1f, 18f, false);
            ParticleSystem[] systems = vfx.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                systems[i].Simulate(0.06f, true, false);
            }

            // Hide the damage number in the pure hit-flash still so each still focuses on its own VFX
            DamageNumberVfx[] nums = vfx.GetComponentsInChildren<DamageNumberVfx>(true);
            for (int i = 0; i < nums.Length; i++)
            {
                nums[i].gameObject.SetActive(false);
            }

            RenderCameraToPng(cam, outPath);
        }

        private static void CaptureDamageNumbers(Camera cam, VfxManager vfx, List<GameObject> tempObjects, string outPath)
        {
            Color chaserRed = new Color(0.78f, 0.24f, 0.20f, 1f);
            Color brutePurple = new Color(0.46f, 0.20f, 0.56f, 1f);

            GameObject m1 = CreateTestMonster("DmgTarget_1", new Vector3(1.6f, 0.5f, 3.0f),
                BalanceConfig.ChaserScale, chaserRed, tempObjects);
            m1.GetComponent<HitFlashVfx>().SetBaseTint(chaserRed);

            GameObject m2 = CreateTestMonster("DmgTarget_2", new Vector3(3.4f, 0.875f, 2.0f),
                BalanceConfig.BruteScale, brutePurple, tempObjects);
            m2.GetComponent<HitFlashVfx>().SetBaseTint(brutePurple);

            // Spawn normal fresh hit, older rising/fading hit, and large golden crit
            DamageNumberVfx nFresh = vfx.SpawnDamageNumber(m1.transform.position + new Vector3(-0.1f, 1.0f, 0f), 18f, false);
            DamageNumberVfx nFading = vfx.SpawnDamageNumber(m1.transform.position + new Vector3(0.4f, 1.3f, 0.3f), 22f, false);
            DamageNumberVfx nCrit = vfx.SpawnDamageNumber(m2.transform.position + new Vector3(0f, 1.5f, 0f), 42f, true);

            if (nFresh != null) nFresh.Step(0.08f);
            if (nFading != null) nFading.Step(0.38f);
            if (nCrit != null) nCrit.Step(0.10f);

            Canvas.ForceUpdateCanvases();
            RenderCameraToPng(cam, outPath);

            if (nFresh != null) nFresh.gameObject.SetActive(false);
            if (nFading != null) nFading.gameObject.SetActive(false);
            if (nCrit != null) nCrit.gameObject.SetActive(false);
        }

        private static void CaptureMonsterDeath(Camera cam, VfxManager vfx, List<GameObject> tempObjects, string outPath)
        {
            Color chaserRed = new Color(0.78f, 0.24f, 0.20f, 1f);
            Color brutePurple = new Color(0.46f, 0.20f, 0.56f, 1f);

            // Living reference Chaser on the left
            GameObject alive = CreateTestMonster("Alive_Reference", new Vector3(0.4f, 0.5f, 3.4f),
                BalanceConfig.ChaserScale, chaserRed, tempObjects);
            alive.GetComponent<HitFlashVfx>().SetBaseTint(chaserRed);

            // Dying Chaser mid-dissolve (shrunk + ember-fading) + exploding particle burst
            GameObject dyingGo = CreateTestMonster("Dying_Chaser", new Vector3(2.4f, 0.5f, 2.4f),
                BalanceConfig.ChaserScale, chaserRed, tempObjects);
            MonsterChaser chaser = dyingGo.AddComponent<MonsterChaser>();
            chaser.OnSpawned(null, null, null, chaserRed);
            chaser.TakeDamage(999f, Vector3.right, 0f);
            chaser.StepDeathDissolve(0.15f);

            // Dying Brute further along dissolve + purple burst
            GameObject dyingBruteGo = CreateTestMonster("Dying_Brute", new Vector3(3.8f, 0.875f, 3.6f),
                BalanceConfig.BruteScale, brutePurple, tempObjects);
            MonsterBrute brute = dyingBruteGo.AddComponent<MonsterBrute>();
            brute.OnSpawned(null, null, null, brutePurple);
            brute.TakeDamage(999f, Vector3.right, 0f);
            brute.StepDeathDissolve(0.20f);

            // Advance active death particle bursts to mid-explosion
            DeathBurstVfx[] bursts = vfx.GetComponentsInChildren<DeathBurstVfx>(false);
            for (int i = 0; i < bursts.Length; i++)
            {
                if (bursts[i].ParticleSystem != null)
                {
                    bursts[i].ParticleSystem.Simulate(0.16f, true, false);
                }
            }

            // Hide any stray damage numbers
            DamageNumberVfx[] nums = vfx.GetComponentsInChildren<DamageNumberVfx>(true);
            for (int i = 0; i < nums.Length; i++)
            {
                nums[i].gameObject.SetActive(false);
            }

            RenderCameraToPng(cam, outPath);
        }

        private static GameObject CreateTestMonster(
            string name, Vector3 pos, Vector3 scale, Color color, List<GameObject> tempObjects)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = scale;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Standard");
            if (shader != null)
            {
                var mat = new Material(shader) { color = color };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_EmissionColor")) mat.EnableKeyword("_EMISSION");
                Renderer r = go.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = mat;
            }

            go.AddComponent<HitFlashVfx>();
            tempObjects.Add(go);
            return go;
        }

        private static GameObject CreateTestArrow(Vector3 pos, Vector3 dir, List<GameObject> tempObjects)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Preview_Arrow";
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            go.transform.localScale = new Vector3(0.14f, 0.14f, 0.85f);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Standard");
            if (shader != null)
            {
                Color arrowColor = new Color(1f, 0.88f, 0.25f, 1f);
                var mat = new Material(shader) { color = arrowColor };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", arrowColor);
                Renderer r = go.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = mat;
            }

            ArrowTrailVfx trail = go.AddComponent<ArrowTrailVfx>();
            trail.EnsureConfigured();
            tempObjects.Add(go);
            return go;
        }

        private static void RenderCameraToPng(Camera cam, string outputPath)
        {
            var rt = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGB24, false);

            RenderTexture prevActive = RenderTexture.active;
            RenderTexture prevTarget = cam.targetTexture;

            try
            {
                cam.targetTexture = rt;
                RenderTexture.active = rt;
                cam.Render();

                tex.ReadPixels(new Rect(0, 0, CaptureWidth, CaptureHeight), 0, 0);
                tex.Apply();

                byte[] png = tex.EncodeToPNG();
                File.WriteAllBytes(outputPath, png);
                Debug.Log($"[VfxScreenshotCapture] Wrote {outputPath} ({png.Length} bytes)");
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
        }

        private static void CleanupTemp(List<GameObject> tempObjects)
        {
            for (int i = 0; i < tempObjects.Count; i++)
            {
                if (tempObjects[i] != null)
                {
                    Object.DestroyImmediate(tempObjects[i]);
                }
            }
            tempObjects.Clear();
        }
    }
}
#endif
