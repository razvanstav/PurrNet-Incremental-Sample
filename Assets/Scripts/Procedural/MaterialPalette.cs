using System.Collections.Generic;
using UnityEngine;

namespace ProgressiveSample
{
    /// <summary>
    /// Cached URP-compatible materials for procedural machines, loot compression tiers, and world biomes.
    /// </summary>
    public static class MaterialPalette
    {
        private static Shader _cachedLitShader;
        private static readonly Dictionary<int, Material> _cache = new();

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Dictionary<int, Texture2D> _biomeTextureCache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            _cachedLitShader = null;
            _cache.Clear();
            _biomeTextureCache.Clear();
        }

        public static Shader GetLitShader()
        {
            if (_cachedLitShader != null)
                return _cachedLitShader;

            _cachedLitShader = Shader.Find("Universal Render Pipeline/Lit");
            if (_cachedLitShader == null)
                _cachedLitShader = Shader.Find("Universal Render Pipeline/Simple Lit");

            if (_cachedLitShader == null)
            {
                var existing = Object.FindFirstObjectByType<MeshRenderer>();
                if (existing != null && existing.sharedMaterial != null)
                    _cachedLitShader = existing.sharedMaterial.shader;
            }

            if (_cachedLitShader == null)
                _cachedLitShader = Shader.Find("Standard");

            return _cachedLitShader;
        }

        public static Material Get(Color albedo, float smoothness = 0.25f, float metallic = 0f, Color? emission = null)
        {
            Color em = emission ?? Color.black;
            int hash = System.HashCode.Combine(
                Mathf.RoundToInt(albedo.r * 255),
                Mathf.RoundToInt(albedo.g * 255),
                Mathf.RoundToInt(albedo.b * 255),
                Mathf.RoundToInt(smoothness * 100),
                Mathf.RoundToInt(metallic * 100),
                Mathf.RoundToInt(em.r * 100) + Mathf.RoundToInt(em.g * 100) * 31 + Mathf.RoundToInt(em.b * 100) * 997);

            if (_cache.TryGetValue(hash, out var mat) && mat != null)
                return mat;

            mat = CreateDynamic(albedo, smoothness, metallic, em);
            _cache[hash] = mat;
            return mat;
        }

        public static Material CreateDynamic(Color albedo, float smoothness = 0.25f, float metallic = 0f, Color? emission = null)
        {
            var mat = new Material(GetLitShader())
            {
                enableInstancing = true
            };

            SetAlbedo(mat, albedo);
            if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, smoothness);
            if (mat.HasProperty(MetallicId)) mat.SetFloat(MetallicId, metallic);

            if (emission.HasValue && emission.Value.maxColorComponent > 0.001f)
                SetEmission(mat, emission.Value);

