Shader "Front/SoftGlow"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.7, 0.3, 1)
        _Intensity ("Intensity", Float) = 2.0
        _Mode ("Mode 0=Dot 1=Streak 2=Star", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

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

            half4 frag(Output i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float a = 0.0;
                if (_Mode < 0.5)
                {
                    // Soft radial spark / ember glow (zero square edges!)
                    float d = length(p) * 2.0;
                    a = pow(saturate(1.0 - d), 2.4);
                }
                else if (_Mode < 1.5)
                {
                    // Thin tapered rain / tracer streak
                    float dx = abs(p.x) * 2.0;
                    float dy = abs(p.y) * 2.0;
                    a = pow(saturate(1.0 - dx), 1.8) * pow(saturate(1.0 - dy), 1.4);
                }
                else
                {
                    // Multi-ray crisp muzzle star flash
                    float d = length(p) * 2.0;
                    float core = pow(saturate(1.0 - d), 2.8);
                    float2 ps = length(p) < 0.0001 ? float2(0.0001, 0.0) : p;
                    float ang = atan2(ps.y, ps.x);
                    float rays = pow(abs(cos(ang * 4.0)), 6.0) * pow(saturate(1.0 - d * 0.92), 1.6);
                    float crossRay = pow(abs(sin(ang * 2.0)), 8.0) * pow(saturate(1.0 - d * 0.78), 1.9);
                    a = saturate(core * 1.15 + rays * 0.65 + crossRay * 0.45);
                }
                half3 rgb = _Color.rgb * _Intensity * (0.75 + a * 0.55);
                return half4(rgb, a * _Color.a);
            }
            ENDHLSL
        }
    }
}
