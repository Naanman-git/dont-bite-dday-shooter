using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class DontBite
{
    Transform beachRoot, bunkerRoot, brickWallRoot;
    Transform distantShip;
    Light wreckFireLight;
    readonly List<Transform> foamBands = new List<Transform>();
    Material brickMat, concreteMat, sandMudMat, rustMat, bagMat, puddleMat, seaMat;

    Material LoadPbrMat(string texName, Color tint, Vector2 tile, float bumpScale, float smoothnessBoost)
    {
        var baseTex = Resources.Load<Texture2D>("Front/" + texName);
        var normalTex = Resources.Load<Texture2D>("Front/" + texName + "Normal");
        var maskTex = Resources.Load<Texture2D>("Front/" + texName + "Mask");

        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", new Color(tint.r, tint.g, tint.b, 1f));
        if (baseTex != null)
        {
            mat.SetTexture("_BaseMap", baseTex);
            mat.SetTextureScale("_BaseMap", tile);
        }
        if (normalTex != null)
        {
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_BumpMap", normalTex);
            mat.SetTextureScale("_BumpMap", tile);
            mat.SetFloat("_BumpScale", bumpScale);
        }
        if (maskTex != null)
        {
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetTexture("_MetallicGlossMap", maskTex);
            mat.SetTextureScale("_MetallicGlossMap", tile);
            mat.EnableKeyword("_OCCLUSIONMAP");
            mat.SetTexture("_OcclusionMap", maskTex);
            mat.SetTextureScale("_OcclusionMap", tile);
        }
        mat.SetFloat("_Smoothness", smoothnessBoost);
        return mat;
    }

    Transform BeachBox(Transform parent, Vector3 pos, Vector3 size, Material mat, bool castShadows = true, PrimitiveType type = PrimitiveType.Cube)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        r.receiveShadows = true;
        return go.transform;
    }

    void BuildBeachDiorama()
    {
        // Hide the legacy wooden trench corridor without deleting baked assets on disk.
        var oldTrench = GameObject.Find("Static trench");
        if (oldTrench != null) oldTrench.SetActive(false);

        beachRoot = new GameObject("Normandy Beachfront").transform;
        beachRoot.SetParent(transform, false);

        brickMat = LoadPbrMat("brick", new Color(1.08f, .98f, .92f), new Vector2(1.4f, 1.2f), 1.1f, .95f);
        concreteMat = LoadPbrMat("concrete", new Color(.98f, 1.0f, 1.03f), new Vector2(2.2f, 1.3f), 1.05f, .92f);
        sandMudMat = LoadPbrMat("sandmud", new Color(1.02f, 1.0f, .98f), new Vector2(9f, 7f), .95f, 1.0f);
        rustMat = LoadPbrMat("rust", new Color(1.0f, .96f, .92f), new Vector2(1.5f, 1.5f), .85f, .95f);
        bagMat = LoadPbrMat("weave", new Color(.95f, .92f, .82f), new Vector2(1.2f, 1.0f), .38f, .82f);

        puddleMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        puddleMat.SetColor("_BaseColor", new Color(.18f, .21f, .25f, 1f));
        puddleMat.SetFloat("_Metallic", .18f);
        puddleMat.SetFloat("_Smoothness", .95f);

        seaMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        seaMat.SetColor("_BaseColor", new Color(.22f, .28f, .34f, 1f));
        seaMat.SetFloat("_Metallic", .24f);
        seaMat.SetFloat("_Smoothness", .74f);
        var seaNormal = Resources.Load<Texture2D>("Front/sandmudNormal");
        if (seaNormal != null)
        {
            seaMat.EnableKeyword("_NORMALMAP");
            seaMat.SetTexture("_BumpMap", seaNormal);
            seaMat.SetTextureScale("_BumpMap", new Vector2(14f, 8f));
            seaMat.SetFloat("_BumpScale", .22f);
        }

        // 1. Wet muddy beach terrain
        BeachBox(beachRoot, new Vector3(0f, -.25f, 5.5f), new Vector3(68f, .5f, 30f), sandMudMat, false);
        // Gentle mound rising toward the concrete bunker on the right
        BeachBox(beachRoot, new Vector3(3.4f, -.08f, 13.8f), new Vector3(13f, .72f, 10f), sandMudMat, false).localRotation = Quaternion.Euler(0, 0, -4f);

        // Reflective shallow puddles mirroring the stormy sky
        BeachBox(beachRoot, new Vector3(-.25f, .008f, 5.6f), new Vector3(2.8f, .02f, 2.0f), puddleMat, false, PrimitiveType.Cylinder);
        BeachBox(beachRoot, new Vector3(1.15f, .008f, 2.3f), new Vector3(1.9f, .02f, 1.4f), puddleMat, false, PrimitiveType.Cylinder);
        BeachBox(beachRoot, new Vector3(-.9f, .008f, 9.2f), new Vector3(3.4f, .02f, 2.1f), puddleMat, false, PrimitiveType.Cylinder);
        BeachBox(beachRoot, new Vector3(.65f, .008f, 1.0f), new Vector3(1.1f, .02f, .9f), puddleMat, false, PrimitiveType.Cylinder);

        // 2. Choppy slate-grey ocean + animated shoreline surf foam
        BeachBox(beachRoot, new Vector3(-6f, -.14f, 40f), new Vector3(130f, .28f, 46f), seaMat, false);
        var foamMat = new Material(GetTracerMaterial());
        foamMat.SetColor("_BaseColor", new Color(.78f, .82f, .85f, 1f));
        foamMat.SetColor("_EmissionColor", new Color(.22f, .25f, .28f, 1f));
        foamMat.SetFloat("_Smoothness", .35f);
        for (int i = 0; i < 3; i++)
        {
            var band = BeachBox(beachRoot, new Vector3(-12f + i * 2f, .02f, 19.2f + i * 2.4f), new Vector3(36f, .03f, .32f - i * .06f), foamMat, false);
            foamBands.Add(band);
        }

        // 3. Foreground-Left damaged jagged red-brick cover wall
        BuildBrickCoverWall();

        // 4. Midground-Right weathered concrete pillbox / bunker
        BuildConcreteBunker();

        // 5. Foreground-Right sandbagged MG pit with tripod machine gun
        BuildSandbagMgPit();

        // 6. Czech hedgehogs, barbed wire posts, loose bricks & wet rocks
        BuildObstaclesAndDebris();

        // 7. Burning wreck glow on the left waterline (under main smoke column)
        var wreck = BeachBox(beachRoot, new Vector3(-5.2f, .25f, 17.8f), new Vector3(2.8f, .55f, 1.4f), rustMat, true);
        wreck.localRotation = Quaternion.Euler(4f, 22f, -6f);
        var glow = BeachBox(beachRoot, new Vector3(-4.9f, .38f, 17.4f), Vector3.one * .48f, GetTracerMaterial(), false, PrimitiveType.Sphere);
        var glowMat = new Material(GetTracerMaterial());
        glowMat.SetColor("_BaseColor", new Color(1f, .46f, .12f, 1f));
        glowMat.SetColor("_EmissionColor", new Color(3.6f, 1.25f, .22f, 1f));
        glow.GetComponent<MeshRenderer>().sharedMaterial = glowMat;

        wreckFireLight = new GameObject("Wreck Fire Light").AddComponent<Light>();
        wreckFireLight.transform.SetParent(beachRoot, false);
        wreckFireLight.transform.position = new Vector3(-4.9f, 1.15f, 17.0f);
        wreckFireLight.range = 8.5f;
        wreckFireLight.intensity = 3.6f;
        wreckFireLight.color = new Color(1f, .50f, .18f);
    }

    void BuildBrickCoverWall()
    {
        brickWallRoot = new GameObject("Damaged Brick Wall").transform;
        brickWallRoot.SetParent(beachRoot, false);
        brickWallRoot.position = new Vector3(-1.95f, 0f, -.25f);
        brickWallRoot.rotation = Quaternion.Euler(0f, 16f, 0f);

        // Stepped jagged wall silhouette (tall left, broken slope toward right so soldier peeks over)
        float[] columnHeights = { 2.08f, 1.98f, 1.78f, 1.46f, 1.12f, .84f, .64f };
        for (int i = 0; i < columnHeights.Length; i++)
        {
            float h = columnHeights[i];
            float x = -1.08f + i * .34f;
            BeachBox(brickWallRoot, new Vector3(x, h * .5f, 0f), new Vector3(.36f, h, .36f), brickMat, true);
            // Jagged protruding broken bricks on top edge
            if (i >= 1)
            {
                var chip = BeachBox(brickWallRoot, new Vector3(x + .05f, h + .04f, (i % 2 == 0 ? .04f : -.04f)), new Vector3(.22f, .09f, .14f), brickMat, true);
                chip.localRotation = Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(-14f, 14f), Random.Range(-8f, 8f));
            }
        }
        // Left return pillar for solid corner depth
        BeachBox(brickWallRoot, new Vector3(-1.18f, 1.05f, -.52f), new Vector3(.42f, 2.1f, .92f), brickMat, true);

        // Loose rubble bricks spilling along the base and into the wet beach mud
        var rng = new System.Random(42);
        for (int i = 0; i < 18; i++)
        {
            float bx = -1.5f + (float)rng.NextDouble() * 4.2f;
            float bz = .35f + (float)rng.NextDouble() * 5.2f;
            var brick = BeachBox(beachRoot, new Vector3(bx, .048f, bz), new Vector3(.22f, .09f, .11f), brickMat, true);
            brick.localRotation = Quaternion.Euler((float)(rng.NextDouble() * 14 - 7), (float)(rng.NextDouble() * 360), (float)(rng.NextDouble() * 10 - 5));
        }
    }

    void BuildConcreteBunker()
    {
        bunkerRoot = new GameObject("Concrete Bunker").transform;
        bunkerRoot.SetParent(beachRoot, false);
        bunkerRoot.position = new Vector3(4.25f, .05f, 14.0f);
        bunkerRoot.rotation = Quaternion.Euler(0f, -18f, 0f);

        // Main massive Atlantic-wall pillbox body (two rounded-look interlocking bays)
        BeachBox(bunkerRoot, new Vector3(-1.05f, 1.05f, 0f), new Vector3(4.6f, 2.1f, 3.8f), concreteMat, true);
        BeachBox(bunkerRoot, new Vector3(2.25f, 1.55f, .15f), new Vector3(3.6f, 3.1f, 4.1f), concreteMat, true);

        // Upper beveled roof overhangs
        BeachBox(bunkerRoot, new Vector3(-1.0f, 2.86f, 0f), new Vector3(4.85f, .88f, 4.0f), concreteMat, true);
        BeachBox(bunkerRoot, new Vector3(-.95f, 3.42f, 0f), new Vector3(4.25f, .42f, 3.45f), concreteMat, true);
        BeachBox(bunkerRoot, new Vector3(2.25f, 3.36f, .15f), new Vector3(3.9f, .62f, 4.35f), concreteMat, true);
        BeachBox(bunkerRoot, new Vector3(2.25f, 3.76f, .15f), new Vector3(3.3f, .34f, 3.75f), concreteMat, true);

        // Rounded corner pilasters for authentic Atlantic-wall concrete silhouette
        float[] px = { -3.32f, 1.2f, 4.0f };
        foreach (float cx in px)
            BeachBox(bunkerRoot, new Vector3(cx, 1.75f, -1.85f), new Vector3(.62f, 3.25f, .62f), concreteMat, true, PrimitiveType.Cylinder);

        // Deep dark recessed firing embrasure slit + warm amber interior glow
        var slitMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        slitMat.SetColor("_BaseColor", new Color(.06f, .05f, .05f, 1f));
        slitMat.SetFloat("_Smoothness", .1f);
        BeachBox(bunkerRoot, new Vector3(-1.05f, 2.22f, -1.78f), new Vector3(3.7f, .52f, .35f), slitMat, false);

        var amberMat = new Material(GetTracerMaterial());
        amberMat.SetColor("_BaseColor", new Color(.95f, .55f, .18f, 1f));
        amberMat.SetColor("_EmissionColor", new Color(1.8f, .78f, .22f, 1f));
        BeachBox(bunkerRoot, new Vector3(-.75f, 2.18f, -1.84f), new Vector3(1.9f, .32f, .08f), amberMat, false);

        var bunkerGlow = new GameObject("Bunker Slit Glow").AddComponent<Light>();
        bunkerGlow.transform.SetParent(bunkerRoot, false);
        bunkerGlow.transform.localPosition = new Vector3(-.85f, 2.15f, -2.55f);
        bunkerGlow.range = 6.5f;
        bunkerGlow.intensity = 4.2f;
        bunkerGlow.color = new Color(1f, .58f, .22f);

        // Embrasure gun barrel pointing out left toward beach
        var barrel = BeachBox(bunkerRoot, new Vector3(-2.3f, 2.22f, -2.25f), new Vector3(1.5f, .09f, .09f), rustMat, true);
        barrel.localRotation = Quaternion.Euler(0f, -18f, 0f);

        // Dark doorway alcove on the right face
        BeachBox(bunkerRoot, new Vector3(1.95f, 1.05f, -1.92f), new Vector3(1.05f, 2.0f, .24f), slitMat, false);

        // Two rooftop AA/MG gun mounts
        BuildMiniGunMount(bunkerRoot, new Vector3(-.95f, 3.68f, -.65f), 195f);
        BuildMiniGunMount(bunkerRoot, new Vector3(2.35f, 3.98f, -.6f), 205f);
    }

    void BuildMiniGunMount(Transform parent, Vector3 pos, float yaw)
    {
        var mount = new GameObject("Roof MG").transform;
        mount.SetParent(parent, false);
        mount.localPosition = pos;
        mount.localRotation = Quaternion.Euler(0f, yaw, 0f);
        BeachBox(mount, new Vector3(0, .14f, 0), new Vector3(.16f, .30f, .16f), rustMat, true);
        BeachBox(mount, new Vector3(0, .32f, .08f), new Vector3(.20f, .16f, .44f), rustMat, true);
        BeachBox(mount, new Vector3(0, .34f, .52f), new Vector3(.06f, .06f, .72f), rustMat, true);
    }

    void BuildSandbagMgPit()
    {
        var pit = new GameObject("Sandbag MG Pit").transform;
        pit.SetParent(beachRoot, false);
        pit.position = new Vector3(3.35f, 0f, 3.15f);
        pit.rotation = Quaternion.Euler(0f, -28f, 0f);

        // 4 curved tiers of burlap sandbags
        for (int tier = 0; tier < 4; tier++)
        {
            int count = 7;
            for (int i = 0; i < count; i++)
            {
                float t = (i / (float)(count - 1)) * 1.15f - .15f;
                float angle = t * Mathf.PI * .78f;
                float r = 1.25f + (tier % 2) * .04f;
                var pos = new Vector3(Mathf.Cos(angle) * r - .3f, .14f + tier * .24f, Mathf.Sin(angle) * -r * .75f);
                var bag = BeachBox(pit, pos, new Vector3(.66f, .27f, .40f), bagMat, true, PrimitiveType.Sphere);
                bag.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg + 90f, (tier % 2 == 0 ? 3f : -3f));
            }
        }

        // Tripod-mounted heavy MG on top of the right-foreground sandbags
        var mg = new GameObject("Pit MG").transform;
        mg.SetParent(pit, false);
        mg.localPosition = new Vector3(-.2f, 1.06f, -.45f);
        mg.localRotation = Quaternion.Euler(2f, -36f, 0f);
        BeachBox(mg, new Vector3(0, .12f, 0), new Vector3(.18f, .18f, .72f), rustMat, true);
        BeachBox(mg, new Vector3(0, .13f, .62f), new Vector3(.085f, .085f, .78f), rustMat, true);
        BeachBox(mg, new Vector3(.17f, .08f, .06f), new Vector3(.16f, .20f, .28f), rustMat, true);
        // Tripod legs
        BeachBox(mg, new Vector3(-.18f, -.16f, -.25f), new Vector3(.045f, .55f, .045f), rustMat, true).localRotation = Quaternion.Euler(-22f, 0f, -26f);
        BeachBox(mg, new Vector3(.18f, -.16f, -.25f), new Vector3(.045f, .55f, .045f), rustMat, true).localRotation = Quaternion.Euler(-22f, 0f, 26f);
        BeachBox(mg, new Vector3(0f, -.15f, .32f), new Vector3(.045f, .58f, .045f), rustMat, true).localRotation = Quaternion.Euler(28f, 0f, 0f);
    }

    void BuildObstaclesAndDebris()
    {
        // Authentic 3-crossed Czech hedgehogs
        Vector3[] hogs =
        {
            new Vector3(-2.35f, .56f, 7.6f),
            new Vector3(-.85f, .52f, 9.8f),
            new Vector3(1.45f, .54f, 10.6f),
            new Vector3(-1.8f, .44f, 14.8f),
            new Vector3(-.25f, .42f, 16.0f),
        };
        float[] scales = { 1.05f, .92f, .96f, .76f, .70f };
        for (int i = 0; i < hogs.Length; i++)
        {
            var hog = new GameObject("Czech Hedgehog " + i).transform;
            hog.SetParent(beachRoot, false);
            hog.position = hogs[i];
            hog.rotation = Quaternion.Euler(0f, i * 37f + 15f, 0f);
            hog.localScale = Vector3.one * scales[i];
            BeachBox(hog, Vector3.zero, new Vector3(.13f, 1.95f, .13f), rustMat, true).localRotation = Quaternion.Euler(35f, 0f, 45f);
            BeachBox(hog, Vector3.zero, new Vector3(.13f, 1.95f, .13f), rustMat, true).localRotation = Quaternion.Euler(-35f, 0f, -45f);
            BeachBox(hog, Vector3.zero, new Vector3(.13f, 1.95f, .13f), rustMat, true).localRotation = Quaternion.Euler(45f, 90f, 0f);
        }

        // Angled barbed-wire stakes on the right midground
        Vector3[] posts =
        {
            new Vector3(1.65f, .62f, 7.2f),
            new Vector3(2.85f, .62f, 7.8f),
            new Vector3(4.15f, .60f, 8.2f),
        };
        for (int i = 0; i < posts.Length; i++)
        {
            var post = BeachBox(beachRoot, posts[i], new Vector3(.08f, 1.38f, .08f), rustMat, true);
            post.localRotation = Quaternion.Euler(12f * (i % 2 == 0 ? 1 : -1), i * 18f, -10f);
            if (i < posts.Length - 1)
            {
                Vector3 a = posts[i], b = posts[i + 1];
                Vector3 mid = (a + b) * .5f;
                float len = Vector3.Distance(a, b);
                for (int w = 0; w < 2; w++)
                {
                    var wire = BeachBox(beachRoot, new Vector3(mid.x, mid.y + .18f - w * .34f, mid.z), new Vector3(len, .022f, .022f), rustMat, false);
                    wire.LookAt(b + Vector3.up * (.18f - w * .34f));
                    wire.Rotate(0f, 90f, 0f);
                }
            }
        }

        // Dark wet beach rocks & shell-crater chunks
        var rng = new System.Random(108);
        for (int i = 0; i < 16; i++)
        {
            float rx = -3.2f + (float)rng.NextDouble() * 7.4f;
            float rz = 1.6f + (float)rng.NextDouble() * 11.2f;
            float sx = .18f + (float)rng.NextDouble() * .34f;
            var rock = BeachBox(beachRoot, new Vector3(rx, sx * .26f, rz), new Vector3(sx, sx * .62f, sx * .85f), concreteMat, true, PrimitiveType.Sphere);
            rock.localRotation = Quaternion.Euler((float)(rng.NextDouble() * 20), (float)(rng.NextDouble() * 360), (float)(rng.NextDouble() * 20));
        }
    }

    void UpdateBeachDiorama()
    {
        for (int i = 0; i < foamBands.Count; i++)
        {
            var f = foamBands[i];
            if (f == null) continue;
            var p = f.localPosition;
            p.z = 19.2f + i * 2.4f + Mathf.Sin(Time.time * .9f + i * 1.6f) * .45f;
            f.localPosition = p;
        }
        if (wreckFireLight != null)
            wreckFireLight.intensity = 3.2f + Mathf.Sin(Time.time * 7.3f) * .6f + Mathf.Sin(Time.time * 13.1f) * .35f;
        if (distantShip != null)
        {
            float dx = Mathf.Repeat(Time.time * .24f + 4f, 44f) - 24f;
            distantShip.position = new Vector3(dx, .16f + Mathf.Sin(Time.time * .8f + 1.5f) * .06f, 48f);
        }
    }
}
