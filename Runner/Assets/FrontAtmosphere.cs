using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public partial class DontBite
{
    [SerializeField] Transform[] plume = new Transform[14];
    readonly Transform[] embers = new Transform[14];
    readonly Transform[] rainDrops = new Transform[22];
    readonly Transform[] seaMist = new Transform[6];
    readonly Transform[] shipSmoke = new Transform[8];
    Transform warship, shipWakeA, shipWakeB;
    Light burstLight;
    Material tracerMat, emberMat, smokeMat, rainMat, sparkMat, muzzleStarMat, gunSmokeMat;
    Transform muzzleStar;
    Volume sceneVolume;
    Vignette sceneVignette;
    float baseVignette = .20f;

    // Pooled ballistic spark streaks + wispy gunsmoke puffs + spinning brass casings
    sealed class SparkParticle { public Transform tf; public Vector3 vel; public float age, life; public bool active; }
    sealed class SmokePuff { public Transform tf; public Vector3 vel; public float age, life, baseScale; public bool active; }
    sealed class ShellCasing { public Transform tf; public Vector3 vel; public Vector3 spin; public float age, life; public bool active; }

    readonly List<SparkParticle> sparkPool = new List<SparkParticle>();
    readonly List<SmokePuff> gunSmokePool = new List<SmokePuff>();
    readonly List<ShellCasing> shellPool = new List<ShellCasing>();

    // Zero-GC pooled bunker firing-slit point lights
    sealed class FlashLightSlot { public Light light; public float age, life, peakIntensity; public bool active; }
    readonly FlashLightSlot[] bunkerFlashPool = new FlashLightSlot[3];

    Material GetTrailMaterial()
    {
        if (trailMat != null) return trailMat;
        var sh = Resources.Load<Shader>("Front/AdditiveTrail");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        trailMat = new Material(sh);
        if (trailMat.HasProperty("_Intensity")) trailMat.SetFloat("_Intensity", 3.4f);
        return trailMat;
    }

    TrailRenderer MakeTracerTrail(string name, Color headCol, Color tailCol, float width, float life)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var tr = go.AddComponent<TrailRenderer>();
        tr.sharedMaterial = GetTrailMaterial();
        tr.time = life;
        tr.minVertexDistance = 0.22f;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.receiveShadows = false;
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, width), new Keyframe(1f, 0f));
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(headCol, 0f), new GradientColorKey(tailCol, 0.55f), new GradientColorKey(tailCol, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.65f, 0.35f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = grad;
        tr.numCapVertices = 2;
        tr.alignment = LineAlignment.View;
        return tr;
    }

    public void TriggerBunkerFlash(Vector3 pos, float peakIntensity = 7.5f, float duration = 0.14f)
    {
        for (int i = 0; i < bunkerFlashPool.Length; i++)
        {
            var slot = bunkerFlashPool[i];
            if (slot == null || slot.light == null) continue;
            if (!slot.active || i == bunkerFlashPool.Length - 1)
            {
                slot.active = true;
                slot.age = 0f;
                slot.life = duration;
                slot.peakIntensity = peakIntensity;
                slot.light.transform.position = pos;
                slot.light.intensity = peakIntensity;
                slot.light.enabled = true;
                return;
            }
        }
    }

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

    Material MakeFireAddMat(Color color, float intensity, float mode)
    {
        var sh = Resources.Load<Shader>("Front/FireGlow");
        if (sh == null) return MakeSoftGlowMat(color, intensity, mode);
        var m = new Material(sh);
        m.SetColor("_Color", color);
        m.SetFloat("_Intensity", intensity);
        m.SetFloat("_Mode", mode);
        return m;
    }

    Material MakeSoftGlowMat(Color color, float intensity, float mode)
    {
        var sh = Resources.Load<Shader>("Front/SoftGlow");
        if (sh == null) return GetTracerMaterial();
        var m = new Material(sh);
        m.SetColor("_Color", color);
        m.SetFloat("_Intensity", intensity);
        m.SetFloat("_Mode", mode);
        return m;
    }

    void AddAtmosphere()
    {
        var cameraData = cam.GetUniversalAdditionalCameraData();
        cameraData.renderPostProcessing = true;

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
        color.saturation.Override(-3f);
        color.contrast.Override(15f);
        color.postExposure.Override(.28f);
        color.colorFilter.Override(Color.white);

        // Subtle balanced Normandy film grading: cool slate-gray shadows + warm overcast break highlights
        if (!profile.TryGet(out SplitToning split)) split = profile.Add<SplitToning>();
        split.active = true;
        split.shadows.Override(new Color(0x6F / 255f, 0x7A / 255f, 0x87 / 255f, 1f));
        split.highlights.Override(new Color(0x9A / 255f, 0x90 / 255f, 0x80 / 255f, 1f));
        split.balance.Override(4f);

        if (!profile.TryGet(out LiftGammaGain lgg)) lgg = profile.Add<LiftGammaGain>();
        lgg.active = true;
        lgg.lift.Override(new Vector4(1.00f, 1.00f, 1.00f, 0f));
        lgg.gamma.Override(new Vector4(1.00f, 1.00f, 1.00f, 0f));
        lgg.gain.Override(new Vector4(1.02f, 1.01f, .99f, 0f));

        if (!profile.TryGet(out sceneVignette)) sceneVignette = profile.Add<Vignette>();
        sceneVignette.active = true;
        sceneVignette.color.Override(Color.black);
        sceneVignette.intensity.Override(baseVignette);
        sceneVignette.smoothness.Override(.62f);

        if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>();
        bloom.active = true;
        bloom.threshold.Override(1.1f);
        bloom.intensity.Override(.40f);
        bloom.scatter.Override(.58f);
        bloom.highQualityFiltering.Override(false);

        // Soft shadowless cool sky-fill light from behind the camera so shadowed faces never crush black
        var fillGo = new GameObject("Overcast Sky Fill");
        fillGo.transform.SetParent(transform, false);
        fillGo.transform.rotation = Quaternion.LookRotation(new Vector3(-1f, -.35f, 2f));
        var fillLight = fillGo.AddComponent<Light>();
        fillLight.type = LightType.Directional;
        fillLight.intensity = .46f;
        fillLight.color = new Color(.88f, .89f, .90f);
        fillLight.shadows = LightShadows.None;

        // Blazing additive multi-ray star muzzle flash (stays vivid even against bright sky!)
        muzzleStarMat = MakeFireAddMat(new Color(1f, .78f, .32f, 1f), 5.8f, 2f);
        var starGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(starGo.GetComponent<Collider>());
        var sr = starGo.GetComponent<MeshRenderer>();
        sr.sharedMaterial = muzzleStarMat;
        sr.shadowCastingMode = ShadowCastingMode.Off;
        sr.receiveShadows = false;
        muzzleStar = starGo.transform;
        muzzleStar.SetParent(flash, false);
        muzzleStar.localPosition = Vector3.zero;
        muzzleStar.localScale = Vector3.one * 5.2f;

        // Hide old opaque sphere core (keep flash Transform + burstLight!)
        var oldFlashRend = flash.GetComponent<Renderer>();
        if (oldFlashRend != null) oldFlashRend.enabled = false;

        burstLight = flash.gameObject.AddComponent<Light>();
        burstLight.range = 4.6f;
        burstLight.intensity = 6.2f;
        burstLight.color = new Color(1f, .64f, .22f);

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

        // Soft glowing additive circular wreck embers (vivid against bright clouds!)
        emberMat = MakeFireAddMat(new Color(1f, .52f, .16f, .95f), 4.8f, 0f);
        for (int i = 0; i < embers.Length; i++)
        {
            var spark = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(spark.GetComponent<Collider>());
            var r = spark.GetComponent<MeshRenderer>();
            r.sharedMaterial = emberMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            spark.transform.SetParent(transform, false);
            spark.transform.localScale = Vector3.one * (.10f + (i % 3) * .045f);
            embers[i] = spark.transform;
        }

        // Thin soft translucent rain streaks (replaces thick opaque white sticks!)
        rainMat = MakeSoftGlowMat(new Color(.82f, .90f, .97f, .24f), 1.0f, 1f);
        for (int i = 0; i < rainDrops.Length; i++)
        {
            var drop = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(drop.GetComponent<Collider>());
            var rr = drop.GetComponent<MeshRenderer>();
            rr.sharedMaterial = rainMat;
            rr.shadowCastingMode = ShadowCastingMode.Off;
            rr.receiveShadows = false;
            drop.transform.SetParent(transform, false);
            drop.transform.localScale = new Vector3(.011f, .58f + (i % 3) * .22f, 1f);
            rainDrops[i] = drop.transform;
        }

        // Low drifting coastal sea-mist wisps kept strictly past the bunker shoreline (never clipping sandbags!)
        var mistMat = MakeSoftGlowMat(new Color(.72f, .73f, .74f, .08f), 1.0f, 0f);
        for (int i = 0; i < seaMist.Length; i++)
        {
            var m = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(m.GetComponent<Collider>());
            var mr = m.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mistMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            m.transform.SetParent(transform, false);
            bool farBand = i >= 3;
            m.transform.localScale = farBand
                ? new Vector3(18f + (i % 3) * 5f, 5.2f + (i % 2) * 1.8f, 1f)
                : new Vector3(11f + (i % 3) * 3.5f, 3.6f + (i % 2) * 1.4f, 1f);
            seaMist[i] = m.transform;
        }

        // Additive blazing ballistic muzzle spark & ricochet pool
        sparkMat = MakeFireAddMat(new Color(1f, .76f, .24f, 1f), 6.2f, 1f);
        for (int i = 0; i < 48; i++)
        {
            var sp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(sp.GetComponent<Collider>());
            var mr = sp.GetComponent<MeshRenderer>();
            mr.sharedMaterial = sparkMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            sp.transform.SetParent(transform, false);
            sp.SetActive(false);
            sparkPool.Add(new SparkParticle { tf = sp.transform });
        }

        // Rising barrel & impact gunsmoke pool
        gunSmokeMat = smokeMat;
        for (int i = 0; i < 20; i++)
        {
            var gm = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(gm.GetComponent<Collider>());
            var mr = gm.GetComponent<MeshRenderer>();
            mr.sharedMaterial = gunSmokeMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            gm.transform.SetParent(transform, false);
            gm.SetActive(false);
            gunSmokePool.Add(new SmokePuff { tf = gm.transform });
        }

        // Spinning brass ejected shell casings pool
        for (int i = 0; i < 8; i++)
        {
            var sh = BeachBox(transform, Vector3.zero, new Vector3(.014f, .046f, .014f), brassMat, false, PrimitiveType.Cylinder);
            sh.gameObject.SetActive(false);
            shellPool.Add(new ShellCasing { tf = sh });
        }

        // Pre-allocate pooled orange bunker firing-slit point lights (disabled when idle -> zero per-frame slot waste!)
        for (int i = 0; i < bunkerFlashPool.Length; i++)
        {
            var lGo = new GameObject("BunkerFlashLight_" + i);
            lGo.transform.SetParent(transform, false);
            var fl = lGo.AddComponent<Light>();
            fl.type = LightType.Point;
            fl.color = new Color(1f, .52f, .16f);
            fl.range = 6.5f;
            fl.intensity = 0f;
            fl.shadows = LightShadows.None;
            fl.enabled = false;
            bunkerFlashPool[i] = new FlashLightSlot { light = fl };
        }

        BuildWarship();
    }

    void SpawnMuzzleSparks(Vector3 origin, Vector3 forward, int count, float speed, float spread = .42f)
    {
        int spawned = 0;
        for (int i = 0; i < sparkPool.Count && spawned < count; i++)
        {
            var s = sparkPool[i];
            if (s.active) continue;
            s.active = true;
            s.age = 0f;
            s.life = Random.Range(.14f, .34f);
            Vector3 dir = (forward + Random.insideUnitSphere * spread).normalized;
            s.vel = dir * (speed * Random.Range(.55f, 1.35f));
            s.tf.position = origin;
            s.tf.localScale = new Vector3(.032f, Random.Range(.14f, .30f), 1f);
            s.tf.gameObject.SetActive(true);
            spawned++;
        }
        // Subtle rising wispy barrel smoke puff
        for (int i = 0; i < gunSmokePool.Count; i++)
        {
            var g = gunSmokePool[i];
            if (g.active) continue;
            g.active = true;
            g.age = 0f;
            g.life = Random.Range(.45f, .85f);
            g.baseScale = Random.Range(.26f, .44f);
            g.vel = forward * Random.Range(.8f, 1.6f) + Vector3.up * Random.Range(.55f, 1.0f) + Random.insideUnitSphere * .25f;
            g.tf.position = origin + forward * .12f;
            g.tf.localScale = Vector3.one * g.baseScale;
            g.tf.gameObject.SetActive(true);
            break;
        }
    }

    void SpawnBrassCasing(Vector3 breechPos, Vector3 rightDir, Vector3 upDir)
    {
        for (int i = 0; i < shellPool.Count; i++)
        {
            var c = shellPool[i];
            if (c.active) continue;
            c.active = true;
            c.age = 0f;
            c.life = .9f;
            c.vel = rightDir * Random.Range(1.6f, 2.5f) + upDir * Random.Range(1.4f, 2.2f) + Random.insideUnitSphere * .35f;
            c.spin = new Vector3(Random.Range(380f, 680f), Random.Range(240f, 520f), Random.Range(180f, 400f));
            c.tf.position = breechPos;
            c.tf.gameObject.SetActive(true);
            return;
        }
    }

    void BuildWarship()
    {
        warship = LoadModel("Warship", transform);
        warship.name = "WWII Warship";
        warship.position = new Vector3(-3.2f, -.04f, 36.0f);
        foreach (var r in warship.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // Translucent foamy bow wave & wake strips
        var wakeMat = MakeSoftGlowMat(new Color(.82f, .88f, .92f, .42f), 1.0f, 1f);
        shipWakeA = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
        Destroy(shipWakeA.GetComponent<Collider>());
        shipWakeA.SetParent(warship, false);
        shipWakeA.localPosition = new Vector3(8.5f, .06f, .62f);
        shipWakeA.localRotation = Quaternion.Euler(90f, 0f, 90f);
        shipWakeA.localScale = new Vector3(.95f, 8.2f, 1f);
        shipWakeA.GetComponent<MeshRenderer>().sharedMaterial = wakeMat;
        shipWakeA.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        shipWakeA.GetComponent<MeshRenderer>().receiveShadows = false;

        shipWakeB = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
        Destroy(shipWakeB.GetComponent<Collider>());
        shipWakeB.SetParent(warship, false);
        shipWakeB.localPosition = new Vector3(8.0f, .06f, -.62f);
        shipWakeB.localRotation = Quaternion.Euler(90f, 0f, 90f);
        shipWakeB.localScale = new Vector3(.78f, 6.8f, 1f);
        shipWakeB.GetComponent<MeshRenderer>().sharedMaterial = wakeMat;
        shipWakeB.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        shipWakeB.GetComponent<MeshRenderer>().receiveShadows = false;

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

        // Second & third destroyers cruising further across the wide horizon
        distantShip = LoadModel("Warship", transform);
        distantShip.name = "Distant Warship";
        distantShip.position = new Vector3(-16f, -.05f, 52f);
        distantShip.localScale = Vector3.one * .72f;
        foreach (var r in distantShip.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        thirdShip = LoadModel("Warship", transform);
        thirdShip.name = "Horizon Cruiser";
        thirdShip.position = new Vector3(24f, -.04f, 64f);
        thirdShip.localScale = Vector3.one * .58f;
        thirdShip.rotation = Quaternion.Euler(0f, 180f, 0f);
        foreach (var r in thirdShip.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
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
        float dt = Time.deltaTime;
        Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
        Quaternion camBillboard = cam != null ? cam.transform.rotation : Quaternion.identity;

        // Billowing dark oil smoke column from left wreck + secondary plume behind right bunker
        if (plume.Length > 0 && plume[0] != null)
        {
            for (int i = 0; i < plume.Length; i++)
            {
                bool mainCol = i < 9;
                float denom = mainCol ? 9f : 5f;
                float idx = mainCol ? i : (i - 9);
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
                puff.rotation = camBillboard * Quaternion.Euler(0f, 0f, i * 83f + Time.time * 5f);
            }
        }

        // Soft glowing circular wreck embers
        if (embers[0] != null)
        {
            for (int i = 0; i < embers.Length; i++)
            {
                float age = Mathf.Repeat(i * .055f + Time.time * (.12f + (i % 3) * .03f), 1f);
                embers[i].position = new Vector3(
                    -4.9f + (i % 4) * .45f + age * 4.2f + Mathf.Sin(Time.time * 1.6f + i * 2.1f) * .45f,
                    .4f + age * 6.6f,
                    16.8f + (i % 3) * .7f);
                embers[i].rotation = camBillboard;
                float s = (.08f + (i % 3) * .04f) * Mathf.Clamp01((1f - age) * 3.0f);
                embers[i].localScale = Vector3.one * s;
            }
        }

        // Thin soft translucent rain streaks anchored around active camera (works anywhere in Free Cam too!)
        if (rainDrops[0] != null)
        {
            for (int i = 0; i < rainDrops.Length; i++)
            {
                float fall = Mathf.Repeat(i * .137f + Time.time * (2.3f + (i % 3) * .35f), 1f);
                float rx = camPos.x - 6.5f + ((i * 2.17f) % 13f) - fall * 1.6f;
                float ry = camPos.y + 5.2f - fall * 8.4f;
                float rz = camPos.z + 1.8f + (i % 6) * 1.6f - 2.2f;
                rainDrops[i].position = new Vector3(rx, ry, rz);
                rainDrops[i].rotation = camBillboard * Quaternion.Euler(0f, 0f, 12f);
            }
        }

        // Low drifting coastal sea mist hugging the shoreline, bunker base & distant ocean horizon
        if (seaMist[0] != null)
        {
            for (int i = 0; i < seaMist.Length; i++)
            {
                bool farBand = i >= 3;
                float mx = farBand
                    ? -42f + Mathf.Repeat(i * 11.4f + Time.time * (.30f + (i % 3) * .08f), 84f)
                    : -30f + Mathf.Repeat(i * 8.2f + Time.time * (.40f + (i % 3) * .10f), 62f);
                float mz = farBand ? 28f + (i % 3) * 4.5f : 19.5f + (i % 4) * 2.4f;
                float my = (farBand ? 1.9f : 1.05f) + Mathf.Sin(Time.time * .5f + i) * .20f;
                seaMist[i].position = new Vector3(mx, my, mz);
                seaMist[i].rotation = camBillboard;
            }
        }

        // Billboard muzzle star flash + subtle random jitter/spin
        if (muzzleStar != null && flash.gameObject.activeSelf)
        {
            muzzleStar.rotation = camBillboard * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            float fs = Random.Range(4.6f, 6.4f);
            muzzleStar.localScale = Vector3.one * fs;
        }

        // Update pooled ballistic muzzle & ricochet spark streaks
        for (int i = 0; i < sparkPool.Count; i++)
        {
            var s = sparkPool[i];
            if (!s.active) continue;
            s.age += dt;
            if (s.age >= s.life) { s.active = false; s.tf.gameObject.SetActive(false); continue; }
            s.vel += Vector3.down * (9.5f * dt);
            s.tf.position += s.vel * dt;
            float fade = 1f - s.age / s.life;
            s.tf.localScale = new Vector3(.028f * fade, .24f * (0.4f + fade * 0.8f), 1f);
            Vector3 toCam = camPos - s.tf.position;
            if (toCam.sqrMagnitude > .01f && s.vel.sqrMagnitude > .01f)
                s.tf.rotation = Quaternion.LookRotation(toCam.normalized, s.vel.normalized);
        }

        // Update pooled rising barrel smoke puffs
        for (int i = 0; i < gunSmokePool.Count; i++)
        {
            var g = gunSmokePool[i];
            if (!g.active) continue;
            g.age += dt;
            if (g.age >= g.life) { g.active = false; g.tf.gameObject.SetActive(false); continue; }
            g.vel *= Mathf.Exp(-dt * 2.2f);
            g.tf.position += g.vel * dt;
            float t = g.age / g.life;
            g.tf.localScale = Vector3.one * (g.baseScale * (1f + t * 2.2f) * (1f - t * .55f));
            g.tf.rotation = camBillboard * Quaternion.Euler(0f, 0f, i * 47f + g.age * 35f);
        }

        // Update spinning brass shell casings
        for (int i = 0; i < shellPool.Count; i++)
        {
            var c = shellPool[i];
            if (!c.active) continue;
            c.age += dt;
            if (c.age >= c.life) { c.active = false; c.tf.gameObject.SetActive(false); continue; }
            c.vel += Vector3.down * (11.5f * dt);
            c.tf.position += c.vel * dt;
            c.tf.Rotate(c.spin * dt, Space.Self);
        }

        // Update pooled bunker firing-slit orange point lights
        for (int i = 0; i < bunkerFlashPool.Length; i++)
        {
            var slot = bunkerFlashPool[i];
            if (slot == null || !slot.active) continue;
            slot.age += dt;
            if (slot.age >= slot.life)
            {
                slot.active = false;
                slot.light.enabled = false;
                continue;
            }
            float f = 1f - slot.age / slot.life;
            slot.light.intensity = slot.peakIntensity * f * f;
        }

        if (warship != null)
        {
            float x = 8.5f - Mathf.Repeat(Time.time * .42f + 6f, 28f);
            ApplyShipBuoyancy(warship, x, -.04f, 36.0f, 0f, 4.8f, 1.4f, .78f);

            for (int i = 0; i < shipSmoke.Length; i++)
            {
                if (shipSmoke[i] == null) continue;
                float age = Mathf.Repeat(i / (float)shipSmoke.Length + Time.time * .19f, 1f);
                float funnelX = (i % 2 == 0) ? .35f : 2.05f;
                float funnelY = (i % 2 == 0) ? 2.90f : 2.68f;
                shipSmoke[i].localPosition = new Vector3(
                    funnelX + age * 6.4f,
                    funnelY + age * 2.2f + Mathf.Sin(Time.time * 1.3f + i) * .12f,
                    -.1f);
                float s = (1.2f + age * 3.1f) * Mathf.Clamp01((1f - age) * 3.5f);
                shipSmoke[i].localScale = Vector3.one * s;
                shipSmoke[i].rotation = camBillboard * Quaternion.Euler(0f, 0f, i * 47f + Time.time * 9f);
            }
        }

        if (sceneVignette != null)
        {
            float hit = Mathf.Clamp01(damageFlash);
            float near = Mathf.Clamp01(nearMissFlash);
            float kill = Mathf.Clamp01(killFlash);
            sceneVignette.intensity.Override(Mathf.Lerp(baseVignette, .44f, Mathf.Max(hit, Mathf.Max(near * .65f, kill * .5f))));
            Color vigTint = Color.Lerp(Color.black, new Color(.85f, .42f, .10f), near * .55f);
            vigTint = Color.Lerp(vigTint, new Color(.98f, .78f, .24f), kill * .55f);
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
