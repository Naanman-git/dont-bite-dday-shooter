Shader "Front/Smoke"
{
 SubShader
 {
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
  Pass
  {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Output {float4 pos:SV_POSITION; float2 uv:TEXCOORD0;};
   Output vert(float3 positionOS:POSITION,float2 uv:TEXCOORD0){
    Output o;
    o.pos=TransformObjectToHClip(positionOS);
    o.uv=uv-.5;
    return o;
   }
   float hash(float2 p){return frac(sin(dot(p,float2(44.3,175.1)))*19624.76);}
   float noise(float2 p){
    float2 cell=floor(p),t=frac(p);
    t=t*t*(3-2*t);
    return lerp(lerp(hash(cell),hash(cell+float2(1,0)),t.x),lerp(hash(cell+float2(0,1)),hash(cell+1),t.x),t.y);
   }
   half4 frag(Output i):SV_Target{
    float2 p=i.uv*4.8+_Time.y*.065;
    float n=.54*noise(p)+.27*noise(p*2.1)+.13*noise(p*4.1)+.06*noise(p*8.2);
    float a=1-smoothstep(.04,.48,length(i.uv)+.34*(n-.5));
    return half4(float3(.028,.030,.034)+.062*n,.62*a);
   }
   ENDHLSL
  }
 }
}
