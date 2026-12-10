Shader "CatPanda/Plush"
{
 Properties { _MainTex ("Atlas", 2D) = "white" {} _Color("Tint", Color) = (1,1,1,1) }
 SubShader
 {
  Tags { "RenderType"="Opaque" }
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #pragma multi_compile_fog
   #include "UnityCG.cginc"
   struct Vertex { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Varying { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half light:TEXCOORD1; UNITY_FOG_COORDS(2) };
   sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color;
   Varying vert(Vertex v) {
     UNITY_SETUP_INSTANCE_ID(v);
     Varying o; o.pos=UnityObjectToClipPos(v.vertex);
     o.uv=TRANSFORM_TEX(v.uv,_MainTex);
     half3 n=UnityObjectToWorldNormal(v.normal);
     o.light=.83h+.17h*dot(n,half3(-.35,.82,.45));
     UNITY_TRANSFER_FOG(o,o.pos); return o;
   }
   fixed4 frag(Varying i):SV_Target {
     fixed4 c=tex2D(_MainTex,i.uv)*_Color;
     c.rgb*=i.light;
     UNITY_APPLY_FOG(i.fogCoord,c); return c;
   }
   ENDCG
  }
 }
}

