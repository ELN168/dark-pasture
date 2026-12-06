using UnityEngine;
using UnityEngine.Rendering;

namespace DarkPasture
{
    /// <summary>
    /// Shared lightweight materials and procedural soft-dot texture for mobile VFX.
    /// Avoids per-instance Material clones and resolves URP or Built-in shaders gracefully.
    /// </summary>
    public static class VfxShaders
    {
        private static Material sharedTrailMaterial;
        private static Material sharedParticleMaterial;
        private static Material sharedHitFlashMaterial;
        private static Material sharedMultishotBoltMaterial;
        private static Texture2D sharedSoftCircleTexture;

        public static Texture2D GetSoftCircleTexture()
        {
            if (sharedSoftCircleTexture != null)
            {
                return sharedSoftCircleTexture;
            }

            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "VFX_SoftCircle",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = (size - 1) * 0.5f;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - dist);
                    alpha = alpha * alpha;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            sharedSoftCircleTexture = tex;
            return sharedSoftCircleTexture;
        }

        public static Material GetTrailMaterial()
        {
            if (sharedTrailMaterial != null)
            {
                return sharedTrailMaterial;
            }

            Material keeper = Resources.Load<Material>("RuntimeMaterials/URP_Particles_Additive")
                ?? Resources.Load<Material>("RuntimeMaterials/URP_Particles_Unlit");
            if (keeper != null)
            {
                var mat = new Material(keeper) { name = "VFX_ArrowTrailMat" };
                ConfigureAlphaBlended(mat, additive: true);
                sharedTrailMaterial = mat;
                return sharedTrailMaterial;
            }

            Shader shader = FindParticleOrUnlitShader();
            if (shader == null)
            {
                return null;
            }

            var fallbackMat = new Material(shader) { name = "VFX_ArrowTrailMat" };
            ConfigureAlphaBlended(fallbackMat, additive: true);
            sharedTrailMaterial = fallbackMat;
            return sharedTrailMaterial;
        }

        public static Material GetParticleMaterial()
        {
            if (sharedParticleMaterial != null)
            {
                return sharedParticleMaterial;
            }

            Texture2D softTex = GetSoftCircleTexture();
            Material keeper = Resources.Load<Material>("RuntimeMaterials/URP_Particles_Unlit");
            Material mat;
            if (keeper != null)
            {
                mat = new Material(keeper) { name = "VFX_ParticleBurstMat" };
            }
            else
            {
                Shader shader = FindParticleOrUnlitShader();
                if (shader == null)
                {
                    return null;
                }

                mat = new Material(shader) { name = "VFX_ParticleBurstMat" };
            }

            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", softTex);
            }

            if (mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", softTex);
            }

            ConfigureAlphaBlended(mat, additive: false);
            sharedParticleMaterial = mat;
            return sharedParticleMaterial;
        }

        public static Material CreateTransparentUnlitMaterial(string matName, bool additive)
        {
            Material keeper = Resources.Load<Material>("RuntimeMaterials/URP_Unlit_Transparent");
            Material mat;
            if (keeper != null)
            {
                mat = new Material(keeper) { name = matName };
            }
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default")
                    ?? Shader.Find("Unlit/Color")
                    ?? Shader.Find("Standard");
                if (shader == null)
                {
                    return null;
                }

                mat = new Material(shader) { name = matName };
            }

            ConfigureAlphaBlended(mat, additive);
            return mat;
        }

        public static Material CreateLitMaterial(string matName, bool enableEmission)
        {
            Material keeper = Resources.Load<Material>("RuntimeMaterials/URP_Lit");
            Material mat;
            if (keeper != null)
            {
                mat = new Material(keeper) { name = matName };
            }
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                    ?? Shader.Find("Standard");
                if (shader == null)
                {
                    return null;
                }

                mat = new Material(shader) { name = matName };
            }

            mat.color = Color.white;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (enableEmission && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            return mat;
        }

        public static Material GetHitFlashMaterial()
        {
            if (sharedHitFlashMaterial != null)
            {
                return sharedHitFlashMaterial;
            }

            Material keeper = Resources.Load<Material>("RuntimeMaterials/HitFlash_White");
            if (keeper != null)
            {
                sharedHitFlashMaterial = keeper;
                return sharedHitFlashMaterial;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Standard");
            if (shader == null)
            {
                return null;
            }

            var mat = new Material(shader) { name = "VFX_HitFlashWhite" };
            mat.color = Color.white;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            sharedHitFlashMaterial = mat;
            return sharedHitFlashMaterial;
        }

        public static Material GetMultishotBoltMaterial()
        {
            if (sharedMultishotBoltMaterial != null)
            {
                return sharedMultishotBoltMaterial;
            }

            Material keeper = Resources.Load<Material>("RuntimeMaterials/Multishot_Cyan");
            if (keeper != null)
            {
                sharedMultishotBoltMaterial = keeper;
                return sharedMultishotBoltMaterial;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Standard");
            if (shader == null)
            {
                return null;
            }

            Color cyan = new Color(0.55f, 0.96f, 1.0f, 1f);
            var mat = new Material(shader) { name = "VFX_MultishotCyan" };
            mat.color = cyan;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", cyan);
            sharedMultishotBoltMaterial = mat;
            return sharedMultishotBoltMaterial;
        }

        private static Shader FindParticleOrUnlitShader()
        {
            return Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Transparent")
                ?? Shader.Find("Standard");
        }

        private static void ConfigureAlphaBlended(Material mat, bool additive)
        {
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", Color.white);
            }

            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", Color.white);
            }

            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f); // Transparent in URP
            }

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            if (mat.HasProperty("_Blend"))
            {
                mat.SetFloat("_Blend", additive ? 2f : 0f);
            }

            if (mat.HasProperty("_SrcBlend"))
            {
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            }

            if (mat.HasProperty("_DstBlend"))
            {
                mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            }

            if (mat.HasProperty("_SrcBlendAlpha"))
            {
                mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            }

            if (mat.HasProperty("_DstBlendAlpha"))
            {
                mat.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            }

            if (mat.HasProperty("_ZWrite"))
            {
                mat.SetFloat("_ZWrite", 0f);
            }

            mat.renderQueue = 3000;
        }
    }
}
