Shader "CatPanda/Rack Guide"
{
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
        Cull Back ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        // Reserve one bit separate from search (8), slot (16) and hover (32).
        // Each pixel is shaded only once, even across overlapping shelf boards.
        Stencil { Ref 4 ReadMask 4 WriteMask 4 Comp NotEqual Pass Replace }
        CGINCLUDE
        #include "UnityCG.cginc"
        float3 _CenterWS;
        struct Varyings { float4 position : SV_POSITION; half strength : TEXCOORD0; };
        Varyings projectRack(float4 vertex, float width)
        {
            Varyings o;
            float4 clip=UnityObjectToClipPos(vertex);
            float4 center=UnityWorldToClipPos(_CenterWS);
            float2 radial=(clip.xy*center.w-center.xy*clip.w)*_ScreenParams.xy;
            float2 direction=radial/max(length(radial),.0001);
            float scale=clamp(_ScreenParams.y/720.0,.8,2.4);
            clip.xy+=direction*width*scale*2.0*clip.w/_ScreenParams.xy;
            o.position=clip;
            o.strength=smoothstep(1.3,4.5,distance(_WorldSpaceCameraPos,_CenterWS));
            return o;
        }
        Varyings body(float4 vertex:POSITION){return projectRack(vertex,0);}
        Varyings rim(float4 vertex:POSITION){return projectRack(vertex,3);}
        Varyings halo(float4 vertex:POSITION){return projectRack(vertex,5.5);}
        fixed4 lit(Varyings i):SV_Target {return fixed4(1,.80,.27,.035+.085*i.strength);}
        fixed4 hidden(Varyings i):SV_Target {return fixed4(1,.62,.06,.12+.29*i.strength);}
        fixed4 gold(Varyings i):SV_Target {return fixed4(1,.79,.18,.72+.28*i.strength);}
        fixed4 glow(Varyings i):SV_Target {return fixed4(1,.48,.01,.17+.20*i.strength);}
        ENDCG
        Pass
        {
            ZTest LEqual
            Offset -1,-1
            CGPROGRAM
            #pragma vertex body
            #pragma fragment lit
            ENDCG
        }
        Pass
        {
            ZTest Greater
            CGPROGRAM
            #pragma vertex body
            #pragma fragment hidden
            ENDCG
        }
        Pass
        {
            ZTest Always
            CGPROGRAM
            #pragma vertex rim
            #pragma fragment gold
            ENDCG
        }
        Pass
        {
            ZTest Always
            CGPROGRAM
            #pragma vertex halo
            #pragma fragment glow
            ENDCG
        }
    }
}
