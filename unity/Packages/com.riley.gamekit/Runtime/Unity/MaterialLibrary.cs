using System.Collections.Generic;
using UnityEngine;

namespace GameKit.Unity
{
    /// <summary>
    /// Cached URP material presets matching GameKit's visuals/material_library.gd:
    /// stone, wet_stone, wood, plaster, foliage, metal.
    /// </summary>
    public sealed class MaterialLibrary
    {
        private readonly Dictionary<string, Material> _cache = new Dictionary<string, Material>();

        public Material Get(string preset, Texture2D albedo = null, Texture2D normal = null, Texture2D orm = null)
        {
            Material baseMat;
            if (!_cache.TryGetValue(preset, out baseMat))
            {
                baseMat = CreateBase(preset);
                if (baseMat == null)
                {
                    Debug.LogError("MaterialLibrary: unknown preset '" + preset + "'");
                    return null;
                }
                _cache[preset] = baseMat;
            }

            if (albedo == null && normal == null && orm == null)
                return baseMat;

            var custom = new Material(baseMat);
            if (preset == "metal")
            {
                if (albedo != null && custom.HasProperty("_BaseMap")) custom.SetTexture("_BaseMap", albedo);
                if (normal != null && custom.HasProperty("_BumpMap")) custom.SetTexture("_BumpMap", normal);
            }
            else
            {
                if (albedo != null)
                {
                    custom.SetTexture("_AlbedoTex", albedo);
                    custom.SetFloat("_UseAlbedo", 1f);
                }
                if (preset != "foliage")
                {
                    if (normal != null)
                    {
                        custom.SetTexture("_NormalTex", normal);
                        custom.SetFloat("_UseNormal", 1f);
                    }
                    if (orm != null)
                    {
                        custom.SetTexture("_OrmTex", orm);
                        custom.SetFloat("_UseOrm", 1f);
                    }
                }
            }
            return custom;
        }

        private static Material CreateBase(string preset)
        {
            switch (preset)
            {
                case "metal":
                {
                    Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    var mat = new Material(lit);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Hex("#a6a9ad"));
                    else mat.color = Hex("#a6a9ad");
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.92f);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.68f);
                    return mat;
                }
                case "wet_stone":
                {
                    var mat = CreateShaderMaterial("GameKit/WetGround");
                    mat.SetColor("_Tint", Hex("#827d77"));
                    return mat;
                }
                case "foliage":
                {
                    var mat = CreateShaderMaterial("GameKit/FoliageSway");
                    mat.SetColor("_Tint", Hex("#61853e"));
                    return mat;
                }
                case "stone":
                {
                    var mat = CreateShaderMaterial("GameKit/TriplanarSurface");
                    mat.SetColor("_Tint", Hex("#91877c"));
                    mat.SetFloat("_Roughness", 0.81f);
                    mat.SetFloat("_Detail", 0.36f);
                    return mat;
                }
                case "wood":
                {
                    var mat = CreateShaderMaterial("GameKit/TriplanarSurface");
                    mat.SetColor("_Tint", Hex("#a16b41"));
                    mat.SetFloat("_Roughness", 0.62f);
                    mat.SetFloat("_Detail", 0.52f);
                    mat.SetVector("_GrainScale", new Vector4(25f, 1.4f, 25f, 0f));
                    return mat;
                }
                case "plaster":
                {
                    var mat = CreateShaderMaterial("GameKit/TriplanarSurface");
                    mat.SetColor("_Tint", Hex("#ddd2bb"));
                    mat.SetFloat("_Roughness", 0.90f);
                    mat.SetFloat("_Detail", 0.12f);
                    return mat;
                }
                default:
                    return null;
            }
        }

        private static Material CreateShaderMaterial(string shaderName)
        {
            Shader s = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            return new Material(s);
        }

        private static Color Hex(string hex)
        {
            Color c;
            ColorUtility.TryParseHtmlString(hex, out c);
            return c;
        }
    }
}
