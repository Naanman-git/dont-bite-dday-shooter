using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Converts the WebGL-optimized binary soldier packs in Assets/Editor/SoldierSource/
/// into native Unity URP Prefabs, Meshes, Materials, AnimationClips, and AnimatorControllers
/// under Assets/Soldiers/ and Assets/Resources/Soldiers/.
/// </summary>
[InitializeOnLoad]
public static class SoldierImporter
{
    const string SourceRoot = "Assets/Editor/SoldierSource";
    const string OutputRoot = "Assets/Soldiers";
    const string PrefabRoot = "Assets/Resources/Soldiers";

    static readonly string[] SoldierNames = { "BritishSoldier", "Panzergrenadier" };

    static SoldierImporter()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            bool missing = false;
            foreach (var name in SoldierNames)
            {
                if (!File.Exists($"{PrefabRoot}/{name}.prefab"))
                {
                    missing = true;
                    break;
                }
            }
            if (missing && Directory.Exists(SourceRoot))
                BuildAll();
        };
    }

    [Serializable]
    class MatMeta
    {
        public string name;
        public float[] baseColor;
        public string baseTex;
        public string normalTex;
        public float normalScale = 1f;
        public string maskTex;
        public float metallic;
        public float smoothness = 0.25f;
        public bool doubleSided;
        public string alphaMode = "OPAQUE";
    }

    [Serializable]
    class ClipMeta
    {
        public string name;
        public float duration;
        public bool loop;
    }

    [Serializable]
    class SoldierMeta
    {
        public string name;
        public float height;
        public float minY;
        public float maxY;
        public int vertexCount;
        public int submeshCount;
        public int boneCount;
        public int weaponBoneIndex = -1;
        public float[] muzzleLocalPos;
        public MatMeta[] materials;
        public ClipMeta[] clips;
    }

    struct BoneData
    {
        public string name;
        public int parent;
        public Vector3 localPos;
        public Quaternion localRot;
        public Vector3 localScale;
        public Matrix4x4 bindpose;
    }

    [MenuItem("Tools/Build Animated Soldiers")]
    public static void BuildAll()
    {
        EnsureFolder("Assets", "Soldiers");
        EnsureFolder("Assets/Resources", "Soldiers");

        foreach (var name in SoldierNames)
        {
            string srcDir = $"{SourceRoot}/{name}";
            if (!Directory.Exists(srcDir))
            {
                Debug.LogWarning($"[SoldierImporter] Missing source folder: {srcDir}");
                continue;
            }
            BuildSoldier(name, srcDir);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SoldierImporter] Built animated soldier prefabs cleanly.");
    }

    static void EnsureFolder(string parent, string child)
    {
        string path = $"{parent}/{child}";
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, child);
    }

    static string ReadStr(BinaryReader r)
    {
        uint len = r.ReadUInt32();
        return Encoding.UTF8.GetString(r.ReadBytes((int)len));
    }

    static Vector3 ReadVec3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    static Quaternion ReadQuat(BinaryReader r) => new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    static Matrix4x4 ReadMat4RowMajor(BinaryReader r)
    {
        var m = new Matrix4x4();
        for (int row = 0; row < 4; row++)
            for (int col = 0; col < 4; col++)
                m[row, col] = r.ReadSingle();
        return m;
    }

    static void BuildSoldier(string name, string srcDir)
    {
        string outDir = $"{OutputRoot}/{name}";
        string texOutDir = $"{outDir}/Textures";
        string matOutDir = $"{outDir}/Materials";
        string animOutDir = $"{outDir}/Animations";
        EnsureFolder(OutputRoot, name);
        EnsureFolder(outDir, "Textures");
        EnsureFolder(outDir, "Materials");
        EnsureFolder(outDir, "Animations");

        string metaJson = File.ReadAllText($"{srcDir}/meta.json");
        var meta = JsonUtility.FromJson<SoldierMeta>(metaJson);

        // 1. Copy & configure textures (WebGL-friendly caps & normal/mask settings)
        string srcTexDir = $"{srcDir}/textures";
        var texMap = new Dictionary<string, Texture2D>();
        if (Directory.Exists(srcTexDir))
        {
            foreach (var file in Directory.GetFiles(srcTexDir))
            {
                if (file.EndsWith(".meta")) continue;
                string fn = Path.GetFileName(file);
                string dst = $"{texOutDir}/{fn}";
                File.Copy(file, dst, true);
                AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport);

                var imp = AssetImporter.GetAtPath(dst) as TextureImporter;
                if (imp != null)
                {
                    imp.wrapMode = TextureWrapMode.Repeat;
                    imp.anisoLevel = 4;
                    imp.maxTextureSize = 1024;
                    imp.textureCompression = TextureImporterCompression.Compressed;
                    if (fn.Contains("_normal."))
                    {
                        imp.textureType = TextureImporterType.NormalMap;
                        imp.sRGBTexture = false;
                    }
                    else if (fn.Contains("_mask."))
                    {
                        imp.textureType = TextureImporterType.Default;
                        imp.sRGBTexture = false;
                        imp.alphaSource = TextureImporterAlphaSource.FromInput;
                    }
                    else
                    {
                        imp.textureType = TextureImporterType.Default;
                        imp.sRGBTexture = true;
                        imp.alphaIsTransparency = fn.EndsWith(".png");
                    }
                    imp.SaveAndReimport();
                }
                texMap[fn] = AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
            }
        }

        // 2. Build URP Lit materials
        var urpLit = Shader.Find("Universal Render Pipeline/Lit");
        var mats = new Material[meta.materials.Length];
        for (int i = 0; i < meta.materials.Length; i++)
        {
            var mm = meta.materials[i];
            string safeMat = Sanitize(mm.name);
            string matPath = $"{matOutDir}/{i:D2}_{safeMat}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.shader = urpLit;

            Color c = (mm.baseColor != null && mm.baseColor.Length >= 4)
                ? new Color(mm.baseColor[0], mm.baseColor[1], mm.baseColor[2], mm.baseColor[3])
                : Color.white;
            mat.SetColor("_BaseColor", c);

            if (!string.IsNullOrEmpty(mm.baseTex) && texMap.TryGetValue(mm.baseTex, out var bTex))
                mat.SetTexture("_BaseMap", bTex);
            else
                mat.SetTexture("_BaseMap", null);

            if (!string.IsNullOrEmpty(mm.normalTex) && texMap.TryGetValue(mm.normalTex, out var nTex))
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", nTex);
                mat.SetFloat("_BumpScale", mm.normalScale);
            }
            else
            {
                mat.DisableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", null);
            }

            if (!string.IsNullOrEmpty(mm.maskTex) && texMap.TryGetValue(mm.maskTex, out var mTex))
            {
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetTexture("_MetallicGlossMap", mTex);
                mat.EnableKeyword("_OCCLUSIONMAP");
                mat.SetTexture("_OcclusionMap", mTex);
                mat.SetFloat("_Metallic", 1f);
                mat.SetFloat("_Smoothness", 1f);
            }
            else
            {
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                mat.DisableKeyword("_OCCLUSIONMAP");
                mat.SetTexture("_MetallicGlossMap", null);
                mat.SetTexture("_OcclusionMap", null);
                mat.SetFloat("_Metallic", mm.metallic);
                mat.SetFloat("_Smoothness", mm.smoothness);
            }

            mat.SetFloat("_Cull", mm.doubleSided ? (float)CullMode.Off : (float)CullMode.Back);

            if (mm.alphaMode == "BLEND")
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            else if (mm.alphaMode == "MASK")
            {
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.5f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_AlphaClip", 0f);
                mat.SetFloat("_ZWrite", 1f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.Geometry;
            }

            EditorUtility.SetDirty(mat);
            mats[i] = mat;
        }

        // 3. Parse binary mesh + skeleton + clips
        Vector3[] verts, norms;
        Vector2[] uvs;
        BoneWeight[] weights;
        int[][] subIndices;
        int[] subMatIdx;
        BoneData[] bones;
        var clipAssets = new List<(string name, bool loop, AnimationClip clip)>();

        using (var fs = File.OpenRead($"{srcDir}/model.usol"))
        using (var r = new BinaryReader(fs))
        {
            string magic = Encoding.ASCII.GetString(r.ReadBytes(4));
            if (magic != "USOL") throw new Exception($"Bad magic in {name}/model.usol: {magic}");
            uint ver = r.ReadUInt32();
            int nVerts = (int)r.ReadUInt32();
            int nSubs = (int)r.ReadUInt32();
            int nBones = (int)r.ReadUInt32();
            int nClips = (int)r.ReadUInt32();

            verts = new Vector3[nVerts];
            for (int i = 0; i < nVerts; i++) verts[i] = ReadVec3(r);

            norms = new Vector3[nVerts];
            for (int i = 0; i < nVerts; i++) norms[i] = ReadVec3(r);

            uvs = new Vector2[nVerts];
            for (int i = 0; i < nVerts; i++) uvs[i] = new Vector2(r.ReadSingle(), r.ReadSingle());

            ushort[,] jArr = new ushort[nVerts, 4];
            for (int i = 0; i < nVerts; i++)
                for (int k = 0; k < 4; k++)
                    jArr[i, k] = r.ReadUInt16();

            weights = new BoneWeight[nVerts];
            for (int i = 0; i < nVerts; i++)
            {
                weights[i] = new BoneWeight
                {
                    boneIndex0 = jArr[i, 0],
                    boneIndex1 = jArr[i, 1],
                    boneIndex2 = jArr[i, 2],
                    boneIndex3 = jArr[i, 3],
                    weight0 = r.ReadSingle(),
                    weight1 = r.ReadSingle(),
                    weight2 = r.ReadSingle(),
                    weight3 = r.ReadSingle(),
                };
            }

            subMatIdx = new int[nSubs];
            subIndices = new int[nSubs][];
            for (int s = 0; s < nSubs; s++)
            {
                subMatIdx[s] = (int)r.ReadUInt32();
                int cnt = (int)r.ReadUInt32();
                var arr = new int[cnt];
                for (int i = 0; i < cnt; i++) arr[i] = (int)r.ReadUInt32();
                subIndices[s] = arr;
            }

            bones = new BoneData[nBones];
            for (int b = 0; b < nBones; b++)
            {
                bones[b] = new BoneData
                {
                    name = ReadStr(r),
                    parent = r.ReadInt32(),
                    localPos = ReadVec3(r),
                    localRot = ReadQuat(r),
                    localScale = ReadVec3(r),
                    bindpose = ReadMat4RowMajor(r),
                };
            }

            // Compute relative paths under root ("Armature/...")
            var bonePaths = new string[nBones];
            string BuildPath(int b)
            {
                if (!string.IsNullOrEmpty(bonePaths[b])) return bonePaths[b];
                string safe = SanitizeBone(bones[b].name);
                if (bones[b].parent < 0) bonePaths[b] = "Armature/" + safe;
                else bonePaths[b] = BuildPath(bones[b].parent) + "/" + safe;
                return bonePaths[b];
            }
            for (int b = 0; b < nBones; b++) BuildPath(b);

            // Build native AnimationClips
            for (int c = 0; c < nClips; c++)
            {
                string cname = ReadStr(r);
                float dur = r.ReadSingle();
                bool loop = r.ReadByte() != 0;
                uint nTracks = r.ReadUInt32();

                string clipPath = $"{animOutDir}/{cname}.anim";
                var clip = new AnimationClip { name = cname, frameRate = 30f };
                clip.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;

                for (uint t = 0; t < nTracks; t++)
                {
                    int bIdx = (int)r.ReadUInt32();
                    byte pathType = r.ReadByte(); // 0=pos, 1=rot
                    int nKeys = (int)r.ReadUInt32();
                    var times = new float[nKeys];
                    for (int k = 0; k < nKeys; k++) times[k] = r.ReadSingle();

                    string bp = bonePaths[bIdx];
                    if (pathType == 0)
                    {
                        var cx = new AnimationCurve();
                        var cy = new AnimationCurve();
                        var cz = new AnimationCurve();
                        for (int k = 0; k < nKeys; k++)
                        {
                            cx.AddKey(times[k], r.ReadSingle());
                            cy.AddKey(times[k], r.ReadSingle());
                            cz.AddKey(times[k], r.ReadSingle());
                        }
                        clip.SetCurve(bp, typeof(Transform), "localPosition.x", cx);
                        clip.SetCurve(bp, typeof(Transform), "localPosition.y", cy);
                        clip.SetCurve(bp, typeof(Transform), "localPosition.z", cz);
                    }
                    else
                    {
                        var cx = new AnimationCurve();
                        var cy = new AnimationCurve();
                        var cz = new AnimationCurve();
                        var cw = new AnimationCurve();
                        for (int k = 0; k < nKeys; k++)
                        {
                            cx.AddKey(times[k], r.ReadSingle());
                            cy.AddKey(times[k], r.ReadSingle());
                            cz.AddKey(times[k], r.ReadSingle());
                            cw.AddKey(times[k], r.ReadSingle());
                        }
                        clip.SetCurve(bp, typeof(Transform), "localRotation.x", cx);
                        clip.SetCurve(bp, typeof(Transform), "localRotation.y", cy);
                        clip.SetCurve(bp, typeof(Transform), "localRotation.z", cz);
                        clip.SetCurve(bp, typeof(Transform), "localRotation.w", cw);
                    }
                }

                clip.EnsureQuaternionContinuity();
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = loop;
                settings.stopTime = dur;
                AnimationUtility.SetAnimationClipSettings(clip, settings);

                var existingClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                if (existingClip != null) AssetDatabase.DeleteAsset(clipPath);
                AssetDatabase.CreateAsset(clip, clipPath);
                clipAssets.Add((cname, loop, clip));
            }
        }

        // 4. Build native Mesh asset
        string meshPath = $"{outDir}/{name}_Mesh.asset";
        var mesh = new Mesh
        {
            name = $"{name}_Mesh",
            indexFormat = verts.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
        };
        mesh.vertices = verts;
        mesh.normals = norms;
        mesh.uv = uvs;
        mesh.boneWeights = weights;
        var bindposes = new Matrix4x4[bones.Length];
        for (int b = 0; b < bones.Length; b++) bindposes[b] = bones[b].bindpose;
        mesh.bindposes = bindposes;
        mesh.subMeshCount = subIndices.Length;
        var subMats = new Material[subIndices.Length];
        for (int s = 0; s < subIndices.Length; s++)
        {
            mesh.SetTriangles(subIndices[s], s, true);
            subMats[s] = mats[Mathf.Clamp(subMatIdx[s], 0, mats.Length - 1)];
        }
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        var oldMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (oldMesh != null) AssetDatabase.DeleteAsset(meshPath);
        AssetDatabase.CreateAsset(mesh, meshPath);

        // 5. Build native AnimatorController
        string ctrlPath = $"{outDir}/{name}.controller";
        if (File.Exists(ctrlPath)) AssetDatabase.DeleteAsset(ctrlPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        var sm = ctrl.layers[0].stateMachine;
        AnimatorState defaultState = null;
        foreach (var (cname, loop, clip) in clipAssets)
        {
            var st = sm.AddState(cname);
            st.motion = clip;
            if (cname == "Crouch") defaultState = st;
        }
        if (defaultState != null) sm.defaultState = defaultState;

        // 6. Build Prefab hierarchy
        var root = new GameObject(name);
        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = ctrl;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var arm = new GameObject("Armature").transform;
        arm.SetParent(root.transform, false);

        var boneTfs = new Transform[bones.Length];
        for (int b = 0; b < bones.Length; b++)
        {
            var go = new GameObject(SanitizeBone(bones[b].name));
            boneTfs[b] = go.transform;
        }
        for (int b = 0; b < bones.Length; b++)
        {
            boneTfs[b].SetParent(bones[b].parent < 0 ? arm : boneTfs[bones[b].parent], false);
            boneTfs[b].localPosition = bones[b].localPos;
            boneTfs[b].localRotation = bones[b].localRot;
            boneTfs[b].localScale = bones[b].localScale;
        }

        // Attach Muzzle marker on Weapon bone
        if (meta.weaponBoneIndex >= 0 && meta.weaponBoneIndex < boneTfs.Length)
        {
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(boneTfs[meta.weaponBoneIndex], false);
            if (meta.muzzleLocalPos != null && meta.muzzleLocalPos.Length == 3)
                muzzle.localPosition = new Vector3(meta.muzzleLocalPos[0], meta.muzzleLocalPos[1], meta.muzzleLocalPos[2]);
            else
                muzzle.localPosition = new Vector3(0f, 0.02f, 0.85f);
        }

        var meshGo = new GameObject("Body");
        meshGo.transform.SetParent(root.transform, false);
        var smr = meshGo.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = mesh;
        smr.sharedMaterials = subMats;
        smr.bones = boneTfs;
        smr.rootBone = boneTfs[0];
        smr.updateWhenOffscreen = true;
        // Expanded local bounds so crouched/aiming/recoil poses never frustum-cull prematurely
        smr.localBounds = new Bounds(new Vector3(0f, 0.9f, 0.1f), new Vector3(2.2f, 2.4f, 2.8f));

        string prefabPath = $"{PrefabRoot}/{name}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);

        Debug.Log($"[SoldierImporter] Saved {prefabPath} ({verts.Length} verts, {subIndices.Length} submeshes, {bones.Length} bones, {clipAssets.Count} clips)");
    }

    static string Sanitize(string s)
    {
        if (string.IsNullOrEmpty(s)) return "Mat";
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(':', '_').Replace('.', '_');
    }

    static string SanitizeBone(string s)
    {
        if (string.IsNullOrEmpty(s)) return "Bone";
        return s.Replace('/', '_');
    }
}
