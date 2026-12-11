Shader "CatPanda/Slot Ghost"
{
    Properties
    {
        _Mint ("Mint fill", Color) = (.639,.914,.788,1)
        _Rim ("Cream rim", Color) = (1,.953,.847,1)
        _Shine ("Arrival highlight", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
        Cull Back
        CGINCLUDE
        #include "UnityCG.cginc"
        struct Input {float4 vertex:POSITION;float3 normal:NORMAL;};
        struct Output {float4 pos:SV_POSITION;half3 normal:TEXCOORD0;float3 toEye:TEXCOORD1;float3 world:TEXCOORD2;};
        Output vert(Input v)
        {
            Output o;o.pos=UnityObjectToClipPos(v.vertex);
            o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.normal=UnityObjectToWorldNormal(v.normal);
            o.toEye=WorldSpaceViewDir(v.vertex);
            return o;
        }
        fixed4 _Mint,_Rim;
        float4 _CenterWS;
        float _Shine,_SweepH;
        float3 _SweepDir;
        Output expand(Input v)
        {
            Output o=vert(v);
            float4 center=mul(UNITY_MATRIX_VP,float4(_CenterWS.xyz,1));
            float2 radial=(o.pos.xy/o.pos.w-center.xy/center.w)*_ScreenParams.xy;
            o.pos.xy+=radial/max(length(radial),.001)*2.9/_ScreenParams.xy*o.pos.w;
            return o;
        }
        fixed4 edge(Output i):SV_Target {return fixed4(_Rim.rgb,.89);}
        fixed4 depth(Output i):SV_Target {return 0;}
        fixed4 ghost(Output i):SV_Target
        {
            half facing=abs(dot(normalize(i.normal),normalize(i.toEye)));
            half rim=1-smoothstep(.08,.43,facing);
            float3 d=i.world-_CenterWS.xyz;
            float lane=dot(d,_SweepDir)+d.y*_SweepH*.55;
            half glint=(1-smoothstep(.045,.20,abs(lane-lerp(-1,1,_Shine))))*.90;
            return fixed4(lerp(_Mint.rgb,_Rim.rgb,saturate(rim+glint)),saturate(lerp(.25,.98,rim)+glint*.66));
        }
        ENDCG
        // Only the frontmost surface of the actual plush contributes translucent colour.
        Pass
        {
            ColorMask 0 ZWrite On
            Stencil { Ref 16 WriteMask 16 Comp Always Pass Replace }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment depth
            ENDCG
        }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 16 ReadMask 16 Comp NotEqual }
            CGPROGRAM
            #pragma vertex expand
            #pragma fragment edge
            ENDCG
        }
        Pass
        {
            ZTest Equal ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment ghost
            ENDCG
        }
    }
}
