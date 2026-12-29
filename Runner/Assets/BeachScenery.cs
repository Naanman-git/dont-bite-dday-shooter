using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

public partial class DontBite
{
    // Tools/build-front.cjs writes the same mesh sections for Unity and WebGL.
    static readonly string[] MapNames = { null, "weave", "post", "wood", "earth" };
    readonly Dictionary<(int, uint), Material> materials = new();
    Transform shoulders;
    float aimAmount;

    Material Surface(int map, uint color)
    {
        if (materials.TryGetValue((map,color),out var existing)) return existing;
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        var tint = new Color((color>>16)/255f, ((color>>8)&255)/255f, (color&255)/255f, 1f);
        if (map != 0)
        {
            var texture = Resources.Load<Texture2D>("Front/" + MapNames[map]);
            material.SetTexture("_BaseMap",texture);
            string prefix="Front/"+MapNames[map];
            var mask=Resources.Load<Texture2D>(prefix+"Mask");
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_BumpMap",Resources.Load<Texture2D>(prefix+"Normal"));
            material.SetFloat("_BumpScale",map==1 ? .21f : .66f);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetTexture("_MetallicGlossMap",mask);
            material.EnableKeyword("_OCCLUSIONMAP");
            material.SetTexture("_OcclusionMap",mask);
        }
        float boost = map > 1 ? 1.68f : 1.2f;
        material.SetColor("_BaseColor", new Color(tint.r * boost, tint.g * boost, tint.b * boost, 1f));
        float lum = tint.r * .299f + tint.g * .587f + tint.b * .114f;
        bool isDarkMetal = map == 0 && lum < .22f;
        material.SetFloat("_Metallic", isDarkMetal ? .42f : 0f);
        material.SetFloat("_Smoothness", map == 0 ? (isDarkMetal ? .46f : .34f) : 1f);
        materials.Add((map,color),material);
        return material;
    }

    public void BuildCover()
    {
        BuildCover(null);
    }

    public void BuildCover(byte[] overrideBytes)
    {
        if (!Application.isPlaying) cam = Camera.main;
        Coast();
        if (overrideBytes != null) LoadModelFromBytes("Trench", overrideBytes, transform);
        else LoadModel("Trench", transform);
    }

    public Transform LoadModel(string asset, Transform parent)
    {
        var data = Resources.Load<TextAsset>("Front/" + asset);
        if (data == null)
        {
            Debug.LogError("Missing model resource: Front/" + asset);
            return new GameObject(asset).transform;
        }
        byte[] bytes = data.bytes;
        if (Application.isPlaying) Resources.UnloadAsset(data);
        return LoadModelFromBytes(asset, bytes, parent);
    }

    public Transform LoadModelFromBytes(string asset, byte[] bytes, Transform parent)
    {
        var root = new GameObject(asset).transform;
        root.SetParent(parent,false);
        using var reader = new BinaryReader(new MemoryStream(bytes));
        int sections = reader.ReadInt32();
        for (int part=0; part<sections; part++)
        {
            int map = reader.ReadInt32();
            uint color = reader.ReadUInt32();
            int count = reader.ReadInt32();
            int[] indices = new int[reader.ReadInt32()];
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            for (int i=0; i<count; i++)
            {
                positions[i] = new Vector3(reader.ReadSingle(),reader.ReadSingle(),-reader.ReadSingle());
                normals[i] = new Vector3(reader.ReadSingle(),reader.ReadSingle(),-reader.ReadSingle());
                uv[i] = new Vector2(reader.ReadSingle(),reader.ReadSingle());
            }
            // Reflecting the depth axis also reverses the face winding.
            for (int i=0; i<indices.Length; i+=3)
            {
                indices[i] = reader.ReadInt32();
                indices[i+2] = reader.ReadInt32();
                indices[i+1] = reader.ReadInt32();
            }
            var mesh = new Mesh { name=asset, indexFormat=count>65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices=positions;
            mesh.normals=normals;
            mesh.uv=uv;
            mesh.triangles=indices;
            mesh.RecalculateTangents();
            if (Application.isPlaying) mesh.UploadMeshData(true);
            var item = new GameObject(MapNames[map] ?? "Detail",typeof(MeshFilter),typeof(MeshRenderer));
            item.transform.SetParent(root,false);
            item.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer = item.GetComponent<MeshRenderer>();
            var surface = Surface(map,color);
            renderer.sharedMaterial = surface;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor",surface.GetColor("_BaseColor"));
            properties.SetTexture("_BaseMap",surface.GetTexture("_BaseMap") ?? Texture2D.whiteTexture);
            renderer.SetPropertyBlock(properties);
        }
        return root;
    }

    Transform Shape(PrimitiveType type, Vector3 pos, Vector3 size, Color color, Transform parent=null)
    {
        var item = GameObject.CreatePrimitive(type);
        Destroy(item.GetComponent<Collider>());
        item.transform.SetParent(parent,false);
        item.transform.localPosition=pos;
        item.transform.localScale=size;
        var rgb = (Color32)color;
        item.GetComponent<Renderer>().sharedMaterial=Surface(0,(uint)(rgb.r<<16 | rgb.g<<8 | rgb.b));
        return item.transform;
    }

    void Coast()
    {
        var sun = RenderSettings.sun;
        if (!sun) sun = FindAnyObjectByType<Light>();
        if (sun)
        {
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(5, -7, 7));
            sun.intensity = 1.55f;
            sun.color = new Color(.84f, .90f, .98f);
            sun.shadows = LightShadows.Soft;
            sun.shadowNormalBias = .18f;
        }
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.52f, .59f, .68f);
        RenderSettings.ambientEquatorColor = new Color(.39f, .43f, .47f);
        RenderSettings.ambientGroundColor = new Color(.22f, .21f, .19f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = .014f;
        RenderSettings.fogColor = new Color(.44f, .49f, .54f);
        if (!RenderSettings.skybox || RenderSettings.skybox.shader.name != "Front/Dusk")
            RenderSettings.skybox = new Material(Resources.Load<Shader>("Front/Dusk"));
        cam.clearFlags = CameraClearFlags.Skybox;
    }

