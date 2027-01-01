using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class DontBite
{
    Transform beachRoot, bunkerRoot, brickWallRoot;
    Transform distantShip, thirdShip;
    readonly Transform[] wreckFlames = new Transform[5];
    Light wreckFireLight;
    Material brickMat, concreteMat, sandMudMat, rustMat, bagMat, woodMat, seaMat, puddleMat, scorchMat, brassMat;

    // Mirrors Tools/build-beach-props.cjs beachHeightAt() so every prop & AI sits flush on the undulating sand!
    public static float GetBeachHeight(float ux, float uz)
    {
        float h = 0f;
        if (uz > 14f) h -= Mathf.Pow((uz - 14f) * .14f, 1.45f) * .32f;
        float bdx = ux - 5.3f, bdz = uz - 15f;
        h += .24f * Mathf.Exp(-(bdx * bdx / 42f + bdz * bdz / 34f));
        float playMask = Mathf.Clamp01((Mathf.Sqrt(ux * ux + (uz - 5f) * (uz - 5f)) - 6f) / 8f);
        h += (Mathf.Sin(ux * .14f) * Mathf.Cos(uz * .16f) * .22f + Mathf.Sin(ux * .33f + uz * .21f) * .08f) * playMask;
        float flank = Mathf.Max(0f, (Mathf.Abs(ux) - 20f) / 28f);
        h += flank * flank * (2.6f + Mathf.Sin(uz * .11f + ux * .07f) * 1.1f) * (uz < 19f ? 1f : .25f);
        if (uz < -9f)
        {
            float rb = (-9f - uz) / 10f;
            h += rb * rb * 2.2f;
        }
        float[,] craters =
        {
            { -.55f, 5.2f, 2.25f, .18f },
            { 1.95f, 2.7f, 1.55f, .15f },
            { -1.75f, 10.6f, 2.35f, .17f },
            { .75f, 1.5f, 1.05f, .12f },
            { -9.5f, 9.2f, 2.8f, .24f },
            { 12.4f, 8.8f, 2.6f, .22f },
            { -18.0f, 4.5f, 3.2f, .25f },
            { 21.0f, 11.2f, 2.9f, .24f }
        };
        for (int i = 0; i < craters.GetLength(0); i++)
        {
            float cx = craters[i, 0], cz = craters[i, 1], cr = craters[i, 2], cd = craters[i, 3];
            float d2 = (ux - cx) * (ux - cx) + (uz - cz) * (uz - cz);
            if (d2 < cr * cr * 2.5f)
            {
                float r = Mathf.Sqrt(d2) / cr;
                float bowl = -cd * Mathf.Exp(-r * r * 2.2f);
                float rim = cd * .22f * Mathf.Exp(-(r - 1.08f) * (r - 1.08f) * 6.5f);
                h += bowl + rim;
            }
        }
        if (ux > -3.8f && ux < 2.0f && uz > -2.8f && uz < 1.2f)
        {
            float ex = Mathf.Min(1f, Mathf.Min(ux + 3.8f, 2.0f - ux) / .8f);
            float ez = Mathf.Min(1f, Mathf.Min(uz + 2.8f, 1.2f - uz) / .8f);
            h *= (1f - Mathf.Max(0f, ex * ez));
        }
        return h;
    }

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

    Mesh BuildSubdividedPlane(float width, float depth, int segX, int segZ)
    {
        var verts = new Vector3[(segX + 1) * (segZ + 1)];
        var uvs = new Vector2[verts.Length];
        var tris = new int[segX * segZ * 6];
        int vi = 0, ti = 0;
        for (int z = 0; z <= segZ; z++)
        {
            float tz = z / (float)segZ;
            for (int x = 0; x <= segX; x++)
            {
                float tx = x / (float)segX;
                verts[vi] = new Vector3((tx - .5f) * width, 0f, (tz - .5f) * depth);
                uvs[vi] = new Vector2(tx, tz);
                vi++;
            }
        }
        for (int z = 0; z < segZ; z++)
        {
            for (int x = 0; x < segX; x++)
            {
                int a = z * (segX + 1) + x;
                int b = a + 1;
                int c = a + (segX + 1);
                int d = c + 1;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
            }
        }
        var m = new Mesh { name = "OceanGrid", indexFormat = verts.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.vertices = verts;
        m.uv = uvs;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    void BuildBeachDiorama()
    {
        var oldTrench = GameObject.Find("Static trench");
        if (oldTrench != null) oldTrench.SetActive(false);

        beachRoot = new GameObject("Normandy Beachfront").transform;
        beachRoot.SetParent(transform, false);

        brickMat = LoadPbrMat("brick", new Color(1.22f, 1.04f, .96f), new Vector2(1.4f, 1.2f), 1.15f, .88f);
        concreteMat = LoadPbrMat("concrete", new Color(1.18f, 1.20f, 1.23f), new Vector2(2.2f, 1.3f), 1.08f, .82f);
        sandMudMat = LoadPbrMat("sandmud", new Color(1.16f, 1.12f, 1.06f), new Vector2(1f, 1f), .85f, .88f);
        rustMat = LoadPbrMat("rust", new Color(1.22f, 1.15f, 1.08f), new Vector2(1.5f, 1.5f), .90f, .90f);
        bagMat = LoadPbrMat("weave", new Color(1.02f, .98f, .88f), new Vector2(1.2f, 1.0f), .45f, .72f);
        woodMat = LoadPbrMat("wood", new Color(1.14f, 1.05f, .92f), new Vector2(1.0f, 1.0f), .75f, .80f);

        scorchMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        scorchMat.SetColor("_BaseColor", new Color(.08f, .07f, .07f, 1f));
        scorchMat.SetFloat("_Smoothness", .08f);

        brassMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        brassMat.SetColor("_BaseColor", new Color(.88f, .68f, .28f, 1f));
        brassMat.SetFloat("_Metallic", .88f);
        brassMat.SetFloat("_Smoothness", .72f);

        // 1. Vast sculpted 150m x 82m Normandy beach terrain (craters, dunes, flanking cliffs, shoreline slope!)
        var terrain = LoadModel("BeachTerrain", beachRoot);
        terrain.name = "Beach Terrain";
        foreach (var r in terrain.GetComponentsInChildren<MeshRenderer>())
        {
            r.sharedMaterial = sandMudMat;
            r.SetPropertyBlock(null);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
        }

        // 2. Real animated 3D ocean waves (Front/Ocean shader: Fresnel sky reflection, multi-directional swells, shoreline surf foam!)
        var oceanShader = Resources.Load<Shader>("Front/Ocean");
        if (oceanShader != null)
        {
            seaMat = new Material(oceanShader);
            seaMat.SetColor("_DeepColor", new Color(.06f, .21f, .36f, 1f));
            seaMat.SetColor("_ShallowColor", new Color(.16f, .37f, .49f, 1f));
            seaMat.SetColor("_SkyColor", new Color(.69f, .69f, .68f, 1f));
            seaMat.SetColor("_FoamColor", new Color(.90f, .94f, .97f, 1f));
            seaMat.SetFloat("_WaveHeight", .30f);
            seaMat.SetFloat("_ShoreZ", 18.2f);
            seaMat.SetFloat("_IsPuddle", 0f);

            var oceanGo = new GameObject("Animated Ocean", typeof(MeshFilter), typeof(MeshRenderer));
            oceanGo.transform.SetParent(beachRoot, false);
            oceanGo.transform.localPosition = new Vector3(0f, -.22f, 62f);
            oceanGo.GetComponent<MeshFilter>().sharedMesh = BuildSubdividedPlane(220f, 92f, 76, 52);
            var or = oceanGo.GetComponent<MeshRenderer>();
            or.sharedMaterial = seaMat;
            or.shadowCastingMode = ShadowCastingMode.Off;
            or.receiveShadows = false;

            // Small localized rainwater pools tucked STRICTLY inside the 3 foreground shell craters (zero giant lake, zero square edge!)
            puddleMat = new Material(oceanShader);
            puddleMat.SetColor("_SkyColor", new Color(.44f, .43f, .40f, 1f));
            puddleMat.SetFloat("_WaveHeight", .008f);
            puddleMat.SetFloat("_IsPuddle", 1f);

            (float x, float z, float w, float d, float yOff)[] pools =
            {
                (-.55f, 5.2f, 3.6f, 3.6f, -.058f),
                (1.95f, 2.7f, 2.6f, 2.6f, -.052f),
                (-1.75f, 10.6f, 3.8f, 3.8f, -.058f)
            };
            for (int i = 0; i < pools.Length; i++)
            {
                var p = pools[i];
                var pGo = new GameObject("Crater Puddle " + i, typeof(MeshFilter), typeof(MeshRenderer));
                pGo.transform.SetParent(beachRoot, false);
                pGo.transform.localPosition = new Vector3(p.x, p.yOff, p.z);
                pGo.GetComponent<MeshFilter>().sharedMesh = BuildSubdividedPlane(p.w, p.d, 8, 8);
                var pr = pGo.GetComponent<MeshRenderer>();
                pr.sharedMaterial = puddleMat;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
        }
        else
        {
            seaMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            seaMat.SetColor("_BaseColor", new Color(.14f, .30f, .44f, 1f));
            seaMat.SetFloat("_Metallic", .3f);
            seaMat.SetFloat("_Smoothness", .85f);
            BeachBox(beachRoot, new Vector3(0f, -.24f, 62f), new Vector3(220f, .28f, 92f), seaMat, false);
        }

        // 3. Expanded foreground damaged red-brick cover wall for player movement
        BuildBrickCoverWall();

        // 4. Midground-right weathered concrete pillbox / bunker (now with bolted armored ball mantlet!)
        BuildConcreteBunker();

        // 5. Dedicated cover fortifications for all 3 combat enemies (zero gaps!)
        BuildEnemyFortifications();

        // 6. Foreground-right compact sandbagged MG pit with seated tripod heavy MG & gun shield
        BuildSandbagMgPit();

        // 7. Sharp angular rocks, I-beam Czech hedgehogs, tangled concertina wire & expanded coast!
        BuildObstaclesAndDebris();
        BuildExpandedNormandyCoast();

        // 8. Half-sunk burning Higgins landing craft wreck with 5 visible layered flickering flame tongues!
        float wy = GetBeachHeight(-5.8f, 18.2f);
        var wreck = LoadModel("HigginsBoat", beachRoot);
        wreck.name = "Burning Wreck";
        wreck.position = new Vector3(-5.8f, wy - .22f, 18.2f);
        wreck.rotation = Quaternion.Euler(8f, 206f, -14f);
        wreck.localScale = Vector3.one * .82f;
        var flameMat = MakeFireAddMat(new Color(1f, .56f, .14f, 1f), 3.6f, 3f);
        (Vector3 off, Vector2 scale)[] flameSpecs =
        {
            (new Vector3(-5.55f, wy + 1.25f, 17.6f), new Vector2(2.2f, 2.8f)),
            (new Vector3(-5.05f, wy + 1.05f, 18.0f), new Vector2(1.7f, 2.3f)),
            (new Vector3(-6.10f, wy + 1.10f, 17.9f), new Vector2(1.6f, 2.1f)),
            (new Vector3(-5.40f, wy + 1.55f, 17.75f), new Vector2(1.3f, 2.0f)),
            (new Vector3(-5.75f, wy + 1.35f, 17.35f), new Vector2(1.4f, 1.9f))
        };
        for (int i = 0; i < flameSpecs.Length; i++)
        {
            var fl = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
            Destroy(fl.GetComponent<Collider>());
            fl.name = "WreckFlame_" + i;
            fl.SetParent(beachRoot, false);
            fl.position = flameSpecs[i].off;
            fl.localScale = new Vector3(flameSpecs[i].scale.x, flameSpecs[i].scale.y, 1f);
            var gr = fl.GetComponent<MeshRenderer>();
            gr.sharedMaterial = flameMat;
            gr.shadowCastingMode = ShadowCastingMode.Off;
            gr.receiveShadows = false;
            wreckFlames[i] = fl;
        }

        wreckFireLight = new GameObject("Wreck Fire Light").AddComponent<Light>();
        wreckFireLight.transform.SetParent(beachRoot, false);
        wreckFireLight.transform.position = new Vector3(-5.5f, wy + 1.65f, 17.2f);
        wreckFireLight.range = 8.5f;
        wreckFireLight.intensity = 3.8f;
        wreckFireLight.color = new Color(1f, .55f, .20f);

        // Subtle neutral bounce light behind the player's brick wall (keeps uniform detail clear without orange wash)
        var coverWarm = new GameObject("Cover Warm Bounce").AddComponent<Light>();
        coverWarm.transform.SetParent(beachRoot, false);
        coverWarm.transform.position = new Vector3(-1.5f, 1.65f, -2.9f);
        coverWarm.range = 6.5f;
        coverWarm.intensity = 2.6f;
        coverWarm.color = new Color(.96f, .90f, .82f);

        // Subtle contact AO grounding strips beneath primary cover walls
        var aoMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        aoMat.SetColor("_BaseColor", new Color(.06f, .05f, .04f, 1f));
        aoMat.SetFloat("_Smoothness", .06f);
        BeachBox(beachRoot, new Vector3(-1.05f, GetBeachHeight(-1.05f, -.25f) + .006f, -.25f), new Vector3(5.35f, .012f, .92f), aoMat, false);
        BeachBox(beachRoot, new Vector3(1.55f, GetBeachHeight(1.55f, 11.35f) + .006f, 11.35f), new Vector3(2.35f, .012f, .95f), aoMat, false);
        BeachBox(beachRoot, new Vector3(-.75f, GetBeachHeight(-.75f, 9.20f) + .006f, 9.20f), new Vector3(3.15f, .012f, 1.15f), aoMat, false);
        BeachBox(beachRoot, new Vector3(-3.05f, GetBeachHeight(-3.05f, 7.45f) + .006f, 7.45f), new Vector3(2.65f, .012f, .95f), aoMat, false);
    }

    void BuildBrickCoverWall()
    {
        brickWallRoot = LoadModel("BrickWall", beachRoot);
        brickWallRoot.name = "Damaged Brick Wall";
        brickWallRoot.position = new Vector3(-1.05f, 0f, -.25f);

        var rngShell = new System.Random(77);
        for (int i = 0; i < 14; i++)
        {
            float sx = -2.1f + (float)rngShell.NextDouble() * 3.8f;
            float sz = -.38f - (float)rngShell.NextDouble() * .48f;
            var shell = BeachBox(brickWallRoot, new Vector3(sx, .016f, sz), new Vector3(.024f, .055f, .024f), brassMat, false, PrimitiveType.Cylinder);
            shell.localRotation = Quaternion.Euler(90f, (float)(rngShell.NextDouble() * 360f), 0f);
        }
    }

    void BuildConcreteBunker()
    {
        bunkerRoot = LoadModel("Bunker", beachRoot);
        bunkerRoot.name = "Concrete Bunker";
        bunkerRoot.position = new Vector3(5.35f, GetBeachHeight(5.35f, 15.0f) - .06f, 15.0f);
        bunkerRoot.rotation = Quaternion.Euler(0f, -10f, 0f);

        var bunkerGlow = new GameObject("Bunker Slit Glow").AddComponent<Light>();
        bunkerGlow.transform.SetParent(bunkerRoot, false);
        bunkerGlow.transform.localPosition = new Vector3(-.65f, 2.15f, -2.05f);
        bunkerGlow.range = 5.5f;
        bunkerGlow.intensity = 3.8f;
        bunkerGlow.color = new Color(1f, .58f, .22f);

        BeachBox(bunkerRoot, new Vector3(-1.05f, 2.66f, -1.94f), new Vector3(3.0f, .22f, .03f), scorchMat, false);
    }

    void BuildEnemyFortifications()
    {
        // Enemy 0 Cover (Right — concrete wing wall + tightly packed compact sandbag lip!)
        var rightCover = new GameObject("Enemy Bunker Wing").transform;
        rightCover.SetParent(beachRoot, false);
        rightCover.position = new Vector3(1.55f, GetBeachHeight(1.55f, 11.35f) - .02f, 11.35f);
        BeachBox(rightCover, new Vector3(0f, .46f, 0f), new Vector3(1.98f, .92f, .44f), concreteMat, true);
        var wingBags = LoadModel("SandbagNest", rightCover);
        wingBags.localPosition = new Vector3(-.05f, .86f, 0f);
        wingBags.localScale = new Vector3(.74f, .50f, .76f);

        // Enemy 1 Cover (Center — compact zero-gap 5-tier sandbag fighting nest + ammo crate)
        var midNest = LoadModel("SandbagNest", beachRoot);
        midNest.name = "Enemy Sandbag Nest";
        midNest.position = new Vector3(-.75f, GetBeachHeight(-.75f, 9.20f) - .03f, 9.20f);

        // Enemy 2 Cover (Left-Midground — jagged red-brick wall + seated sandbags)
        var leftBrick = LoadModel("EnemyBrick", beachRoot);
        leftBrick.name = "Enemy Brick Cover";
        leftBrick.position = new Vector3(-3.05f, GetBeachHeight(-3.05f, 7.45f) - .03f, 7.45f);
    }

    void BuildSandbagMgPit()
    {
        var pit = LoadModel("MgPit", beachRoot);
        pit.name = "Sandbag MG Pit";
        pit.position = new Vector3(3.85f, GetBeachHeight(3.85f, 3.25f) - .04f, 3.25f);
        pit.rotation = Quaternion.Euler(0f, -32f, 0f);
    }

    void BuildObstaclesAndDebris()
    {
        Vector3[] hogs =
        {
            new Vector3(-4.4f, 0f, 10.6f),
            new Vector3(.65f, 0f, 13.8f),
            new Vector3(2.85f, 0f, 7.6f),
            new Vector3(-2.1f, 0f, 15.2f),
            new Vector3(-.15f, 0f, 16.4f),
        };
        float[] scales = { 1.0f, .86f, .92f, .74f, .68f };
        for (int i = 0; i < hogs.Length; i++)
        {
            var hog = LoadModel("Hedgehog", beachRoot);
            hog.name = "Czech Hedgehog " + i;
            float hy = GetBeachHeight(hogs[i].x, hogs[i].z);
            hog.position = new Vector3(hogs[i].x, hy + .52f * scales[i], hogs[i].z);
            hog.rotation = Quaternion.Euler(0f, i * 37f + 15f, 0f);
            hog.localScale = Vector3.one * scales[i];
        }

        // Tangled 3-coil concertina barbed wire + buried X-frame pickets
        var wire = LoadModel("BarbedWire", beachRoot);
        wire.name = "Concertina Wire";
        wire.position = new Vector3(3.85f, GetBeachHeight(3.85f, 6.95f) - .02f, 6.95f);
        wire.rotation = Quaternion.Euler(0f, 22f, 0f);

        // Sharp angular fractured rocks (keep AI skirmish lanes & player sightline clear!)
        var rng = new System.Random(108);
        for (int i = 0; i < 24; i++)
        {
            float rx = -14f + (float)rng.NextDouble() * 28f;
            float rz = 1.4f + (float)rng.NextDouble() * 14.5f;
            if (Mathf.Abs(rx + 1.05f) < 1.4f && rz < 2.6f) continue;
            if (Mathf.Abs(rx - 13f) < 3f || Mathf.Abs(rx + 13f) < 3f) continue;
            float sx = .20f + (float)rng.NextDouble() * .40f;
            float ry = GetBeachHeight(rx, rz);
            var rock = LoadModel((i % 2 == 0) ? "RockA" : "RockB", beachRoot);
            rock.name = "SharpRock " + i;
            rock.position = new Vector3(rx, ry + sx * .14f, rz);
            rock.localScale = new Vector3(sx, sx * (.72f + (float)rng.NextDouble() * .42f), sx * (.78f + (float)rng.NextDouble() * .35f));
            rock.rotation = Quaternion.Euler((float)(rng.NextDouble() * 18 - 9), (float)(rng.NextDouble() * 360), (float)(rng.NextDouble() * 18 - 9));
        }
    }

    // Expands Normandy coast far left & right for exploration & Free-Cam spectator battle!
    void BuildExpandedNormandyCoast()
    {
        var coastRoot = new GameObject("Expanded Coastline").transform;
        coastRoot.SetParent(beachRoot, false);

        // Beached LCVP Higgins landing craft along the surf line
        (Vector3 pos, float yaw, float scale)[] boats =
        {
            new (new Vector3(-16.5f, 0f, 19.5f), 192f, 1.05f),
            new (new Vector3(-31.5f, 0f, 20.8f), 168f, 1.0f),
            new (new Vector3(19.5f, 0f, 20.2f), 174f, 1.05f),
            new (new Vector3(36.0f, 0f, 21.5f), 198f, 1.0f)
        };
        for (int i = 0; i < boats.Length; i++)
        {
            var b = LoadModel("HigginsBoat", coastRoot);
            b.name = "Higgins Landing Craft " + i;
            float y = GetBeachHeight(boats[i].pos.x, boats[i].pos.z);
            b.position = new Vector3(boats[i].pos.x, y - .12f, boats[i].pos.z);
            b.rotation = Quaternion.Euler(2.5f, boats[i].yaw, i % 2 == 0 ? 3f : -2.5f);
            b.localScale = Vector3.one * boats[i].scale;
        }

        // Flanking Atlantic-Wall concrete bunkers far down the beach
        (float x, float z, float yaw)[] extraBunkers =
        {
            (-24.5f, 14.5f, 18f),
            (28.0f, 13.8f, -24f),
            (-42.0f, 11.2f, 32f)
        };
        foreach (var (bx, bz, yaw) in extraBunkers)
        {
            var bk = LoadModel("Bunker", coastRoot);
            bk.name = "Flanking Bunker";
            bk.position = new Vector3(bx, GetBeachHeight(bx, bz) - .18f, bz);
            bk.rotation = Quaternion.Euler(0f, yaw, 0f);
            bk.localScale = Vector3.one * .92f;
        }

        // Extra ruined brick walls, sandbag nests, MG pits, wire & hedgehogs spanning X[-44, +44]
        float[] hogXs = { -36f, -29f, -21f, -13.5f, -9.2f, 9.8f, 14.2f, 23.0f, 31.5f, 40.0f };
        for (int i = 0; i < hogXs.Length; i++)
        {
            float hz = 11.5f + (i % 3) * 2.4f;
            var h = LoadModel("Hedgehog", coastRoot);
            h.position = new Vector3(hogXs[i], GetBeachHeight(hogXs[i], hz) + .48f, hz);
            h.rotation = Quaternion.Euler(0f, i * 47f, 0f);
            h.localScale = Vector3.one * (.86f + (i % 3) * .12f);
        }

        float[] wireXs = { -20f, -11.5f, -7.2f, 11.5f, 16.5f, 24.5f };
        for (int i = 0; i < wireXs.Length; i++)
        {
            float wz = 7.4f + (i % 2) * 3.1f;
            var w = LoadModel("BarbedWire", coastRoot);
            w.position = new Vector3(wireXs[i], GetBeachHeight(wireXs[i], wz) - .02f, wz);
            w.rotation = Quaternion.Euler(0f, -18f + i * 11f, 0f);
        }

        // Paired opposing covers along the beach so every Allied & Axis skirmish soldier fights face-to-face!
        (float x, float z, float yaw, string model)[] extraCovers =
        {
            (-14.5f, 2.1f, 16f, "EnemyBrick"),    // Pair A Ally cover
            (-11.2f, 10.6f, 196f, "SandbagNest"), // Pair A Axis cover
            (-21.0f, 3.6f, 344f, "SandbagNest"),  // Pair B Ally cover (faces West Bunker Axis!)
            (13.0f, 2.5f, 22f, "EnemyBrick"),     // Pair C Ally cover
            (17.5f, 9.8f, 22f, "MgPit"),          // Pair C Axis cover (sandbags face inland toward Ally!)
            (22.5f, 2.2f, 4f, "EnemyBrick"),      // Pair D Ally cover
            (23.0f, 10.6f, 184f, "SandbagNest")   // Pair D Axis cover (replaces lone East sandbag!)
        };
        foreach (var (cx, cz, yaw, model) in extraCovers)
        {
            var c = LoadModel(model, coastRoot);
            c.position = new Vector3(cx, GetBeachHeight(cx, cz) - .03f, cz);
            c.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        // Large dramatic cliff/beach boulders flanking the outer dunes (keep Pair D sightline clear!)
        var rng = new System.Random(2026);
        for (int i = 0; i < 34; i++)
        {
            float rx = (i % 2 == 0 ? -1f : 1f) * (16f + (float)rng.NextDouble() * 44f);
            float rz = -4f + (float)rng.NextDouble() * 20f;
            if (Mathf.Abs(rx - 22.8f) < 4.5f && rz > .5f && rz < 12.5f) continue;
            if (Mathf.Abs(rx + 22.5f) < 4.5f && rz > 2f && rz < 15.5f) continue;
            float sx = .65f + (float)rng.NextDouble() * 1.9f;
            var rock = LoadModel(i % 2 == 0 ? "RockA" : "RockB", coastRoot);
            rock.position = new Vector3(rx, GetBeachHeight(rx, rz) + sx * .10f, rz);
            rock.localScale = new Vector3(sx, sx * (.68f + (float)rng.NextDouble() * .5f), sx * (.8f + (float)rng.NextDouble() * .4f));
            rock.rotation = Quaternion.Euler((float)(rng.NextDouble() * 20 - 10), (float)(rng.NextDouble() * 360), (float)(rng.NextDouble() * 20 - 10));
        }
    }

    void UpdateBeachDiorama()
    {
        if (cam != null)
        {
            for (int i = 0; i < wreckFlames.Length; i++)
            {
                if (wreckFlames[i] == null) continue;
                wreckFlames[i].rotation = cam.transform.rotation;
                float pulse = 1f + Mathf.Sin(Time.time * (9f + i * 2.1f) + i) * .12f;
                float baseW = i == 0 ? 2.2f : (i < 3 ? 1.65f : 1.35f);
                float baseH = i == 0 ? 2.8f : (i < 3 ? 2.2f : 1.95f);
                wreckFlames[i].localScale = new Vector3(baseW * (2f - pulse) * .5f + baseW * .5f, baseH * pulse, 1f);
            }
        }
        if (wreckFireLight != null)
            wreckFireLight.intensity = 3.6f + Mathf.Sin(Time.time * 5.5f) * .45f + Mathf.Sin(Time.time * 10.3f) * .25f;
        if (distantShip != null)
        {
            float dx = Mathf.Repeat(Time.time * .24f + 4f, 68f) - 34f;
            ApplyShipBuoyancy(distantShip, dx, -.05f, 52f, 0f, 3.6f, 1.1f, .65f);
        }
        if (thirdShip != null)
        {
            float tx = 44f - Mathf.Repeat(Time.time * .19f + 12f, 88f);
            ApplyShipBuoyancy(thirdShip, tx, -.04f, 64f, 180f, 3.0f, 0.95f, .58f);
        }
    }

    // Mirrors Ocean.shader swell frequencies so destroyers heave, pitch & roll realistically with the visible waves.
    static float SampleOceanSwell(float x, float z, float t)
    {
        float h = Mathf.Sin(x * 0.18f + z * 0.42f + t * 1.45f) * 0.46f;
        h += Mathf.Sin(x * -0.31f + z * 0.27f + t * 1.15f + 1.4f) * 0.28f;
        h += Mathf.Sin(x * 0.55f + z * 0.19f - t * 1.85f + 2.8f) * 0.16f;
        return h * 0.30f;
    }

    static void ApplyShipBuoyancy(Transform ship, float x, float baseY, float z, float baseYaw, float halfLen, float halfBeam, float weight)
    {
        float t = Time.time;
        float hBow = SampleOceanSwell(x + halfLen, z, t);
        float hStern = SampleOceanSwell(x - halfLen, z, t);
        float hPort = SampleOceanSwell(x, z + halfBeam, t);
        float hStar = SampleOceanSwell(x, z - halfBeam, t);

        float avgHeave = (hBow + hStern + hPort + hStar) * 0.25f * weight;
        float pitchDeg = Mathf.Clamp(Mathf.Atan2((hBow - hStern) * weight, halfLen * 2f) * Mathf.Rad2Deg * 1.35f, -2.4f, 2.4f);
        float rollDeg = Mathf.Clamp(Mathf.Atan2((hPort - hStar) * weight, halfBeam * 2f) * Mathf.Rad2Deg * 0.85f, -2.0f, 2.0f);

        ship.position = new Vector3(x, baseY + avgHeave, z);
        ship.rotation = Quaternion.Euler(rollDeg, baseYaw, pitchDeg);
    }
}
