Shader "Front/Dusk"
{
 SubShader
 {
  Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
  Cull Off ZWrite Off
  Pass
  {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Varyings {float4 pos:SV_POSITION; float3 dir:TEXCOORD0;};
   Varyings vert(float4 vertexPos:POSITION){
       Varyings o;
       o.pos=TransformObjectToHClip(vertexPos.xyz);
       o.dir=vertexPos.xyz;
       return o;
   }
   float hash(float2 p){return frac(sin(dot(p,float2(41.7,289.1)))*43758.54);}
   float noise(float2 p){
       float2 i=floor(p),f=frac(p);
       f=f*f*(3-2*f);
       return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
   }
   half4 frag(Varyings i):SV_Target{
       float3 d=normalize(i.dir);
       // Layered overcast stormy Normandy cloud deck
       float2 p=d.xz/(abs(d.y)+0.22)*1.35 + float2(0.4, -0.2);
       float n=0, a=.52;
       for(int k=0;k<5;k++){ n+=a*noise(p); p=p*2.08+float2(1.7,2.3); a*=.5; }
       float2 ph=d.xy*float2(4.2,9.0);
       float nh=0.55*noise(ph)+0.3*noise(ph*2.1+3.0)+0.15*noise(ph*4.3);
       float cloud=lerp(nh,n,smoothstep(.04,.35,abs(d.y)));

       // Cool slate overcast base -> pale steel horizon break
       float3 zenith=float3(0.24,0.29,0.36);
       float3 midSky=float3(0.38,0.44,0.50);
       float3 horizon=float3(0.62,0.68,0.73);
       float hFade=smoothstep(-0.04,0.24,d.y);
       float zFade=smoothstep(0.18,0.65,d.y);
       float3 sky=lerp(horizon,midSky,hFade);
       sky=lerp(sky,zenith,zFade);

       // Dark storm cloud bellies
       float3 darkCloud=float3(0.15,0.18,0.22);
       float3 lightCloud=float3(0.56,0.62,0.67);
       float cMix=smoothstep(0.28,0.76,cloud);
       sky=lerp(sky,lerp(darkCloud,lightCloud,smoothstep(0.75,0.22,cloud)),cMix*0.82);

       // Subtle pale break behind the center-left ocean horizon
       float breakGlow=pow(saturate(dot(d,normalize(float3(-0.18,0.08,1.0)))),8.0);
       sky+=float3(0.16,0.19,0.22)*breakGlow*(1.0-smoothstep(0.05,0.38,d.y));

       return half4(pow(max(sky,0.001),2.2),1);
   }
   ENDHLSL
  }
 }
}
