Shader "CatPanda/Opening showroom"
{
    Properties
    {
        _MainTex("Shop atlas", 2D)="white" {}
        _BakedLight("Shop lightmap", 2D)="white" {}
        _HasBake("Lightmapped", Float)=0
        _Color("Tint", Color)=(1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float2 uvLight:TEXCOORD1; half fill:TEXCOORD2; };
            sampler2D _MainTex,_BakedLight;
            fixed4 _Color;
            half _HasBake;
            Varyings vert(appdata_full v)
            {
                Varyings o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;o.uvLight=v.texcoord1.xy;
                o.fill=.79+.21*dot(UnityObjectToWorldNormal(v.normal),half3(-.40,.82,-.41));
                return o;
            }
            fixed4 frag(Varyings i):SV_Target
            {
                half3 light=DecodeLightmap(tex2D(_BakedLight,i.uvLight));
                half3 lit=lerp(i.fill.xxx,clamp(light,.27,1.65),_HasBake);
                return fixed4(tex2D(_MainTex,i.uv).rgb*_Color.rgb*lit,1);
            }
            ENDCG
        }
    }
}
