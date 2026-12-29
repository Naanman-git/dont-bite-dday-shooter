using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public partial class DontBite
{
    [SerializeField] Transform[] plume = new Transform[26];
    readonly Transform[] embers = new Transform[14];
    readonly Transform[] shipSmoke = new Transform[8];
    Transform warship, shipWakeA, shipWakeB;
    Light burstLight;
    Material tracerMat, emberMat, smokeMat;
    Volume sceneVolume;
    Vignette sceneVignette;
    float baseVignette = .20f;

    Material GetTracerMaterial()
    {
        if (tracerMat != null) return tracerMat;
        var asset = Resources.Load<Material>("Front/TracerEmissive");
        if (asset != null)
        {
            tracerMat = new Material(asset);
        }
        else
        {
            tracerMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            tracerMat.SetColor("_BaseColor", new Color(1f, .85f, .5f, 1f));
            tracerMat.EnableKeyword("_EMISSION");
            tracerMat.SetColor("_EmissionColor", new Color(2.8f, 1.9f, .85f, 1f));
        }
        return tracerMat;
    }

    void AddAtmosphere()
    {
        var cameraData = cam.GetUniversalAdditionalCameraData();
        cameraData.renderPostProcessing = true;

        // Reuse the existing scene Global Volume so two volumes never compete.
        sceneVolume = FindAnyObjectByType<Volume>();
        if (sceneVolume == null)
        {
            sceneVolume = new GameObject("Global Volume").AddComponent<Volume>();
            sceneVolume.isGlobal = true;
            sceneVolume.priority = 0;
        }
        var profile = sceneVolume.profile;
        if (!profile.TryGet(out Tonemapping tone)) tone = profile.Add<Tonemapping>();
        tone.active = true;
        tone.mode.Override(TonemappingMode.ACES);

        if (!profile.TryGet(out ColorAdjustments color)) color = profile.Add<ColorAdjustments>();
        color.active = true;
        color.saturation.Override(-14f);
        color.contrast.Override(14f);
        color.postExposure.Override(.06f);
        color.colorFilter.Override(new Color(.93f, .96f, 1.0f));

        if (!profile.TryGet(out sceneVignette)) sceneVignette = profile.Add<Vignette>();
        sceneVignette.active = true;
        sceneVignette.color.Override(Color.black);
        sceneVignette.intensity.Override(baseVignette);
        sceneVignette.smoothness.Override(.58f);

        if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>();
        bloom.active = true;
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(.16f);
        bloom.scatter.Override(.55f);
        bloom.highQualityFiltering.Override(false);

        burstLight = flash.gameObject.AddComponent<Light>();
        burstLight.range = 2.8f;
        burstLight.intensity = 4.6f;
        burstLight.color = new Color(1f, .58f, .2f);

        var smokeShader = Resources.Load<Shader>("Front/Smoke");
        smokeMat = new Material(smokeShader);
        for (int i = 0; i < plume.Length; i++)
        {
            var puff = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(puff.GetComponent<Collider>());
            var renderer = puff.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = smokeMat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            puff.transform.SetParent(transform, false);
            plume[i] = puff.transform;
        }

        // Subtle glowing embers drifting from the burning wreck.
        emberMat = new Material(GetTracerMaterial());
        emberMat.SetColor("_BaseColor", new Color(1f, .55f, .18f, 1f));
        emberMat.SetColor("_EmissionColor", new Color(3.2f, 1.1f, .22f, 1f));
        for (int i = 0; i < embers.Length; i++)
        {
            var spark = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(spark.GetComponent<Collider>());
            var r = spark.GetComponent<MeshRenderer>();
            r.sharedMaterial = emberMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            spark.transform.SetParent(transform, false);
            spark.transform.localScale = Vector3.one * (.04f + (i % 3) * .018f);
            embers[i] = spark.transform;
        }

        BuildWarship();
    }

    void BuildWarship()
    {
        // Hero WWII destroyer cruising across the open left-center ocean gap between brick wall & bunker.
        warship = new GameObject("WWII Warship").transform;
        warship.SetParent(transform, false);
        warship.position = new Vector3(-3.2f, .06f, 34.5f);

        Color hullCol = new Color(.22f, .26f, .30f);
        Color upperCol = new Color(.28f, .33f, .38f);
        Color darkCol = new Color(.14f, .17f, .20f);

        ShipPart(warship, new Vector3(0f, .44f, 0f), new Vector3(10.8f, .86f, 1.7f), hullCol);
        ShipPart(warship, new Vector3(-5.8f, .56f, 0f), new Vector3(2.3f, 1.0f, 1.2f), hullCol).localRotation = Quaternion.Euler(0, 0, -9f);
        ShipPart(warship, new Vector3(5.5f, .40f, 0f), new Vector3(1.6f, .76f, 1.3f), hullCol);

        // Stepped armored superstructure & bridge tower
        ShipPart(warship, new Vector3(-.2f, 1.15f, 0f), new Vector3(5.2f, .66f, 1.3f), upperCol);
        ShipPart(warship, new Vector3(-.9f, 1.82f, 0f), new Vector3(2.4f, .92f, 1.0f), upperCol);
        ShipPart(warship, new Vector3(-1.2f, 2.48f, 0f), new Vector3(1.3f, .52f, .8f), darkCol);

        // Twin angled funnels
        ShipPart(warship, new Vector3(.55f, 2.04f, 0f), new Vector3(.68f, 1.22f, .68f), darkCol).localRotation = Quaternion.Euler(0, 0, -10f);
        ShipPart(warship, new Vector3(1.8f, 1.82f, 0f), new Vector3(.58f, .98f, .58f), darkCol).localRotation = Quaternion.Euler(0, 0, -10f);

        // Fore and aft gun turrets + barrels
        ShipPart(warship, new Vector3(-3.6f, 1.05f, 0f), new Vector3(1.1f, .46f, .88f), upperCol);
        ShipPart(warship, new Vector3(-4.6f, 1.12f, 0f), new Vector3(1.3f, .1f, .12f), darkCol).localRotation = Quaternion.Euler(0, 0, -6f);
        ShipPart(warship, new Vector3(3.35f, 1.0f, 0f), new Vector3(1.0f, .42f, .82f), upperCol);
        ShipPart(warship, new Vector3(4.25f, 1.06f, 0f), new Vector3(1.2f, .1f, .12f), darkCol).localRotation = Quaternion.Euler(0, 0, 5f);

        // Mast + radar crossbar
        ShipPart(warship, new Vector3(-.55f, 3.0f, 0f), new Vector3(.13f, 2.15f, .13f), darkCol);
        ShipPart(warship, new Vector3(-.55f, 3.5f, 0f), new Vector3(.09f, .09f, 1.05f), darkCol);
        ShipPart(warship, new Vector3(-.55f, 3.68f, 0f), new Vector3(.92f, .08f, .08f), darkCol);

        // Pale bow wave & trailing stern wake strips
        var wakeMat = new Material(GetTracerMaterial());
        wakeMat.SetColor("_BaseColor", new Color(.78f, .82f, .85f, 1f));
        wakeMat.SetColor("_EmissionColor", new Color(.22f, .25f, .28f, 1f));
        wakeMat.SetFloat("_Smoothness", .4f);
        shipWakeA = Shape(PrimitiveType.Cube, new Vector3(6.8f, .04f, .52f), new Vector3(6.4f, .06f, .28f), new Color(.76f, .8f, .82f), warship);
        shipWakeB = Shape(PrimitiveType.Cube, new Vector3(6.4f, .04f, -.52f), new Vector3(5.2f, .06f, .24f), new Color(.76f, .8f, .82f), warship);
        foreach (var w in new[] { shipWakeA, shipWakeB })
        {
            var wr = w.GetComponent<MeshRenderer>();
            wr.sharedMaterial = wakeMat;
            wr.shadowCastingMode = ShadowCastingMode.Off;
            wr.receiveShadows = false;
        }

        // Funnel smoke trail (drifts aft/upward to the right)
        for (int i = 0; i < shipSmoke.Length; i++)
        {
            var puff = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(puff.GetComponent<Collider>());
            var r = puff.GetComponent<MeshRenderer>();
            r.sharedMaterial = smokeMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            puff.transform.SetParent(warship, false);
            shipSmoke[i] = puff.transform;
        }

        // Fainter distant second silhouette further left on the horizon
        distantShip = new GameObject("Distant Warship").transform;
        distantShip.SetParent(transform, false);
        distantShip.position = new Vector3(-13f, .16f, 48f);
        distantShip.localScale = Vector3.one * .58f;
        ShipPart(distantShip, new Vector3(0f, .4f, 0f), new Vector3(9.5f, .78f, 1.5f), new Color(.31f, .36f, .41f));
        ShipPart(distantShip, new Vector3(-.4f, 1.1f, 0f), new Vector3(3.6f, .85f, 1.1f), new Color(.31f, .36f, .41f));
        ShipPart(distantShip, new Vector3(.6f, 1.85f, 0f), new Vector3(.65f, 1.1f, .65f), new Color(.28f, .33f, .38f));
        ShipPart(distantShip, new Vector3(-.3f, 2.35f, 0f), new Vector3(.14f, 1.6f, .14f), new Color(.28f, .33f, .38f));
    }

    Transform ShipPart(Transform parent, Vector3 pos, Vector3 size, Color col)
    {
        var part = Shape(PrimitiveType.Cube, pos, size, col, parent);
        var r = part.GetComponent<MeshRenderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return part;
    }

    void Wind()
    {
        // Dramatic billowing dark oil smoke column from left wreck + secondary plume behind right bunker.
        if (plume.Length > 0 && plume[0] != null)
        {
            for (int i = 0; i < plume.Length; i++)
            {
                bool mainCol = i < 16;
                float denom = mainCol ? 16f : 10f;
                float idx = mainCol ? i : (i - 16);
                float age = Mathf.Repeat(idx / denom + Time.time * (mainCol ? .058f : .046f), 1f);
                var puff = plume[i];
                if (mainCol)
                {
                    puff.position = new Vector3(
                        -4.9f + age * 6.8f + Mathf.Sin(i + Time.time * .5f) * .35f,
                        .55f + age * 10.6f,
                        17.5f + (i % 3) * .6f);
                    puff.localScale = Vector3.one * (2.2f + 6.4f * age) * Mathf.Clamp01((1f - age) * 4.2f);
                }
                else
                {
                    puff.position = new Vector3(
                        6.8f + age * 4.2f + Mathf.Sin(i + Time.time * .4f) * .28f,
                        1.8f + age * 8.5f,
                        17.8f + (i % 2) * .6f);
                    puff.localScale = Vector3.one * (2.1f + 5.2f * age) * Mathf.Clamp01((1f - age) * 4.2f);
                }
                puff.rotation = Quaternion.Euler(0f, 0f, i * 83f + Time.time * 5f);
            }
        }

        if (embers[0] != null)
        {
            for (int i = 0; i < embers.Length; i++)
            {
                float age = Mathf.Repeat(i * .071f + Time.time * (.12f + (i % 3) * .03f), 1f);
                embers[i].position = new Vector3(
                    -4.9f + (i % 4) * .45f + age * 4.2f + Mathf.Sin(Time.time * 1.6f + i * 2.1f) * .35f,
                    .4f + age * 6.2f,
                    16.8f + (i % 3) * .7f);
                embers[i].rotation = Quaternion.Euler(0f, 0f, Time.time * 45f + i * 31f);
            }
        }

        if (warship != null)
        {
            // Smoothly steams right-to-left across the open horizon gap
            float x = 5.5f - Mathf.Repeat(Time.time * .42f + 6f, 22f);
            float bob = Mathf.Sin(Time.time * 1.15f) * .08f;
            float pitch = Mathf.Sin(Time.time * .9f + .6f) * 1.2f;
            warship.position = new Vector3(x, .06f + bob, 34.5f);
            warship.rotation = Quaternion.Euler(0f, 0f, pitch);

            if (shipWakeA != null)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 2.5f) * .1f;
                shipWakeA.localScale = new Vector3(6.4f * pulse, .06f, .28f);
                shipWakeB.localScale = new Vector3(5.2f * (2f - pulse), .06f, .24f);
            }

            for (int i = 0; i < shipSmoke.Length; i++)
            {
                if (shipSmoke[i] == null) continue;
                float age = Mathf.Repeat(i / (float)shipSmoke.Length + Time.time * .19f, 1f);
                float funnelX = (i % 2 == 0) ? .6f : 1.85f;
                float funnelY = (i % 2 == 0) ? 2.65f : 2.35f;
                shipSmoke[i].localPosition = new Vector3(
                    funnelX + age * 5.8f,
                    funnelY + age * 2.1f + Mathf.Sin(Time.time * 1.3f + i) * .12f,
                    -.1f);
                float s = (1.1f + age * 2.8f) * Mathf.Clamp01((1f - age) * 3.5f);
                shipSmoke[i].localScale = Vector3.one * s;
                shipSmoke[i].localRotation = Quaternion.Euler(0f, 0f, i * 47f + Time.time * 9f);
            }
        }

        if (sceneVignette != null)
        {
            float hit = Mathf.Clamp01(damageFlash);
            float near = Mathf.Clamp01(nearMissFlash);
            sceneVignette.intensity.Override(Mathf.Lerp(baseVignette, .44f, Mathf.Max(hit, near * .65f)));
            Color vigTint = Color.Lerp(Color.black, new Color(.85f, .42f, .10f), near * .55f);
            vigTint = Color.Lerp(vigTint, new Color(.72f, .07f, .04f), hit * .88f);
            sceneVignette.color.Override(vigTint);
        }
    }

    void AddDistanceMesh(Transform model, string resource, float threshold)
    {
        var detailed = new List<Renderer>();
        foreach (Transform child in model)
            if (child.TryGetComponent<Renderer>(out var renderer)) detailed.Add(renderer);
        var simplified = LoadModel(resource + "Low", model);
        var lod = model.gameObject.AddComponent<LODGroup>();
        lod.SetLODs(new[] { new LOD(threshold, detailed.ToArray()), new LOD(.003f, simplified.GetComponentsInChildren<Renderer>()) });
        lod.RecalculateBounds();
    }
}
