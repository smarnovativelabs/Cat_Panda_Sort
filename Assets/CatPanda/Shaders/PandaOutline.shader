Shader "CatPanda/Outline"
{
 Properties { _Color("Rim",Color)=(1,.7,.1,1) }
 SubShader { Tags { "Queue"="Geometry+2" } Pass { Cull Front ZWrite Off
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "UnityCG.cginc"
 struct Vertex { float4 vertex:POSITION; float3 normal:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
 fixed4 _Color;
 float4 vert(Vertex v):SV_POSITION {
    UNITY_SETUP_INSTANCE_ID(v);
    float4 p=UnityObjectToClipPos(v.vertex);
    float3 n=mul((float3x3)UNITY_MATRIX_V,UnityObjectToWorldNormal(v.normal));
    float len=max(.001,length(n.xy));
    p.xy+=n.xy/len*(3.5/_ScreenParams.xy)*p.w;
    return p;
 }
 fixed4 frag():SV_Target {return _Color;}
 ENDCG
 } }
}

