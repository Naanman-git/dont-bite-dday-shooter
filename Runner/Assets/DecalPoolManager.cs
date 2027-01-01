using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Zero-GC pooled URP DecalProjector manager for procedural WWII weathering (scorch, grime, chips)
/// and dynamic surface-matched bullet impact decals on cover and terrain.
/// </summary>
public class DecalPoolManager : MonoBehaviour
{
    public enum DecalKind { BulletHole, Scorch, Grime }

    const int StaticWeatheringCount = 14;
    const int DynamicImpactPoolSize = 16;

    Material bulletMat, scorchMat, grimeMat;
    readonly DecalProjector[] dynamicPool = new DecalProjector[DynamicImpactPoolSize];
    int dynamicCursor;
    bool ready;

    public void Initialize(Transform bunkerRoot, Transform brickWallRoot, Transform[] extraCovers)
    {
        if (ready) return;
        ready = true;

        var decalShader = Resources.Load<Shader>("Front/GrimeDecal");
        if (decalShader == null)
            decalShader = Shader.Find("Shader Graphs/Decal");
        if (decalShader == null)
            return;

        bulletMat = MakeDecalMat(decalShader, BuildBulletHoleTex(128), new Color(1f, 1f, 1f, 0.92f));
        scorchMat = MakeDecalMat(decalShader, BuildScorchTex(128), new Color(0.10f, 0.09f, 0.08f, 0.68f));
        grimeMat = MakeDecalMat(decalShader, BuildGrimeTex(128), new Color(0.16f, 0.14f, 0.11f, 0.46f));

        // Pre-allocate dynamic ring-buffer pool (ZERO allocations during combat!)
        var poolRoot = new GameObject("Dynamic Decal Pool").transform;
        poolRoot.SetParent(transform, false);
        for (int i = 0; i < DynamicImpactPoolSize; i++)
        {
            var go = new GameObject("ImpactDecal_" + i);
            go.transform.SetParent(poolRoot, false);
            var dp = go.AddComponent<DecalProjector>();
            dp.material = bulletMat;
            dp.size = new Vector3(0.18f, 0.18f, 0.35f);
            dp.drawDistance = 42f;
            dp.fadeScale = 0.85f;
            go.SetActive(false);
            dynamicPool[i] = dp;
        }

        // Pre-scatter subtle procedural weathering decals across bunker & cover walls
        var weatherRoot = new GameObject("Static Weathering Decals").transform;
        weatherRoot.SetParent(transform, false);
        ScatterWeathering(weatherRoot, bunkerRoot, brickWallRoot, extraCovers);
    }

