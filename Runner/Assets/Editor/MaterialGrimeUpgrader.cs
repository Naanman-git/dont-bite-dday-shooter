using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Scans project and scene materials to eliminate plastic-looking sheen for a gritty WWII look,
/// enables Detail Normal Maps when present, and enforces WebGL 2.0 texture budgets (1024 hero / 512 props).
/// </summary>
public static class MaterialGrimeUpgrader
{
    static readonly string[] SkinKeys = { "skin", "head", "face", "hand", "arm", "body_skin" };
    static readonly string[] ClothKeys = { "weave", "burlap", "bag", "sandbag", "cloth", "uniform", "fabric", "textile", "coat", "pant", "boot", "strap", "belt", "gear" };
    static readonly string[] RoughKeys = { "concrete", "bunker", "brick", "earth", "sand", "mud", "rock", "stone", "plaster", "rubble", "wood", "post" };
    static readonly string[] MetalKeys = { "rifle", "gun", "weapon", "barrel", "helmet", "steel", "metal", "iron", "hedgehog", "mg", "brass", "detail-251", "detail-292" };
    static readonly string[] RustKeys = { "rust", "wire" };

    [MenuItem("Tools/Coastal Front/Upgrade PBR Materials (Grime & Matte)")]
    public static void UpgradeAllMaterials()
    {
        int updated = 0;
        var seen = new HashSet<Material>();

        string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets" });
        foreach (string guid in matGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.Contains("/Resources/Front/Decal") || path.Contains("Sky")) continue;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || seen.Contains(mat)) continue;
            if (ApplyProfile(mat))
            {
                EditorUtility.SetDirty(mat);
                seen.Add(mat);
                updated++;
            }
        }

        // Also touch any materials currently referenced on active scene renderers.
        foreach (var rend in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
        {
            if (rend == null) continue;
            foreach (var mat in rend.sharedMaterials)
            {
                if (mat == null || seen.Contains(mat)) continue;
                if (ApplyProfile(mat))
                {
                    EditorUtility.SetDirty(mat);
                    seen.Add(mat);
                    updated++;
                }
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[MaterialGrimeUpgrader] Upgraded {updated} URP PBR materials for WWII matte/worn-metal finish.");
    }

    [MenuItem("Tools/Coastal Front/Enforce WebGL Texture Budgets (1024-512)")]
    public static void EnforceTextureBudgets()
    {
        int touched = 0;
        string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" });
        foreach (string guid in texGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.Contains("TemplateData") || path.Contains("Lightmap") || path.Contains("UI")) continue;

            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;

            string lower = path.ToLowerInvariant();
            bool isHero = lower.Contains("soldier") || lower.Contains("bunker") || lower.Contains("concrete") || lower.Contains("sandmud") || lower.Contains("terrain");
            int maxSize = isHero ? 1024 : 512;

            bool changed = false;
            if (imp.maxTextureSize > maxSize) { imp.maxTextureSize = maxSize; changed = true; }
            if (!imp.mipmapEnabled) { imp.mipmapEnabled = true; changed = true; }
            if (imp.textureCompression != TextureImporterCompression.Compressed) { imp.textureCompression = TextureImporterCompression.Compressed; changed = true; }
            if (!imp.crunchedCompression) { imp.crunchedCompression = true; imp.compressionQuality = 60; changed = true; }

            var webgl = imp.GetPlatformTextureSettings("WebGL");
            if (!webgl.overridden || webgl.maxTextureSize > maxSize || !webgl.crunchedCompression)
            {
                webgl.overridden = true;
                webgl.maxTextureSize = maxSize;
                webgl.format = TextureImporterFormat.DXT5Crunched;
                webgl.crunchedCompression = true;
                webgl.compressionQuality = 60;
                imp.SetPlatformTextureSettings(webgl);
                changed = true;
            }

            if (changed)
            {
                imp.SaveAndReimport();
                touched++;
            }
        }
        Debug.Log($"[MaterialGrimeUpgrader] Enforced WebGL MipMap + Crunch budgets on {touched} textures.");
    }

    static bool ApplyProfile(Material mat)
    {
        if (mat.shader == null || (!mat.shader.name.Contains("Universal Render Pipeline/Lit") && !mat.shader.name.Contains("Universal Render Pipeline/Simple Lit")))
            return false;

        string n = mat.name.ToLowerInvariant();
        bool hasMaskMap = mat.HasProperty("_MetallicGlossMap") && mat.GetTexture("_MetallicGlossMap") != null;
        float metallic = 0f;
        float smoothness = 0.25f;
        float bumpScale = 0.85f;
        bool matched = false;

        if (ContainsAny(n, SkinKeys))
        {
            metallic = 0f;
            smoothness = 0.16f;
            bumpScale = 0.55f;
            matched = true;
        }
        else if (ContainsAny(n, ClothKeys))
        {
            metallic = 0f;
            smoothness = 0.19f;
            bumpScale = 0.65f;
            matched = true;
        }
        else if (ContainsAny(n, RustKeys))
        {
            metallic = 0.55f;
            smoothness = 0.36f;
            bumpScale = 0.90f;
            matched = true;
        }
        else if (ContainsAny(n, MetalKeys))
        {
            metallic = 0.80f;
            smoothness = 0.60f;
            bumpScale = 0.70f;
            matched = true;
        }
        else if (ContainsAny(n, RoughKeys))
        {
            metallic = 0f;
            smoothness = 0.25f;
            bumpScale = 1.05f;
            matched = true;
        }

        if (!matched) return false;

        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        // When a packed MetallicGlossMap drives smoothness via alpha, keep multiplier sensible so bricks/concrete never gleam plastic.
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", hasMaskMap ? Mathf.Min(smoothness * 1.45f, 0.72f) : smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", hasMaskMap ? Mathf.Min(smoothness * 1.45f, 0.72f) : smoothness);

        if (mat.HasProperty("_BumpMap") && mat.GetTexture("_BumpMap") != null)
        {
            mat.EnableKeyword("_NORMALMAP");
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
        }

        // Enable Detail Normal Map support when a detail map slot is populated (e.g., after importing CC0 packs).
        if (mat.HasProperty("_DetailNormalMap") && mat.GetTexture("_DetailNormalMap") != null)
        {
            mat.EnableKeyword("_DETAIL_MULX2");
            if (mat.HasProperty("_DetailNormalMapScale")) mat.SetFloat("_DetailNormalMapScale", 0.45f);
        }

        return true;
    }

    static bool ContainsAny(string haystack, string[] needles)
    {
        foreach (string k in needles)
            if (haystack.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        return false;
    }
}
