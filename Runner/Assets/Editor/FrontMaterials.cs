using UnityEditor;
using UnityEngine;

public class FrontMaterials : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/Front/")) return;
        var importer = (TextureImporter)assetImporter;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.anisoLevel = 4;
        if (assetPath.EndsWith("Normal.png"))
            importer.textureType = TextureImporterType.NormalMap;
        if (!assetPath.EndsWith("Mask.png")) return;
        // Convert source AO/metal/smoothness to URP Lit's metal/AO/unused/smoothness.
        importer.sRGBTexture = false;
        importer.swizzleR = TextureImporterSwizzle.G;
        importer.swizzleG = TextureImporterSwizzle.R;
        importer.swizzleB = TextureImporterSwizzle.Zero;
        importer.swizzleA = TextureImporterSwizzle.B;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
    }

    public static void Apply(Material mat, string name)
    {
        var normal=Resources.Load<Texture2D>("Front/"+name+"Normal");
        var mask=Resources.Load<Texture2D>("Front/"+name+"Mask");
        mat.EnableKeyword("_NORMALMAP");
        mat.SetTexture("_BumpMap",normal);
        mat.SetFloat("_BumpScale",name=="weave" ? .21f : .66f);
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        mat.SetTexture("_MetallicGlossMap",mask);
        mat.SetFloat("_Smoothness",1);
        mat.EnableKeyword("_OCCLUSIONMAP");
        mat.SetTexture("_OcclusionMap",mask);
        if (name is "brick" or "concrete")
        {
            var detail = Resources.Load<Texture2D>("Front/" + name + "DetailNormal");
            if (detail != null)
            {
                mat.EnableKeyword("_DETAIL_MULX2");
                mat.SetTexture("_DetailNormalMap", detail);
                mat.SetFloat("_DetailNormalMapScale", name == "brick" ? .58f : .62f);
                mat.SetTextureScale("_DetailAlbedoMap", new Vector2(4.5f, 4.5f));
            }
        }
    }

    public static void RefreshSurfaces()
    {
        foreach(var guid in AssetDatabase.FindAssets("t:Material",new[]{"Assets/CoastalFront"}))
        {
            var path=AssetDatabase.GUIDToAssetPath(guid);
            string name=System.IO.Path.GetFileNameWithoutExtension(path).Split('-')[0];
            if(name is not ("wood" or "post" or "earth" or "weave" or "brick" or "concrete" or "sandmud" or "rust"))continue;
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            Apply(mat,name);
            EditorUtility.SetDirty(mat);
        }
        AssetDatabase.SaveAssets();
    }
}
