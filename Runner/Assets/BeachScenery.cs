using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

public partial class DontBite
{
    // Tools/build-front.cjs writes the same mesh sections for Unity and WebGL.
    static readonly string[] MapNames = { null, "weave", "post", "wood", "earth", "brick", "concrete", "sandmud", "rust" };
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
            material.SetFloat("_BumpScale", map == 1 ? .21f : (map >= 5 ? (map == 8 ? .85f : 1.05f) : .66f));
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetTexture("_MetallicGlossMap",mask);
            material.EnableKeyword("_OCCLUSIONMAP");
            material.SetTexture("_OcclusionMap",mask);
            // High-frequency seamless Detail Normal Maps strictly on close hero masonry (bunker concrete & brick cover)
            if (map == 5 || map == 6)
            {
                string detailName = map == 5 ? "Front/brickDetailNormal" : "Front/concreteDetailNormal";
                var detailNormal = Resources.Load<Texture2D>(detailName);
                if (detailNormal != null)
                {
                    material.EnableKeyword("_DETAIL_MULX2");
                    material.SetTexture("_DetailNormalMap", detailNormal);
                    material.SetFloat("_DetailNormalMapScale", map == 5 ? .58f : .62f);
                    material.SetTextureScale("_DetailAlbedoMap", new Vector2(4.5f, 4.5f));
                }
            }
        }
        float boost = map >= 5 ? 1.0f : (map > 1 ? 1.52f : (map == 1 ? 1.12f : 1.04f));
        material.SetColor("_BaseColor", new Color(tint.r * boost, tint.g * boost, tint.b * boost, 1f));
        float lum = tint.r * .299f + tint.g * .587f + tint.b * .114f;
        bool isDarkMetal = map == 0 && lum < .20f;
        bool isRust = map == 8;
        bool isSkin = map == 0 && tint.r > .45f && tint.r > tint.g * 1.25f && tint.g > tint.b * 1.15f;
        // Authentic matte/rough/worn-metal WWII PBR values (zero plastic sheen!)
        float met = isDarkMetal ? .80f : (isRust ? .55f : 0f);
        float sm = map == 0
            ? (isDarkMetal ? .60f : (isSkin ? .16f : .19f))
            : (map == 1 ? .22f : (map == 8 ? .42f : .28f));
        material.SetFloat("_Metallic", met);
        material.SetFloat("_Smoothness", sm);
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
            // Low-angle ~25° warm overcast break sun with soft shadows for grounded relief across cover
            sun.transform.rotation = Quaternion.Euler(25f, -38f, 0f);
            sun.intensity = 2.15f;
            sun.color = new Color(1.0f, .94f, .86f);
            sun.shadows = LightShadows.Soft;
            sun.shadowNormalBias = .18f;
        }
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.54f, .60f, .68f);
        RenderSettings.ambientEquatorColor = new Color(.46f, .49f, .53f);
        RenderSettings.ambientGroundColor = new Color(.30f, .29f, .28f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = .0062f;
        // #6E7780 grey horizon fog
        RenderSettings.fogColor = new Color(0x6E / 255f, 0x77 / 255f, 0x80 / 255f);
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
        lift = Mathf.Lerp(lift, duck && !firing ? -.34f : (exposed ? .16f : -.06f), blend);

        // Wide lateral movement behind the expanded 4.4m brick cover wall (-1.65m .. +1.55m)
        float walkBob = Mathf.Abs(direction) > 0 ? Mathf.Sin(Time.time * 11f) * .028f : 0f;
        float breath = Mathf.Sin(Time.time * 2.2f) * .008f;
        float baseX = -1.05f + move;

        // Aim player naturally toward the currently active enemy lane
        Vector3 activeTarget = GetActiveEnemyAimPoint();
        Vector3 toEnemy = activeTarget - new Vector3(baseX, 0f, -.85f);
        float desiredYaw = Mathf.Atan2(toEnemy.x, Mathf.Max(1f, toEnemy.z)) * Mathf.Rad2Deg;

        me.gameObject.SetActive(!zoom || freeCamActive);
        gun.gameObject.SetActive(zoom && !freeCamActive);

        if (usingRealPlayer)
        {
            float baseY = Mathf.Lerp(-.16f, 0f, aimAmount) + (Mathf.Abs(direction) > 0 ? walkBob * .38f : 0f);
            float baseZ = Mathf.Lerp(-1.14f, -.88f, aimAmount);
            me.position = new Vector3(baseX, baseY, baseZ);
            me.rotation = Quaternion.Euler(0f, desiredYaw, 0f);
            if ((!zoom || freeCamActive) && playerAnimator != null && Time.time >= playerShootLockUntil)
                PlaySoldierState(playerAnimator, ref playerAnimState, exposed ? "Aim" : "Crouch", 0.14f);
        }
        else
        {
            float baseY = -.28f + lift + breath + walkBob;
            me.position = new Vector3(baseX, baseY, -.85f);
            float lean = Mathf.Lerp(14f, 3f, aimAmount) + (recoilKick * -8f);
            float yaw = Mathf.Lerp(desiredYaw + 28f, desiredYaw, aimAmount);
            me.rotation = Quaternion.AngleAxis(-lean - direction * 5f, Vector3.forward) * Quaternion.Euler(0f, yaw, 0f);
            if (shoulders != null)
                shoulders.localRotation = Quaternion.Euler(-52f * aimAmount - recoilKick * 14f, 0f, 0f);
        }

        if (!freeCamActive)
        {
            if (state == GameState.Attract || boardMode)
            {
                // Subtle cinematic idle drift across the brick wall, bunker, warship, waves & AI firefight!
                float t = Time.time;
                float driftX = Mathf.Sin(t * .24f) * 1.35f;
                float driftY = Mathf.Sin(t * .38f) * .16f;
                float driftZ = Mathf.Cos(t * .20f) * .45f;
                Vector3 attractCam = new Vector3(-.52f + driftX, 1.62f + driftY, -3.15f + driftZ);
                Vector3 attractLook = new Vector3(.15f + Mathf.Sin(t * .18f) * 1.8f, 1.35f + Mathf.Cos(t * .31f) * .14f, 11.5f);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 54f, 1f - Mathf.Exp(-Time.deltaTime * 4f));
                cam.transform.position = Vector3.Lerp(cam.transform.position, attractCam, 1f - Mathf.Exp(-Time.deltaTime * 3.2f));
                cam.transform.LookAt(attractLook);
            }
            else
            {
                float fovBase = Mathf.Max(48f, 2f * Mathf.Atan(.46f / cam.aspect) * Mathf.Rad2Deg);
                float targetFov = zoom ? 22f : Mathf.Lerp(fovBase, fovBase - 7f, aimAmount);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, blend);

                float distance = 2.95f + Mathf.Max(0f, 1f - cam.aspect) * 1.15f;
                Vector3 coverCam = new Vector3(baseX + .52f, 1.48f, -distance);
                Vector3 peekCam = new Vector3(baseX + .68f, 1.66f, -distance + .78f);
                Vector3 adsCam = new Vector3(baseX + .12f, 1.48f, .32f);
                var cameraPosition = zoom ? adsCam : Vector3.Lerp(coverCam, peekCam, aimAmount);

                float sx = (Mathf.PerlinNoise(Time.time * 38f, 1f) - .5f) * shakeAmt * .14f;
                float sy = (Mathf.PerlinNoise(1f, Time.time * 38f) - .5f) * shakeAmt * .12f + recoilKick * .07f;
                cameraPosition += new Vector3(sx, sy, -recoilKick * .09f);

                cam.transform.position = Vector3.Lerp(cam.transform.position, cameraPosition, blend);
                Vector3 lookTarget = zoom
                    ? activeTarget
                    : Vector3.Lerp(new Vector3(baseX * .35f - .2f, 1.24f, 9.6f), activeTarget * .55f + new Vector3(0f, .55f, 4.8f), aimAmount * .7f);
                cam.transform.LookAt(lookTarget + new Vector3(sx * 1.4f, sy * 1.8f + recoilKick * .22f, 0f));
                // Subtle tactical roll tilt when strafing left/right behind cover
                if (!zoom && Mathf.Abs(direction) > 0)
                    cam.transform.Rotate(0f, 0f, -direction * 1.35f, Space.Self);
            }
        }

        gun.localPosition = new Vector3(0f, -.131f, firing ? .54f : .62f);
        flash.position = (zoom && !freeCamActive)
            ? gun.TransformPoint(0f, .03f, .68f)
            : (playerMuzzle != null ? playerMuzzle.position : me.TransformPoint(0f, 1.23f, 1.17f));
        flash.gameObject.SetActive(firing && Time.time < flashEnd - .05f);
    }

    void Panel(Rect rect,Color tint)
    {
        GUI.color=tint;
        GUI.DrawTexture(rect,Texture2D.whiteTexture);
        GUI.color=Color.white;
    }
}