            return mat;
        }

        public static void SetAlbedo(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, color);
        }

        public static void SetTexture(Material mat, Texture tex)
        {
            if (mat == null) return;
            if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, tex);
            if (mat.HasProperty(MainTexId)) mat.SetTexture(MainTexId, tex);
        }

        /// <summary>
        /// Generates a crisp seamless tileable 256x256 terrain texture per biome ring (rock strata,
        /// desert dunes, crystal fissures, volcanic basalt, quantum stone, or industrial base pad).
        /// </summary>
        public static Texture2D GetOrCreateBiomeGroundTexture(int ringNumber, Color baseTint, Color accentColor)
        {
            if (_biomeTextureCache.TryGetValue(ringNumber, out var existing) && existing != null)
                return existing;

            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };

            var pixels = new Color32[size * size];
            float inv = 1f / size;

            for (int y = 0; y < size; y++)
            {
                float ny = y * inv;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * inv;
                    // Seamless periodic multi-octave noise using toroidal trig wrap
                    float n1 = SeamlessNoise(nx, ny, 4f, ringNumber * 17.3f);
                    float n2 = SeamlessNoise(nx, ny, 10f, ringNumber * 41.7f + 11f);
                    float n3 = SeamlessNoise(nx, ny, 22f, ringNumber * 73.1f + 29f);
                    float grain = n1 * 0.52f + n2 * 0.30f + n3 * 0.18f;

                    Color col = baseTint * Mathf.Lerp(0.76f, 1.24f, grain);

                    if (ringNumber == 0)
                    {
                        // Industrial concrete Base Pad with crisp recessed panel grid
                        bool seam = (x % 64 < 2) || (y % 64 < 2);
                        col = baseTint * Mathf.Lerp(0.90f, 1.10f, n2 * 0.5f + n3 * 0.5f);
                        if (seam) col *= 0.62f;
                    }
                    else if (ringNumber == 2)
                    {
                        // Limestone quarry strata & warm copper pebbles
                        float strata = Mathf.Abs(Mathf.Sin((nx * 3f + ny * 1.5f + n1 * 0.8f) * Mathf.PI * 2f));
                        col = Color.Lerp(col * 0.86f, col * 1.14f, strata);
                        if (n3 > 0.78f) col = Color.Lerp(col, accentColor, 0.38f);
                    }
                    else if (ringNumber == 3)
                    {
                        // Golden sandstone dunes & sunlit glint flecks
                        float ripple = 0.5f + 0.5f * Mathf.Sin((ny * 6f + n1 * 0.7f) * Mathf.PI * 2f);
                        col = Color.Lerp(col * 0.88f, col * 1.15f, ripple);
                        if (n3 > 0.83f) col = Color.Lerp(col, accentColor, 0.50f);
                    }
                    else if (ringNumber == 4)
                    {
                        // Dark crystal cavern slate with glowing cyan vein cracks
                        float crack = Mathf.Abs(n2 - 0.5f);
                        // Keep floor veins below the brightness of turret beams and the Hydra's active facet.
                        float glow = (1f - Mathf.SmoothStep(0f, 1f, crack / .029f)) * Mathf.SmoothStep(.35f, .85f, n1);
                        col = Color.Lerp(col, accentColor, .26f * glow);
                    }
                    else if (ringNumber == 5)
                    {
                        // Basalt obsidian crust with molten magma fissures
                        float fissure = Mathf.Abs(n1 - 0.48f);
                        if (fissure < 0.025f && n2 > 0.42f)
                            col = Color.Lerp(col, accentColor, 0.85f);
                        else
                            col *= Mathf.Lerp(0.72f, 1.18f, n3);
                    }
                    else if (ringNumber >= 6)
                    {
                        // Quantum core hex/circuit energy lines over dark astral stone
                        bool gridLine = (x % 32 == 0 || y % 32 == 0) && n1 > 0.45f;
                        if (gridLine || Mathf.Abs(n2 - 0.5f) < 0.022f)
                            col = Color.Lerp(col, accentColor, 0.65f);
                    }

                    col.a = 1f;
                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            _biomeTextureCache[ringNumber] = tex;
            return tex;
        }

        private static float SeamlessNoise(float u, float v, float freq, float seed)
        {
            // Smooth 4D-approximated periodic tileable noise via blended trigonometric harmonics + Perlin
            float a = u * Mathf.PI * 2f;
            float b = v * Mathf.PI * 2f;
            float px = Mathf.Cos(a) * freq * 0.35f + seed;
            float py = Mathf.Sin(a) * freq * 0.35f + Mathf.Cos(b) * freq * 0.35f + seed * 0.37f;
            float pz = Mathf.Sin(b) * freq * 0.35f + seed * 0.71f;
            float p1 = Mathf.PerlinNoise(px + 100f, py + 100f);
            float p2 = Mathf.PerlinNoise(py + 200f, pz + 200f);
            return (p1 + p2) * 0.5f;
        }

        public static void SetEmission(Material mat, Color emissionColor)
        {
            if (mat == null) return;
            if (!mat.HasProperty(EmissionColorId)) return;

            if (emissionColor.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, emissionColor);
            }
            else
            {
                mat.SetColor(EmissionColorId, Color.black);
            }
        }
    }
}
