Shader "CatPanda/Outline"
{
 Properties { _Color("Rim",Color)=(1,.7,.1,1) }
 SubShader
 {
    Tags { "Queue"="Geometry+2" }
    Cull Off ZWrite Off ZTest LEqual
    CGINCLUDE
    #include "UnityCG.cginc"
    struct Vertex { float4 vertex:POSITION; float3 normal:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
    fixed4 _Color;
    float3 _MeshCenter;
    float4 original(Vertex v):SV_POSITION
    {
        UNITY_SETUP_INSTANCE_ID(v);
        return UnityObjectToClipPos(v.vertex);
    }
    float4 expand(Vertex v,float pixels)
    {
        UNITY_SETUP_INSTANCE_ID(v);
        float4 p=UnityObjectToClipPos(v.vertex);
        float4 center=UnityObjectToClipPos(_MeshCenter);
        float2 radial=(p.xy/max(p.w,.001)-center.xy/max(center.w,.001))*_ScreenParams.xy;
        radial/=max(length(radial),.001);
        float2 n=mul((float3x3)UNITY_MATRIX_V,UnityObjectToWorldNormal(v.normal)).xy;
        n.y*=_ProjectionParams.x;
        n/=max(.001,length(n));
        n=radial+n*saturate(dot(n,radial));
        float size=clamp(_ScreenParams.y/720.0,.8,1.75);
        p.xy+=n/max(.001,length(n))*pixels*size*2/_ScreenParams.xy*p.w;
        return p;
    }
    float4 outer(Vertex v):SV_POSITION {return expand(v,8.0);}
    float4 inner(Vertex v):SV_POSITION {return expand(v,5.8);}
    fixed4 border():SV_Target {return fixed4(.22,.085,.015,1);}
    fixed4 gold():SV_Target {return _Color;}
    ENDCG
    Pass {
        // Mask the original silhouette, including separate ears, paws and face meshes.
        ColorMask 0 Cull Back ZTest Always
        Stencil { Ref 8 WriteMask 8 Comp Always Pass Replace }
        CGPROGRAM
        #pragma vertex original
        #pragma fragment border
        #pragma multi_compile_instancing
        ENDCG
    }
    Pass {
        Stencil { Ref 8 ReadMask 8 Comp NotEqual }
        CGPROGRAM
        #pragma vertex outer
        #pragma fragment border
        #pragma multi_compile_instancing
        ENDCG
    }
    Pass {
        Stencil { Ref 8 ReadMask 8 Comp NotEqual }
        CGPROGRAM
        #pragma vertex inner
        #pragma fragment gold
        #pragma multi_compile_instancing
        ENDCG
    }
 }
}

