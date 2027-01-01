Shader "Front/GrimeDecal"
{
    Properties
    {
        _BaseMap ("Decal Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-50" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "DecalScreenSpaceProjector"
            Tags { "LightMode"="DecalScreenSpaceProjector" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest GEqual
            Cull Front

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos  : TEXCOORD0;
                float3 rayOS      : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.screenPos = ComputeScreenPos(o.positionCS);
                // World-to-object view ray for depth reconstruction inside unit decal cube
                float3 camOS = TransformWorldToObject(GetCameraPositionWS());
                o.rayOS = v.positionOS.xyz - camOS;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uvScreen = i.screenPos.xy / max(i.screenPos.w, 0.0001);
                float rawDepth = SampleSceneDepth(uvScreen);
                #if UNITY_REVERSED_Z
                    if (rawDepth <= 0.00001) discard;
                #else
                    if (rawDepth >= 0.99999) discard;
                #endif

                float3 posWS = ComputeWorldSpacePosition(uvScreen, rawDepth, UNITY_MATRIX_I_VP);
                float3 posOS = TransformWorldToObject(posWS);

                // Clip strictly to the DecalProjector box bounds [-0.5, 0.5]^3
                clip(0.5 - abs(posOS));

                // Project along local +Z onto XY face
                float2 uv = posOS.xy + 0.5;
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _Color;

                // Soft fade near projector front/back faces to avoid hard stretch edges
                float zFade = saturate((0.5 - abs(posOS.z)) * 4.0);
                tex.a *= zFade;
                clip(tex.a - 0.02);
                return tex;
            }
            ENDHLSL
        }
    }
}
