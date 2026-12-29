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

                // Crisp analytic multi-octave normal perturbation (zero repeating tile stripes!)
                float e = 0.35;
                float amp = _IsPuddle > 0.5 ? 0.035 : 0.42;
                float n0 = noise(p * 0.85 + float2(t * 0.22, -t * 0.31)) * 0.55
                         + noise(p * 2.15 + float2(-t * 0.38, t * 0.19)) * 0.30
                         + noise(p * 4.80 + float2(t * 0.52, t * 0.41)) * 0.15;
                float nx = noise((p + float2(e, 0)) * 0.85 + float2(t * 0.22, -t * 0.31)) * 0.55
                         + noise((p + float2(e, 0)) * 2.15 + float2(-t * 0.38, t * 0.19)) * 0.30
                         + noise((p + float2(e, 0)) * 4.80 + float2(t * 0.52, t * 0.41)) * 0.15;
                float nz = noise((p + float2(0, e)) * 0.85 + float2(t * 0.22, -t * 0.31)) * 0.55
                         + noise((p + float2(0, e)) * 2.15 + float2(-t * 0.38, t * 0.19)) * 0.30
                         + noise((p + float2(0, e)) * 4.80 + float2(t * 0.52, t * 0.41)) * 0.15;

                // Add broader rolling wave tilt to normal so sunlight catches curved swells!
                float whx = sampleWaveH(p + float2(0.8, 0), t) - sampleWaveH(p - float2(0.8, 0), t);
                float whz = sampleWaveH(p + float2(0, 0.8), t) - sampleWaveH(p - float2(0, 0.8), t);
                float3 N = normalize(float3(-(nx - n0) * amp * 4.5 - whx * (_IsPuddle > 0.5 ? 0.04 : 0.62), 1.0, -(nz - n0) * amp * 4.5 - whz * (_IsPuddle > 0.5 ? 0.04 : 0.62)));

                float3 V = normalize(GetCameraPositionWS() - i.positionWS);
                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.2);

                float distShore = saturate((p.y - (_ShoreZ - 1.5)) / 18.0);
                float3 baseCol = _IsPuddle > 0.5
                    ? lerp(float3(0.08, 0.13, 0.18), _SkyColor.rgb, saturate(0.28 + fresnel * 0.72))
                    : lerp(_ShallowColor.rgb, _DeepColor.rgb, distShore);

                // Sky reflection + cool stormy sun specular glints across wave crests
                float3 sunDir = normalize(float3(-0.42, 0.56, -0.58));
                float3 H = normalize(V + sunDir);
                float spec = pow(saturate(dot(N, H)), _IsPuddle > 0.5 ? 90.0 : 54.0) * (_IsPuddle > 0.5 ? 0.45 : 0.85);
                float3 col = lerp(baseCol, _SkyColor.rgb, fresnel * (_IsPuddle > 0.5 ? 0.78 : 0.66)) + float3(0.92, 0.96, 1.0) * spec;

                float alpha = _IsPuddle > 0.5 ? 0.72 : saturate(0.82 + distShore * 0.18);

                if (_IsPuddle < 0.5)
                {
                    // Irregular breaking surf foam lines near shoreline
                    float surfWarp = noise(p * 0.35 + float2(t * 0.12, -t * 0.25)) * 3.8;
                    float shoreDist = (p.y - _ShoreZ) + surfWarp;
                    float surfLineA = smoothstep(2.4, 0.0, abs(shoreDist - 2.6 + sin(t * 1.15) * 1.2)) * smoothstep(-1.0, 2.5, p.y - _ShoreZ + 2.0);
                    float surfLineB = smoothstep(1.8, 0.0, abs(shoreDist - 6.8 + sin(t * 0.92 + 1.9) * 1.5)) * 0.72;
                    float crestFoam = smoothstep(0.42, 0.88, i.wavePeak + (n0 - 0.5) * 0.62) * 0.55;
                    float foam = saturate(max(max(surfLineA, surfLineB), crestFoam) * (0.55 + n0 * 0.65));
                    col = lerp(col, _FoamColor.rgb, foam * 0.82);

                    // Atmospheric fog blend toward stormy horizon
                    float fogDist = length(GetCameraPositionWS() - i.positionWS);
                    float fogF = 1.0 - exp(-pow(fogDist * 0.0125, 2.0));
                    col = lerp(col, float3(0.44, 0.49, 0.54), saturate(fogF));
                }

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
