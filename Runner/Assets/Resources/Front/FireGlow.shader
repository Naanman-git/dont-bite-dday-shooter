Shader "Front/FireGlow"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.65, 0.2, 1)
        _Intensity ("Intensity", Float) = 4.0
        _Mode ("Mode 0=Dot 1=Streak 2=Star 3=Flame", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _Mode;
            CBUFFER_END

            struct Output { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Output vert(float3 posOS : POSITION, float2 uv : TEXCOORD0)
            {
                Output o;
                o.pos = TransformObjectToHClip(posOS);
                o.uv = uv;
                return o;
            }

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

            half4 frag(Output i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float a = 0.0;
                half3 tint = _Color.rgb;
                if (_Mode < 0.5)
                {
                    float d = length(p) * 2.0;
                    a = pow(saturate(1.0 - d), 2.2);
                }
                else if (_Mode < 1.5)
                {
                    float dx = abs(p.x) * 2.0;
                    float dy = abs(p.y) * 2.0;
                    a = pow(saturate(1.0 - dx), 1.6) * pow(saturate(1.0 - dy), 1.2);
                }
                else if (_Mode < 2.5)
                {
                    // Blazing multi-ray muzzle star blast
                    float d = length(p) * 2.0;
                    float core = pow(saturate(1.0 - d), 2.2);
                    float2 ps = length(p) < 0.0001 ? float2(0.0001, 0.0) : p;
                    float ang = atan2(ps.y, ps.x);
                    float rays = pow(abs(cos(ang * 4.0)), 4.5) * pow(saturate(1.0 - d * 0.90), 1.3);
                    float crossRay = pow(abs(sin(ang * 2.0)), 6.0) * pow(saturate(1.0 - d * 0.72), 1.6);
                    a = saturate(core * 1.4 + rays * 0.95 + crossRay * 0.65);
                    tint = lerp(float3(1.0, 0.45, 0.08), float3(1.0, 0.96, 0.78), saturate(core * 1.1));
                }
                else
                {
                    // Animated flickering teardrop flame tongue!
                    float t = _Time.y * 5.2;
                    float y = i.uv.y;
                    float sway = (noise(float2(y * 3.8 - t, 1.7)) - 0.5) * 0.34 * y;
                    float x = (i.uv.x - 0.5) + sway;
                    float width = lerp(0.42, 0.05, pow(saturate(y), 0.72));
                    float shape = smoothstep(width, width * 0.15, abs(x));
                    float heightFade = smoothstep(0.0, 0.16, y) * smoothstep(1.0, 0.25, y);
                    float n = noise(float2(x * 5.0, y * 4.5 - t * 1.4));
                    a = saturate(shape * heightFade * (0.72 + n * 0.65));
                    // Hot white-yellow core -> bright orange body -> deep crimson licking tips
                    tint = lerp(float3(0.95, 0.20, 0.04), float3(1.0, 0.62, 0.12), smoothstep(0.95, 0.30, y));
                    tint = lerp(tint, float3(1.0, 0.96, 0.68), smoothstep(0.55, 0.08, y) * shape);
                }
                return half4(tint * _Intensity, a * _Color.a);
            }
            ENDHLSL
        }
    }
}
