Shader "Front/AdditiveTrail"
{
    Properties
    {
        _Intensity ("Glow Intensity", Float) = 3.2
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Soft vertical core glow across trail ribbon width
                float edge = 1.0 - abs(i.uv.y * 2.0 - 1.0);
                float core = edge * edge;
                float3 rgb = i.color.rgb * (_Intensity * (0.45 + core * 1.15));
                float alpha = saturate(i.color.a * core);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
