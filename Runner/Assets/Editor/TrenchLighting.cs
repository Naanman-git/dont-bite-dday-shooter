using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class TrenchLighting
{
    const string Folder = "Assets/CoastalFront";
    const string SourceFolder = "Assets/Editor/FrontSource";
    const string ScenePath = "Assets/Scenes/CoastalFront.unity";

    [MenuItem("Tools/Coastal Front/Rebuild trench lighting")]
    public static void Bake()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets","CoastalFront");
        EditorSceneManager.SaveScene(scene,ScenePath);
        var builder = new GameObject("Static trench").AddComponent<DontBite>();
        var trenchData = AssetDatabase.LoadAssetAtPath<TextAsset>(SourceFolder + "/Trench.bytes");
        builder.BuildCover(trenchData != null ? trenchData.bytes : null);
        foreach (var filter in builder.GetComponentsInChildren<MeshFilter>())
        {
            var mesh = filter.sharedMesh;
            var renderer = filter.GetComponent<MeshRenderer>();
            string label = filter.name + "-" + ColorUtility.ToHtmlStringRGB(renderer.sharedMaterial.color);
            UnwrapParam.SetDefaults(out var unwrap);
            unwrap.hardAngle = 78;
            unwrap.packMargin = .002f;
            Unwrapping.GenerateSecondaryUVSet(mesh,unwrap);
            filter.sharedMesh = SaveAsset(mesh,Folder+"/"+label+".asset");
            renderer.sharedMaterial = SaveAsset(renderer.sharedMaterial,Folder+"/"+label+".mat");
            renderer.receiveGI=ReceiveGI.Lightmaps;
            renderer.SetPropertyBlock(null);
            GameObjectUtility.SetStaticEditorFlags(filter.gameObject,StaticEditorFlags.ContributeGI);
        }
        AddCoverLods(builder);
        Object.DestroyImmediate(builder);
        var sun = Object.FindAnyObjectByType<Light>();
        RenderSettings.sun=sun;
        sun.lightmapBakeType=LightmapBakeType.Mixed;
        var sky = SaveAsset(new Material(Resources.Load<Shader>("Front/Dusk")),Folder+"/Sky.mat");
        RenderSettings.skybox=sky;
        var probes = new GameObject("Trench bounce").AddComponent<LightProbeGroup>();
        var positions = new List<Vector3>();
        for(int z=-2;z<=16;z+=2)
            foreach(float x in new[]{-1.75f,0,1.75f})
                foreach(float y in new[]{.3f,1.45f,2.35f})
                    positions.Add(new Vector3(x,y,z));
        probes.probePositions=positions.ToArray();
        foreach(int z in new[]{0,10})
        {
            var probe=new GameObject("Cover reflection").AddComponent<ReflectionProbe>();
            probe.transform.position=new Vector3(0,1.55f,z);
            probe.mode=ReflectionProbeMode.Baked;
            probe.resolution=128;
            probe.size=new Vector3(7,6,13);
            probe.boxProjection=true;
            probe.farClipPlane=45;
        }
        var settings=new LightingSettings {
            bakedGI=true, mixedBakeMode=MixedLightingMode.IndirectOnly,
            lightmapper=LightingSettings.Lightmapper.UnityComputeGPU,
            lightmapResolution=10, lightmapMaxSize=1024, indirectSampleCount=32,
            directSampleCount=16, environmentSampleCount=32, maxBounces=2,
            ao=true, aoMaxDistance=.65f
        };
        Lightmapping.lightingSettings=SaveAsset(settings,Folder+"/DuskLighting.asset");
        FrontMaterials.RefreshSurfaces();
        EditorSceneManager.SaveScene(scene);
        if (!Lightmapping.Bake()) throw new System.Exception("Lighting bake failed");
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Coastal bake complete "+LightmapSettings.lightmaps.Length);
    }

    public static void AddCoverLods(DontBite builder)
    {
        var trench = GameObject.Find("Static trench").transform.Find("Trench");
        var lowData = AssetDatabase.LoadAssetAtPath<TextAsset>(SourceFolder + "/TrenchLow.bytes");
        var low = lowData != null ? builder.LoadModelFromBytes("TrenchLow", lowData.bytes, trench) : builder.LoadModel("TrenchLow", trench);
        for(int i=low.childCount-1; i>=0; i--)
        {
            var detail = trench.GetChild(i);
            if (detail.name != "weave" && detail.name != "Detail") continue;
            var reduced=low.GetChild(i);
            var filter=reduced.GetComponent<MeshFilter>();
            var renderer=detail.GetComponent<MeshRenderer>();
            string label=renderer.sharedMaterial.name+"-Distant";
            filter.sharedMesh=SaveAsset(filter.sharedMesh,Folder+"/"+label+".asset");
            var distant=reduced.GetComponent<MeshRenderer>();
            distant.sharedMaterial=renderer.sharedMaterial;
            distant.SetPropertyBlock(null);
            reduced.SetParent(detail,false);
            // The close view uses the baked atlas. Distant geometry samples the corridor probes.
            var lod=detail.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[]{ new LOD(.48f,new Renderer[]{renderer}),new LOD(.001f,new Renderer[]{distant}) });
            lod.RecalculateBounds();
        }
        Object.DestroyImmediate(low.gameObject);
    }

    public static void UpgradeCover()
    {
        var scene=EditorSceneManager.OpenScene(ScenePath);
        var builder=new GameObject("LOD builder").AddComponent<DontBite>();
        AddCoverLods(builder);
        Object.DestroyImmediate(builder.gameObject);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    static T SaveAsset<T>(T item,string path) where T: Object
    {
        var asset=AssetDatabase.LoadAssetAtPath<T>(path);
        if (!asset){
            AssetDatabase.CreateAsset(item,path);
            return item;
        }
        EditorUtility.CopySerialized(item,asset);
        EditorUtility.SetDirty(asset);
        return asset;
    }
}
