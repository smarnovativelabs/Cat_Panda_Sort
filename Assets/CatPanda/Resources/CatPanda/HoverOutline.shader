Shader "CatPanda/Hover Outline"
{
    Properties
    {
        _Rim ("Raspberry", Color) = (1,.388,.608,1)
        _Edge ("Dark edge", Color) = (.227,.094,.173,1)
        _Opacity ("Opacity", Range(0,1)) = 1
        _OuterWidth ("Outer width", Float) = 3.5
        _InnerWidth ("Inner width", Float) = 2.15
    }
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        CGINCLUDE
        #include "UnityCG.cginc"
        fixed4 _Rim, _Edge;
        float _Opacity, _OuterWidth, _InnerWidth;
        float4 _CenterWS;
        struct Input { float4 vertex:POSITION; float3 normal:NORMAL; };
        float4 expand(Input v,float pixels)
        {
            float4 p=UnityObjectToClipPos(v.vertex);
            float2 n=mul((float3x3)UNITY_MATRIX_V,UnityObjectToWorldNormal(v.normal)).xy;
            float4 center=mul(UNITY_MATRIX_VP,float4(_CenterWS.xyz,1));
            float2 radial=(p.xy/p.w-center.xy/center.w)*_ScreenParams.xy;
            radial/=max(length(radial),.001);
            n/=max(length(n),.001);
            float2 direction=radial+n*saturate(dot(n,radial));
            p.xy+=direction/max(length(direction),.001)*pixels*2.0/_ScreenParams.xy*p.w;
            return p;
        }
        float4 outer(Input v):SV_POSITION {return expand(v,_OuterWidth);}
        float4 inner(Input v):SV_POSITION {return expand(v,_InnerWidth);}
        float4 original(Input v):SV_POSITION {return UnityObjectToClipPos(v.vertex);}
        fixed4 edge():SV_Target {return fixed4(_Edge.rgb,_Opacity);}
        fixed4 rim():SV_Target {return fixed4(_Rim.rgb,_Opacity);}
        ENDCG
        Pass
        {
            // Mask the entire silhouette even when the opaque renderer and this draw round depth differently.
            // The coloured outline passes still depth-test against the scene.
            ColorMask 0 Cull Back ZTest Always
            Stencil { Ref 32 WriteMask 32 Comp Always Pass Replace }
            CGPROGRAM
            #pragma vertex original
            #pragma fragment edge
            ENDCG
        }
        Pass
        {
            Stencil { Ref 32 ReadMask 32 Comp NotEqual }
            CGPROGRAM
            #pragma vertex outer
            #pragma fragment edge
            ENDCG
        }
        Pass
        {
            Stencil { Ref 32 ReadMask 32 Comp NotEqual }
            CGPROGRAM
            #pragma vertex inner
            #pragma fragment rim
            ENDCG
        }
    }
}