    public void SpawnImpact(Vector3 worldPos, Vector3 worldNormal, bool heavyScorch = false)
    {
        if (!ready || bulletMat == null) return;
        var dp = dynamicPool[dynamicCursor];
        dynamicCursor = (dynamicCursor + 1) % DynamicImpactPoolSize;
        if (dp == null) return;

        Vector3 n = worldNormal.sqrMagnitude > 0.001f ? worldNormal.normalized : -Vector3.forward;
        dp.material = heavyScorch ? scorchMat : bulletMat;
        float s = heavyScorch ? Random.Range(0.45f, 0.72f) : Random.Range(0.11f, 0.18f);
        dp.size = new Vector3(s, s, 0.36f);
        dp.transform.SetPositionAndRotation(
            worldPos + n * 0.04f,
            Quaternion.LookRotation(-n) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
        dp.gameObject.SetActive(true);
    }

    void ScatterWeathering(Transform parent, Transform bunkerRoot, Transform brickWallRoot, Transform[] extraCovers)
    {
        var rng = new System.Random(1944);
        int placed = 0;

        // Concrete bunker scorch marks, chips & grime streaks facing the beach
        if (bunkerRoot != null)
        {
            for (int i = 0; i < 8 && placed < StaticWeatheringCount; i++, placed++)
            {
                bool isScorch = i < 4;
                bool isGrime = i >= 4 && i < 8;
                float lx = Mathf.Lerp(-2.6f, 2.5f, (float)rng.NextDouble());
                float ly = isGrime ? Mathf.Lerp(1.6f, 3.3f, (float)rng.NextDouble()) : Mathf.Lerp(0.7f, 3.2f, (float)rng.NextDouble());
                Vector3 wp = bunkerRoot.TransformPoint(new Vector3(lx, ly, -2.02f));
                Vector3 wn = bunkerRoot.TransformDirection(Vector3.back);
                CreateStaticDecal(parent, isScorch ? scorchMat : (isGrime ? grimeMat : bulletMat),
                    wp, wn,
                    isScorch ? new Vector2(1.1f + (float)rng.NextDouble() * 0.7f, 0.9f + (float)rng.NextDouble() * 0.6f)
                    : (isGrime ? new Vector2(0.8f + (float)rng.NextDouble() * 0.6f, 1.8f + (float)rng.NextDouble() * 1.1f)
                    : new Vector2(0.18f, 0.18f)),
                    isGrime ? 0f : (float)rng.NextDouble() * 360f);
            }
        }

        // Player & enemy damaged brick walls (bullet holes + soot)
        if (brickWallRoot != null)
        {
            for (int i = 0; i < 6 && placed < StaticWeatheringCount; i++, placed++)
            {
                bool isScorch = i == 0 || i == 3;
                float lx = Mathf.Lerp(-1.9f, 1.9f, (float)rng.NextDouble());
                float ly = Mathf.Lerp(0.35f, 1.05f, (float)rng.NextDouble());
                Vector3 wp = brickWallRoot.TransformPoint(new Vector3(lx, ly, 0.24f));
                CreateStaticDecal(parent, isScorch ? scorchMat : bulletMat,
                    wp, Vector3.forward,
                    isScorch ? new Vector2(0.65f, 0.55f) : new Vector2(0.14f, 0.14f),
                    (float)rng.NextDouble() * 360f);
            }
        }

        if (extraCovers != null)
        {
            for (int c = 0; c < extraCovers.Length && placed < StaticWeatheringCount; c++)
            {
                var ec = extraCovers[c];
                if (ec == null) continue;
                for (int k = 0; k < 2 && placed < StaticWeatheringCount; k++, placed++)
                {
                    float lx = Mathf.Lerp(-0.7f, 0.7f, (float)rng.NextDouble());
                    float ly = Mathf.Lerp(0.45f, 0.95f, (float)rng.NextDouble());
                    CreateStaticDecal(parent, k == 0 ? scorchMat : grimeMat,
                        ec.TransformPoint(new Vector3(lx, ly, -0.25f)),
                        ec.TransformDirection(Vector3.back),
                        k == 0 ? new Vector2(0.6f, 0.5f) : new Vector2(0.55f, 0.75f),
                        (float)rng.NextDouble() * 360f);
                }
            }
        }
    }

    static void CreateStaticDecal(Transform parent, Material mat, Vector3 worldPos, Vector3 worldNormal, Vector2 xySize, float rollDeg)
    {
        var go = new GameObject("WeatherDecal");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(worldPos, Quaternion.LookRotation(-worldNormal) * Quaternion.Euler(0f, 0f, rollDeg));
        var dp = go.AddComponent<DecalProjector>();
        dp.material = mat;
        dp.size = new Vector3(xySize.x, xySize.y, 0.55f);
        dp.drawDistance = 48f;
        dp.fadeScale = 0.8f;
    }

    static Material MakeDecalMat(Shader shader, Texture2D tex, Color tint)
    {
        var m = new Material(shader);
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
        if (m.HasProperty("Base_Map")) m.SetTexture("Base_Map", tex);
        return m;
    }

    static Texture2D BuildBulletHoleTex(int sz)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[sz * sz];
        float c = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float jag = Mathf.Sin(ang * 7f) * 0.08f + Mathf.Cos(ang * 13f) * 0.05f;
                float core = Mathf.Clamp01((0.30f + jag - r) * 14f);
                float chip = Mathf.Clamp01((0.68f + jag * 1.4f - r) * 3.5f);
                byte v = (byte)Mathf.Lerp(92, 16, core);
                byte a = (byte)(Mathf.Max(core, chip * 0.52f) * 255f);
                px[y * sz + x] = new Color32(v, (byte)(v * 0.96f), (byte)(v * 0.90f), a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return tex;
    }

    static Texture2D BuildScorchTex(int sz)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[sz * sz];
        float c = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float n = Mathf.PerlinNoise(x * 0.09f + 4.1f, y * 0.09f + 2.3f);
                float a = Mathf.Clamp01((0.92f - r) * 1.6f * (0.45f + n * 0.85f));
                a = a * a;
                px[y * sz + x] = new Color32(24, 21, 18, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return tex;
    }

    static Texture2D BuildGrimeTex(int sz)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[sz * sz];
        float c = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            float vy = y / (float)(sz - 1);
            for (int x = 0; x < sz; x++)
            {
                float dx = Mathf.Abs(x - c) / c;
                float streak = Mathf.PerlinNoise(x * 0.22f + 1.3f, y * 0.035f + 7.2f);
                float mask = Mathf.Clamp01(1f - dx * 1.15f) * Mathf.Clamp01(vy * 2.2f) * Mathf.Clamp01((1f - vy) * 3.0f);
                float a = Mathf.Clamp01(mask * (streak * 1.15f - 0.15f));
                px[y * sz + x] = new Color32(42, 38, 30, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return tex;
    }
}
