Shader "Front/Ocean"
{
    Properties
    {
        _DeepColor ("Deep Color", Color) = (0.04, 0.14, 0.24, 1)
        _ShallowColor ("Shallow Color", Color) = (0.12, 0.28, 0.36, 1)
        _SkyColor ("Horizon Sky", Color) = (0.50, 0.57, 0.64, 1)
        _FoamColor ("Foam Color", Color) = (0.82, 0.88, 0.92, 1)
        _WaveHeight ("Wave Height", Float) = 0.28
        _ShoreZ ("Shoreline Z", Float) = 17.5
        _IsPuddle ("Is Puddle Mode", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
        Cull Back

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _ShallowColor;
                float4 _SkyColor;
                float4 _FoamColor;
                float _WaveHeight;
                float _ShoreZ;
                float _IsPuddle;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float wavePeak : TEXCOORD1;
            };

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(hash(i), hash(i + float2(1, 0)), f.x),
                    lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x),
                    f.y);
            }

            float sampleWaveH(float2 xz, float t)
            {
                // Multi-directional non-aligned swells so ZERO horizontal stripes appear!
                float h = 0.0;
                h += sin(dot(xz, float2(0.18, 0.42)) + t * 1.45) * 0.46;
                h += sin(dot(xz, float2(-0.31, 0.27)) + t * 1.15 + 1.4) * 0.28;
                h += sin(dot(xz, float2(0.55, 0.19)) - t * 1.85 + 2.8) * 0.16;
                h += (noise(xz * 0.18 + float2(t * 0.18, -t * 0.28)) - 0.5) * 0.42;
                return h;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float t = _Time.y;
                float shoreAtten = _IsPuddle > 0.5 ? 0.05 : saturate((ws.z - (_ShoreZ - 2.0)) / 9.0);
                float wh = sampleWaveH(ws.xz, t);
                ws.y += wh * _WaveHeight * shoreAtten;
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.wavePeak = wh * shoreAtten;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.positionWS.xz;

                // Fast WebGL/60FPS multi-directional normal perturbation (3 noise taps total vs 14!)
                float e = 0.42;
                float amp = _IsPuddle > 0.5 ? 0.035 : 0.44;
                float2 nUv = p * 0.92 + float2(t * 0.24, -t * 0.31);
                float n0 = noise(nUv);
                float nx = noise(nUv + float2(e, 0));
                float nz = noise(nUv + float2(0, e));

                // Analytic directional swell slope (zero extra noise calls!)
                float whx = cos(dot(p, float2(0.18, 0.42)) + t * 1.45) * 0.08 + cos(dot(p, float2(-0.31, 0.27)) + t * 1.15 + 1.4) * -0.09;
                float whz = cos(dot(p, float2(0.18, 0.42)) + t * 1.45) * 0.19 + cos(dot(p, float2(-0.31, 0.27)) + t * 1.15 + 1.4) * 0.08;
                float3 N = normalize(float3(-(nx - n0) * amp * 4.2 - whx * (_IsPuddle > 0.5 ? 0.05 : 1.4), 1.0, -(nz - n0) * amp * 4.2 - whz * (_IsPuddle > 0.5 ? 0.05 : 1.4)));

                float3 V = normalize(GetCameraPositionWS() - i.positionWS);
                float fresnel = pow(max(1.0 - saturate(dot(N, V)), 0.0001), 3.2);

                float distShore = saturate((p.y - (_ShoreZ - 1.5)) / 18.0);
                float3 baseCol = _IsPuddle > 0.5
                    ? lerp(float3(0.09, 0.08, 0.07), _SkyColor.rgb, saturate(0.18 + fresnel * 0.52))
                    : lerp(_ShallowColor.rgb, _DeepColor.rgb, distShore);

                // Sky reflection + cool stormy sun specular glints across wave crests
                float3 sunDir = normalize(float3(-0.42, 0.56, -0.58));
                float3 H = normalize(V + sunDir);
                float spec = pow(max(saturate(dot(N, H)), 0.0001), _IsPuddle > 0.5 ? 90.0 : 54.0) * (_IsPuddle > 0.5 ? 0.45 : 0.85);
                float3 col = lerp(baseCol, _SkyColor.rgb, fresnel * (_IsPuddle > 0.5 ? 0.78 : 0.66)) + float3(0.92, 0.96, 1.0) * spec;

                float alpha = _IsPuddle > 0.5 ? 0.72 : saturate(0.82 + distShore * 0.18);

                if (_IsPuddle < 0.5)
                {
                    // Irregular breaking surf foam lines near shoreline (reuses n0!)
                    float surfWarp = n0 * 3.8;
                    float shoreDist = (p.y - _ShoreZ) + surfWarp;
                    float surfLineA = smoothstep(2.4, 0.0, abs(shoreDist - 2.6 + sin(t * 1.15) * 1.2)) * smoothstep(-1.0, 2.5, p.y - _ShoreZ + 2.0);
                    float surfLineB = smoothstep(1.8, 0.0, abs(shoreDist - 6.8 + sin(t * 0.92 + 1.9) * 1.5)) * 0.72;
                    float crestFoam = smoothstep(0.42, 0.88, i.wavePeak + (n0 - 0.5) * 0.62) * 0.55;
                    float foam = saturate(max(max(surfLineA, surfLineB), crestFoam) * (0.55 + n0 * 0.65));
                    col = lerp(col, _FoamColor.rgb, foam * 0.82);

                    // Directional aerial perspective matching Dusk.shader horizon scattering
                    float fogDist = length(GetCameraPositionWS() - i.positionWS);
                    float fogF = 1.0 - exp(-pow(fogDist * 0.0115, 2.0));
                    float3 viewDir = normalize(i.positionWS - GetCameraPositionWS());
                    float scatter = pow(max(saturate(dot(viewDir, normalize(float3(-0.24, 0.14, 1.0)))), 0.0001), 6.0);
                    float3 fogCol = lerp(float3(0.48, 0.51, 0.55), float3(0.58, 0.58, 0.57), scatter * 0.42);
                    col = lerp(col, fogCol, saturate(fogF * 0.92));
                }

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
