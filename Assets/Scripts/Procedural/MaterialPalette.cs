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
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            _cachedLitShader = null;
            _cache.Clear();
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