    void Pose(bool peek, bool duck, int direction)
    {
        bool firing = Time.time < flashEnd;
        float blend = 1f - Mathf.Exp(-Time.deltaTime * 16f);
        bool exposed = (peek && !duck) || firing;
        aimAmount = Mathf.Lerp(aimAmount, exposed ? 1f : 0f, blend);
        lift = Mathf.Lerp(lift, duck && !firing ? -.36f : (exposed ? .14f : -.08f), blend);

        // Animated third-person soldier tucked behind the damaged red-brick wall, popping up to aim right.
        float breath = Mathf.Sin(Time.time * 2.2f) * .008f;
        float baseX = Mathf.Lerp(-1.68f, -1.04f, aimAmount) + move * .48f;
        float baseY = -.28f + lift + breath;
        me.position = new Vector3(baseX, baseY, -.65f);
        float lean = Mathf.Lerp(16f, 4f, aimAmount) + (recoilKick * -9f);
        float yaw = Mathf.Lerp(56f, 16f, aimAmount);
        me.rotation = Quaternion.AngleAxis(-lean - direction * 4f, Vector3.forward) * Quaternion.Euler(0f, yaw, 0f);
        shoulders.localRotation = Quaternion.Euler(-52f * aimAmount - recoilKick * 14f, 0f, 0f);

        float fovBase = Mathf.Max(46f, 2f * Mathf.Atan(.44f / cam.aspect) * Mathf.Rad2Deg);
        float targetFov = zoom ? 21f : Mathf.Lerp(fovBase, fovBase - 8f, aimAmount);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, blend);

        float distance = 2.85f + Mathf.Max(0f, 1f - cam.aspect) * 1.15f;
        Vector3 coverCam = new Vector3(-.68f + move * .34f, 1.40f, -distance);
        Vector3 peekCam = new Vector3(-.52f + move * .40f, 1.56f, -distance + .72f);
        Vector3 adsCam = new Vector3(Mathf.Clamp(-.92f + move * .42f, -1.25f, -.62f), 1.48f, .52f);
        var cameraPosition = zoom ? adsCam : Vector3.Lerp(coverCam, peekCam, aimAmount);

        // Tactile recoil kick + suppression micro screen-shake
        float sx = (Mathf.PerlinNoise(Time.time * 38f, 1f) - .5f) * shakeAmt * .14f;
        float sy = (Mathf.PerlinNoise(1f, Time.time * 38f) - .5f) * shakeAmt * .12f + recoilKick * .07f;
        cameraPosition += new Vector3(sx, sy, -recoilKick * .09f);

        cam.transform.position = Vector3.Lerp(cam.transform.position, cameraPosition, blend);
        Vector3 lookTarget = zoom ? new Vector3(.62f, 1.28f, 11.65f) : Vector3.Lerp(new Vector3(.35f, 1.18f, 11.2f), new Vector3(.68f, 1.32f, 11.65f), aimAmount);
        cam.transform.LookAt(lookTarget + new Vector3(sx * 1.4f, sy * 1.8f + recoilKick * .22f, 0f));

        me.gameObject.SetActive(!zoom);
        gun.gameObject.SetActive(zoom);
        gun.localPosition = new Vector3(0f, -.131f, firing ? .54f : .62f);
        flash.position = zoom ? gun.TransformPoint(0f, .03f, .68f) : me.TransformPoint(0f, 1.23f, 1.17f);
        flash.gameObject.SetActive(firing && Time.time % .08f < .048f);
    }

    void Panel(Rect rect,Color tint)
    {
        GUI.color=tint;
        GUI.DrawTexture(rect,Texture2D.whiteTexture);
        GUI.color=Color.white;
    }
}
