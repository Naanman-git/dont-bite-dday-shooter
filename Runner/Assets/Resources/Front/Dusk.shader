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
       // Brighter dramatic Normandy overcast cloud deck with crisp horizon break
       float2 p=d.xz/(abs(d.y)+0.24)*1.28 + float2(0.45, -0.15);
       float n=0, a=.52;
       for(int k=0;k<5;k++){ n+=a*noise(p); p=p*2.05+float2(1.7,2.3); a*=.5; }
       float2 ph=d.xy*float2(3.8,8.5);
       float nh=0.55*noise(ph)+0.3*noise(ph*2.1+3.0)+0.15*noise(ph*4.3);
       float cloud=lerp(nh,n,smoothstep(.04,.32,abs(d.y)));

       // Neutral overcast Normandy sky -> clean misty horizon
       float3 sunDir=normalize(float3(-0.24,0.14,1.0));
       float sunDot=max(saturate(dot(d,sunDir)),0.0001);
       float3 zenith=float3(0.33,0.36,0.40);
       float3 midSky=float3(0.50,0.53,0.57);
       float3 horizon=float3(0.70,0.72,0.74);
       float hFade=smoothstep(-0.04,0.24,d.y);
       float zFade=smoothstep(0.18,0.72,d.y);
       float3 sky=lerp(horizon,midSky,hFade);
       sky=lerp(sky,zenith,zFade);

       // Subtle analytical Rayleigh/Mie atmospheric scattering toward the low overcast sun break
       float airMass=exp(-max(d.y,0.0)*5.5);
       float mieWide=pow(sunDot,6.0);
       float mieCore=pow(sunDot,38.0);
       sky+=float3(0.14,0.14,0.13)*airMass*mieWide;
       sky+=float3(0.24,0.23,0.21)*mieCore*(1.0-smoothstep(0.08,0.46,d.y));

       // Sculpted storm clouds with crisp silver rims
       float3 darkCloud=float3(0.25,0.27,0.30);
       float3 lightCloud=lerp(float3(0.72,0.74,0.76),float3(0.82,0.81,0.79),mieWide*0.45);
       float cMix=smoothstep(0.26,0.74,cloud);
       float cloudAlpha=cMix*0.76*smoothstep(-0.02,0.12,d.y);
       sky=lerp(sky,lerp(darkCloud,lightCloud,smoothstep(0.74,0.20,cloud)),cloudAlpha);

       // Seamless lower-band aerial sea-haze veil
       float hazeBand=exp(-max(d.y+0.01,0.0)*14.0);
       float3 hazeCol=lerp(float3(0.60,0.62,0.65),float3(0.70,0.70,0.69),mieWide*0.45);
       sky=lerp(sky,hazeCol,hazeBand*0.58);

       // Final subtle horizon sun break glow
       sky+=float3(0.12,0.12,0.11)*pow(sunDot,9.0)*(1.0-smoothstep(0.05,0.42,d.y));

       return half4(pow(max(sky,0.001),2.05),1);
   }
   ENDHLSL
  }
 }
}
